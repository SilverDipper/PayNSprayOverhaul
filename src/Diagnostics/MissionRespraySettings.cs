using System;
using System.Diagnostics;
using System.IO;
using GTA;
using GTA.Native;
namespace PayNSprayOverhaul {
    internal sealed class MissionRespraySettings {
        private readonly ExecutableStructure image;
        private readonly uint loadBase,moduleSize;
        private readonly FreeResprayStructure structure;
        private static readonly Lazy<MissionRespraySettings> current=new Lazy<MissionRespraySettings>(()=>new MissionRespraySettings());
        private MissionRespraySettings(){
            if(IntPtr.Size!=4)throw new InvalidOperationException("Free respray reader requires x86");
            var module=Process.GetCurrentProcess().MainModule;
            if(!String.Equals(Path.GetFullPath(module.FileName),Path.GetFullPath(Path.Combine(Game.InstallFolder,"GTAIV.exe")),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected mission settings module");
            loadBase=unchecked((uint)module.BaseAddress.ToInt32());moduleSize=(uint)module.ModuleMemorySize;
            image=ExecutableStructure.CaptureLoaded(File.ReadAllBytes(module.FileName),loadBase,moduleSize,SafeProcessMemory.Read);
            structure=new FreeResprayStructure(image);
        }
        public static bool Free {
            get {
                var s=current.Value;return s.structure.Read(s.image,s.loadBase,s.moduleSize,SafeProcessMemory.Read);
            }
        }
        public static void Consume(){
            if(!Free)throw new InvalidOperationException("Free respray entitlement changed");
            Function.Call("SET_FREE_RESPRAYS",false);
            if(Free)throw new InvalidOperationException("Free respray consumption unconfirmed");
        }
    }
}
