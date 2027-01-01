using System;
using System.Collections.Generic;

namespace PayNSprayOverhaul {
    internal interface IResprayBackend {
        bool Safe {get;}
        bool Healthy {get;}
        bool TargetExists {get;}
        int Money {get;}
        int Wanted {get;}
        bool FreeRespray {get;}
        void ConsumeFreeRespray();
        VehicleAppearance Capture();
        void ApplyPaint(int[] colors);
        void Clean();
        bool ChargeIfUnchanged(int money,int price);
        WantedClearStatus ClearWantedAfterRespray(int expected);
        void RememberPaint(int[] colors,bool paymentPending);
        void ForgetPaint();
        void Log(string text);
    }
    internal sealed class ResprayService {
        private readonly IResprayBackend backend;
        public readonly List<PaintPreset> Presets;
        public readonly int FactoryPrice,CustomPrice;
        public int FactoryQuote {get{return backend.FreeRespray?0:FactoryPrice;}}
        public int CustomQuote {get{return backend.FreeRespray?0:CustomPrice;}}
        public int Price {get{return IsCustom?CustomQuote:FactoryQuote;}}
        private readonly List<int> customIndices=new List<int>();
        private int[] customColors;
        public bool IsCustom {get;private set;}
        public int Channel {get;private set;}
        public bool CustomAvailable {get{return customIndices.Count>0;}}
        private VehicleAppearance committed;
        private bool uncertain;
        private bool wantedPending;
        private bool cleaningFailed;
        public bool Active {get;private set;}
        public int Index {get;private set;}
        public string Status {get;private set;}
        public PaintPreset Selected {get{return IsCustom?new PaintPreset(customColors[0],customColors[1],customColors[2],customColors[3]):Presets[Index];}}
        public bool IsCurrent {get{return committed!=null && Selected.Matches(committed.Colors);}}
        public ResprayService(IResprayBackend backend,List<PaintPreset> presets,int price,PaintPalette palette=null,int customPrice=500) {
            if(price<0 || customPrice<0)throw new ArgumentOutOfRangeException("price");this.backend=backend;Presets=presets;FactoryPrice=price;CustomPrice=customPrice;
            if(palette!=null){customIndices.AddRange(palette.Rgb.Keys);customIndices.Sort();}
        }
        public bool Begin(bool custom=false) {
            if(Active)return IsCustom==custom;
            if(!backend.Safe){Status="Respray unavailable: vehicle/control status changed.";return false;}
            if(custom?!CustomAvailable:Presets.Count==0){Status=custom?"Custom respray unavailable: no valid palette colors.":"Respray unavailable: no factory presets for this vehicle.";return false;}
            if(!backend.Healthy){Status="Repair your vehicle before respraying.";return false;}
            committed=backend.Capture();IsCustom=custom;Channel=0;customColors=(int[])committed.Colors.Clone();Index=Presets.FindIndex(p=>p.Matches(committed.Colors));if(Index<0)Index=0;
            backend.RememberPaint(committed.Colors,false);Active=true;uncertain=false;wantedPending=false;cleaningFailed=false;
            backend.Log("PAINT selection begin; mode="+(IsCustom?"custom":"factory")+"; price="+Price+"; committed="+committed);Preview();return true;
        }
        private void Preview() {
            if(!backend.Safe || !backend.Healthy)throw new InvalidOperationException("Paint preview no longer safe/healthy");
            backend.ApplyPaint(Selected.Colors);
            var expected=new VehicleAppearance(Selected.Colors,committed.Extras,committed.Livery);
            if(!expected.Matches(backend.Capture()))throw new InvalidOperationException("Paint readback or extras/livery changed");
            Status=IsCurrent?"Current paint":"Preview only";
            backend.Log("PAINT preview="+Selected+"; money="+backend.Money+"; wanted="+backend.Wanted);
        }
        public void Move(int step){
            if(!Active || uncertain || step==0)return;
            if(IsCustom){int at=customIndices.IndexOf(customColors[Channel]);if(at<0)at=step>0?-1:0;customColors[Channel]=customIndices[(at+step%customIndices.Count+customIndices.Count)%customIndices.Count];}
            else Index=(Index+step%Presets.Count+Presets.Count)%Presets.Count;
            Preview();
        }
        public void MoveChannel(int step){if(Active && IsCustom && !uncertain)Channel=(Channel+step%4+4)%4;}
        public bool CanConfirm() {
            if(!Active || uncertain || !backend.Safe || !backend.Healthy){Status="Purchase blocked";return false;}
            if(IsCurrent){Status="Already current - no charge";return false;}
            if(backend.Money<Price){Status="Insufficient funds";return false;}
            return true;
        }
        public bool LastPurchaseSucceeded {get;private set;}
        public string Purchase() {
            LastPurchaseSucceeded=false;
            if(!CanConfirm())return Status;
            int cash=backend.Money,wanted=backend.Wanted;
            bool free=backend.FreeRespray;int price=free?0:(IsCustom?CustomPrice:FactoryPrice);
            if(cash<price)return Status="Insufficient funds";
            var next=new VehicleAppearance(Selected.Colors,committed.Extras,committed.Livery);
            if(!next.Matches(backend.Capture()))throw new InvalidOperationException("Paint changed outside selection");
            if(!backend.Safe || backend.Wanted!=wanted)return Status="Purchase blocked";
            backend.RememberPaint(next.Colors,true);
            bool charged;
            try {
                charged=backend.ChargeIfUnchanged(cash,price);
            }catch {
                // A debit may already have occurred. Keep the selected paint and never charge again.
                committed=next;uncertain=true;Status="Payment uncertain - purchases blocked";throw;
            }
            if(!charged){backend.RememberPaint(committed.Colors,false);return Status="Payment conflict - no charge";}
            committed=next;
            LastPurchaseSucceeded=true;
            bool freeConsumptionFailed=false;
            if(free){try{backend.ConsumeFreeRespray();}catch(Exception ex){uncertain=true;freeConsumptionFailed=true;backend.Log("PAINT free entitlement consumption unconfirmed; subsequent purchases blocked: "+ex.Message);}}
            backend.RememberPaint(committed.Colors,false);
            WantedClearStatus wantedStatus=WantedClearStatus.Retained;
            try {wantedStatus=backend.ClearWantedAfterRespray(wanted);}
            catch(Exception ex){backend.Log("PAINT purchased; wanted clear failed: "+ex.Message);}
            wantedPending=wantedStatus==WantedClearStatus.Pending;
            cleaningFailed=false;
            try {backend.Clean();}
            catch(Exception ex){cleaningFailed=true;backend.Log("PAINT purchased; cleaning failed: "+ex.Message);return Status="Purchased - cleaning failed";}
            backend.Log("PAINT purchased="+Selected+"; price="+price+"; free="+free+"; money="+backend.Money+"; wanted="+backend.Wanted);
            return Status=freeConsumptionFailed?"Purchased - free setting confirmation failed":wantedStatus==WantedClearStatus.Clear?"Purchased":wantedPending?"Purchased - clearing wanted level":"Purchased - wanted level retained";
        }
        public bool CompleteWantedCheck(bool cleared) {
            if(!wantedPending)return false;wantedPending=false;
            if(Active && IsCurrent && !cleaningFailed){Status=cleared?"Purchased":"Purchased - wanted status changed";return true;}
            return false;
        }
        public void Cancel() {
            if(!Active)return;
            if(!backend.TargetExists){backend.ForgetPaint();Active=false;backend.Log("PAINT target lost; no other vehicle modified");return;}
            backend.ApplyPaint(committed.Colors);
            if(!committed.Matches(backend.Capture()))throw new InvalidOperationException("Paint rollback not verified");
            backend.ForgetPaint();Active=false;backend.Log("PAINT selection closed; committed restored="+committed);
        }
    }
}
