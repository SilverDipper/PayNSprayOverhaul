using System;
namespace PayNSprayOverhaul {
    internal static class EpisodePolicy {
        public static bool Supported(int episode){return episode>=0 && episode<=2;}
        public static string Name(int episode){return episode==0?"GTAIV":episode==1?"TLAD":episode==2?"TBOGT":"UNKNOWN";}
        public static string Folder(int episode){if(episode==1)return "TLAD";if(episode==2)return "TBoGT";throw new ArgumentOutOfRangeException("episode");}
        public static bool Same(int captured,int current){return Supported(captured) && captured==current;}
        public static int[] Wheels(bool motorcycle){return motorcycle?new[]{0,4}:new[]{0,1,2,3,4,5};}
    }
    internal sealed class EpisodeRefreshGate {
        private DateTime? stable;
        public int Episode {get;private set;}
        public bool Waiting {get;private set;}
        public EpisodeRefreshGate(int episode){Episode=episode;}
        public bool Changed(int episode){if(episode==Episode)return false;Episode=episode;Waiting=true;stable=null;return true;}
        public bool Ready(DateTime now,bool gameplayReady){
            if(!Waiting)return false;
            if(!EpisodePolicy.Supported(Episode) || !gameplayReady){stable=null;return false;}
            if(!stable.HasValue)stable=now;
            if(now-stable.Value<TimeSpan.FromSeconds(3))return false;
            Waiting=false;return true;
        }
    }
}
