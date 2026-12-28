using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using GTA;
using GTA.Native;
namespace PayNSprayOverhaul {
    internal sealed class ServiceEffects : IServiceEffects {
        private readonly Vehicle car;
        private readonly Func<bool> safe;
        private readonly Action<string> log;
        private readonly string fadePath,soundPath;
        private readonly ModSettings settings;
        private int sound=-1;
        private bool soundJournalOwned;
        private readonly PaintSoundSequence soundSequence=new PaintSoundSequence();
        public bool OwnsSound {get{return sound>=0 || soundJournalOwned || soundSequence.Active;}}
        public bool OwnsFade {get;private set;}
        public ServiceEffects(Vehicle car,Func<bool> safe,string folder,ModSettings settings,Action<string> log) {
            this.car=car;this.safe=safe;this.settings=settings;this.log=log;
            fadePath=Path.Combine(folder,"PayNSpray.service-fade");soundPath=Path.Combine(folder,"PayNSpray.service-sound");
        }
        private static string Token(){using(var p=Process.GetCurrentProcess())return p.Id+":"+p.StartTime.ToUniversalTime().Ticks;}
        private static void Record(string path,string value){byte[] b=Encoding.ASCII.GetBytes("v1|"+Token()+"|"+value);using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(b,0,b.Length);f.Flush(true);}}
        public static void Recover(string folder,Action<string> log) {
            foreach(string kind in new[]{"fade","sound"}) {
                string path=Path.Combine(folder,"PayNSpray.service-"+kind);if(!File.Exists(path))continue;
                string[] r=File.ReadAllText(path).Split('|');if(r.Length!=3 || r[0]!="v1")throw new InvalidOperationException("Unknown owned effect journal");
                if(r[1]==Token()) {
                    if(kind=="fade"){if(r[2]!="owned")throw new InvalidOperationException("Invalid fade journal");Function.Call("DO_SCREEN_FADE_IN",0);}
                    else {int id;if(!Int32.TryParse(r[2],out id) || id<0)throw new InvalidOperationException("Invalid sound journal");Function.Call("STOP_SOUND",id);Function.Call("RELEASE_SOUND_ID",id);}
                    log("EFFECT recovered owned "+kind+" after script restart");
                }
                File.Delete(path);
            }
        }
        public bool Safe {get{return safe();}}
        public bool Black {get{return Function.Call<bool>("IS_SCREEN_FADED_OUT") && !Function.Call<bool>("IS_SCREEN_FADING");}}
        public bool Visible {get{return Function.Call<bool>("IS_SCREEN_FADED_IN") && !Function.Call<bool>("IS_SCREEN_FADING");}}
        public void FadeOut() {
            if(!Safe || !Visible)throw new InvalidOperationException("External fade is active");
            Record(fadePath,"owned");OwnsFade=true;
            Function.Call("DO_SCREEN_FADE_OUT",settings.ServiceFadeMilliseconds);log("EFFECT fade-out requested");
        }
        public void FadeIn(){Function.Call("DO_SCREEN_FADE_IN",settings.EnableFadeIn?settings.ServiceFadeMilliseconds:0);log("EFFECT fade-in requested; animated="+settings.EnableFadeIn);}
        public void Finish(){OwnsFade=false;if(File.Exists(fadePath))File.Delete(fadePath);log("EFFECT screen visible");}
        public void Cancel(){try{StopSound();}finally{if(OwnsFade){Function.Call("DO_SCREEN_FADE_IN",0);Finish();}}}
        public void PaintSound() {
            if(!settings.EnableRespraySound)return;
            StopSound();
            // Keep the complete stock motor + variable-driven spray graph.
            // The child alone skips initialization; no extra child is layered on it.
            PlaySound("PAYANDSPRAY_COMPRESSOR");
            soundSequence.Begin(DateTime.UtcNow);
        }
        private void PlaySound(string name) {
            if(File.Exists(soundPath))throw new InvalidOperationException("Sound recovery pending");
            sound=Function.Call<int>("GET_SOUND_ID");if(sound<0){sound=-1;return;}
            try {
                Record(soundPath,sound.ToString());
                soundJournalOwned=true;
                Vector3 p=car.Position;
                Function.Call("PLAY_SOUND_FROM_POSITION",sound,name,p.X,p.Y,p.Z);
                log("SFX stock "+name+" started");
            }catch{StopSound();throw;}
        }
        public void Tick(){
            if(!soundSequence.Active)return;
            try {
                PaintSoundStep step=soundSequence.Tick(DateTime.UtcNow,Safe);
                if(step==PaintSoundStep.Stop)StopSound();
            }catch(Exception ex){StopSound();log("SFX sequence cancelled: "+ex.Message);}
        }
        private void StopSound(){soundSequence.Cancel();ReleaseSound();}
        public void StopPaintSound(){StopSound();}
        private void ReleaseSound(){if(sound>=0){Function.Call("STOP_SOUND",sound);Function.Call("RELEASE_SOUND_ID",sound);sound=-1;}if(soundJournalOwned){if(File.Exists(soundPath))File.Delete(soundPath);soundJournalOwned=false;}}
        public void Log(string text){log(text);}
    }
}
