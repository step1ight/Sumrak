using System;
using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Windows.Threading;

namespace Nocturne
{
    // A plain popup keeps its size in physical pixels even on mixed-DPI desktops.
    internal sealed class Curtain : NativeWindow, IDisposable
    {
        const int WS_POPUP = unchecked((int)0x80000000);
        const int WS_EX_TOPMOST = 8, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        const int SWP_NOACTIVATE = 16, SWP_SHOWWINDOW = 64, SWP_NOOWNERZORDER = 512;
        const int WM_PAINT = 15, WM_CLOSE = 16, WM_ERASEBKGND = 20, WM_SETCURSOR = 32;
        const int WM_MOUSEACTIVATE = 33, WM_LBUTTONDOWN = 513, WM_LBUTTONUP = 514, WM_LBUTTONDBLCLK = 515;
        const int MA_NOACTIVATE = 3, CS_DBLCLKS = 8, BLACK_BRUSH = 4, SW_SHOWNOACTIVATE = 4;
        static readonly IntPtr Topmost = new IntPtr(-1);
        readonly Action rescue;
        Rectangle bounds;
        bool doubleClick, disposed;

        public Curtain(Action rescue)
        {
            if (rescue == null) throw new ArgumentNullException("rescue");
            this.rescue = rescue;
        }

        public void Cover(Rectangle bounds)
        {
            if (disposed) throw new ObjectDisposedException("Curtain");
            if (bounds.Width <= 0 || bounds.Height <= 0) throw new ArgumentOutOfRangeException("bounds");
            if (Handle == IntPtr.Zero)
                CreateHandle(new CreateParams {
                    Style = WS_POPUP, ClassStyle = CS_DBLCLKS,
                    ExStyle = WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
                    X = bounds.X, Y = bounds.Y, Width = bounds.Width, Height = bounds.Height
                });
            else if (bounds != this.bounds)
                RestoreCursor();
            this.bounds = bounds;
            Maintain();
        }

        public void Maintain()
        {
            if (disposed || Handle == IntPtr.Zero) return;
            if (IsIconic(Handle)) ShowWindow(Handle, SW_SHOWNOACTIVATE);
            if (!SetWindowPos(Handle, Topmost, bounds.X, bounds.Y, bounds.Width, bounds.Height,
                SWP_NOACTIVATE | SWP_SHOWWINDOW | SWP_NOOWNERZORDER))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            UpdateWindow(Handle);
            Point p = Cursor.Position;
            if (bounds.Contains(p) && WindowFromPoint(p) == Handle) SetCursor(IntPtr.Zero);
        }

        protected override void WndProc(ref Message message)
        {
            switch (message.Msg)
            {
                case WM_MOUSEACTIVATE:
                    message.Result = new IntPtr(MA_NOACTIVATE);
                    return;
                case WM_SETCURSOR:
                    SetCursor(IntPtr.Zero);
                    message.Result = new IntPtr(1);
                    return;
                case WM_ERASEBKGND:
                    message.Result = new IntPtr(1);
                    return;
                case WM_PAINT:
                    PaintData paint;
                    IntPtr dc = BeginPaint(message.HWnd, out paint);
                    FillRect(dc, ref paint.Clip, GetStockObject(BLACK_BRUSH));
                    EndPaint(message.HWnd, ref paint);
                    return;
                case WM_LBUTTONDOWN:
                case WM_LBUTTONDBLCLK:
                    doubleClick = message.Msg == WM_LBUTTONDBLCLK;
                    return;
                case WM_LBUTTONUP:
                    // Keep the popup in place until the second release has been consumed.
                    if (!doubleClick) return;
                    goto case WM_CLOSE;
                case WM_CLOSE:
                    doubleClick = false;
                    Dispatcher.CurrentDispatcher.BeginInvoke(new Action(delegate {
                        if (!disposed) rescue();
                    }));
                    return;
            }
            base.WndProc(ref message);
        }

        void RestoreCursor()
        {
            if (WindowFromPoint(Cursor.Position) == Handle && GetCursor() == IntPtr.Zero)
                SetCursor(Cursors.Default.Handle);
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            if (Handle == IntPtr.Zero) return;
            RestoreCursor();
            DestroyHandle();
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Rect { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        struct PaintData
        {
            public IntPtr Dc;
            public int Erase;
            public Rect Clip;
            public int Restore, IncUpdate;
            public long Reserved1, Reserved2, Reserved3, Reserved4;
        }

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, int flags);
        [DllImport("user32.dll")] static extern bool UpdateWindow(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr hwnd, int command);
        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
        [DllImport("user32.dll")] static extern IntPtr SetCursor(IntPtr cursor);
        [DllImport("user32.dll")] static extern IntPtr GetCursor();
        [DllImport("user32.dll")] static extern IntPtr BeginPaint(IntPtr hwnd, out PaintData data);
        [DllImport("user32.dll")] static extern bool EndPaint(IntPtr hwnd, ref PaintData data);
        [DllImport("user32.dll")] static extern int FillRect(IntPtr dc, ref Rect rect, IntPtr brush);
        [DllImport("gdi32.dll")] static extern IntPtr GetStockObject(int index);
    }
}
