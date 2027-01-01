using System;
using System.Runtime.InteropServices;
using System.Security.Cryptography;

namespace PayNSprayOverhaul {
    // ScriptHook 0.5.1 lacks the name mapping for UPDATE_PTFX_TINT. Resolve
    // the registered CE native by its ID, without modifying the game or hook.
    internal sealed class ParticleTint {
        [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
        internal delegate void Native(IntPtr context);
        private readonly ExecutableStructure image;
        private readonly uint entry,wrapper,body,lookup;
        private static ParticleTint cached;
        internal ParticleTint(ExecutableStructure snapshot){
            if(snapshot==null || IntPtr.Size!=4)throw new InvalidOperationException("No CE x86 image");
            image=snapshot;
            entry=image.Native(0x42fc2c31);
            Verify(entry,64,"a1680962b3175f4cc189ac2c3f07aef72f334fec2e01c316d2d9b4f1a3b97afe");
            wrapper=image.Call(entry,55);
            Verify(wrapper,65,"2c239747445a4c1d5bdb3c372ae77402e04125627f9d723a1e1ae1ecb1ddae2a",10);
            body=image.Call(wrapper,59);
            Verify(body,306,"b563cee954671679dbe54f0517e6dcc03dd014c15c925848e5cb03de788616a8",
                0x6d,0x77,0x8e,0x9a,0xa0,0xac,0xc4);
            lookup=image.Call(body,42);
            Verify(lookup,69,"dd7a90356d845b0ca39dcc2c0121cef6f732b08850388178b66995b33dcc80d5");
        }
        // Normalize only the absolute addresses relocated by the loader.
        private void Verify(uint rva,int length,string expected,params int[] addresses){
            var bytes=image.Code(rva,length);
            foreach(int at in addresses){
                uint value=checked(0x400000u+image.Rva(BitConverter.ToUInt32(bytes,at)));
                Array.Copy(BitConverter.GetBytes(value),0,bytes,at,4);
            }
            using(var sha=SHA256.Create()){
                if(!String.Equals(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-",""),expected,StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("Unsupported UPDATE_PTFX_TINT implementation");
            }
        }
        internal void Validate(Func<uint,int,byte[]> read){
            image.ValidateRegion(image.PreferredBase,entry,64,read);
            image.ValidateRegion(image.PreferredBase,wrapper,65,read);
            image.ValidateRegion(image.PreferredBase,body,306,read);
            image.ValidateRegion(image.PreferredBase,lookup,69,read);
        }
        internal static Native Resolve(){
            if(cached==null)cached=new ParticleTint(MissionServiceSignal.LoadedImage);
            cached.Validate(SafeProcessMemory.Read);
            var address=new IntPtr(unchecked((int)checked(cached.image.PreferredBase+cached.entry)));
            return (Native)Marshal.GetDelegateForFunctionPointer(address,typeof(Native));
        }
        internal static unsafe void Apply(Native native,int handle,int[] rgb){
            if(handle==0 || rgb==null || rgb.Length!=3)throw new ArgumentException("Invalid tint request");
            int* args=stackalloc int[5];
            args[0]=handle;
            for(int i=0;i<3;i++){
                if((uint)rgb[i]>255)throw new ArgumentOutOfRangeException("rgb");
                ((float*)args)[i+1]=rgb[i]/255f;
            }
            ((float*)args)[4]=1f;
            // The checked void handler only reads the argument pointer at +8.
            int result=0;
            int* context=stackalloc int[4];
            context[0]=(int)&result;context[1]=5;context[2]=(int)args;context[3]=0;
            native((IntPtr)context);
        }
    }
}
