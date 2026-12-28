using System;
using System.IO;
using System.Diagnostics;
using System.Reflection;
using GTA;
namespace PayNSprayOverhaul {
    internal sealed class VehicleSurfaceReader {
        private sealed class Layout {
            public ExecutableStructure Image;
            public uint Base,Size,Head,HealthSlot;
        }
        private static readonly Lazy<Layout> Structure=new Lazy<Layout>(Resolve);
        public string ValidationInfo {get{return "structure=surface-v1; headRva=0x"+(Structure.Value.Head-Structure.Value.Base).ToString("X")+"; healthSlot=0x"+Structure.Value.HealthSlot.ToString("X");}}
        // The installed SDK retains this exact getter as non-public. Use its own
        // handle resolver, never an executable address guessed from another build.
        private static readonly MethodInfo AddressGetter=typeof(Vehicle).GetMethod("get_MemoryAddress",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public);
        private DateTime next;
        private SurfaceSnapshot cached;
        public void Invalidate(){next=DateTime.MinValue;cached=null;}
        private static Layout Resolve(){
            if(IntPtr.Size!=4)throw new InvalidOperationException("Surface reader requires x86 game");
            string exe=Path.Combine(Game.InstallFolder,"GTAIV.exe");
            byte[] file=File.ReadAllBytes(exe);
            var module=Process.GetCurrentProcess().MainModule;
            if(!String.Equals(Path.GetFullPath(exe),Path.GetFullPath(module.FileName),StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException("Unexpected surface module");
            uint loadBase=unchecked((uint)module.BaseAddress.ToInt32());
            var image=ExecutableStructure.CaptureLoaded(file,loadBase,(uint)module.ModuleMemorySize,Read);
            uint slot,rva=SurfaceCodeLayout.Resolve(image,out slot);
            image.ValidateLive(loadBase,(uint)module.ModuleMemorySize,Read);
            return new Layout{Image=image,Base=loadBase,Size=(uint)module.ModuleMemorySize,Head=checked(loadBase+rva),HealthSlot=slot};
        }
        private static byte[] Read(uint address,int size){return SafeProcessMemory.Read(address,size);}
        private static uint Entity(Vehicle car){
            if(car==null || !car.Exists())throw new InvalidOperationException("Surface target unavailable");
            if(AddressGetter==null || AddressGetter.ReturnType!=typeof(int) || AddressGetter.GetParameters().Length!=0)throw new InvalidOperationException("SDK vehicle address getter unavailable");
            uint entity=unchecked((uint)(int)AddressGetter.Invoke(car,null));if(entity<0x10000)throw new InvalidOperationException("Invalid surface entity");
            var layout=Structure.Value;
            uint healthOffset=SurfaceCodeLayout.EntityHealthOffset(layout.Image,layout.Base,entity,layout.HealthSlot,Read);
            byte[] health=Read(checked(entity+healthOffset),4);if(health==null)throw new InvalidOperationException("Surface entity unreadable");
            float value=BitConverter.ToSingle(health,0);
            if(Single.IsNaN(value) || Single.IsInfinity(value) || Math.Abs(value-car.Health)>1.01f)throw new InvalidOperationException("Surface entity health mismatch");
            return entity;
        }
        public int RemoveMarks(Vehicle car,Func<bool> safe){
            if(!safe())throw new InvalidOperationException("Unsafe surface cleanup");
            var layout=Structure.Value;layout.Image.ValidateLive(layout.Base,layout.Size,Read);
            uint entity=Entity(car);
            byte[] first=Read(layout.Head,4);if(first==null)throw new InvalidOperationException("Surface manager unreadable");
            try{return SurfaceCondition.Expire(BitConverter.ToUInt32(first,0),entity,Read,SafeProcessMemory.WriteExpiredAge,()=>safe() && Entity(car)==entity);}
            finally{Invalidate();}
        }
        public SurfaceSnapshot Capture(Vehicle car){
            if(cached!=null && DateTime.UtcNow<next)return cached;
            next=DateTime.UtcNow.AddMilliseconds(250);
            try{
                uint entity=Entity(car);
                byte[] first=Read(Structure.Value.Head,4);if(first==null)throw new InvalidOperationException("Surface manager unreadable");
                cached=SurfaceCondition.Read(BitConverter.ToUInt32(first,0),entity,Read);
            }catch(Exception ex){cached=new SurfaceSnapshot(false,0,ex.Message);}
            return cached;
        }
    }
}
