namespace PayNSprayOverhaul {
    internal enum WantedClearStatus { Clear,Pending,Retained }
    internal static class WantedPolicy {
        public static bool CanUse(int level,bool greyStars){return level>=0 && level<=6 && (level==0 || greyStars);}
        public static bool CanClearAfterPurchase(int expected,int current,bool greyStars){return expected>0 && expected==current && CanUse(current,greyStars);}
    }
}
