using System;
using System.Runtime.InteropServices;
namespace PayNSprayOverhaul {
    internal sealed class XInputReader {
        [StructLayout(LayoutKind.Sequential)] internal struct Gamepad {
            public ushort Buttons;
            public byte LeftTrigger,RightTrigger;
            public short LeftX,LeftY,RightX,RightY;
        }
        [StructLayout(LayoutKind.Sequential)] internal struct State {public uint Packet;public Gamepad Pad;}
        [DllImport("xinput1_4.dll",EntryPoint="XInputGetState",CallingConvention=CallingConvention.StdCall)]
        private static extern uint GetState(uint index,out State state);
        private bool unavailable;
        public bool Available {get{return !unavailable;}}
        public bool Read(out int index,out MenuButtons buttons) {
            index=-1;buttons=MenuButtons.None;if(unavailable)return false;
            try {
                for(uint i=0;i<4;i++){State state;if(GetState(i,out state)==0){index=(int)i;buttons=(MenuButtons)(state.Pad.Buttons&0x300f);return true;}}
            }catch(DllNotFoundException){unavailable=true;}
            catch(EntryPointNotFoundException){unavailable=true;}
            catch(BadImageFormatException){unavailable=true;}
            return false;
        }
    }
}
