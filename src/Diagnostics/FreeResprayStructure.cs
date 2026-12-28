using System;
namespace PayNSprayOverhaul {
    internal sealed class FreeResprayStructure {
        public readonly uint FlagRva;
        public bool Read(ExecutableStructure image,uint loadBase,uint moduleSize,Func<uint,int,byte[]> read){
            image.ValidateLive(loadBase,moduleSize,read);
            var b=read(checked(loadBase+FlagRva),1);
            if(b==null || b.Length!=1 || b[0]>1)throw new InvalidOperationException("Free respray flag unreadable/invalid");
            return b[0]!=0;
        }
        public FreeResprayStructure(ExecutableStructure image){
            uint handler=image.Native(0x00710a49);var h=image.Prove(handler,26);
            GarageLayoutDecoder.Match(h,0,0x8b,0x44,0x24,4,0x8b,0x40,8,0x83,0x38,0,0x0f,0x95,0x44,0x24,4,0xff,0x74,0x24,4,0xe8);
            GarageLayoutDecoder.Match(h,24,0x59,0xc3);
            uint setter=image.Call(handler,19);var s=image.Prove(setter,10);
            GarageLayoutDecoder.Match(s,0,0x8a,0x44,0x24,4,0xa2);GarageLayoutDecoder.Match(s,9,0xc3);
            uint flag=BitConverter.ToUInt32(s,5);FlagRva=image.Rva(flag);image.Data(FlagRva,1);
            // Link the setter to the native garage's one-use success path.
            // All addresses come from these connected code/data contracts.
            int found=-1;var bytes=image.Image;
            for(int at=0;at<=bytes.Length-84;at++){
                if(bytes[at]!=0x80 || bytes[at+1]!=0x3d || BitConverter.ToUInt32(bytes,at+2)!=flag || bytes[at+6]!=0 || bytes[at+7]!=0x74 || bytes[at+8]!=0x4b ||
                   bytes[at+72]!=0xc6 || bytes[at+73]!=5 || BitConverter.ToUInt32(bytes,at+74)!=flag || bytes[at+78]!=0 || bytes[at+79]!=0xe9)continue;
                uint rva;try{rva=image.AtOffset(at);}catch{continue;}
                if(!image.Contains(rva,84,0x60000000))continue;
                if(found>=0)throw new InvalidOperationException("Ambiguous free respray consumption");found=at;
            }
            if(found<0)throw new InvalidOperationException("Free respray success contract unavailable");
            image.Prove(image.AtOffset(found),84);
        }
    }
}
