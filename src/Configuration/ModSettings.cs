using System;
using System.Collections.Generic;
using System.IO;
using System.Globalization;

namespace PayNSprayOverhaul {
    internal sealed class ModSettings {
        public bool Enabled = true;
        public bool EnableDebugActions;
        public bool EnableAutomaticApproach;
        public bool EnableServiceSessions;
        public bool EnableAdditionalGarages;
        public bool ShowDebugMessages;
        public bool ShowControlHints=false;
        public bool EnableUISounds=true;
        public bool EnableResprayParticles=true;
        public bool EnableFadeIn=true;
        public bool EnableRespraySound=true;
        public int ServiceFadeMilliseconds=250;
        public int RepairPrice=100; // Fixed mode and unavailable-data fallback.
        public int ResprayPrice=100;
        public int CustomResprayPrice=500;
        public bool DamageBasedRepairPricing=true;
        public int MaxRepairPrice=1000;
        public int MinRepairPrice=100;
        public bool EnableShopWorkLights=true;
        public float ShopWorkLightIntensity=16f;
        public float ShopWorkLightRange=7.5f;
        public float RepairDirtThreshold=1f;
        public string CarcolsPath="";
        public string TLADCarcolsPath="",TBOGTCarcolsPath="";
        public int PollMilliseconds = 50;
        public static ModSettings Load(string path) {
            ModSettings s = new ModSettings();
            if (!File.Exists(path)) return s;
            foreach (string raw in File.ReadAllLines(path)) {
                string line = raw.Trim();
                if (line.StartsWith(";") || line.StartsWith("#")) continue;
                string[] pair = line.Split(new char[] {'='}, 2);
                if (pair.Length != 2) continue;
                bool flag; int number; float amount;
                if(pair[0].Trim().Equals("ShowControlHints",StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(),out flag))s.ShowControlHints=flag;
                if(pair[0].Trim().Equals("EnableResprayParticles",StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(),out flag))s.EnableResprayParticles=flag;
                if(pair[0].Trim().Equals("EnableUISounds",StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(),out flag))s.EnableUISounds=flag;
                if(pair[0].Trim().Equals("EnableShopWorkLights",StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(),out flag))s.EnableShopWorkLights=flag;
                if(pair[0].Trim().Equals("ShopWorkLightIntensity",StringComparison.OrdinalIgnoreCase) && Single.TryParse(pair[1].Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out amount) && !Single.IsNaN(amount) && !Single.IsInfinity(amount) && amount>=0 && amount<=20)s.ShopWorkLightIntensity=amount;
                if(pair[0].Trim().Equals("ShopWorkLightRange",StringComparison.OrdinalIgnoreCase) && Single.TryParse(pair[1].Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out amount) && !Single.IsNaN(amount) && !Single.IsInfinity(amount) && amount>=1 && amount<=12)s.ShopWorkLightRange=amount;
                if(pair[0].Trim().Equals("RepairDirtThreshold",StringComparison.OrdinalIgnoreCase) && Single.TryParse(pair[1].Trim(),NumberStyles.Float,CultureInfo.InvariantCulture,out amount) && !Single.IsNaN(amount) && !Single.IsInfinity(amount) && amount>=0.1f && amount<=15f)s.RepairDirtThreshold=amount;
                if(pair[0].Trim().Equals("CustomResprayPrice",StringComparison.OrdinalIgnoreCase) && int.TryParse(pair[1].Trim(),out number) && number>=0 && number<=1000000)s.CustomResprayPrice=number;
                if(pair[0].Trim().Equals("DamageBasedRepairPricing",StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(),out flag))s.DamageBasedRepairPricing=flag;
                if(pair[0].Trim().Equals("MinRepairPrice",StringComparison.OrdinalIgnoreCase) && int.TryParse(pair[1].Trim(),out number))s.MinRepairPrice=Math.Max(1,Math.Min(1000,number));
                if(pair[0].Trim().Equals("MaxRepairPrice",StringComparison.OrdinalIgnoreCase) && int.TryParse(pair[1].Trim(),out number))s.MaxRepairPrice=Math.Max(1,Math.Min(1000,number));
                if(pair[0].Trim().Equals("ShowDebugMessages",StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(),out flag))s.ShowDebugMessages=flag;
                if(pair[0].Trim().Equals("EnableFadeIn",StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(),out flag))s.EnableFadeIn=flag;
                if(pair[0].Trim().Equals("EnableRespraySound",StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(),out flag))s.EnableRespraySound=flag;
                if(pair[0].Trim().Equals("ServiceFadeMilliseconds",StringComparison.OrdinalIgnoreCase) && int.TryParse(pair[1].Trim(),out number))s.ServiceFadeMilliseconds=Math.Max(100,Math.Min(1000,number));
                if (pair[0].Trim().Equals("Enabled", StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(), out flag)) s.Enabled = flag;
                if (pair[0].Trim().Equals("EnableDebugActions", StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(), out flag)) s.EnableDebugActions = flag;
                if (pair[0].Trim().Equals("EnableAutomaticApproach", StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(), out flag)) s.EnableAutomaticApproach = flag;
                if (pair[0].Trim().Equals("EnableServiceSessions", StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(), out flag)) s.EnableServiceSessions = flag;
                if (pair[0].Trim().Equals("EnableAdditionalGarages", StringComparison.OrdinalIgnoreCase) && bool.TryParse(pair[1].Trim(), out flag)) s.EnableAdditionalGarages = flag;
                if (pair[0].Trim().Equals("RepairPrice", StringComparison.OrdinalIgnoreCase) && int.TryParse(pair[1].Trim(), out number) && number>=0 && number<=1000000) s.RepairPrice=number;
                if (pair[0].Trim().Equals("ResprayPrice", StringComparison.OrdinalIgnoreCase) && int.TryParse(pair[1].Trim(), out number) && number>=0 && number<=1000000) s.ResprayPrice=number;
                if (pair[0].Trim().Equals("CarcolsPath", StringComparison.OrdinalIgnoreCase)) s.CarcolsPath=pair[1].Trim();
                if(pair[0].Trim().Equals("TLADCarcolsPath",StringComparison.OrdinalIgnoreCase))s.TLADCarcolsPath=pair[1].Trim();
                if(pair[0].Trim().Equals("TBOGTCarcolsPath",StringComparison.OrdinalIgnoreCase))s.TBOGTCarcolsPath=pair[1].Trim();
                if (pair[0].Trim().Equals("PollMilliseconds", StringComparison.OrdinalIgnoreCase) && int.TryParse(pair[1].Trim(), out number)) s.PollMilliseconds = Math.Max(10, Math.Min(1000, number));
            }
            return s;
        }
    }
}
