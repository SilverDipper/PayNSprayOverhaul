using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
namespace PayNSprayOverhaul {
    // The engine's normal serializer still runs. Only its temporary output for an
    // explicitly owned shop is normalized; the running garage and save file are not edited.
    internal static unsafe class GarageSaveGuard {
        private static readonly string[] ids={"NJ1PnS","Bs3RS","NJ3PNS","PNS_MH3","PNS_MH5"};
        private static SavePatch patch;
        private static bool attempted;
        private static int reported;
        private static Action<string> logger;
        private static uint table;
        [DllImport("kernel32.dll")]private static extern bool WriteProcessMemory(IntPtr process,IntPtr address,byte[] bytes,UIntPtr size,out UIntPtr written);
        internal static IntPtr Ptr(uint p){return new IntPtr(unchecked((int)p));}
        internal static uint Address(IntPtr p){return unchecked((uint)p.ToInt32());}
        internal sealed class SavePatch {
            internal readonly uint Entry,Code,State;
            private readonly long original,replacement;
            private bool enabled;
            internal SavePatch(uint entry,byte[] copy){
                if(IntPtr.Size!=4 || (entry&7)!=0 || copy==null || copy.Length<8)throw new InvalidOperationException("Save copy requires aligned x86 entry");
                Entry=entry;original=BitConverter.ToInt64(copy,0);
                Code=Address(NativeSignalPatch.Win.VirtualAlloc(IntPtr.Zero,new UIntPtr(4096),0x3000,4));
                State=Address(NativeSignalPatch.Win.VirtualAlloc(IntPtr.Zero,new UIntPtr(4096),0x3000,4));
                if(Code==0 || State==0)throw new InvalidOperationException("Save bridge allocation failed");
                Marshal.Copy(copy,0,Ptr(Code+512),copy.Length);
                byte[] code=GarageSaveCode.Build(Code+64,Code+512,State);if(code.Length>448)throw new InvalidOperationException("Save bridge size");
                Marshal.Copy(code,0,Ptr(Code+64),code.Length);
                uint old;if(!NativeSignalPatch.Win.VirtualProtect(Ptr(Code),new UIntPtr(4096),0x20,out old) || !NativeSignalPatch.Win.FlushInstructionCache(NativeSignalPatch.Win.GetCurrentProcess(),Ptr(Code),new UIntPtr(4096)))throw new InvalidOperationException("Save bridge RX setup failed");
                byte[] jump={0xe9,0,0,0,0,0x90,0x90,0x90};Array.Copy(BitConverter.GetBytes(unchecked(Code+64-entry-5)),0,jump,1,4);replacement=BitConverter.ToInt64(jump,0);
                if(!NativeSignalPatch.Win.VirtualProtect(Ptr(entry),new UIntPtr(8),0x40,out old))throw new InvalidOperationException("Save copy protection failed");
                bool changed;try{changed=Interlocked.CompareExchange(ref *(long*)Ptr(entry).ToPointer(),replacement,original)==original;}
                finally{uint ignored;NativeSignalPatch.Win.VirtualProtect(Ptr(entry),new UIntPtr(8),old,out ignored);NativeSignalPatch.Win.FlushInstructionCache(NativeSignalPatch.Win.GetCurrentProcess(),Ptr(entry),new UIntPtr(8));}
                if(!changed)throw new InvalidOperationException("Foreign save-copy hook; no overwrite");
                enabled=true;Marshal.WriteInt32(Ptr(State),1);
            }
            internal void Disable(){
                // Keep data active for an old copy already executing this process-lifetime stub.
                if(!enabled)return;uint old;
                if(NativeSignalPatch.Win.VirtualProtect(Ptr(Entry),new UIntPtr(8),0x40,out old)){
                    try{Interlocked.CompareExchange(ref *(long*)Ptr(Entry).ToPointer(),original,replacement);}
                    finally{uint ignored;NativeSignalPatch.Win.VirtualProtect(Ptr(Entry),new UIntPtr(8),old,out ignored);NativeSignalPatch.Win.FlushInstructionCache(NativeSignalPatch.Win.GetCurrentProcess(),Ptr(Entry),new UIntPtr(8));}
                }
                enabled=false; // Keep pages until process exit, including an in-flight original copy.
            }
        }
        public static bool Prepare(Action<string> log){
            if(attempted)return patch!=null;attempted=true;logger=log;
            try {
                using(var p=Process.GetCurrentProcess()){
                    var m=p.MainModule;uint start=Address(m.BaseAddress);
                    var image=ExecutableStructure.CaptureLoaded(File.ReadAllBytes(m.FileName),start,(uint)m.ModuleMemorySize,SafeProcessMemory.Read);
                    var garage=new GarageCodeStructure(image);var save=new GarageSaveStructure(image,garage);
                    image.ValidateLive(start,(uint)m.ModuleMemorySize,SafeProcessMemory.Read);
                    patch=new SavePatch(start+save.CopyRva,save.CopyBytes);
                    table=start+garage.TableRva;
                    AppDomain.CurrentDomain.DomainUnload+=(s,e)=>Cleanup();
                    log("SAVEGUARD connected; owned save-copy output only; rva=0x"+save.CopyRva.ToString("X"));return true;
                }
            }catch(Exception e){log("SAVEGUARD unavailable; leave original service active: "+e.Message);return false;}
        }
        private static int Slot(string id){for(int i=0;i<ids.Length;i++)if(ids[i]==id)return 16+i*16;throw new InvalidOperationException("Unknown save-guard target");}
        public static bool Protect(string id,GarageLiveState s){
            if(patch==null || s==null || s.Address==0)return false;int at=Slot(id);
            if(s.Address<table || s.Address>=table+40*0x6c || (s.Address-table)%0x6c!=0)return false;
            Marshal.WriteInt32(Ptr(patch.State+(uint)at),0);
            Marshal.WriteInt32(Ptr(patch.State+(uint)at+4),unchecked((int)s.Hash));
            Marshal.WriteInt32(Ptr(patch.State+(uint)at+8),s.Type==3?s.Flags&~8:s.Flags);
            Marshal.WriteInt32(Ptr(patch.State+(uint)at+12),s.Type==3?-1:unchecked((int)s.NextEvent));
            Marshal.WriteInt32(Ptr(patch.State+(uint)at),unchecked((int)s.Address));return true;
        }
        public static bool OriginalCamera(string id){return patch!=null && (Marshal.ReadInt32(Ptr(patch.State+(uint)Slot(id)+8))&8)!=0;}
        public static void Clear(string id){if(patch!=null)Marshal.WriteInt32(Ptr(patch.State+(uint)Slot(id)),0);}
        public static void ClearAll(){foreach(string id in ids)Clear(id);}
        public static void Poll(){if(patch==null)return;int n=Marshal.ReadInt32(Ptr(patch.State+4));if(n!=reported){reported=n;logger("SAVEGUARD normalized garage records="+n);}}
        private static void Cleanup(){
            if(patch==null)return;
            // No ScriptHook/CLR callback from native code. On domain unload restore
            // only still-owned, hash-matching records before removing the entry hook.
            bool restored=true;
            for(int i=0;i<5;i++){
                int slot=16+i*16;uint source=unchecked((uint)Marshal.ReadInt32(Ptr(patch.State+(uint)slot)));
                if(source==0)continue;
                byte[] live=SafeProcessMemory.Read(source,0x50);
                uint hash=unchecked((uint)Marshal.ReadInt32(Ptr(patch.State+(uint)slot+4)));
                if(live==null){restored=false;continue;}
                if(BitConverter.ToUInt32(live,0x40)!=hash || live[0x48]!=3)continue;
                byte flags=(byte)((live[0x4c]&~8)|(Marshal.ReadInt32(Ptr(patch.State+(uint)slot+8))&8));UIntPtr written;
                restored &= WriteProcessMemory(NativeSignalPatch.Win.GetCurrentProcess(),Ptr(source+0x4c),new[]{flags},new UIntPtr(1),out written) && written.ToUInt32()==1;
                restored &= WriteProcessMemory(NativeSignalPatch.Win.GetCurrentProcess(),Ptr(source+0x48),new byte[]{2},new UIntPtr(1),out written) && written.ToUInt32()==1;
            }
            // If cleanup could not restore an owned record, retain the self-contained
            // output guard until process exit rather than allow a dirty final save.
            if(restored)patch.Disable();
        }
    }
}
