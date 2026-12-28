using System;

namespace PayNSprayOverhaul {
    internal enum AutomaticGarageAction { None, Acquire, Release, Close }
    internal sealed class AutomaticGarageInput {
        public bool DriverEligible {get;set;}
        public bool InApproachZone {get;set;}
        public bool FarAway {get;set;}
        public bool AcquisitionSafe {get;set;}
        public bool VehicleInside {get;set;}
        public bool ParkedAtCenter {get;set;}
        public bool OutsideClear {get;set;}
        public bool Owned {get;set;}
        public bool Releasing {get;set;}
        public bool JournalExists {get;set;}
    }
    // Garage ownership and individual visits have separate lifetimes.
    // A clear exit rearms a visit without restoring vanilla garage type.
    internal sealed class AutomaticGarageApproach {
        public bool Blocked {get;private set;}
        private bool closedOnce;
        private DateTime? stoppedSince;
        private DateTime? outsideSince;
        public bool VisitReady {get{return !closedOnce;}}
        public void BlockUntilAway(){Blocked=true;closedOnce=true;stoppedSince=null;outsideSince=null;}
        public void MarkDoorHandled(){closedOnce=true;stoppedSince=null;outsideSince=null;}
        public static bool InFrontApproach(float dx,float dy,float dz,float speed) {
            return Math.Abs(dx)<=10f && dy>=13f && dy<=39f && Math.Abs(dz)<=5f && speed>=0f && speed<=8f;
        }
        public static bool ParkedNearCenter(float dx,float dy,float dz,float speed) {
            return dx*dx+dy*dy+dz*dz<=25f && speed>=0f && speed<=0.3f;
        }
        public AutomaticGarageAction Update(AutomaticGarageInput s,DateTime now) {
            if(s.Owned) {
                Blocked=true;
                if(s.Releasing){stoppedSince=null;return AutomaticGarageAction.None;}
                if(s.FarAway || !s.DriverEligible){stoppedSince=null;return AutomaticGarageAction.Release;}
                if(closedOnce) {
                    if(s.OutsideClear && !s.VehicleInside && !outsideSince.HasValue)outsideSince=now;
                    // Once the whole car has cleared the doorway, a rapid return
                    // may wait out this cooldown INSIDE, still under type 3.
                    if(outsideSince.HasValue && now-outsideSince.Value>=TimeSpan.FromMilliseconds(750)) {
                        closedOnce=false;outsideSince=null;stoppedSince=null;
                    } else {stoppedSince=null;return AutomaticGarageAction.None;}
                }
                if(!s.VehicleInside || !s.ParkedAtCenter){stoppedSince=null;return AutomaticGarageAction.None;}
                if(!stoppedSince.HasValue)stoppedSince=now;
                if(now-stoppedSince.Value<TimeSpan.FromMilliseconds(750))return AutomaticGarageAction.None;
                closedOnce=true;outsideSince=null;
                return AutomaticGarageAction.Close;
            }
            stoppedSince=null;
            if(Blocked) {
                if(s.FarAway && !s.JournalExists){Blocked=false;closedOnce=false;}
                return AutomaticGarageAction.None;
            }
            if(s.JournalExists){Blocked=true;return AutomaticGarageAction.None;}
            if(!s.DriverEligible)return AutomaticGarageAction.None;
            // A missed approach must never become a late takeover inside the garage.
            if(s.VehicleInside){Blocked=true;return AutomaticGarageAction.None;}
            if(s.InApproachZone && s.AcquisitionSafe){Blocked=true;closedOnce=false;return AutomaticGarageAction.Acquire;}
            return AutomaticGarageAction.None;
        }
    }
}
