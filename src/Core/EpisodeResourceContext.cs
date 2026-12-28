using System;
using System.Diagnostics;
using System.IO;
namespace PayNSprayOverhaul {
    internal static class EpisodeResourceContext {
        private static string Token(){using(var p=Process.GetCurrentProcess())return p.Id+":"+p.StartTime.ToUniversalTime().Ticks;}
        public static void Prepare(string folder,int episode,Action<string> log){
            if(!EpisodePolicy.Supported(episode))throw new InvalidOperationException("Unknown episode context");
            string marker=Path.Combine(folder,"PayNSpray.episode-context");
            bool changed=episode!=0; // Old builds only ran in the base game.
            if(File.Exists(marker)){
                string[] parts=File.ReadAllText(marker).Split('|');int previous;
                if(parts.Length!=3 || parts[0]!="v1" || String.IsNullOrEmpty(parts[1]) || !Int32.TryParse(parts[2],out previous) || !EpisodePolicy.Supported(previous))throw new InvalidOperationException("Unknown episode-context record");
                changed=previous!=episode;
            }
            if(changed){
                string[] names={"PayNSpray.service-controls","PayNSpray.service-camera","PayNSpray.service-paint","PayNSpray.service-fade","PayNSpray.service-sound"};
                foreach(string name in names){string path=Path.Combine(folder,name);if(File.Exists(path) && (!File.ReadAllText(path).StartsWith("v1|") || File.ReadAllText(path).Split('|').Length<3))throw new InvalidOperationException("Unknown cross-episode journal: "+name);}
                string backup=Path.Combine(Path.GetDirectoryName(folder),"PayNSprayOverhaulBackups/episode-context-"+DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-ffff")+"-"+Guid.NewGuid().ToString("N"));
                foreach(string name in names){string path=Path.Combine(folder,name);if(!File.Exists(path))continue;Directory.CreateDirectory(backup);File.Move(path,Path.Combine(backup,name));log("EPISODE archived old-world journal without native/vehicle writes: "+name);}
            }
            File.WriteAllText(marker,"v1|"+Token()+"|"+episode);
        }
    }
}
