using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Input;
using System.Runtime.InteropServices;
using System.Text;

namespace Nocturne
{
    internal sealed class Shortcuts : IDisposable
    {
        const int NoRepeat = 0x4000;
        public const string Rescue = "rescue";
        readonly IntPtr window;
        readonly Dictionary<string,int> ids = new Dictionary<string,int>();
        readonly Dictionary<string,int> codes = new Dictionary<string,int>();
        int next = 100;
        public Shortcuts(IntPtr window) { this.window = window; }

        [DllImport("user32.dll", SetLastError=true)]
        static extern bool RegisterHotKey(IntPtr window,int id,int modifiers,int key);
        [DllImport("user32.dll")]
        static extern bool UnregisterHotKey(IntPtr window,int id);
        [DllImport("user32.dll")]
        static extern uint MapVirtualKey(uint code, uint type);
        [DllImport("user32.dll", CharSet=CharSet.Unicode)]
        static extern int GetKeyNameText(int param, StringBuilder name, int count);

        public int Get(string id) { return codes.ContainsKey(id) ? codes[id] : 0; }
        public string Lookup(int number) { return ids.FirstOrDefault(p=>p.Value == number).Key; }

        public bool Set(string id, int code)
        {
            if (Get(id)==code) return true;
            if (next >= 0xbfff) next=100;
            while (ids.ContainsValue(next)) next++;
            int fresh=next++;
            if (code!=0 && (!Valid(code) || codes.ContainsValue(code) ||
                !RegisterHotKey(window,fresh,(code>>8)|NoRepeat,code&255))) return false;
            if(ids.ContainsKey(id)) {
                UnregisterHotKey(window,ids[id]); ids.Remove(id); codes.Remove(id);
            }
            if(code!=0) { ids[id]=fresh; codes[id]=code; }
            return true;
        }

        public void Dispose()
        {
            foreach(int id in ids.Values) UnregisterHotKey(window,id);
            ids.Clear(); codes.Clear();
        }

        public static int FromEvent(KeyEventArgs e)
        {
            var key = e.Key == Key.System ? e.SystemKey : e.Key == Key.ImeProcessed ? e.ImeProcessedKey : e.Key;
            return ((int)Keyboard.Modifiers << 8) | KeyInterop.VirtualKeyFromKey(key);
        }

        public static bool Modifier(int code)
        {
            int k = code & 255;
            return (k>=16 && k<=18) || (k>=160 && k<=165) || k==91 || k==92;
        }

        public static bool Valid(int code)
        {
            int k=code&255;
            if (code<1 || code>4095 || k<8 || k==255 || Modifier(code) || k==27 || k==123) return false;
            if (k == 9 || k==13 || k==8 || k==32 || k==46)
                return (code>>8)>1 && (code>>8)!=4;
            return true;
        }

        public static string Name(int code)
        {
            if(code==0) return "";
            var pieces = new List<string>();
            var mod=(ModifierKeys)(code>>8);
            if((mod & ModifierKeys.Control)!=0) pieces.Add("Ctrl");
            if((mod & ModifierKeys.Alt)!=0) pieces.Add("Alt");
            if((mod & ModifierKeys.Shift)!=0) pieces.Add("Shift");
            if((mod & ModifierKeys.Windows)!=0) pieces.Add("Win");
            int k=code&255;
            string part=null;
            if ((k>=48 && k<=57) || (k>=65 && k<=90)) part=((char)k).ToString();
            else if(k>=112 && k<=135) part="F"+(k-111);
            else if(k>=96 && k<=105) part="Num "+(k-96);
            else {
                var sb=new StringBuilder(48);
                int scan=(int)MapVirtualKey((uint)k,4);
                if(scan!=0 && GetKeyNameText(((scan & 255)<<16) | (scan>255 ? 1<<24 : 0),sb,sb.Capacity)>0)
                    part=sb.ToString();
            }
            pieces.Add(part ?? KeyInterop.KeyFromVirtualKey(k).ToString());
            return string.Join(" + ",pieces);
        }
    }
}