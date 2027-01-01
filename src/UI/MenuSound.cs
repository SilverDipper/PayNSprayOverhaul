using System;
using System.Collections.Generic;
using GTA.Native;

namespace PayNSprayOverhaul {
    internal static class MenuSound {
        public const string Move="FRONTEND_MENU_HIGHLIGHT";
        public const string Select="FRONTEND_MENU_SELECT";
        public const string Back="FRONTEND_MENU_BACK";
        public const string Error="FRONTEND_MENU_ERROR";
        private static readonly HashSet<string> unavailable=new HashSet<string>();

        public static void Play(ModSettings settings,string name) {
            if(!settings.EnableUISounds || unavailable.Contains(name))return;
            try {Function.Call("PLAY_SOUND_FRONTEND",-1,name);}
            catch(Exception){unavailable.Add(name);}
        }
    }
}
