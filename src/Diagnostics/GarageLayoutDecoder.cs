using System;

namespace PayNSprayOverhaul {
    // Decodes only the instruction layouts checked against the researched CE.
    // No reads/writes to live memory here. Unknown code is rejected.
    internal static class GarageLayoutDecoder {
        public static void Match(byte[] data, int offset, params byte[] pattern) {
            if (offset < 0 || offset + pattern.Length > data.Length) throw new InvalidOperationException("Truncated garage code");
            for (int i=0;i<pattern.Length;i++) if(data[offset+i]!=pattern[i]) throw new InvalidOperationException("Unsupported garage code signature");
        }
        public static long RelativeCall(byte[] code, long address, int offset) {
            Match(code,offset,0xe8);
            if(offset+5>code.Length) throw new InvalidOperationException("Truncated call");
            return address+offset+5+BitConverter.ToInt32(code,offset+1);
        }
        public static long CloseImplementation(byte[] handler, long address) {
            Match(handler,0,0x8b,0x44,0x24,0x04,0x8b,0x40,0x08,0xff,0x30,0xe8);
            Match(handler,14,0x59,0xc3);
            return RelativeCall(handler,address,9);
        }
        public static long Table(byte[] body) {
            Match(body,0,0xff,0x74,0x24,0x04,0xe8);
            Match(body,9,0x83,0xc4,0x04,0x85,0xc0,0x78,0x0f,0x6b,0xc0,0x6c,0x05);
            Match(body,24,0x8b,0xc8,0xe9);
            Match(body,31,0xc3);
            return BitConverter.ToUInt32(body,20);
        }
        public static long CountAddress(byte[] lookup, long table) {
            Match(lookup,0,0x56,0x6a,0x00,0xff,0x74,0x24,0x0c,0xe8);
            Match(lookup,12,0x8b,0x15);
            Match(lookup,18,0x8b,0xf0,0x83,0xc4,0x08,0x33,0xc0,0x85,0xd2,0x74,0x11,0xb9);
            if(BitConverter.ToUInt32(lookup,30)!=table+0x40) throw new InvalidOperationException("Garage hash table mismatch");
            return BitConverter.ToUInt32(lookup,14);
        }
    }
}
