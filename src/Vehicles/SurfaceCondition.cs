using System;
using System.Collections.Generic;
namespace PayNSprayOverhaul {
    internal sealed class SurfaceSnapshot {
        public readonly bool Known;
        public readonly int Marks;
        public readonly string Error;
        public SurfaceSnapshot(bool known,int marks,string error){Known=known;Marks=marks;Error=error;}
    }
    internal static class SurfaceCondition {
        // Dirt returns almost immediately after washing. Ignore that small accumulation.
        // This is a gameplay threshold, not a claim about visible pixels on every model.
        public static bool NeedsService(float dirt,SurfaceSnapshot surface,float dirtThreshold=1f){return (Finite(dirt) && dirt>=dirtThreshold) || (surface!=null && surface.Known && surface.Marks>0);}
        public static int Quote(int mechanicalQuote,bool mechanicalHealthy,bool surfaceNeeded,int fallback,int maximum){
            return mechanicalHealthy && surfaceNeeded?Math.Max(1,Math.Min(Math.Min(1000,Math.Max(1,maximum)),fallback)):mechanicalQuote;
        }
        private static bool Finite(float v){return !Single.IsNaN(v) && !Single.IsInfinity(v);}
        private sealed class Mark {
            public uint Owner,Address;
            public byte[] Data;
        }
        private static bool Active(byte[] data){
            float age=BitConverter.ToSingle(data,0x48),life=BitConverter.ToSingle(data,0x20),fadeIn=BitConverter.ToSingle(data,0x24);
            if(!Finite(age) || !Finite(life) || !Finite(fadeIn) || age<0 || life<0 || fadeIn<0 || fadeIn>life || data[0x2c]>1)
                throw new InvalidOperationException("Unexpected mark lifetime/flags");
            // CE renderer gives zero opacity once age >= lifetime. Non-washable
            // marks IGNORE +7c entirely; testing that float alone was incorrect.
            if(age>=life)return false;
            if(data[0x2c]==0)return true;
            float intensity=BitConverter.ToSingle(data,0x7c);
            if(!Finite(intensity) || intensity<0 || intensity>1.01f)throw new InvalidOperationException("Unexpected wash intensity");
            return intensity>0.001f;
        }
        private static List<Mark> Collect(uint head,uint entity,Func<uint,int,byte[]> read){
            if(entity<0x10000)throw new InvalidOperationException("Invalid vehicle address");
            var owners=new HashSet<uint>();var marks=new HashSet<uint>();var active=new List<Mark>();
            while(head!=0){
                if(owners.Count>=4096 || !owners.Add(head))throw new InvalidOperationException("Owner list limit/cycle");
                byte[] owner=read(head,0xbc);if(owner==null || owner.Length!=0xbc)throw new InvalidOperationException("Unreadable owner");
                if(BitConverter.ToUInt32(owner,8)==entity){
                    uint node=BitConverter.ToUInt32(owner,0xb8);
                    while(node!=0){
                        if(node>UInt32.MaxValue-0x80 || marks.Count>=8192 || !marks.Add(node))throw new InvalidOperationException("Mark list limit/cycle/range");
                        byte[] data=read(node,0x80);if(data==null || data.Length!=0x80)throw new InvalidOperationException("Unreadable mark");
                        if(Active(data))active.Add(new Mark{Owner=head,Address=node,Data=data});
                        node=BitConverter.ToUInt32(data,0);
                    }
                }
                head=BitConverter.ToUInt32(owner,0);
            }
            return active;
        }
        // Reads only the target entity's active marks; unknown is never damage.
        public static SurfaceSnapshot Read(uint head,uint entity,Func<uint,int,byte[]> read){
            try {
                return new SurfaceSnapshot(true,Collect(head,entity,read).Count,"");
            }catch(Exception ex){return new SurfaceSnapshot(false,0,ex.Message);}
        }
        // End the lifetime; leave unlinking/freeing to the engine. Never alter
        // linked-list pointers, material flags, shaders, paint or executable code.
        public static int Expire(uint head,uint entity,Func<uint,int,byte[]> read,Func<uint,byte[],bool> write,Func<bool> safe){
            var active=Collect(head,entity,read); // Validate entire list before any write.
            if(active.Count>256)throw new InvalidOperationException("Too many surface marks for a single cleanup");
            int changed=0;
            foreach(var mark in active){
                if(!safe())throw new InvalidOperationException("Surface cleanup target lost");
                // Revalidate membership and metadata immediately before each write.
                var fresh=Collect(head,entity,read).Find(m=>m.Owner==mark.Owner && m.Address==mark.Address);
                if(fresh==null)continue; // Engine already removed/expired it.
                for(int i=0;i<0x80;i++)if((i<0x48 || i>=0x4c) && (i<0x7c || i>=0x80) && fresh.Data[i]!=mark.Data[i])
                    throw new InvalidOperationException("Surface record changed before cleanup");
                if(BitConverter.ToSingle(fresh.Data,0x20)>=Single.MaxValue)throw new InvalidOperationException("Unbounded mark lifetime");
                byte[] expired=BitConverter.GetBytes(Single.MaxValue);
                if(!write(mark.Address+0x48,expired))throw new InvalidOperationException("Surface expiry write failed");
                var after=read(mark.Address+0x48,4);
                if(after==null || BitConverter.ToSingle(after,0)!=Single.MaxValue)throw new InvalidOperationException("Surface expiry readback failed");
                changed++;
            }
            var remaining=Read(head,entity,read);
            if(!remaining.Known || remaining.Marks!=0)throw new InvalidOperationException("Surface cleanup not verified");
            return changed;
        }
    }
}
