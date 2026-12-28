using System;
using System.Collections.Generic;
namespace PayNSprayOverhaul {
    // Remember only an index. Never reuse a previous record or count.
    internal sealed class GarageRecordLookup {
        private readonly Dictionary<uint,int> hints=new Dictionary<uint,int>();
        private readonly Func<int,byte[]> read;
        public GarageRecordLookup(Func<int,byte[]> readRecord){read=readRecord;}
        public byte[] Find(uint hash,int count,out int index){
            if(count<0 || count>40)throw new InvalidOperationException("Invalid garage count");
            int hint;
            if(hints.TryGetValue(hash,out hint) && hint<count){
                var live=read(hint);
                if(BitConverter.ToUInt32(live,0x40)==hash){index=hint;return live;}
            }
            for(int i=0;i<count;i++){
                var live=read(i);
                if(BitConverter.ToUInt32(live,0x40)!=hash)continue;
                hints[hash]=index=i;
                return live;
            }
            hints.Remove(hash);index=-1;return null;
        }
    }
}
