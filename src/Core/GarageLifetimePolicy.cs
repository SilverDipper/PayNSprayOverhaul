using System;
namespace PayNSprayOverhaul {
    internal static class GarageLifetimePolicy {
        public static bool RemoteStock(bool stock,bool busy,float playerDistance,float vehicleDistance){
            return stock && !busy && Away(playerDistance) && Away(vehicleDistance);
        }
        public static bool Near(float distance){return !Single.IsNaN(distance) && distance>=0 && distance<=35;}
        public static bool Away(float distance){return !Single.IsNaN(distance) && distance>55;}
    }
}
