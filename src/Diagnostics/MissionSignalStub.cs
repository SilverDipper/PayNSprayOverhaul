using System;
using System.Collections.Generic;
namespace PayNSprayOverhaul {
    // Entirely unmanaged x86 code. No callback into a collectible CLR domain.
    internal static class MissionSignalStub {
        public static byte[] Build(uint address,uint original,uint state,uint clock){
            var b=new List<byte>();var falseJumps=new List<int>();
            Action<byte[]> emit=x=>b.AddRange(x);
            Action<byte> branch=op=>{b.Add(op);falseJumps.Add(b.Count);b.Add(0);};
            emit(new byte[]{0xe8});emit(BitConverter.GetBytes(unchecked(original-(address+5))));
            emit(new byte[]{0x84,0xc0,0x74,1,0xc3,0x53,0x56,0xbb});emit(BitConverter.GetBytes(state));
            emit(new byte[]{0x8b,0x73,4,0x85,0xf6});branch(0x74); // owner tag must exist
            emit(new byte[]{0x3b,0x73,12});branch(0x75);          // activity belongs to this owner
            emit(new byte[]{0xb8});emit(BitConverter.GetBytes(clock));emit(new byte[]{0xff,0xd0});
            emit(new byte[]{0x8b,0x13,0x2b,0xd0});branch(0x7e); // owner lease expired
            emit(new byte[]{0x8b,0x53,8,0x85,0xd2});branch(0x74);
            emit(new byte[]{0x2b,0xd0});branch(0x7e);           // activity lease expired
            emit(new byte[]{0x3b,0x73,4});branch(0x75);
            emit(new byte[]{0x3b,0x73,12});branch(0x75);        // reject owner changes during read
            emit(new byte[]{0xb8,1,0,0,0,0xeb,2});
            int no=b.Count;emit(new byte[]{0x33,0xc0,0x5e,0x5b,0xc3});
            foreach(int at in falseJumps){int delta=no-(at+1);if(delta>127)throw new InvalidOperationException("Signal stub branch range");b[at]=(byte)delta;}
            return b.ToArray();
        }
    }
}
