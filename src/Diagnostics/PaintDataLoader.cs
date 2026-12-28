using System;
using System.IO;
using System.Collections.Generic;
using GTA;

namespace PayNSprayOverhaul {
    internal static class PaintDataLoader {
        public static PaintPalette Load(string root,string configured,Action<string> log,int episode=0,string tladPath="",string tbogtPath="") {
            try {
                    var palette=EpisodePaintData.Load(root,episode,configured,tladPath,tbogtPath,log);
                    log("PAINT loaded episode="+EpisodePolicy.Name(episode)+"; palette="+palette.Rgb.Count+"; models="+palette.Models.Count+"; warnings="+palette.Warnings.Count);
                    foreach(var warning in palette.Warnings)log("PAINT data warning: "+warning);
                    return palette;
            } catch(Exception ex){log("PAINT data unavailable; respray disabled: "+ex.Message);return new PaintPalette();}
        }
        public static List<PaintPreset> Find(PaintPalette data,Model model) {
            List<PaintPreset> found=null;
            foreach(var pair in data.Models)if(Game.GenerateHash(pair.Key.ToLowerInvariant())==model.Hash) {
                if(found!=null)return new List<PaintPreset>(); // Fail closed on hash collisions.
                found=pair.Value;
            }
            return found ?? new List<PaintPreset>();
        }
    }
}
