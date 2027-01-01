using System;

namespace PayNSprayOverhaul {
    internal enum ServiceSessionState { Idle,Closing,Ready,RepairProcessing,PaintSelection,PaintProcessing,Opening,WaitingForExit,Finished,Aborted }
    internal interface IServiceSessionBackend {
        bool Safe {get;}
        bool Inside {get;}
        int DoorState {get;}
        void TakeControls();
        void ReleaseControls();
        void StartCamera();
        void StartExitCamera();
        void StopCamera();
        void CloseDoor();
        void OpenDoor();
        void Report(string message);
        void Log(string message);
    }
    internal sealed class ServiceSession {
        private readonly IServiceSessionBackend backend;
        private readonly RepairService repair;
        private readonly ServiceTransition transition;
        private ServiceSessionState afterTransition;
        public bool ServiceInterrupted {get{return transition!=null && transition.Failed;}}
        public bool PaintFadingIn {get{return State==ServiceSessionState.PaintProcessing && transition!=null && transition.FadingIn && Paint!=null && Paint.LastPurchaseSucceeded;}}
        public bool PaintRevealed(ServiceSessionState before){
            return before==ServiceSessionState.PaintProcessing && State==ServiceSessionState.PaintSelection
                && !ServiceInterrupted && Paint!=null && Paint.LastPurchaseSucceeded;
        }
        public string Message {get;private set;}
        private void Notify(string message){Message=message;backend.Report(message);}
        public readonly ResprayService Paint;
        public int MenuIndex {get;private set;}
        public bool RepairAttempted {get{return repair.Attempted;}}
        public bool RepairCompleted {get{return repair.Completed;}}
        public bool RepairNeeded {get;private set;}
        public int RepairPrice {get{return repair.Price;}}
        public void MoveMenu(int step){if(State==ServiceSessionState.Ready)MenuIndex=(MenuIndex+step%4+4)%4;}
        public void ActivateMenu(DateTime now) {
            if(State!=ServiceSessionState.Ready)return;
            if(MenuIndex==0)Repair();else if(MenuIndex==1)SelectPaint(now);else if(MenuIndex==2)SelectPaint(now,true);else RequestExit();
        }
        // Only mechanical door transitions have a watchdog. Normal menus have
        // no expiry, including idle selection, previews and post-purchase use.
        private DateTime doorDeadline,exitCameraDeadline;
        private bool exitRequested;
        public ServiceSessionState State {get;private set;}
        public bool Active {get{return State!=ServiceSessionState.Idle && State!=ServiceSessionState.Finished && State!=ServiceSessionState.Aborted;}}
        public ServiceSession(IServiceSessionBackend backend,RepairService repair,int price,ResprayService paint=null,ServiceTransition transition=null){this.backend=backend;this.repair=repair;Paint=paint;this.transition=transition;Message="Choose a service.";RepairNeeded=true;}
        private void Set(ServiceSessionState value){State=value;backend.Log("SESSION state="+value);}
        public void Begin(DateTime now) {
            if(State!=ServiceSessionState.Idle || !backend.Safe || !backend.Inside)return;
            Set(ServiceSessionState.Closing);doorDeadline=now.AddSeconds(10);
            try {backend.TakeControls();backend.StartCamera();backend.CloseDoor();}catch(Exception ex){backend.Log("SESSION begin failed: "+ex.Message);Abort();}
        }
        public void RequestExit(){if(transition==null || !transition.Active)exitRequested=true;}
        public void Back() {
            if(State==ServiceSessionState.PaintSelection){Paint.Cancel();Set(ServiceSessionState.Ready);Message="Choose a service.";}
            else RequestExit();
        }
        public void SelectPaint(DateTime now,bool custom=false) {
            if(State!=ServiceSessionState.Ready || Paint==null)return;
            if(Paint.Begin(custom))Set(ServiceSessionState.PaintSelection);
            Notify(Paint.Status);
        }
        public RepairResult Repair() {
            if(State!=ServiceSessionState.Ready || !backend.Safe)return RepairResult.Unsafe;
            if(repair.Attempted){Notify("This repair has already been processed.");return RepairResult.AlreadyAttempted;}
            var check=repair.CheckRequest();if(check!=RepairResult.Success){if(check==RepairResult.NotNeeded)RepairNeeded=false;Notify(check==RepairResult.NotNeeded?"Your vehicle does not need repairs.":check==RepairResult.InsufficientFunds?"You do not have enough money.":"Service is unavailable right now.");return check;}
            if(transition!=null) {
                if(!transition.Begin(DateTime.UtcNow,()=>{ApplyRepair();return false;})){Notify("Service is unavailable right now.");return RepairResult.Unsafe;}
                afterTransition=ServiceSessionState.Ready;Set(ServiceSessionState.RepairProcessing);Message="Repairing your vehicle...";return RepairResult.Pending;
            }
            return ApplyRepair();
        }
        private RepairResult ApplyRepair() {
            Set(ServiceSessionState.RepairProcessing);
            var result=repair.Execute();
            RepairNeeded=repair.NeedsService;
            Notify(result==RepairResult.Success ? "Your vehicle has been repaired and washed." : result==RepairResult.NotNeeded?"Your vehicle does not need repairs.":result==RepairResult.InsufficientFunds?"You do not have enough money.":"Repair could not be completed.");
            if(transition==null)Set(ServiceSessionState.Ready);return result;
        }
        public void PurchasePaint() {
            if(State!=ServiceSessionState.PaintSelection || Paint==null)return;
            if(!Paint.CanConfirm()){Notify(Paint.Status);return;}
            if(transition==null){Notify(Paint.Purchase());return;}
            if(!transition.Begin(DateTime.UtcNow,()=>{string result=Paint.Purchase();Notify(result);return Paint.LastPurchaseSucceeded;},true)){Notify("Service is unavailable right now.");return;}
            afterTransition=ServiceSessionState.PaintSelection;Set(ServiceSessionState.PaintProcessing);Message="Applying new paint...";
        }
        public void Abort() {
            // The control release must be attempted even if opening a door fails.
            try {try {if(transition!=null)transition.Cancel();}finally {try {if(Paint!=null)Paint.Cancel();}finally {try {backend.StopCamera();}finally {backend.ReleaseControls();}}}}finally {
                try {backend.OpenDoor();}catch(Exception ex){backend.Log("SESSION door cleanup deferred: "+ex.Message);}
                Set(ServiceSessionState.Aborted);
            }
        }
        public void Tick(DateTime now) {
            if(!Active)return;
            try {
                if(!backend.Safe){Abort();return;}
                if(transition!=null && transition.Active) {
                    transition.Tick(now);
                    if(!transition.Active){Set(afterTransition);RepairNeeded=repair.NeedsService;if(transition.Failed)Notify("Service interrupted. Please check your vehicle.");}
                    return;
                }
                if(State==ServiceSessionState.WaitingForExit) {
                    if(!backend.Inside || now>=exitCameraDeadline){backend.StopCamera();Set(ServiceSessionState.Finished);}
                    return;
                }
                if(State==ServiceSessionState.Opening && !backend.Inside)backend.StopCamera();
                if(!backend.Inside && State!=ServiceSessionState.Opening){Abort();return;}
                bool doorExpired=(State==ServiceSessionState.Closing || State==ServiceSessionState.Opening) && now>=doorDeadline;
                if(exitRequested || doorExpired) {
                    if(State!=ServiceSessionState.Opening) {
                        if(Paint!=null)Paint.Cancel();
                        try {backend.StartExitCamera();}finally {backend.ReleaseControls();}
                        backend.OpenDoor();Set(ServiceSessionState.Opening);doorDeadline=now.AddSeconds(10);exitRequested=false;
                    } else if(doorExpired){Abort();return;}
                }
                if(State==ServiceSessionState.Closing && backend.DoorState==0) {
                    RepairNeeded=repair.NeedsService;
                    Set(ServiceSessionState.Ready);
                    Message="Choose a service.";
                } else if(State==ServiceSessionState.Opening && backend.DoorState==1) {
                    Set(ServiceSessionState.WaitingForExit);exitCameraDeadline=now.AddSeconds(45);
                    Notify("Drive out when you are ready.");
                }
            } catch(Exception ex){backend.Log("SESSION error: "+ex.Message);Abort();}
        }
    }
}
