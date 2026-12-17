using System;
using System.Collections.Generic;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Nocturne
{
    internal sealed class DisplayInfo
    {
        public string Id;
        public string Model;
        public int Number;
        public int Hz;
        public Screen Screen;

        private string devicePath;

        [StructLayout(LayoutKind.Sequential)]
        struct Rect {public int Left,Top,Right,Bottom;}
        delegate bool EnumProc(IntPtr monitor, IntPtr dc, ref Rect bounds, IntPtr state);
        [DllImport("user32.dll")]
        static extern bool EnumDisplayMonitors(IntPtr dc,IntPtr clip,EnumProc callback,IntPtr state);

        static IEnumerable<Screen> CurrentScreens()
        {
            // Screen.AllScreens is cached, so polling it may miss a lost WM_DISPLAYCHANGE.
            var screens = new Dictionary<string,Screen>();
            bool ok=EnumDisplayMonitors(IntPtr.Zero,IntPtr.Zero,
                delegate(IntPtr monitor, IntPtr dc, ref Rect r, IntPtr state) {
                    var center = new Point(r.Left+(r.Right-r.Left)/2,r.Top+(r.Bottom-r.Top)/2);
                    var screen=System.Windows.Forms.Screen.FromPoint(center);
                    screens[screen.DeviceName]=screen;
                    return true;
                },IntPtr.Zero);
            if(ok && screens.Count>0) return screens.Values;
            return System.Windows.Forms.Screen.AllScreens;
        }

        public static bool SameLayout(DisplayInfo[] a,DisplayInfo[] b)
        {
            if(a.Length!=b.Length)return false;
            for(int i=0;i<a.Length;i++)
                if(a[i].Id!=b[i].Id || a[i].Number!=b[i].Number || a[i].Model!=b[i].Model ||
                    a[i].Hz!=b[i].Hz || a[i].Screen.Bounds!=b[i].Screen.Bounds ||
                    a[i].Screen.Primary!=b[i].Screen.Primary || !a[i].Screen.Equals(b[i].Screen))
                    return false;
            return true;
        }

        // Read one record per desktop surface. Mirrored outputs share that surface.
        public static DisplayInfo[] Read()
        {
            var list = new List<DisplayInfo>();
            foreach (var screen in CurrentScreens())
            {
                string name = screen.DeviceName;
                int i = name.Length;
                while (i > 0 && char.IsDigit(name[i - 1])) i--;
                int number;
                if (!int.TryParse(name.Substring(i), out number) || number < 1)
                    number = list.Count + 1;

                var info = new DisplayInfo { Screen = screen, Number = number, Model = "Монитор " + number };
                var mode = new DeviceMode { Size = (ushort)Marshal.SizeOf(typeof(DeviceMode)) };
                if (EnumDisplaySettings(name, -1, ref mode) && mode.Frequency > 1)
                    info.Hz = mode.Frequency;

                info.devicePath = name;
                var monitor = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
                for (int n = 0; EnumDisplayDevices(name, n, ref monitor, 1); n++)
                {
                    if ((monitor.Flags & 1) == 0 || string.IsNullOrEmpty(monitor.InterfacePath)) continue;
                    info.devicePath = monitor.InterfacePath.ToUpperInvariant();
                    info.ReadIdentity();
                    break;
                }
                list.Add(info);
            }

            // Some panels have the same factory serial. Tie those to their connectors
            // rather than binding two different desktops to the same shortcut.
            var ids = new HashSet<string>(StringComparer.Ordinal);
            var duplicates = new HashSet<string>(StringComparer.Ordinal);
            foreach (var info in list)
                if (info.Id != null && !ids.Add(info.Id)) duplicates.Add(info.Id);
            ids.Clear();
            foreach (var info in list)
            {
                var key = info.Id == null || duplicates.Contains(info.Id) ? info.devicePath : info.Id;
                info.Id = HashId(key);
                if(!ids.Add(info.Id)) info.Id = HashId(key + ":" + info.Screen.DeviceName);
            }
            return list.OrderBy(x => x.Number).ToArray();
        }

        // A physical monitor's serial survives a port change and DISPLAYn renumbering.
        // Read the local EDID cache only. Remote/virtual screens need no EDID.
        private void ReadIdentity()
        {
            string[] parts = devicePath.Split('#');
            if (parts.Length < 4 || parts[0] != @"\\?\DISPLAY") return;
            string key = @"SYSTEM\CurrentControlSet\Enum\DISPLAY\" + parts[1] + @"\" + parts[2] + @"\Device Parameters";
            byte[] edid;
            try
            {
                using (var source = Registry.LocalMachine.OpenSubKey(key))
                    edid = source == null ? null : source.GetValue("EDID") as byte[];
            }
            catch (IOException) { return; }
            catch (UnauthorizedAccessException) { return; }
            catch (SecurityException) { return; }
            if (edid == null || edid.Length < 128) return;

            string title = Descriptor(edid, 0xfc);
            if (title.Length > 0) Model = title;
            string serial = Descriptor(edid, 0xff);
            uint numeric = BitConverter.ToUInt32(edid, 12);
            if (serial.Length > 0 && serial.Trim('0', ' ').Length > 0)
                Id = parts[1] + ":S:" + serial;
            else if (numeric != 0 && numeric != uint.MaxValue && numeric != 0x01010101)
                Id = parts[1] + ":N:" + numeric.ToString("X8");
        }

        private static string Descriptor(byte[] data, int tag)
        {
            for (int i = 54; i <= 108; i += 18)
            {
                if (data[i] != 0 || data[i + 1] != 0 || data[i + 2] != 0 || data[i + 3] != tag) continue;
                int start = i + 5, end = start;
                while (end < i + 18 && data[end] >= 32 && data[end] < 127) end++;
                return Encoding.ASCII.GetString(data, start, end - start).Trim();
            }
            return "";
        }

        private static string HashId(string key)
        {
            using (var hash = SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(key)), 0, 16).Replace("-", "");
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DisplayDevice
        {
            public int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string Name;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
            public int Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string InterfacePath;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Key;
        }

        // DEVMODEW has a fixed layout on both x86 and x64.
        [StructLayout(LayoutKind.Explicit, Size = 220)]
        private struct DeviceMode
        {
            [FieldOffset(68)] public ushort Size;
            [FieldOffset(184)] public int Frequency;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string device, int index, ref DisplayDevice result, int flags);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplaySettings(string device, int mode, ref DeviceMode result);
    }
}
