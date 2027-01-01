using System;
using GTA;
using GTA.Native;

namespace PayNSprayOverhaul {
    // The stock effect is positioned at garage floor height and tinted with
    // the vehicle's primary colour. Own only the handle returned by START_PTFX.
    internal sealed class ResprayMist {
        private readonly Func<ParticleTint.Native> resolve;
        public ResprayMist():this(ParticleTint.Resolve){}
        internal ResprayMist(Func<ParticleTint.Native> resolve){this.resolve=resolve;}
        private int handle;
        private DateTime stopAt;
        public bool Active {get{return handle!=0;}}
        private static void Note(Action<string> log,string text){try{log(text);}catch{}}
        public void Start(Vehicle car,float floor,int primary,PaintPalette palette,DateTime now,Action<string> log){
            Stop(log);
            try{
                if(car==null || !car.Exists() || car.Color.Index!=primary)return;
                int[] rgb;
                if(!palette.Rgb.TryGetValue(primary,out rgb)){
                    Note(log,"PTFX no palette entry for primary #"+primary);return;
                }
                var tint=resolve();
                Vector3 p=car.Position;
                float heading=car.Heading;
                handle=Function.Call<int>("START_PTFX","veh_respray_smoke",p.X,p.Y,floor,0f,0f,heading,1f);
                if(handle==0){Note(log,"PTFX veh_respray_smoke unavailable");return;}
                ParticleTint.Apply(tint,handle,rgb);
                stopAt=now.AddMilliseconds(900);
                Note(log,"PTFX veh_respray_smoke requested; phase=fade-in; primary="+primary+"; rgb="+string.Join(",",rgb)+"; handle="+handle);
            }catch(Exception ex){Stop(log);Note(log,"PTFX unavailable: "+ex.Message);}
        }
        public void Tick(DateTime now,bool keepMist,Action<string> log){
            if(Active && (!keepMist || now>=stopAt))Stop(log);
        }
        public void Stop(Action<string> log){
            if(!Active)return;
            int owned=handle;handle=0;
            try{Function.Call("STOP_PTFX",owned);}
            catch(Exception ex){Note(log,"PTFX stop failed: "+ex.Message);}
        }
    }
}
