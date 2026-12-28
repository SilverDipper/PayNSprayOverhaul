using System;

namespace PayNSprayOverhaul {
    // No SDK calls: initial hook/renderer settling and continuous gameplay readiness.
    internal sealed class StartupGate {
        private readonly DateTime created;
        private DateTime? stableSince;
        public bool Opened {get;private set;}
        public StartupGate(DateTime now){created=now;}
        public bool CanSample(DateTime now){return now-created>=TimeSpan.FromSeconds(5);}
        public bool Observe(DateTime now,bool gameplayReady) {
            if(Opened)return true;
            if(!CanSample(now) || !gameplayReady){stableSince=null;return false;}
            if(!stableSince.HasValue)stableSince=now;
            if(now-stableSince.Value<TimeSpan.FromSeconds(3))return false;
            Opened=true;return true;
        }
    }
}
