using System;
using System.Runtime.InteropServices;
using System.Threading;
namespace PayNSprayOverhaul {
    // Process-lifetime RX stub + separate RW lease page. Once published these
    // pages deliberately survive script reload; Windows releases them at exit.
    internal sealed unsafe class NativeSignalPatch {
        internal static class Win {
            [DllImport("kernel32.dll")]internal static extern IntPtr VirtualAlloc(IntPtr p,UIntPtr size,uint type,uint protection);
            [DllImport("kernel32.dll")]internal static extern bool VirtualFree(IntPtr p,UIntPtr size,uint type);
            [DllImport("kernel32.dll")]internal static extern bool VirtualProtect(IntPtr p,UIntPtr size,uint protection,out uint old);
            [DllImport("kernel32.dll")]internal static extern bool FlushInstructionCache(IntPtr process,IntPtr p,UIntPtr size);
            [DllImport("kernel32.dll")]internal static extern IntPtr GetCurrentProcess();
            [DllImport("kernel32.dll")]internal static extern uint GetTickCount();
            [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]internal static extern IntPtr GetModuleHandle(string name);
            [DllImport("kernel32.dll",CharSet=CharSet.Ansi)]internal static extern IntPtr GetProcAddress(IntPtr module,string name);
            [DllImport("kernel32.dll")]internal static extern UIntPtr VirtualQuery(IntPtr p,out Region region,UIntPtr size);
            [StructLayout(LayoutKind.Sequential)]internal struct Region {public uint Base,Allocation,AllocationProtect,Size,State,Protect,Type;}
        }
        internal readonly uint Entry,CodePage,State,Original,Clock;
        internal readonly byte[] EntryBytes;
        private uint owner;
        private const uint LeaseMs=2000,ActivityMs=1500;
        private static IntPtr Ptr(uint p){return new IntPtr(unchecked((int)p));}
        private static uint Address(IntPtr p){return unchecked((uint)p.ToInt32());}
        private static void Region(uint p,int size,uint protection){
            Win.Region r;if(Win.VirtualQuery(Ptr(p),out r,new UIntPtr((uint)Marshal.SizeOf(typeof(Win.Region)))).ToUInt32()==0 || r.State!=0x1000 || r.Type!=0x20000 || r.Protect!=protection || p<r.Base || (ulong)p+(uint)size>(ulong)r.Base+r.Size)throw new InvalidOperationException("Signal page ownership/protection mismatch");
        }
        private static long ReadWord(uint p){return Interlocked.CompareExchange(ref *(long*)Ptr(p).ToPointer(),0,0);}
        private static bool Swap(uint p,long next,long old){return Interlocked.CompareExchange(ref *(long*)Ptr(p).ToPointer(),next,old)==old;}
        private static long Pack(uint tag,uint expiry){return unchecked((long)(((ulong)tag<<32)|expiry));}
        private static uint Tag(long word){return (uint)((ulong)word>>32);}
        private static uint Expiry(long word){return unchecked((uint)word);}
        private static uint Due(uint now,uint delay){uint value=unchecked(now+delay);return value==0?1:value;}
        private static bool Fresh(uint due,uint now){return due!=0 && unchecked((int)(due-now))>0;}
        private static void Put(byte[] b,int at,uint v){Array.Copy(BitConverter.GetBytes(v),0,b,at,4);}
        private static byte[] Descriptor(uint page,uint entry,uint original,uint state,uint clock){
            var b=new byte[64];var magic=System.Text.Encoding.ASCII.GetBytes("PNS-SIGNAL-v1");Array.Copy(magic,b,magic.Length);
            Put(b,16,entry);Put(b,20,original);Put(b,24,state);Put(b,28,clock);Put(b,32,page);return b;
        }
        private static void Equal(byte[] a,byte[] b){if(a==null || b==null || a.Length!=b.Length)throw new InvalidOperationException("Signal descriptor unreadable");for(int i=0;i<a.Length;i++)if(a[i]!=b[i])throw new InvalidOperationException("Foreign signal bridge bytes");}
        internal static uint ClockAddress {get{return Address(Win.GetProcAddress(Win.GetModuleHandle("kernel32.dll"),"GetTickCount"));}}
        private NativeSignalPatch(uint entry,uint page,uint state,uint original,uint clock){Entry=entry;CodePage=page;State=state;Original=original;Clock=clock;EntryBytes=new byte[8];EntryBytes[0]=0xe8;Put(EntryBytes,1,unchecked(page+64-entry-5));EntryBytes[5]=0x0f;EntryBytes[6]=0xb6;EntryBytes[7]=0xc8;}
        internal static NativeSignalPatch Attach(uint entry,byte[] current){
            if(current==null || current.Length!=8 || current[0]!=0xe8 || current[5]!=0x0f || current[6]!=0xb6 || current[7]!=0xc8)throw new InvalidOperationException("Foreign active query entry");
            uint stub=unchecked(entry+5+BitConverter.ToUInt32(current,1));if(stub<0x10040)throw new InvalidOperationException("Invalid signal stub");
            uint page=stub-64;Region(page,256,0x20);var header=SafeProcessMemory.Read(page,64);if(header==null)throw new InvalidOperationException("Signal header unavailable");
            uint original=BitConverter.ToUInt32(header,20),state=BitConverter.ToUInt32(header,24),clock=ClockAddress;
            if((page&0xfff)!=0 || (state&0xfff)!=0 || page==state || clock==0)throw new InvalidOperationException("Invalid signal page/clock");
            Region(state,24,4);Equal(header,Descriptor(page,entry,original,state,clock));
            var code=MissionSignalStub.Build(stub,original,state,clock);Equal(SafeProcessMemory.Read(stub,code.Length),code);
            var result=new NativeSignalPatch(entry,page,state,original,clock);Equal(current,result.EntryBytes);return result;
        }
        internal static NativeSignalPatch Install(uint entry,uint original,byte[] expected){
            if(IntPtr.Size!=4 || (entry&7)!=0 || expected==null || expected.Length!=8)throw new InvalidOperationException("Signal patch requires aligned x86 entry");
            uint clock=ClockAddress;if(clock==0)throw new InvalidOperationException("Tick clock unavailable");
            IntPtr page=Win.VirtualAlloc(IntPtr.Zero,new UIntPtr(4096),0x3000,4),state=IntPtr.Zero;bool published=false;
            if(page==IntPtr.Zero)throw new InvalidOperationException("Signal code allocation failed");
            try{
                state=Win.VirtualAlloc(IntPtr.Zero,new UIntPtr(4096),0x3000,4);if(state==IntPtr.Zero)throw new InvalidOperationException("Signal lease allocation failed");
                var result=new NativeSignalPatch(entry,Address(page),Address(state),original,clock);
                var header=Descriptor(result.CodePage,entry,original,result.State,clock);Marshal.Copy(header,0,page,header.Length);
                var code=MissionSignalStub.Build(result.CodePage+64,original,result.State,clock);Marshal.Copy(code,0,Ptr(result.CodePage+64),code.Length);
                uint old;if(!Win.VirtualProtect(page,new UIntPtr(4096),0x20,out old) || !Win.FlushInstructionCache(Win.GetCurrentProcess(),page,new UIntPtr(4096)))throw new InvalidOperationException("Signal executable page setup failed");
                if(!Win.VirtualProtect(Ptr(entry),new UIntPtr(8),0x40,out old))throw new InvalidOperationException("Native query entry is not writable");
                bool restored;
                try{published=Swap(entry,BitConverter.ToInt64(result.EntryBytes,0),BitConverter.ToInt64(expected,0));}
                finally{uint ignored;restored=Win.VirtualProtect(Ptr(entry),new UIntPtr(8),old,out ignored);Win.FlushInstructionCache(Win.GetCurrentProcess(),Ptr(entry),new UIntPtr(8));}
                if(!published)throw new InvalidOperationException("Native query changed during atomic install");
                if(!restored)throw new InvalidOperationException("Native entry protection restore failed; inactive bridge retained");
                return result;
            }finally{if(!published){if(state!=IntPtr.Zero)Win.VirtualFree(state,UIntPtr.Zero,0x8000);Win.VirtualFree(page,UIntPtr.Zero,0x8000);}}
        }
        internal void ValidateEntry(){Equal(SafeProcessMemory.Read(Entry,8),EntryBytes);}
        internal void Claim(){
            Region(State,24,4);long old=ReadWord(State);uint now=Win.GetTickCount();
            if(Tag(old)!=0 && Fresh(Expiry(old),now))throw new InvalidOperationException("Another live script owns the signal lease");
            uint tag=unchecked((uint)Interlocked.Increment(ref *(int*)Ptr(State+16).ToPointer()));if(tag==0)tag=unchecked((uint)Interlocked.Increment(ref *(int*)Ptr(State+16).ToPointer()));
            if(!Swap(State,Pack(tag,Due(now,LeaseMs)),old))throw new InvalidOperationException("Signal owner changed during claim");
            owner=tag;Clear();
        }
        internal bool Heartbeat(){
            long old=ReadWord(State);if(owner==0 || Tag(old)!=owner)return false;
            return Swap(State,Pack(owner,Due(Win.GetTickCount(),LeaseMs)),old);
        }
        internal void Publish(){
            ValidateEntry();if(!Heartbeat())throw new InvalidOperationException("Signal lease ownership lost");
            long old=ReadWord(State+8);if(Tag(ReadWord(State))!=owner || !Swap(State+8,Pack(owner,Due(Win.GetTickCount(),ActivityMs)),old))throw new InvalidOperationException("Signal activity changed concurrently");
        }
        internal void Clear(){
            if(owner==0 || Tag(ReadWord(State))!=owner)return;
            long old=ReadWord(State+8);if(Tag(old)!=0 && Tag(old)!=owner)return;
            Swap(State+8,Pack(owner,0),old);
        }
    }
}
