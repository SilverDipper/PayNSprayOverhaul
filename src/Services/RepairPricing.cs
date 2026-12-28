using System;
namespace PayNSprayOverhaul {
    internal static class RepairPricing {
        private static bool Finite(float value){return !Single.IsNaN(value) && !Single.IsInfinity(value);}
        private static double Unit(double value){return Math.Max(0,Math.Min(1,value));}
        public static int Quote(float health,float engine,float tank,int tyres,int doors,float deformation,int fallback,int maximum,int minimum=100) {
            maximum=Math.Max(1,Math.Min(1000,maximum));
            minimum=Math.Max(1,Math.Min(maximum,minimum));
            if(!Finite(health) || !Finite(engine) || !Finite(tank) || !Finite(deformation) || deformation<0 || tyres<0 || tyres>6 || doors<0 || doors>6)
                return Math.Max(minimum,Math.Min(maximum,fallback));
            double severity=Math.Max(Unit((1000-health)/1000.0),Math.Max(Unit((1000-engine)/1000.0),Unit((1000-tank)/1000.0)));
            severity=Math.Max(severity,Math.Max(tyres/6.0,Math.Max(doors/6.0,Unit(deformation/0.5))));
            return Math.Max(minimum,Math.Min(maximum,(int)Math.Ceiling(maximum*severity)));
        }
    }
}
