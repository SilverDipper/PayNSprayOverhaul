using System;
namespace PayNSprayOverhaul {
    internal sealed class GarageCodeStructure {
        public readonly uint TableRva,CountRva,CloseRva;
        public GarageCodeStructure(ExecutableStructure image){
            CloseRva=image.Native(0x5c083072);
            byte[] handler=image.Prove(CloseRva,16);
            uint close=image.Rva(checked((uint)GarageLayoutDecoder.CloseImplementation(handler,(long)image.PreferredBase+CloseRva)));
            byte[] body=image.Prove(close,32);uint table=checked((uint)GarageLayoutDecoder.Table(body));
            uint lookup=image.Call(close,4);byte[] lookupCode=image.Prove(lookup,36);
            TableRva=image.Rva(table);CountRva=image.Rva(checked((uint)GarageLayoutDecoder.CountAddress(lookupCode,table)));
            image.Data(TableRva,40*0x6c);image.Data(CountRva,4);
            // Close method consumes state+49. Validate its branch target too.
            uint closeMethod=image.Call(close,26);byte[] method=image.Prove(closeMethod,16);
            GarageLayoutDecoder.Match(method,0,0x8a,0x41,0x49,0x3c,1,0x74,4,0x3c,3,0x75,4,0xc6,0x41,0x49,2,0xc3);
            uint change=image.Native(0x6e0a438a);byte[] ch=image.Prove(change,21);
            GarageLayoutDecoder.Match(ch,0,0x8b,0x44,0x24,4,0x8b,0x40,8,0xff,0x70,4,0xff,0x30,0xe8);
            GarageLayoutDecoder.Match(ch,17,0x83,0xc4,8,0xc3);
            uint wrapper=image.Call(change,12);byte[] cw=image.Prove(wrapper,34);
            GarageLayoutDecoder.Match(cw,0,0xff,0x74,0x24,4,0xe8);
            GarageLayoutDecoder.Match(cw,9,0x83,0xc4,4,0x85,0xc0,0x78,0x11,0x0f,0xb6,0x4c,0x24,8,0x6a,0,0x51,0x50,0xe8);
            GarageLayoutDecoder.Match(cw,30,0x83,0xc4,0x0c,0xc3);
            if(image.Call(wrapper,4)!=lookup)throw new InvalidOperationException("Garage native lookup mismatch");
            uint setter=image.Call(wrapper,25);byte[] set=image.Prove(setter,18);
            GarageLayoutDecoder.Match(set,0,0x8b,0x4c,0x24,4,0x8a,0x44,0x24,8,0x6b,0xc9,0x6c,0x88,0x81);
            GarageLayoutDecoder.Match(set,17,0xc3);
            if(BitConverter.ToUInt32(set,13)!=(ulong)table+0x48)throw new InvalidOperationException("Garage type/stride contract mismatch");
        }
    }
}
