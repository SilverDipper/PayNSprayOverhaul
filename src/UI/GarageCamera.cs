using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using GTA;
using GTA.Native;

namespace PayNSprayOverhaul {
    // Per-site WPL geometry; Northwood retains its tested camera framing.
    internal sealed class GarageCamera {
        private readonly Vehicle car;
        private readonly string path;
        private readonly Action<string> log;
        private readonly GarageSite site;
        private readonly Vector3 entryOutside;
        private int handle;
        private bool journalOwned,exitShot,restorePending;
        public bool Owned {get{return handle!=0 || journalOwned;}}
        public GarageCamera(Vehicle car,string folder,Action<string> log,GarageSite site,Vector3 entryOutside){this.car=car;path=Path.Combine(folder,"PayNSpray.service-camera");this.log=log;this.site=site;this.entryOutside=entryOutside;}
        private static string Token(){using(var p=Process.GetCurrentProcess())return p.Id+":"+p.StartTime.ToUniversalTime().Ticks;}
        private static void Commands(Action action) {
            using(var context=new Pointer(typeof(int))) {
                Function.Call("BEGIN_CAM_COMMANDS",context);
                try {action();}finally {Function.Call("END_CAM_COMMANDS",context);}
            }
        }
        private static void Release(int camera) {
            if(!Function.Call<bool>("DOES_CAM_EXIST",camera))return;
            Commands(()=>{
                // Never destroy all cameras. Only relinquish rendering if ours is still active.
                if(Function.Call<bool>("IS_CAM_ACTIVE",camera)) {
                    Function.Call("SET_CAM_PROPAGATE",camera,false);
                    Function.Call("SET_CAM_ACTIVE",camera,false);
                    Function.Call("ACTIVATE_SCRIPTED_CAMS",false,false);
                }
                Function.Call("DESTROY_CAM",camera);
            });
        }
        public static void Recover(string folder,Action<string> log) {
            string path=Path.Combine(folder,"PayNSpray.service-camera");
            if(!File.Exists(path))return;
            string[] record=File.ReadAllText(path).Trim().Split('|');int camera;
            if(record.Length!=3 || record[0]!="v1" || !int.TryParse(record[2],out camera) || camera<=0)
                throw new InvalidOperationException("Unknown owned-camera journal");
            if(record[1]==Token()){Release(camera);log("CAMERA released owned camera after same-process reload");}
            else log("CAMERA discarded prior-process journal without camera writes");
            File.Delete(path);
        }
        public void Start() {
            if(Owned)return;
            exitShot=false;restorePending=false;
            if(File.Exists(path))throw new InvalidOperationException("Camera cleanup pending");
            Vector3 proposed=car.GetOffsetPosition(new Vector3(-3.4f,4.5f,2.0f));
            Vector3 target=car.GetOffsetPosition(new Vector3(0f,0f,0.55f));
            Vector3 position=new Vector3(
                Math.Max(-310.8f,Math.Min(-303.9f,proposed.X)),
                Math.Max(1534.8f,Math.Min(1544.1f,proposed.Y)),
                Math.Max(21.3f,Math.Min(22.8f,proposed.Z)));
            if(!site.Northwood){float[] p=site.Bounds.ClampCamera(proposed.X,proposed.Y,proposed.Z);position=new Vector3(p[0],p[1],p[2]);}
            using(var output=new Pointer(typeof(int))) {
                Function.Call("CREATE_CAM",14,output);handle=Convert.ToInt32(output.Value);
            }
            if(handle<=0 || !Function.Call<bool>("DOES_CAM_EXIST",handle)){handle=0;throw new InvalidOperationException("Camera creation failed");}
            try {
                journalOwned=true;
                byte[] record=Encoding.ASCII.GetBytes("v1|"+Token()+"|"+handle);
                using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){file.Write(record,0,record.Length);file.Flush(true);}
                // Type 3 remains our replacement garage; prevent the engine's exterior garage shot.
                Function.Call("SET_GARAGE_LEAVE_CAMERA_ALONE",site.Id,true);
                Function.Call("SET_CAM_POS",handle,position.X,position.Y,position.Z);
                Function.Call("POINT_CAM_AT_COORD",handle,target.X,target.Y,target.Z);
                Function.Call("SET_CAM_FOV",handle,65f);
                Function.Call("SET_CAM_NEAR_CLIP",handle,0.1f);
                Commands(()=>{
                    Function.Call("SET_CAM_ACTIVE",handle,true);
                    Function.Call("SET_CAM_PROPAGATE",handle,true);
                    Function.Call("ACTIVATE_SCRIPTED_CAMS",true,true);
                });
                log("CAMERA interior active; site="+site.Id+"; handle="+handle+"; position="+position+"; target="+target+"; FOV=65");
            }catch {Stop();throw;}
        }
        public void Stop() {
            if(!Owned)return;
            if(handle!=0){Release(handle);handle=0;}
            // The garage can still take the view for several frames after the
            // vehicle leaves its service volume. Release our shot now, but
            // keep that second camera out of the driving view at the door.
            restorePending=exitShot;
            if(!restorePending)RestoreGarageCamera();
            if(File.Exists(path))File.Delete(path);
            journalOwned=false;
            log("CAMERA released; garage camera restore pending="+restorePending);
        }
        private void RestoreGarageCamera(){
            Function.Call("SET_GARAGE_LEAVE_CAMERA_ALONE",site.Id,GarageSaveGuard.OriginalCamera(site.Id));
            restorePending=false;
        }
        public void UpdateExit(Vector3 position,Func<bool> stillOwned){
            if(!restorePending || Owned)return;
            // Retain suppression if the driver stops or reverses at the threshold.
            const float clearance=7f;
            var b=site.Bounds;
            if(!(position.X<b.MinX-clearance || position.X>b.MaxX+clearance ||
                 position.Y<b.MinY-clearance || position.Y>b.MaxY+clearance))return;
            if(!stillOwned()){restorePending=false;return;}
            RestoreGarageCamera();
            log("CAMERA garage camera restored clear of doorway; site="+site.Id+"; position="+position);
        }
        public bool RestorePending {get{return restorePending;}}
        public void ShowExit() {
            if(handle==0 || !Function.Call<bool>("DOES_CAM_EXIST",handle))throw new InvalidOperationException("Owned exit camera missing");
            // Reframe the existing camera, so the driving camera never flashes between shots.
            // Northwood entrance faces north (+Y); this fixed view covers the door and apron.
            float[] position=site.Northwood?new[]{-307.3f,1563.0f,23.5f}:site.Bounds.ExitPosition(entryOutside.X,entryOutside.Y);
            float[] target=site.Northwood?new[]{-307.3f,1544.0f,21.0f}:site.Bounds.ExitTarget(entryOutside.X,entryOutside.Y);
            Function.Call("SET_CAM_POS",handle,position[0],position[1],position[2]);
            Function.Call("POINT_CAM_AT_COORD",handle,target[0],target[1],target[2]);
            Function.Call("SET_CAM_FOV",handle,65f);
            exitShot=true;
            log("CAMERA exterior exit active; site="+site.Id+"; handle="+handle+"; position="+String.Join(",",position)+"; target="+String.Join(",",target)+"; FOV=65");
        }
    }
}
