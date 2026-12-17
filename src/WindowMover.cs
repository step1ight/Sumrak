using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Nocturne
{
    // Only top-level application windows on the current desktop are candidates.
    internal sealed class WindowMover
    {
        private const uint WS_CHILD = 0x40000000, WS_CAPTION = 0x00C00000,
            WS_THICKFRAME = 0x00040000, WS_EX_TOOLWINDOW = 0x80,
            WS_EX_APPWINDOW = 0x40000, WS_EX_NOACTIVATE = 0x08000000;
        private const uint SWP_ASYNCWINDOWPOS = 0x4000, SWP_NOACTIVATE = 0x10,
            SWP_NOZORDER = 4, SWP_NOOWNERZORDER = 0x200, SWP_NOSIZE = 1,
            WPF_ASYNCWINDOWPLACEMENT = 4, DWMWA_CLOAKED = 14;
        private const uint MoveFlags = SWP_ASYNCWINDOWPOS | SWP_NOACTIVATE | SWP_NOZORDER | SWP_NOOWNERZORDER;
        private static readonly uint OwnProcess = GetCurrentProcessId();

        private sealed class Attempt
        {
            public uint ProcessId;
            public Rectangle Origin, Target;
            public int Started;
            public bool Failed;
        }

        private sealed class Home
        {
            public uint ProcessId, Thread;
            public ushort Class;
            public Screen Monitor;
            public Rectangle Work, Bounds, Normal;
            public Placement Placement;

            public bool Matches(Screen screen)
            {
                // Never apply coordinates from a disconnected or reconfigured desktop.
                return Monitor.Equals(screen) && Monitor.DeviceName == screen.DeviceName &&
                    Monitor.Bounds == screen.Bounds;
            }
        }

        private Dictionary<IntPtr, Attempt> pending = new Dictionary<IntPtr, Attempt>();
        private readonly Dictionary<IntPtr, Home> homes = new Dictionary<IntPtr, Home>();

        // Return the number of windows that rejected a move or stayed put after it.
        public int MoveOff(Screen[] dark, Screen[] lit)
        {
            var returning = new HashSet<IntPtr>();
            int failed = ReturnWindows(dark, lit, returning);
            if (dark.Length == 0 || lit.Length == 0)
            {
                pending.Clear();
                return failed;
            }

            var next = new Dictionary<IntPtr, Attempt>();
            EnumWindows(delegate(IntPtr hwnd, IntPtr unused)
            {
                // A window can still be on the newly dark screen until its thread
                // processes the asynchronous return queued just above.
                if (returning.Contains(hwnd)) return true;
                uint pid;
                uint thread = GetWindowThreadProcessId(hwnd, out pid);
                if (thread == 0 || pid == OwnProcess || !IsWindowVisible(hwnd)) return true;
                Screen source = Screen.FromHandle(hwnd);
                if (Array.IndexOf(dark, source) < 0) return true;

                uint style = GetWindowLong(hwnd, -16);
                uint extended = GetWindowLong(hwnd, -20);
                if (!IsApplication(hwnd, style, extended)) return true;
                bool tool = (extended & WS_EX_TOOLWINDOW) != 0;
                bool minimized = IsIconic(hwnd);
                bool maximized = IsZoomed(hwnd);
                var placement = new Placement { Length = Marshal.SizeOf(typeof(Placement)) };
                if (!GetWindowPlacement(hwnd, ref placement)) return true;

                Rect rect;
                if (!GetWindowRect(hwnd, out rect)) return true;
                Rectangle current = minimized ? ToScreen(placement.Normal, source, tool) : rect.Value;
                if (current.Width < 2 || current.Height < 2 || !current.IntersectsWith(source.Bounds))
                    return true;
                Screen target = Nearest(current, lit);
                // A refused move must not keep interrupting an app on every timer tick.
                Attempt previous;
                if (pending.TryGetValue(hwnd, out previous) && previous.ProcessId == pid &&
                    previous.Origin == current && previous.Target == target.WorkingArea)
                {
                    next[hwnd] = previous;
                    uint age = unchecked((uint)(Environment.TickCount - previous.Started));
                    if (previous.Failed || age > 1500) failed++;
                    return true;
                }

                if (Dragging(hwnd, thread)) return true;
                ushort windowClass = GetClassWord(hwnd, -32);
                bool ok = Move(hwnd, source, target, current, tool, minimized, maximized,
                    (style & WS_THICKFRAME) != 0, placement);
                // The first successful move owns the snapshot, including A -> B -> C.
                if (ok && !homes.ContainsKey(hwnd))
                    homes.Add(hwnd, new Home { ProcessId = pid, Thread = thread, Class = windowClass,
                        Monitor = source, Work = source.WorkingArea, Bounds = current, Placement = placement,
                        Normal = ToScreen(placement.Normal, source, tool) });
                next[hwnd] = new Attempt { ProcessId = pid, Origin = current, Target = target.WorkingArea,
                    Started = Environment.TickCount, Failed = !ok };
                if (!ok) failed++;
                return true;
            }, IntPtr.Zero);
            pending = next;
            return failed;
        }

        private int ReturnWindows(Screen[] dark, Screen[] lit, HashSet<IntPtr> returning)
        {
            if (dark.Length == 0 && lit.Length == 0) homes.Clear();
            if (homes.Count == 0) return 0;
            int failed = 0;
            foreach (IntPtr hwnd in new List<IntPtr>(homes.Keys))
            {
                Home home = homes[hwnd];
                uint pid;
                // A destroyed HWND can be recycled before the next timer tick.
                if (GetWindowThreadProcessId(hwnd, out pid) != home.Thread ||
                    pid != home.ProcessId || GetClassWord(hwnd, -32) != home.Class)
                {
                    homes.Remove(hwnd);
                    continue;
                }
                Screen target = Array.Find(lit, home.Matches);
                if (target == null)
                {
                    if (!Array.Exists(dark, home.Matches)) homes.Remove(hwnd);
                    continue;
                }
                homes.Remove(hwnd);
                uint style = GetWindowLong(hwnd, -16), extended = GetWindowLong(hwnd, -20);
                if (!IsWindowVisible(hwnd) || !IsApplication(hwnd, style, extended) ||
                    Dragging(hwnd, home.Thread)) continue;
                returning.Add(hwnd);
                if (!Restore(hwnd, home, target, (extended & WS_EX_TOOLWINDOW) != 0)) failed++;
            }
            return failed;
        }

        private static bool Dragging(IntPtr hwnd, uint thread)
        {
            var info = new GuiThreadInfo { Size = Marshal.SizeOf(typeof(GuiThreadInfo)) };
            return GetGUIThreadInfo(thread, ref info) && info.MoveSize == hwnd;
        }

        private static bool Restore(IntPtr hwnd, Home home, Screen target, bool tool)
        {
            var place = new Placement { Length = Marshal.SizeOf(typeof(Placement)) };
            if (!GetWindowPlacement(hwnd, ref place)) return false;
            bool minimized = IsIconic(hwnd), maximized = IsZoomed(hwnd);
            bool sameState = place.Show == home.Placement.Show;
            Rectangle normal = home.Normal, work = target.WorkingArea;
            if (!normal.IntersectsWith(target.Bounds) || work != home.Work)
                normal = Fit(normal, home.Work, work, true);

            if (minimized || maximized)
            {
                // Respect an explicit change of show state while away. In particular
                // never unminimize an app just to return it to its original monitor.
                if (sameState) place = home.Placement;
                if (!tool) normal.Offset(target.Bounds.Left - work.Left, target.Bounds.Top - work.Top);
                place.Normal = new Rect(normal);
                place.Flags |= WPF_ASYNCWINDOWPLACEMENT;
                bool accepted = SetWindowPlacement(hwnd, ref place);
                if (minimized) return accepted;
            }
            Rectangle bounds = sameState ? home.Bounds : normal;
            if (maximized && (!sameState || work != home.Work))
            {
                Rect current;
                if (!GetWindowRect(hwnd, out current)) return false;
                bounds = MaximizedBounds(current.Value, Screen.FromHandle(hwnd).WorkingArea, work);
            }
            // Even if the first move is still in the destination thread's queue,
            // enqueue the complete original rectangle after it, including the size.
            return SetWindowPos(hwnd, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, MoveFlags);
        }

        private static bool IsApplication(IntPtr hwnd, uint style, uint extended)
        {
            if ((style & WS_CHILD) != 0 || (extended & WS_EX_NOACTIVATE) != 0 ||
                hwnd == GetShellWindow() || hwnd == GetDesktopWindow()) return false;
            bool caption = (style & WS_CAPTION) == WS_CAPTION;
            bool app = (extended & WS_EX_APPWINDOW) != 0;
            if (!app && (extended & WS_EX_TOOLWINDOW) != 0 && !caption) return false;
            if (!app && !caption && (style & WS_THICKFRAME) == 0 && GetWindowTextLength(hwnd) == 0)
                return false;
            int cloaked;
            if (DwmGetWindowAttribute(hwnd, DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0)
                return false;
            var name = new StringBuilder(256);
            if (GetClassName(hwnd, name, name.Capacity) == 0) return false;
            switch (name.ToString())
            {
                case "Progman": case "WorkerW": case "Shell_TrayWnd": case "Shell_SecondaryTrayWnd":
                case "NotifyIconOverflowWindow": case "TaskListThumbnailWnd": case "MultitaskingViewFrame":
                case "XamlExplorerHostIslandWindow": case "Shell_InputSwitchTopLevelWindow":
                case "UAC_InputIndicatorOverlayWnd": case "UAC Input Indicator":
                case "tooltips_class32": case "#32768": case "SysShadow": case "IME": case "MSCTFIME UI":
                    return false;
                case "Windows.UI.Core.CoreWindow":
                    return app;
                default:
                    return true;
            }
        }

        private static bool Move(IntPtr hwnd, Screen source, Screen target, Rectangle current,
            bool tool, bool minimized, bool maximized, bool resizable, Placement placement)
        {
            Rectangle from = source.WorkingArea, to = target.WorkingArea;
            if (minimized || maximized)
            {
                // WINDOWPLACEMENT uses workspace coordinates, unlike SetWindowPos.
                Rectangle normal = ToScreen(placement.Normal, source, tool);
                normal = Fit(normal, from, to, resizable);
                if (!tool) normal.Offset(target.Bounds.Left - to.Left, target.Bounds.Top - to.Top);
                placement.Normal = new Rect(normal);
                placement.Max = new Point(-1, -1);
                placement.Flags |= WPF_ASYNCWINDOWPLACEMENT;
                bool accepted = SetWindowPlacement(hwnd, ref placement);
                if (minimized) return accepted;
            }

            uint flags = MoveFlags;
            Rectangle bounds;
            if (current == source.Bounds)
                bounds = target.Bounds;
            else if (maximized)
            {
                // Changing the restore rectangle alone leaves a maximized window in place.
                bounds = MaximizedBounds(current, from, to);
            }
            else
            {
                bounds = Fit(current, from, to, resizable);
                if (current.Size == bounds.Size) flags |= SWP_NOSIZE;
            }
            return SetWindowPos(hwnd, IntPtr.Zero, bounds.X, bounds.Y, bounds.Width, bounds.Height, flags);
        }

        private static int Border(int pixels) { return Math.Max(0, Math.Min(40, pixels)); }

        private static Rectangle MaximizedBounds(Rectangle current, Rectangle from, Rectangle to)
        {
            // Preserve the invisible resize borders outside the work area.
            return Rectangle.FromLTRB(to.Left - Border(from.Left - current.Left),
                to.Top - Border(from.Top - current.Top), to.Right + Border(current.Right - from.Right),
                to.Bottom + Border(current.Bottom - from.Bottom));
        }

        private static Rectangle ToScreen(Rect rect, Screen screen, bool tool)
        {
            Rectangle value = rect.Value;
            if (!tool) value.Offset(screen.WorkingArea.Left - screen.Bounds.Left,
                                   screen.WorkingArea.Top - screen.Bounds.Top);
            return value;
        }

        // Preserve the relative position in available space, including left/upper monitors.
        internal static Rectangle Fit(Rectangle rect, Rectangle from, Rectangle to, bool resizable)
        {
            int width = resizable ? Math.Min(rect.Width, to.Width) : rect.Width;
            int height = resizable ? Math.Min(rect.Height, to.Height) : rect.Height;
            int x = Offset(rect.Left - from.Left, from.Width - rect.Width, to.Width - width);
            int y = Offset(rect.Top - from.Top, from.Height - rect.Height, to.Height - height);
            return new Rectangle(to.Left + x, to.Top + y, width, height);
        }

        private static int Offset(int offset, int span, int available)
        {
            double ratio = span <= 0 ? 0.5 : Math.Max(0, Math.Min(1, offset / (double)span));
            return (int)Math.Round(ratio * Math.Max(0, available));
        }

        private static Screen Nearest(Rectangle rect, Screen[] lit)
        {
            long x = rect.Left + rect.Width / 2, y = rect.Top + rect.Height / 2;
            long best = long.MaxValue;
            Screen chosen = lit[0];
            foreach (Screen screen in lit)
            {
                Rectangle b = screen.WorkingArea;
                long dx = Math.Max(0, Math.Max(b.Left - x, x - b.Right));
                long dy = Math.Max(0, Math.Max(b.Top - y, y - b.Bottom));
                long distance = dx * dx + dy * dy;
                if (distance < best || (distance == best && screen.Primary))
                {
                    best = distance;
                    chosen = screen;
                }
            }
            return chosen;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left, Top, Right, Bottom;
            public Rect(Rectangle rect)
            {
                Left = rect.Left; Top = rect.Top; Right = rect.Right; Bottom = rect.Bottom;
            }
            public Rectangle Value { get { return Rectangle.FromLTRB(Left, Top, Right, Bottom); } }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Placement
        {
            public int Length;
            public uint Flags, Show;
            public Point Min, Max;
            public Rect Normal;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct GuiThreadInfo
        {
            public int Size, Flags;
            public IntPtr Active, Focus, Capture, Menu, MoveSize, Caret;
            public Rect CaretRect;
        }

        private delegate bool EnumProc(IntPtr hwnd, IntPtr state);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc callback, IntPtr state);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentProcessId();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] private static extern ushort GetClassWord(IntPtr hwnd, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint GetWindowLong(IntPtr hwnd, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hwnd, StringBuilder text, int length);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
        [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr hwnd, ref Placement placement);
        [DllImport("user32.dll")] private static extern bool SetWindowPlacement(IntPtr hwnd, ref Placement placement);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, uint attribute, out int value, int length);
    }
}
