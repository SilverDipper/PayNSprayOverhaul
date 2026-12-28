using System;
using System.Runtime.InteropServices;
namespace PayNSprayOverhaul {
    internal static class SafeProcessMemory {
        [DllImport("kernel32.dll")]private static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll",SetLastError=true)]private static extern bool ReadProcessMemory(IntPtr process,IntPtr address,byte[] buffer,UIntPtr size,out UIntPtr count);
        [DllImport("kernel32.dll",SetLastError=true)]private static extern bool WriteProcessMemory(IntPtr process,IntPtr address,byte[] buffer,UIntPtr size,out UIntPtr count);
        public static byte[] Read(uint address,int size){
            if(size<=0 || address<0x10000 || (ulong)address+(uint)size>0x100000000UL)return null;
            var b=new byte[size];UIntPtr count;
            return ReadProcessMemory(GetCurrentProcess(),new IntPtr(unchecked((int)address)),b,new UIntPtr((uint)size),out count) && count.ToUInt64()==(uint)size?b:null;
        }
        public static bool WriteExpiredAge(uint address,byte[] bytes){
            if(address<0x10000 || bytes==null || bytes.Length!=4 || (ulong)address+4>0x100000000UL || BitConverter.ToSingle(bytes,0)!=Single.MaxValue)return false;
            UIntPtr count;
            return WriteProcessMemory(GetCurrentProcess(),new IntPtr(unchecked((int)address)),bytes,new UIntPtr(4),out count) && count.ToUInt64()==4;
        }
    }
}
