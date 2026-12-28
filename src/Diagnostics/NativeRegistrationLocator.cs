using System;

namespace PayNSprayOverhaul {
    // Read-only PE file parser. Does not use ScriptHook's address resolver.
    internal static class NativeRegistrationLocator {
        private static void Range(byte[] image, int offset, int size) {
            if(offset<0 || size<0 || offset>image.Length-size) throw new InvalidOperationException("Truncated PE image");
        }
        private static uint U32(byte[] image,int offset) { Range(image,offset,4); return BitConverter.ToUInt32(image,offset); }
        private static ushort U16(byte[] image,int offset) { Range(image,offset,2); return BitConverter.ToUInt16(image,offset); }
        public static uint HandlerRva(byte[] image,uint nativeHash) {
            Range(image,0,0x40);
            if(U16(image,0)!=0x5a4d) throw new InvalidOperationException("Missing DOS header");
            uint peOffset=U32(image,0x3c);
            if(peOffset>int.MaxValue) throw new InvalidOperationException("Invalid PE offset");
            int pe=(int)peOffset;
            Range(image,pe,24);
            if(U32(image,pe)!=0x4550 || U16(image,pe+4)!=0x14c) throw new InvalidOperationException("Expected x86 PE");
            int sectionCount=U16(image,pe+6),optionalSize=U16(image,pe+20);
            if(sectionCount<1 || sectionCount>96 || optionalSize<0x60) throw new InvalidOperationException("Invalid PE layout");
            int optional=pe+24;
            Range(image,optional,optionalSize);
            if(U16(image,optional)!=0x10b) throw new InvalidOperationException("Expected PE32 optional header");
            uint preferredBase=U32(image,optional+28),sizeOfImage=U32(image,optional+56);
            int sections=optional+optionalSize;
            Range(image,sections,sectionCount*40);
            uint found=0;
            int hits=0;
            for(int s=0;s<sectionCount;s++) {
                int header=sections+s*40;
                if((U32(image,header+36)&0x20000000)==0) continue;
                uint rawSize=U32(image,header+16),rawOffset=U32(image,header+20);
                if(rawSize>int.MaxValue || rawOffset>int.MaxValue) throw new InvalidOperationException("Invalid executable section");
                Range(image,(int)rawOffset,(int)rawSize);
                int start=(int)rawOffset,end=start+(int)rawSize;
                for(int i=start+6;i<=end-9;i++) {
                    if(image[i-6]!=0x68 || image[i-1]!=0x68 || image[i+4]!=0xe8 || U32(image,i)!=nativeHash) continue;
                    uint handler=U32(image,i-5);
                    if(handler<preferredBase) throw new InvalidOperationException("Invalid handler VA");
                    uint rva=handler-preferredBase;
                    if(rva>=sizeOfImage || !ExecutableRva(image,sections,sectionCount,rva)) throw new InvalidOperationException("Handler outside executable section");
                    found=rva;
                    hits++;
                }
            }
            if(hits!=1) throw new InvalidOperationException("Expected one native registration; found "+hits);
            return found;
        }
        private static bool ExecutableRva(byte[] image,int sections,int count,uint rva) {
            for(int s=0;s<count;s++) {
                int h=sections+s*40;
                uint start=U32(image,h+12),size=U32(image,h+16);
                if((U32(image,h+36)&0x20000000)!=0 && rva>=start && (ulong)rva<(ulong)start+size) return true;
            }
            return false;
        }
    }
}
