using System;
namespace PayNSprayOverhaul {
    internal sealed class ScriptFramePump {
        private bool polled;
        private int lastPoll;
        private bool observed;
        private int lastObservation;
        public bool ShouldObserve(int milliseconds){
            if(observed && unchecked((uint)(milliseconds-lastObservation))<250u)return false;
            observed=true;lastObservation=milliseconds;return true;
        }
        public void Tick(int milliseconds,int pollMilliseconds,Action frame,Action poll){
            frame(); // Game-native lighting runs every script frame, independently of service polling.
            if(polled && unchecked((uint)(milliseconds-lastPoll))<(uint)pollMilliseconds)return;
            polled=true;lastPoll=milliseconds;poll();
        }
    }
}
