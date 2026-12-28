using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace PayNSprayOverhaul {
    internal static class InputFocus {
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
        private static readonly uint processId=CurrentProcess();
        private static uint CurrentProcess(){using(var p=Process.GetCurrentProcess())return (uint)p.Id;}
        public static bool HasFocus(){uint owner;IntPtr window=GetForegroundWindow();return window!=IntPtr.Zero && GetWindowThreadProcessId(window,out owner)!=0 && owner==processId;}
    }
}
