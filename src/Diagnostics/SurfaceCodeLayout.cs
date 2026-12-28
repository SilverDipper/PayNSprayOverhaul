using System;
namespace PayNSprayOverhaul {
    internal static class SurfaceCodeLayout {
        private static void Range(byte[] b,int at,int size){if(at<0 || size<0 || at>b.Length-size)throw new InvalidOperationException("Surface PE bounds");}
        private static uint U(byte[] b,int at){Range(b,at,4);return BitConverter.ToUInt32(b,at);}
        private static int Offset(byte[] b,uint rva,int size){
            int pe=(int)U(b,0x3c);Range(b,pe,24);int sections=pe+24+BitConverter.ToUInt16(b,pe+20),count=BitConverter.ToUInt16(b,pe+6);
            for(int i=0;i<count;i++){int h=sections+i*40;Range(b,h,40);uint start=U(b,h+12),length=U(b,h+16);
                if(rva>=start && (ulong)rva+(uint)size<=(ulong)start+length){long at=(long)U(b,h+20)+rva-start;if(at>Int32.MaxValue)break;Range(b,(int)at,size);return (int)at;}}
            throw new InvalidOperationException("Surface RVA outside file section");
        }
        private static void Expect(byte[] b,int at,params byte[] bytes){Range(b,at,bytes.Length);for(int i=0;i<bytes.Length;i++)if(b[at+i]!=bytes[i])throw new InvalidOperationException("Surface code pattern changed");}
        private static void WashContract(ExecutableStructure image,uint rva){
            string template="57 8b b9 ?? ?? ?? ?? 85 ff 74 76 f3 0f 10 0d ?? ?? ?? ?? f3 0f 10 15 ?? ?? ?? ?? 53 8b 5c 24 10 55 8b 6c 24 10 56 85 db 74 05 39 5f 08 75 49 8b 97 b8 00 00 00 85 d2 74 3f 8d a4 24 00 00 00 00 80 7a 2c 00 8b 32 74 2a f3 0f 10 42 7c f3 0f 59 c1 8b cd f7 d9 f3 0f 2c c0 2b c8 33 c0 85 c9 0f 4f c1 66 0f 6e c0 0f 5b c0 f3 0f 59 c2 f3 0f 11 42 7c 8b d6 85 f6 75 c8 8b 3f 85 ff 75 a8 5e 5d 5b 5f c2 08 00";
            string[] bytes=template.Split(' ');var code=image.Prove(rva,bytes.Length);
            for(int i=0;i<bytes.Length;i++)if(bytes[i]!="??" && code[i]!=Convert.ToByte(bytes[i],16))throw new InvalidOperationException("Surface traversal contract differs at +0x"+i.ToString("X"));
            foreach(int at in new[]{15,23})if(!image.Contains(image.Rva(BitConverter.ToUInt32(code,at)),4,0x40000000))throw new InvalidOperationException("Surface constants outside image data");
        }
        private static int UniqueCode(byte[] b,string hex){
            byte[] pattern=new byte[hex.Length/2];for(int i=0;i<pattern.Length;i++)pattern[i]=Convert.ToByte(hex.Substring(i*2,2),16);
            int pe=(int)U(b,0x3c),sections=pe+24+BitConverter.ToUInt16(b,pe+20),found=-1;
            for(int s=0;s<BitConverter.ToUInt16(b,pe+6);s++){
                int h=sections+s*40;if((U(b,h+36)&0x20000000)==0)continue;
                int start=checked((int)U(b,h+20)),end=checked(start+(int)U(b,h+16));Range(b,start,end-start);
                for(int at=start;at<=end-pattern.Length;at++){
                    if(b[at]!=pattern[0])continue;bool match=true;for(int i=1;i<pattern.Length;i++)if(b[at+i]!=pattern[i]){match=false;break;}
                    if(match){if(found>=0)throw new InvalidOperationException("Ambiguous surface lifetime code");found=at;}
                }
            }
            if(found<0)throw new InvalidOperationException("Surface lifetime code unavailable");return found;
        }
        private static void VerifyLifetime(ExecutableStructure image){
            byte[] b=image.Image;
            // Engine update: compare age+48 to lifetime+20, return true to expire.
            int update=UniqueCode(b,"f30f104f48f30f1057200f2fca0f87");
            int expired=checked(update+19+BitConverter.ToInt32(b,update+15));
            Expect(b,expired,0x5f,0xb0,1,0x5e,0x8b,0xe5,0x5d,0xc2,0x0c,0);
            image.Prove(image.AtOffset(update),19);image.Prove(image.AtOffset(expired),10);
            // Renderer: age>=lifetime -> zero opacity, also for non-washable marks.
            string renderer="f30f105748f30f104f240f2fcaf30f11442448760f0f28c2f30f5ec1f30f11442448eb37f30f104f200f2fd1720b0f57c0f30f11442448eb22";
            image.Prove(image.AtOffset(UniqueCode(b,renderer)),renderer.Length/2);
        }
        private static uint Call(byte[] b,uint rva,int offset){int at=Offset(b,rva,offset+5);Expect(b,at+offset,0xe8);long result=(long)rva+offset+5+BitConverter.ToInt32(b,at+offset+1);if(result<0 || result>UInt32.MaxValue)throw new InvalidOperationException("Surface call range");Offset(b,(uint)result,1);return (uint)result;}
        public static uint HeadRva(byte[] b){uint slot;return Resolve(new ExecutableStructure(b),out slot);}
        public static uint Resolve(ExecutableStructure image,out uint healthSlot){
            byte[] b=image.Image;
            VerifyLifetime(image);
            int pe=(int)U(b,0x3c);uint preferred=U(b,pe+24+28);
            uint handler=NativeRegistrationLocator.HandlerRva(b,0x69491cfa);int h=Offset(b,handler,20);
            Expect(b,h,0x8b,0x44,0x24,0x04,0x8b,0x40,0x08,0xff,0x70,0x04,0xff,0x30);
            uint wrapper=Call(b,handler,12);int w=Offset(b,wrapper,31);
            Expect(b,w,0xff,0x74,0x24,0x04,0x8b,0x0d);Expect(b,w+15,0x50,0xff,0x74,0x24,0x0c,0xb9);Expect(b,w+30,0xc3);
            uint manager=U(b,w+21);if(manager<preferred)throw new InvalidOperationException("Surface manager range");
            uint wash=Call(b,wrapper,25);int f=Offset(b,wash,0x85);
            image.Prove(handler,20);image.Prove(wrapper,31);WashContract(image,wash);
            Expect(b,f,0x57,0x8b,0xb9);uint field=U(b,f+3);
            Expect(b,f+0x2a,0x39,0x5f,0x08);Expect(b,f+0x2f,0x8b,0x97,0xb8,0,0,0);
            Expect(b,f+0x40,0x80,0x7a,0x2c,0,0x8b,0x32);Expect(b,f+0x48,0xf3,0x0f,0x10,0x42,0x7c);
            Expect(b,f+0x6d,0xf3,0x0f,0x11,0x42,0x7c);Expect(b,f+0x72,0x8b,0xd6);Expect(b,f+0x78,0x8b,0x3f);
            ulong result=(ulong)(manager-preferred)+field;
            // The manager lives in zero-initialized .data, not necessarily backed
            // by file bytes. Validate its mapped image range instead of raw size.
            if(result+4>U(b,pe+24+56))throw new InvalidOperationException("Surface head outside mapped image");
            int sections=pe+24+BitConverter.ToUInt16(b,pe+20),count=BitConverter.ToUInt16(b,pe+6);bool mapped=false;
            for(int i=0;i<count;i++){int s=sections+i*40;Range(b,s,40);uint start=U(b,s+12),size=Math.Max(U(b,s+8),U(b,s+16));
                if(result>=start && result+4<=(ulong)start+size && (U(b,s+36)&0x80000000)!=0)mapped=true;}
            if(!mapped)throw new InvalidOperationException("Surface head not in writable mapped data");
            image.Data((uint)result,4);
            // Derive the health virtual slot from GET_CAR_HEALTH. Do not assume
            // a CPhysical health field offset on a different executable.
            uint hh=image.Native(0x4d417cd3);var hc=image.Prove(hh,21);
            GarageLayoutDecoder.Match(hc,0,0x8b,0x44,0x24,4,0x8b,0x40,8,0xff,0x70,4,0xff,0x30,0xe8);
            GarageLayoutDecoder.Match(hc,17,0x83,0xc4,8,0xc3);
            uint hw=image.Call(hh,12);var hb=image.Prove(hw,39);
            GarageLayoutDecoder.Match(hb,0,0xff,0x74,0x24,4,0x8b,0x0d);
            image.Call(hw,10);
            GarageLayoutDecoder.Match(hb,15,0x8b,0x10,0x8b,0xc8,0x8b,0x82);
            GarageLayoutDecoder.Match(hb,25,0xff,0xd0,0xe8);
            GarageLayoutDecoder.Match(hb,32,0x8b,0x4c,0x24,8,0x89,1,0xc3);
            healthSlot=BitConverter.ToUInt32(hb,21);
            if(healthSlot<4 || healthSlot>0x400 || (healthSlot&3)!=0)throw new InvalidOperationException("Invalid native health virtual slot");
            return (uint)result;
        }
        private static uint Read32(uint address,Func<uint,int,byte[]> read){var b=read(address,4);if(b==null || b.Length!=4)throw new InvalidOperationException("Entity proof unreadable");return BitConverter.ToUInt32(b,0);}
        public static uint EntityHealthOffset(ExecutableStructure image,uint loadBase,uint entity,uint slot,Func<uint,int,byte[]> read){
            uint table=Read32(entity,read);
            if(table<loadBase || !image.Contains(table-loadBase,checked((int)slot+4),0x40000000) || image.Contains(table-loadBase,checked((int)slot+4),0x20000000))throw new InvalidOperationException("Vehicle vtable outside image data");
            uint getter=Read32(checked(table+slot),read);if(getter<loadBase)throw new InvalidOperationException("Vehicle health getter outside image");
            uint rva=getter-loadBase;byte[] code=image.Code(rva,7);
            GarageLayoutDecoder.Match(code,0,0xd9,0x81);GarageLayoutDecoder.Match(code,6,0xc3);
            image.ValidateRegion(loadBase,rva,7,read);
            uint offset=BitConverter.ToUInt32(code,2);if(offset<0x70 || offset>0x4000 || (offset&3)!=0)throw new InvalidOperationException("Unsupported health field");return offset;
        }
    }
}
