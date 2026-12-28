using System;
using System.IO;
namespace PayNSprayOverhaul {
    internal static class EpisodePaintData {
        private static string Resolve(string root,string configured,string fallback){return String.IsNullOrWhiteSpace(configured)?Path.Combine(root,fallback):Path.IsPathRooted(configured)?configured:Path.Combine(root,configured);}
        public static PaintPalette Load(string root,int episode,string basePath,string tladPath,string tbogtPath,Action<string> log){
            if(!EpisodePolicy.Supported(episode))throw new InvalidOperationException("Unsupported episode; paint data disabled");
            bool fusion=File.Exists(Path.Combine(root,"plugins/GTAIV.EFLC.FusionFix.asi"));
            string update="update/common/data/carcols.dat";
            string source=Resolve(root,basePath,fusion && File.Exists(Path.Combine(root,update))?update:"common/data/carcols.dat");
            PaintPalette palette;
            using(var reader=new StreamReader(source))palette=CarcolsParser.Parse(reader);
            log("PAINT base data="+source+"; episode="+EpisodePolicy.Name(episode));
            if(episode!=0){
                string relative=EpisodePolicy.Folder(episode)+"/common/data/carcols.dat";
                string overridePath="update/"+relative;
                source=Resolve(root,episode==1?tladPath:tbogtPath,fusion && File.Exists(Path.Combine(root,overridePath))?overridePath:relative);
                using(var reader=new StreamReader(source))palette=CarcolsParser.Parse(reader,palette);
                log("PAINT episode data="+source+"; inherited base palette and model entries");
            }
            return palette;
        }
    }
}
