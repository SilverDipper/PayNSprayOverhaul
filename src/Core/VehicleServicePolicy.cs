namespace PayNSprayOverhaul {
    internal static class VehicleServicePolicy {
        // The replacement shop supports missions as well as free roam. Neither
        // the player's mission flag nor vehicle script retention blocks service.
        // Operational safety (driver/control/fade/garage/police sight) is checked
        // separately. Keep the historical restriction only in the door experiment.
        public static bool MissionBlocked(bool serviceMode,bool playerOnMission,bool vehicleScriptOwned) {
            return !serviceMode && (playerOnMission || vehicleScriptOwned);
        }
    }
}
