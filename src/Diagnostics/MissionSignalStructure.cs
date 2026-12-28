using System;
namespace PayNSprayOverhaul {
    internal sealed class MissionSignalStructure {
        public readonly uint EntryRva,OriginalTarget,TableRva,DisabledRva;
        public readonly byte[] OriginalEntry;
        public MissionSignalStructure(ExecutableStructure image,uint originalTarget=0){
            EntryRva=image.Native(0x1ee70376);
            var h=image.Code(EntryRva,17);
            GarageLayoutDecoder.Match(h,0,0xe8);GarageLayoutDecoder.Match(h,5,0x0f,0xb6,0xc8,0x8b,0x44,0x24,4,0x8b,0,0x89,8,0xc3);
            image.Prove(EntryRva+8,9);
            OriginalTarget=originalTarget==0?checked(image.PreferredBase+image.Call(EntryRva,0)):originalTarget;
            uint wrapper=image.Rva(OriginalTarget);var w=image.Prove(wrapper,5);GarageLayoutDecoder.Match(w,0,0xe9);
            uint body=image.Call(wrapper,0);var b=image.Prove(body,49);
            GarageLayoutDecoder.Match(b,0,0x80,0x3d);GarageLayoutDecoder.Match(b,6,0,0x75,0x22,0xb8);
            GarageLayoutDecoder.Match(b,14,0x8b,0xff,0x80,0x78,0xf8,2,0x75,0x0b,0x83,0x38,0,0x74,6,0x80,0x78,0xf9,1,0x75,0x0d,0x83,0xc0,0x6c,0x3d);
            GarageLayoutDecoder.Match(b,41,0x7c,0xe5,0x32,0xc0,0xc3,0xb0,1,0xc3);
            DisabledRva=image.Rva(BitConverter.ToUInt32(b,2));image.Data(DisabledRva,1);
            uint first=BitConverter.ToUInt32(b,10),end=BitConverter.ToUInt32(b,37);
            if(first<0x50 || (ulong)first+40*0x6c!=end)throw new InvalidOperationException("Active query table stride/count mismatch");
            TableRva=image.Rva(first-0x50);image.Data(TableRva,40*0x6c);
            if(new GarageCodeStructure(image).TableRva!=TableRva)throw new InvalidOperationException("Active query uses another garage table");
            OriginalEntry=new byte[8];OriginalEntry[0]=0xe8;
            Array.Copy(BitConverter.GetBytes(unchecked(OriginalTarget-(image.PreferredBase+EntryRva+5))),0,OriginalEntry,1,4);
            OriginalEntry[5]=0x0f;OriginalEntry[6]=0xb6;OriginalEntry[7]=0xc8;
        }
        public bool ReadOriginal(ExecutableStructure image,uint loadBase,uint size,Func<uint,int,byte[]> read){
            image.ValidateLive(loadBase,size,read);
            var disabled=read(checked(loadBase+DisabledRva),1);if(disabled==null || disabled.Length!=1)throw new InvalidOperationException("Native active setting unreadable");
            if(disabled[0]!=0)return false;
            var table=read(checked(loadBase+TableRva),40*0x6c);if(table==null || table.Length!=40*0x6c)throw new InvalidOperationException("Native active table unreadable");
            for(int i=0;i<40;i++){int at=i*0x6c;if(table[at+0x48]==2 && table[at+0x49]!=1 && BitConverter.ToUInt32(table,at+0x50)!=0)return true;}
            return false;
        }
    }
}
