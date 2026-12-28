namespace PayNSprayOverhaul {
    // Pure decision rules for the opt-in Northwood prototype.
    // Inputs must come from a verified live snapshot; disk defaults are insufficient.
    internal sealed class GarageControlSnapshot {
        public bool LayoutVerified { get; set; }
        public bool TargetVerified { get; set; }
        public bool Mission { get; set; }
        public bool ScreenTransition { get; set; }
        public bool ServiceActive { get; set; }
        public bool VehicleInside { get; set; }
        public bool PlayerHasControl { get; set; }
        public int Type { get; set; }
        public int State { get; set; }
    }

    internal enum GarageRecoveryDecision {
        NoLease,
        WaitForSafeBoundary,
        RequestOpenWhileManual,
        RestoreCapturedType,
        ForeignChange
    }

    internal static class GarageTakeoverPolicy {
        public static bool CanAdoptReplacement(GarageControlSnapshot s,bool serviceMode,bool owned,bool journalExists) {
            return serviceMode && !owned && !journalExists && s.LayoutVerified && s.TargetVerified &&
                !s.Mission && !s.ScreenTransition && !s.ServiceActive && !s.VehicleInside &&
                s.PlayerHasControl && s.Type==3 && s.State==1;
        }
        public static bool CanPreAcquireReplacement(GarageControlSnapshot s,bool serviceMode,bool owned,bool journalExists) {
            return serviceMode && !owned && !journalExists && CanAcquire(s);
        }
        public static bool CanAcquire(GarageControlSnapshot s) {
            return s.LayoutVerified && s.TargetVerified && !s.Mission &&
                !s.ScreenTransition && !s.ServiceActive && !s.VehicleInside &&
                s.PlayerHasControl && s.Type == 2 && s.State == 1;
        }

        public static GarageRecoveryDecision Recovery(GarageControlSnapshot s, bool ownsLease, int capturedType) {
            if (!ownsLease) return GarageRecoveryDecision.NoLease;
            if (!s.LayoutVerified || !s.TargetVerified) return GarageRecoveryDecision.WaitForSafeBoundary;
            // Never reset another mod's type change to our guessed original value.
            if (capturedType != 2 || s.Type != 3) return GarageRecoveryDecision.ForeignChange;
            if (s.Mission || s.ScreenTransition || s.ServiceActive || !s.PlayerHasControl)
                return GarageRecoveryDecision.WaitForSafeBoundary;
            if (s.State == 0 || s.State == 2 || s.State == 3)
                return GarageRecoveryDecision.RequestOpenWhileManual;
            // Restoring type 2 while the car remains inside can restart vanilla service.
            if (s.State != 1 || s.VehicleInside) return GarageRecoveryDecision.WaitForSafeBoundary;
            return GarageRecoveryDecision.RestoreCapturedType;
        }
    }
}
