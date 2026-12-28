using System;
namespace PayNSprayOverhaul {
    internal enum PaintSoundStep { None, Stop }
    internal sealed class PaintSoundSequence {
        private DateTime stopAt;
        public bool Active {get;private set;}
        public void Begin(DateTime now){Active=true;stopAt=now.AddMilliseconds(3200);}
        public PaintSoundStep Tick(DateTime now,bool safe) {
            if(!Active)return PaintSoundStep.None;
            if(!safe || now>=stopAt){Cancel();return PaintSoundStep.Stop;}
            return PaintSoundStep.None;
        }
        public void Cancel(){Active=false;}
    }
}
