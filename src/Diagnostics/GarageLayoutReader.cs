using System;
using System.Diagnostics;
using System.IO;
using GTA.Native;

namespace PayNSprayOverhaul {
    internal sealed class GarageLayoutReader {
        private readonly long moduleBase;
        private readonly long moduleEnd;
        private readonly long table;
        private readonly long countAddress;
        private readonly GarageRecordLookup records;
        private byte[] ReadRecord(int index){return Read(table+index*0x6c,0x54);}
        public string ResolutionInfo { get; private set; }
        public GarageLayoutReader(string exe) {
            if(IntPtr.Size!=4) throw new InvalidOperationException("Garage reader requires the 32-bit game process");
            byte[] file=File.ReadAllBytes(exe);
            ProcessModule module=Process.GetCurrentProcess().MainModule;
            moduleBase=unchecked((uint)module.BaseAddress.ToInt32());
            moduleEnd=moduleBase+module.ModuleMemorySize;
            if(!String.Equals(Path.GetFullPath(exe),Path.GetFullPath(module.FileName),StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Unexpected main module");
            var image=ExecutableStructure.CaptureLoaded(file,(uint)moduleBase,(uint)module.ModuleMemorySize,SafeProcessMemory.Read);
            var structure=new GarageCodeStructure(image);
            image.ValidateLive((uint)moduleBase,(uint)module.ModuleMemorySize,SafeProcessMemory.Read);
            table=moduleBase+structure.TableRva;countAddress=moduleBase+structure.CountRva;
            ResolutionInfo="structure=garage-v1; resolver=loaded-native-code; closeRva=0x"+structure.CloseRva.ToString("X")+"; tableRva=0x"+structure.TableRva.ToString("X");
            // Comparison only. A different SHDN result cannot influence the read path.
            try { ResolutionInfo+="; shdnReportedRva=0x"+unchecked((uint)Function.GetAddress("CLOSE_GARAGE")).ToString("X"); }
            catch(Exception) { ResolutionInfo+="; shdnComparison=unavailable"; }
            CheckRange(table,40*0x6c);
            CheckRange(countAddress,4);
            records=new GarageRecordLookup(ReadRecord);
        }
        private void CheckRange(long address,int size) {
            if(size<0 || address<moduleBase || address+size<address || address+size>moduleEnd)
                throw new InvalidOperationException("Garage address outside verified main module");
        }
        private byte[] Read(long address,int size) {
            CheckRange(address,size);
            byte[] data=SafeProcessMemory.Read((uint)address,size);
            if(data==null)throw new InvalidOperationException("Garage memory unavailable");return data;
        }
        public GarageLiveState Capture(string id) {
            int count=BitConverter.ToInt32(Read(countAddress,4),0);
            if(count<0 || count>40) throw new InvalidOperationException("Invalid garage count");
            uint hash=unchecked((uint)Function.Call<int>("GET_HASH_KEY",id));
            int i;
            byte[] record=records.Find(hash,count,out i);
            if(record!=null){
                int type=record[0x48],state=record[0x49];
                if(type>5 || state>5) throw new InvalidOperationException("Unsupported garage record values");
                // +0x50 is only labelled nonzero-reference until its ownership is fully verified.
                return new GarageLiveState {Address=checked((uint)(table+i*0x6c)),Hash=BitConverter.ToUInt32(record,0x40),NextEvent=BitConverter.ToUInt32(record,0x38),Type=type,State=state,Flags=record[0x4c],HasReference=BitConverter.ToUInt32(record,0x50)!=0,
                    MinX=BitConverter.ToSingle(record,0x28),MaxX=BitConverter.ToSingle(record,0x2c),MinY=BitConverter.ToSingle(record,0x30),MaxY=BitConverter.ToSingle(record,0x34),Floor=BitConverter.ToSingle(record,8),Ceiling=BitConverter.ToSingle(record,0x1c)};
            }
            return null;
        }
        public string Snapshot(string id) {var s=Capture(id);return s==null ? "not found in current garage table" : s.ToString();}
    }
    internal sealed class GarageLiveState {
        public uint Address,Hash,NextEvent;
        public float MinX,MaxX,MinY,MaxY,Floor,Ceiling;
        public bool Matches(GarageBounds bounds){return bounds.Matches(MinX,MaxX,MinY,MaxY,Floor,Ceiling);}
        public int Type { get; set; }
        public int State { get; set; }
        public int Flags { get; set; }
        public bool HasReference { get; set; }
        public override string ToString() {return "type="+Type+"; state="+State+"; flags="+Flags+"; ref50Nonzero="+HasReference;}
    }
}
