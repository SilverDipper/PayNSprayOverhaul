using System;

namespace PayNSprayOverhaul {
    internal interface IGarageIdentityReader {
        GarageControlSnapshot ReadIdentity();
    }
    internal interface IGarageTakeoverBackend {
        GarageControlSnapshot Read();
        void ChangeType(int type);
        void Open();
        void Close();
        void Journal(int originalType);
        void ClearJournal();
        void Report(string text);
    }
    // Native-free session logic, exercised against a fake backend in tests.
    internal sealed class GarageTakeoverSession {
        private readonly IGarageTakeoverBackend backend;
        public bool Owned { get; private set; }
        public bool Releasing { get; private set; }
        private bool entered;
        private int originalType;
        private DateTime expires;
        private DateTime? reopenAt;
        public GarageTakeoverSession(IGarageTakeoverBackend backend) {this.backend=backend;}
        private int ReadBackType(){
            var identity=backend as IGarageIdentityReader;
            return (identity==null ? backend.Read() : identity.ReadIdentity()).Type;
        }
        public bool Acquire(DateTime now,bool quiet=false) {
            if(Owned) return false;
            var s=backend.Read();
            if(!GarageTakeoverPolicy.CanAcquire(s)) {if(!quiet)backend.Report("Refused: require open, idle garage; stay outside in free roam.");return false;}
            originalType=s.Type;
            backend.Journal(originalType); // durable before mutation
            Owned=true;Releasing=false;entered=false;expires=now.AddSeconds(45);
            backend.ChangeType(3);
            if(ReadBackType()!=3) {Releasing=true;throw new InvalidOperationException("Type 3 readback failed");}
            backend.Report("TYPE 3 READY (45s). Drive in. F8 closes, F7 opens (Ctrl+Shift).");
            return true;
        }
        public void Resume(int capturedType) {
            if(capturedType!=2 && capturedType!=3)throw new InvalidOperationException("Unsupported journal type");
            originalType=capturedType;Owned=true;Releasing=true;
            backend.Report("Pending recovery loaded. Opening and restoring only when safe.");
        }
        public bool AdoptReplacement(DateTime now,bool serviceMode,bool journalExists) {
            if(!GarageTakeoverPolicy.CanAdoptReplacement(backend.Read(),serviceMode,Owned,journalExists))return false;
            // These service targets are verified stock type2 shops. Type3 here can
            // be an older version's saved replacement, which must not become permanent.
            backend.Journal(3);
            originalType=serviceMode?2:3;Owned=true;Releasing=false;entered=false;expires=now.AddSeconds(45);
            if(ReadBackType()!=3){Releasing=true;throw new InvalidOperationException("Adopted manual garage changed");}
            backend.Report("Existing manual shop adopted temporarily; stock type2 will be restored.");return true;
        }
        public void Release() {if(Owned && !Releasing){Releasing=true;backend.Report("Cleanup requested: controls/door recovery pending.");}}
        public bool Close(DateTime now) {
            if(!Owned || Releasing)return false;
            var s=backend.Read();
            if(!SafeManual(s) || s.State!=1)return false;
            reopenAt=now.AddSeconds(8);
            backend.Close();
            backend.Report("TYPE 3 CLOSE requested. Auto-open in 8s.");
            return true;
        }
        public void Open() {
            if(!Owned)return;
            var s=backend.Read();
            if(!SafeManual(s))return;
            if(s.State==0 || s.State==2)backend.Open();
            reopenAt=null;
        }
        private static bool SafeManual(GarageControlSnapshot s) {
            return s.LayoutVerified && s.TargetVerified && s.Type==3 && !s.Mission &&
                !s.ScreenTransition && !s.ServiceActive && s.PlayerHasControl;
        }
        public void Tick(DateTime now,bool retainNearbyOwnership=false,bool replaceVanilla=false) {
            if(!Owned)return;
            // Stable service leases use only the verified type. Recovery always needs fresh occupancy.
            var identity=backend as IGarageIdentityReader;
            var s=replaceVanilla && !Releasing && identity!=null ? identity.ReadIdentity() : backend.Read();
            if(replaceVanilla && originalType==3)originalType=2;
            if(originalType==2 && s.Type==originalType && s.LayoutVerified && s.TargetVerified) {
                Owned=false;Releasing=false;backend.ClearJournal();backend.Report("Original type observed; session ended.");return;
            }
            if(replaceVanilla) {
                if(s.LayoutVerified && s.TargetVerified && s.Type!=3) {
                    Owned=false;backend.Report("Replacement ownership lost; no overwrite.");return;
                }
                if(!Releasing)return;
                originalType=2; // Stock identity for the five verified service targets, including legacy journals.
            }
            // A replacement-only type3 lease has no original type2 to restore.
            if(originalType==3)return;
            if(s.VehicleInside)entered=true;
            // Automatic mode owns the local garage across visits. Restoring here
            // would reopen vanilla service during the separate visit cooldown.
            if((!retainNearbyOwnership && ((entered && !s.VehicleInside) || now>=expires)) ||
                s.Mission || s.ScreenTransition || s.ServiceActive || !s.PlayerHasControl)Releasing=true;
            if(reopenAt.HasValue && now>=reopenAt.Value){Open();s=backend.Read();}
            if(!Releasing)return;
            var decision=GarageTakeoverPolicy.Recovery(s,true,originalType);
            if(decision==GarageRecoveryDecision.ForeignChange) {
                Owned=false;backend.Report("Foreign type change detected; no overwrite. Journal retained.");return;
            }
            if(decision==GarageRecoveryDecision.RequestOpenWhileManual) {
                if(s.State==0 || s.State==2)backend.Open();
            } else if(decision==GarageRecoveryDecision.RestoreCapturedType) {
                backend.ChangeType(originalType);
                if(ReadBackType()!=originalType)throw new InvalidOperationException("Original type readback failed");
                Owned=false;Releasing=false;backend.ClearJournal();backend.Report("RESTORED: original type 2. Test ended.");
            }
        }
    }
}
