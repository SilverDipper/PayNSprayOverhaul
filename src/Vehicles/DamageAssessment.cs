using System;
namespace PayNSprayOverhaul {
    internal static class DamageAssessment {
        public static bool Finite(float v){return !Single.IsNaN(v) && !Single.IsInfinity(v);}
        public static bool KnownDamage(float health,float engine,float tank,int tyres,int doors,float deformation){
            return (Finite(health) && health<999f) || (Finite(engine) && engine<999f) || (Finite(tank) && tank<999f) ||
                tyres>0 || doors>0 || (Finite(deformation) && deformation>0.01f);
        }
    }
}
