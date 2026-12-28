using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using DesktopClock.Core;

namespace DesktopClock.Native
{
    public static class Win32
    {
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int Size; public RECT Monitor, Work; public int Flags; }

        [StructLayout(LayoutKind.Sequential)]
        struct CHOOSECOLOR { public int Size; public IntPtr Owner, Instance; public int Result; public IntPtr Custom; public int Flags; public IntPtr Data, Hook, Template; }

        delegate bool MonitorProc(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);

        [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int he, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorProc proc, IntPtr data);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, int flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFO i);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode)] static extern bool ChooseColorW(ref CHOOSECOLOR c);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessageW(string s);
        [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h, int msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);

        const int GWL_EXSTYLE = -20;
        const long WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80;
        const uint SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_FRAMECHANGED = 0x20;

        public static POINT Cursor() { POINT p; GetCursorPos(out p); return p; }

        public static PxRect Bounds(IntPtr h) { RECT r; GetWindowRect(h, out r); return new PxRect(r.L, r.T, r.R - r.L, r.B - r.T); }

        /// <summary>Width and height that the title bar and borders add around a window's content.</summary>
        public static void Frame(IntPtr h, out int w, out int height)
        {
            RECT outer, inner;
            GetWindowRect(h, out outer);
            GetClientRect(h, out inner);
            w = outer.R - outer.L - inner.R;
            height = outer.B - outer.T - inner.B;
        }

        public static void SetBounds(IntPtr h, PxRect r) { SetWindowPos(h, IntPtr.Zero, r.X, r.Y, r.W, r.H, SWP_NOZORDER | SWP_NOACTIVATE); }

        /// <summary>Sends the window behind everything else.</summary>
        public static void SendToBack(IntPtr h) { SetWindowPos(h, new IntPtr(1), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE); }

        /// <summary>For a WM_WINDOWPOSCHANGING message: whatever was asked, stay at the back.</summary>
        public static void ForceBack(IntPtr windowPos)
        {
            Marshal.WriteIntPtr(windowPos, IntPtr.Size, new IntPtr(1));
            int flagsAt = IntPtr.Size * 2 + 16;
            Marshal.WriteInt32(windowPos, flagsAt, Marshal.ReadInt32(windowPos, flagsAt) & ~(int)SWP_NOZORDER);
        }

        public static double ScaleOf(IntPtr h) { uint d = GetDpiForWindow(h); return (d == 0 ? 96 : d) / 96.0; }

        public static void Move(IntPtr h, int x, int y) { SetWindowPos(h, IntPtr.Zero, x, y, 0, 0, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOSIZE); }

        /// <summary>Keeps the clock out of Alt+Tab, and lets the mouse fall through to whatever is behind it when asked.</summary>
        public static void SetClockStyle(IntPtr h, bool clickThrough)
        {
            long old = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            long now = (old | WS_EX_TOOLWINDOW) & ~WS_EX_TRANSPARENT;
            if (clickThrough) now |= WS_EX_TRANSPARENT;
            if (now == old) return;
            SetWindowLongPtr(h, GWL_EXSTYLE, new IntPtr(now));
            SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
        }

        public sealed class Monitor { public PxRect Bounds, Work; public bool Primary; public double Scale; }

        static Monitor Describe(IntPtr m)
        {
            var i = new MONITORINFO { Size = Marshal.SizeOf(typeof(MONITORINFO)) };
            GetMonitorInfoW(m, ref i);
            uint x = 96, y;
            GetDpiForMonitor(m, 0, out x, out y);
            return new Monitor
            {
                Bounds = new PxRect(i.Monitor.L, i.Monitor.T, i.Monitor.R - i.Monitor.L, i.Monitor.B - i.Monitor.T),
                Work = new PxRect(i.Work.L, i.Work.T, i.Work.R - i.Work.L, i.Work.B - i.Work.T),
                Primary = (i.Flags & 1) != 0,
                Scale = (x == 0 ? 96 : x) / 96.0
            };
        }

        public static List<Monitor> Monitors()
        {
            var list = new List<Monitor>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (m, d, r, p) => { list.Add(Describe(m)); return true; }, IntPtr.Zero);
            return list;
        }

        public static Monitor MonitorAtCursor()
        {
            var p = Cursor();
            var all = Monitors();
            return all.Find(m => p.X >= m.Bounds.X && p.X < m.Bounds.Right && p.Y >= m.Bounds.Y && p.Y < m.Bounds.Bottom) ?? all[0];
        }

        public static Monitor MonitorOf(IntPtr h) { return Describe(MonitorFromWindow(h, 2)); }

        /// <summary>Dark title bar for the settings window. Older Windows 10 builds simply ignore it.</summary>
        public static void DarkTitleBar(IntPtr h, int captionRgb)
        {
            int on = 1, bgr = ((captionRgb & 0xFF) << 16) | (captionRgb & 0xFF00) | (captionRgb >> 16);
            DwmSetWindowAttribute(h, 20, ref on, 4);
            DwmSetWindowAttribute(h, 35, ref bgr, 4);
        }

        static readonly int[] CustomColors = new int[16];

        public static bool PickColor(IntPtr owner, ref System.Windows.Media.Color color)
        {
            var custom = Marshal.AllocCoTaskMem(64);
            try
            {
                Marshal.Copy(CustomColors, 0, custom, 16);
                var c = new CHOOSECOLOR { Size = Marshal.SizeOf(typeof(CHOOSECOLOR)), Owner = owner, Custom = custom, Result = color.R | color.G << 8 | color.B << 16, Flags = 3 };
                if (!ChooseColorW(ref c)) return false;
                Marshal.Copy(custom, CustomColors, 0, 16);
                color = System.Windows.Media.Color.FromRgb((byte)c.Result, (byte)(c.Result >> 8), (byte)(c.Result >> 16));
                return true;
            }
            finally { Marshal.FreeCoTaskMem(custom); }
        }
    }
}
