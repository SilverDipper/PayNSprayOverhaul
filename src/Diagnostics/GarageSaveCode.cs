using System;
using System.Collections.Generic;
namespace PayNSprayOverhaul {
    internal static class GarageSaveCode {
        public static byte[] Build(uint address,uint clone,uint state){
            var b=new List<byte>();var ends=new List<int>();
            Action<byte[]> emit=v=>b.AddRange(v);
            Action<uint> word=v=>b.AddRange(BitConverter.GetBytes(v));
            Action end=()=>{emit(new byte[]{0xe9});ends.Add(b.Count);word(0);};
            emit(new byte[]{0x56,0x57,0x8b,0xf1,0x8b,0x7c,0x24,0x0c,0x57,0xe8});word(unchecked(clone-address-(uint)b.Count-4));
            emit(new byte[]{0x9c,0x60,0xba});word(state); // preserve original registers/flags after the normal copy
            emit(new byte[]{0x83,0x3a,1,0x0f,0x85});ends.Add(b.Count);word(0);
            emit(new byte[]{0x80,0x3e,3,0x0f,0x85});ends.Add(b.Count);word(0);
            for(int i=0;i<5;i++){
                byte slot=(byte)(16+i*16);var next=new List<int>();
                emit(new byte[]{0x3b,0x7a,slot,0x0f,0x85});next.Add(b.Count);word(0);
                emit(new byte[]{0x8b,0x42,(byte)(slot+4),0x3b,0x46,0x40,0x0f,0x85});next.Add(b.Count);word(0);
                emit(new byte[]{0xc6,6,2,0xc6,0x46,1,1}); // saved type2, idle/open state
                emit(new byte[]{0x8a,0x46,2,0x24,0xf7,0x8a,0x5a,(byte)(slot+8),0x80,0xe3,8,0x0a,0xc3,0x88,0x46,2});
                emit(new byte[]{0x8b,0x42,(byte)(slot+12),0x89,0x46,0x3c,0xff,0x42,4});end();
                foreach(int at in next){var v=BitConverter.GetBytes(b.Count-at-4);for(int j=0;j<4;j++)b[at+j]=v[j];}
            }
            foreach(int at in ends){var v=BitConverter.GetBytes(b.Count-at-4);for(int j=0;j<4;j++)b[at+j]=v[j];}
            emit(new byte[]{0x61,0x9d,0x5f,0x5e,0xc2,4,0});return b.ToArray();
        }
    }
}
