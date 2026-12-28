using System;
namespace PayNSprayOverhaul {
    [Flags] internal enum MenuButtons : ushort {None=0,Up=1,Down=2,Left=4,Right=8,Accept=0x1000,Back=0x2000}
    internal sealed class ControllerEdges {
        private bool armed;
        private MenuButtons previous;
        private MenuButtons repeatDirection;
        private DateTime nextRepeat;
        public void Reset(){armed=false;previous=MenuButtons.None;repeatDirection=MenuButtons.None;}
        public MenuButtons Update(MenuButtons current) {
            MenuButtons edges=armed?current & ~previous:MenuButtons.None;
            previous=current;armed=true;return edges;
        }
        public MenuButtons Update(MenuButtons current,DateTime now,bool repeatColors) {
            MenuButtons edges=Update(current);
            if(!repeatColors){repeatDirection=MenuButtons.None;return edges;}
            // Purchases/cancellation are press edges only and win over scrolling.
            MenuButtons actions=edges&(MenuButtons.Accept|MenuButtons.Back);
            if(actions!=MenuButtons.None){repeatDirection=MenuButtons.None;return actions;}
            MenuButtons horizontal=current&(MenuButtons.Left|MenuButtons.Right);
            if(horizontal==(MenuButtons.Left|MenuButtons.Right)){repeatDirection=MenuButtons.None;return edges&~horizontal;}
            if(horizontal==MenuButtons.None){repeatDirection=MenuButtons.None;return edges;}
            if(horizontal!=repeatDirection) {
                // Held inputs present when a menu/device is armed require release.
                repeatDirection=(edges&horizontal)!=0?horizontal:MenuButtons.None;
                nextRepeat=now.AddMilliseconds(400);return edges;
            }
            if(now>=nextRepeat){edges|=horizontal;nextRepeat=now.AddMilliseconds(100);}
            return edges;
        }
    }
}
