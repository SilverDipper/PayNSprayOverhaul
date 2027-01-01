using System;
namespace PayNSprayOverhaul {
    internal interface IServiceActivitySignal {
        void Begin();
        void Tick();
        void End();
    }
    internal interface IServiceEffects {
        bool Safe {get;}
        bool Black {get;}
        bool Visible {get;}
        void FadeOut();
        void FadeIn();
        void Finish();
        void Cancel();
        void PaintSound();
        void StopPaintSound();
        void Log(string text);
    }
    internal sealed class ServiceTransition {
        private readonly IServiceEffects effects;
        private readonly IServiceActivitySignal signal;
        private Func<bool> work;
        private DateTime deadline;
        private bool waitingIn;
        private bool soundAtStart;
        public bool Active {get;private set;}
        public bool Failed {get;private set;}
        public bool FadingIn {get{return Active && waitingIn;}}
        public ServiceTransition(IServiceEffects effects,IServiceActivitySignal signal=null){this.effects=effects;this.signal=signal;}
        private void Signal(Action<IServiceActivitySignal> action){if(signal==null)return;try{action(signal);}catch(Exception e){try{effects.Log("Mission signal unavailable: "+e.Message);}catch{}}}
        public bool Begin(DateTime now,Func<bool> action,bool startPaintSound=false) {
            if(Active || !effects.Safe || !effects.Visible)return false;
            work=action;waitingIn=false;soundAtStart=startPaintSound;Failed=false;Active=true;deadline=now.AddSeconds(4);
            try{Signal(s=>s.Begin());effects.FadeOut();if(soundAtStart)Sound(effects.PaintSound);return true;}catch{Cancel();return false;}
        }
        public void Tick(DateTime now) {
            if(!Active)return;
            try {
                if(!effects.Safe || now>=deadline){Cancel();return;}
                Signal(s=>s.Tick());
                if(!waitingIn && effects.Black) {
                    var action=work;work=null; // Mark consumed before any service mutation.
                    bool purchased=action();
                    if(soundAtStart && !purchased)Sound(effects.StopPaintSound);
                    effects.FadeIn();waitingIn=true;deadline=now.AddSeconds(4);
                } else if(waitingIn && effects.Visible){effects.Finish();Active=false;Signal(s=>s.End());}
            }catch(Exception ex){effects.Log("Transition interrupted: "+ex.Message);Cancel();}
        }
        private void Sound(Action action){try{action();}catch(Exception ex){effects.Log("SFX failed: "+ex.Message);}}
        public void Cancel(){try{effects.Cancel();}finally{Active=false;Failed=true;work=null;Signal(s=>s.End());}}
    }
}
