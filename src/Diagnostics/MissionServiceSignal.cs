using System;
using System.Diagnostics;
using System.IO;
using GTA;
using GTA.Native;
namespace PayNSprayOverhaul {
    internal sealed class MissionServiceSignal : IServiceActivitySignal {
        private static MissionServiceSignal instance;
        private readonly Action<string> log;
        private ExecutableStructure image;
        internal static ExecutableStructure LoadedImage {get{return instance==null?null:instance.image;}}
        private MissionSignalStructure structure;
        private NativeSignalPatch patch;
        private uint loadBase,moduleSize;
        private bool disabled,warning;
        private MissionServiceSignal(Action<string> log){this.log=log;AppDomain.CurrentDomain.DomainUnload+=(sender,e)=>End();AppDomain.CurrentDomain.ProcessExit+=(sender,e)=>End();}
        public static IServiceActivitySignal Get(Action<string> log){if(instance==null)instance=new MissionServiceSignal(log);return instance;}
        private void Note(string value){try{log(value);}catch{}}
        private void Prepare(){
            if(patch!=null || disabled)return;
            if(IntPtr.Size!=4)throw new InvalidOperationException("Mission signal requires x86");
            var module=Process.GetCurrentProcess().MainModule;
            if(!String.Equals(Path.GetFullPath(module.FileName),Path.GetFullPath(Path.Combine(Game.InstallFolder,"GTAIV.exe")),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected active query module");
            loadBase=unchecked((uint)module.BaseAddress.ToInt32());moduleSize=(uint)module.ModuleMemorySize;
            image=ExecutableStructure.CaptureLoaded(File.ReadAllBytes(module.FileName),loadBase,moduleSize,SafeProcessMemory.Read);
            uint rva=image.Native(0x1ee70376),entry=checked(loadBase+rva);var first=image.Code(rva,8);
            uint target=unchecked(entry+5+BitConverter.ToUInt32(first,1));NativeSignalPatch attached=null;
            if(target<loadBase || (ulong)target>=(ulong)loadBase+moduleSize)attached=NativeSignalPatch.Attach(entry,first);
            structure=new MissionSignalStructure(image,attached==null?0:attached.Original);
            image.ValidateLive(loadBase,moduleSize,SafeProcessMemory.Read);
            var candidate=attached ?? NativeSignalPatch.Install(entry,structure.OriginalTarget,structure.OriginalEntry);
            candidate.ValidateEntry();candidate.Claim();patch=candidate;
            Note("SIGNAL connected native IS_PAY_N_SPRAY_ACTIVE; structure=mission-signal-v1; entryRva=0x"+rva.ToString("X")+"; original OR leased transaction; attached="+(attached!=null));
        }
        private void Failure(Exception e){if(patch!=null){try{patch.Clear();}catch{}}disabled=true;if(!warning){warning=true;Note("SIGNAL unavailable; service remains usable: "+e.Message);}}
        public void Begin(){if(disabled)return;try{Prepare();if(patch!=null)patch.Publish();}catch(Exception e){Failure(e);}}
        public void Tick(){if(disabled || patch==null)return;try{patch.Publish();}catch(Exception e){Failure(e);}}
        public void End(){if(patch!=null){try{patch.Clear();}catch(Exception e){Failure(e);}}}
        public static void Heartbeat(){if(instance==null || instance.patch==null || instance.disabled)return;try{if(!instance.patch.Heartbeat())throw new InvalidOperationException("Signal lease ownership lost");}catch(Exception e){instance.Failure(e);}}
        public static bool NativeActive(){
            if(instance!=null && instance.patch!=null && !instance.disabled){
                try{instance.patch.ValidateEntry();return instance.structure.ReadOriginal(instance.image,instance.loadBase,instance.moduleSize,SafeProcessMemory.Read);}
                catch(Exception e){instance.Failure(e);}
            }
            return Function.Call<bool>("IS_PAY_N_SPRAY_ACTIVE");
        }
    }
}
