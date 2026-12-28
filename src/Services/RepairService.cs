using System;

namespace PayNSprayOverhaul {
    internal sealed class VehicleAppearance {
        public int[] Colors {get;private set;}
        public bool[] Extras {get;private set;}
        public int? Livery {get;private set;}
        public VehicleAppearance(int[] colors,bool[] extras,int? livery) {
            if(colors==null || colors.Length!=4 || extras==null)throw new ArgumentException("Incomplete appearance");
            Colors=(int[])colors.Clone();Extras=(bool[])extras.Clone();Livery=livery;
        }
        public bool Matches(VehicleAppearance other) {
            if(other==null || Livery!=other.Livery || Extras.Length!=other.Extras.Length)return false;
            for(int i=0;i<4;i++)if(Colors[i]!=other.Colors[i])return false;
            for(int i=0;i<Extras.Length;i++)if(Extras[i]!=other.Extras[i])return false;
            return true;
        }
        public override string ToString(){return "colors="+String.Join(",",Colors)+"; extras="+String.Join(",",Array.ConvertAll(Extras,b=>b?"1":"0"))+"; livery="+(Livery.HasValue ? Livery.Value.ToString() : "none");}
    }
    internal interface IRepairBackend {
        bool Safe {get;}
        bool NeedsService {get;}
        int Money {get;}
        int Wanted {get;}
        VehicleAppearance Capture();
        void Fix();
        void Clean();
        void Restore(VehicleAppearance original);
        bool MechanicalRepairVerified();
        bool ChargeIfUnchanged(int expectedMoney,int price);
        void Log(string message);
    }
    internal enum RepairResult { Success,Pending,NotNeeded,AlreadyAttempted,Unsafe,InsufficientFunds,AppearanceMismatch,HealthMismatch,PaymentConflict,PaymentUncertain,Failed }
    internal sealed class RepairService {
        private readonly IRepairBackend backend;
        private int price;
        private readonly Func<int> requote;
        private bool busy,paymentUncertain;
        private VehicleAppearance pendingAppearance;
        public bool Attempted {get{return busy || Completed || paymentUncertain;}}
        public bool Completed {get;private set;}
        public int Price {get{return price;}}
        public bool NeedsService {get{return backend.NeedsService;}}
        public RepairService(IRepairBackend backend,int price,Func<int> requote=null){if(price<0)throw new ArgumentOutOfRangeException("price");this.backend=backend;this.price=price;this.requote=requote;}
        public bool RefreshQuote(){if(requote!=null && !Attempted){try{int next=requote();if(next<0)return false;price=next;}catch{return false;}}return true;}
        public RepairResult CheckRequest(){
            if(Attempted)return RepairResult.AlreadyAttempted;
            if(!backend.Safe)return RepairResult.Unsafe;
            if(pendingAppearance!=null){
                try{backend.Restore(pendingAppearance);if(!pendingAppearance.Matches(backend.Capture()))return RepairResult.AppearanceMismatch;pendingAppearance=null;}
                catch{return RepairResult.AppearanceMismatch;}
            }
            if(!backend.NeedsService)return RepairResult.NotNeeded;
            if(!RefreshQuote())return RepairResult.Failed;
            if(backend.Money<price)return RepairResult.InsufficientFunds;
            return RepairResult.Success;
        }
        public RepairResult Execute() {
            var check=CheckRequest();if(check!=RepairResult.Success)return check;
            int money=backend.Money,wanted=backend.Wanted;
            if(money<price)return RepairResult.InsufficientFunds;
            busy=true;
            VehicleAppearance original=null;
            bool paymentStarted=false;
            try {
                original=backend.Capture();backend.Log("REPAIR before: "+original+"; money="+money+"; wanted="+wanted);
                if(!backend.Safe)return RepairResult.Unsafe;
                pendingAppearance=original;
                try {backend.Fix();} finally {if(original!=null)backend.Restore(original);}
                backend.Clean();
                var after=backend.Capture();backend.Log("REPAIR after: "+after+"; money="+backend.Money+"; wanted="+backend.Wanted);
                if(!original.Matches(after))return RepairResult.AppearanceMismatch;
                pendingAppearance=null;
                if(!backend.MechanicalRepairVerified())return RepairResult.HealthMismatch;
                if(!backend.Safe || backend.Wanted!=wanted)return RepairResult.Unsafe;
                paymentStarted=true;
                if(!backend.ChargeIfUnchanged(money,price)){paymentStarted=false;return RepairResult.PaymentConflict;}
                Completed=true;return RepairResult.Success;
            } catch(Exception ex) {
                paymentUncertain=paymentStarted;
                try{backend.Log("REPAIR error; "+(paymentStarted ? "payment uncertain, retry blocked: " : "no charge requested: ")+ex);}catch{}
                return paymentStarted ? RepairResult.PaymentUncertain : RepairResult.Failed;
            } finally {busy=false;if(!Attempted)RefreshQuote();}
        }
    }
}
