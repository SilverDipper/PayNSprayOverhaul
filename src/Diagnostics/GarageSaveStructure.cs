using System;
using System.Collections.Generic;
namespace PayNSprayOverhaul {
    internal sealed class GarageSaveStructure {
        public readonly uint CopyRva;
        public readonly uint SaveCallerRva;
        public readonly byte[] CopyBytes;
        public static byte[] ExpectedCopy(){
            var b=new List<byte>(new byte[]{0x8b,0x54,0x24,4,0x0f,0xb6,0x42,0x48,0x88,1,0x0f,0xb6,0x42,0x49,0x88,0x41,1,0x0f,0xb6,0x42,0x4c,0x88,0x41,2});
            b.AddRange(new byte[]{0x8b,2,0x89,0x41,4});
            for(byte offset=4;offset<=0x38;offset+=4)b.AddRange(new byte[]{0x8b,0x42,offset,0x89,0x41,(byte)(offset+4)});
            b.AddRange(new byte[]{0x8b,0x42,0x40,0x89,0x41,0x40,0x0f,0xb6,0x42,0x4a,0x88,0x41,0x44,0x0f,0xb6,0x42,0x4b,0x88,0x41,0x45,0xc2,4,0});return b.ToArray();
        }
        public GarageSaveStructure(ExecutableStructure image,GarageCodeStructure garage){
            CopyBytes=ExpectedCopy();uint found=0;int count=0;
            for(int i=0;i<=image.Image.Length-CopyBytes.Length;i++){
                if(image.Image[i]!=CopyBytes[0] || image.Image[i+7]!=0x48)continue;
                bool same=true;for(int j=1;j<CopyBytes.Length;j++)if(image.Image[i+j]!=CopyBytes[j]){same=false;break;}
                if(!same)continue;
                uint rva=image.AtOffset(i);image.Prove(rva,CopyBytes.Length);found=rva;count++;
            }
            if(count!=1 || (found&7)!=0)throw new InvalidOperationException("Save-garage copy contract is not unique/aligned");CopyRva=found;
            int callers=0;uint caller=0;
            for(int i=5;i<image.Image.Length-26;i++){
                if(image.Image[i]!=0xe8)continue;
                uint rva;try{rva=image.AtOffset(i);if(image.Call(rva,0)!=CopyRva)continue;}catch{continue;}
                byte[] loop=image.Prove(rva-5,31);
                GarageLayoutDecoder.Match(loop,0,0x56,0x8d,0x4c,0x24,0x0c,0xe8);
                GarageLayoutDecoder.Match(loop,10,0x8d,0x44,0x24,8,0x6a,0x48,0x50,0xe8);
                GarageLayoutDecoder.Match(loop,22,0x83,0xc4,8,0x83,0xc6,0x6c,0x4f,0x75,0xd8);
                caller=rva;callers++;
            }
            if(callers!=1)throw new InvalidOperationException("Save serialization caller/stride contract changed");SaveCallerRva=caller;
            // Prove the camera-ownership bit and that its setter targets this same garage table.
            uint native=image.Native(0x5bc10979);byte[] h=image.Prove(native,31);
            GarageLayoutDecoder.Match(h,0,0x8b,0x44,0x24,4,0x8b,0x40,8,0x83,0x78,4,0,0x0f,0x95,0x44,0x24,4,0xff,0x74,0x24,4,0xff,0x30,0xe8);
            GarageLayoutDecoder.Match(h,27,0x83,0xc4,8,0xc3);
            uint setter=image.Call(native,22);byte[] c=image.Prove(setter,42);
            GarageLayoutDecoder.Match(c,0,0xff,0x74,0x24,4,0xe8);
            GarageLayoutDecoder.Match(c,9,0x83,0xc4,4,0x85,0xc0,0x78,0x19,0x8a,0x4c,0x24,8,0x6b,0xc0,0x6c,0xc0,0xe1,3,0x32,0x88);
            GarageLayoutDecoder.Match(c,32,0x80,0xe1,8,0x30,0x88);GarageLayoutDecoder.Match(c,41,0xc3);
            if(BitConverter.ToUInt32(c,28)!=image.PreferredBase+garage.TableRva+0x4c || BitConverter.ToUInt32(c,37)!=image.PreferredBase+garage.TableRva+0x4c)throw new InvalidOperationException("Camera flag/table contract mismatch");
        }
    }
}
