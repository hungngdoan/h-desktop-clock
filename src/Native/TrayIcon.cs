using System;
using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace DesktopClock.Native
{
    /// <summary>
    /// The tray icon and the hidden top-level window behind it. That window also hears system-wide news:
    /// clock changes, resume from sleep, monitors coming and going, Explorer restarts, a second launch.
    /// </summary>
    public sealed class TrayIcon : IDisposable
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct NOTIFYICONDATA
        {
            public int Size; public IntPtr Window; public int Id, Flags, Callback; public IntPtr Icon;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Tip;
            public int State, StateMask;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Info;
            public int Version;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string InfoTitle;
            public int InfoFlags; public Guid Item; public IntPtr BalloonIcon;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern bool Shell_NotifyIconW(int msg, ref NOTIFYICONDATA d);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr LoadImageW(IntPtr inst, IntPtr name, int type, int w, int h, int flags);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandleW(string n);

        const int WM_TRAY = 0x8001, WM_LBUTTONUP = 0x202, WM_RBUTTONUP = 0x205, WM_TIMECHANGE = 0x1E, WM_DISPLAYCHANGE = 0x7E, WM_POWERBROADCAST = 0x218, WM_QUERYENDSESSION = 0x11;
        const int PBT_RESUMEAUTOMATIC = 0x12;

        public static readonly int ShowSettingsMessage = Win32.RegisterWindowMessageW("DesktopClock.ShowSettings.7C1E");
        static readonly int TaskbarCreated = Win32.RegisterWindowMessageW("TaskbarCreated");

        readonly HwndSource _window;
        readonly IntPtr _icon;
        NOTIFYICONDATA _data;

        public event Action LeftClick, RightClick, TimeChanged, DisplaysChanged, SessionEnding, ShowSettingsRequested;

        public TrayIcon(string tip)
        {
            _window = new HwndSource(new HwndSourceParameters("DesktopClock.Host") { WindowStyle = unchecked((int)0x80000000), Width = 0, Height = 0 });
            _window.AddHook(Hook);
            _icon = LoadImageW(GetModuleHandleW(null), new IntPtr(32512), 1, GetSystemMetrics(49), GetSystemMetrics(50), 0);
            _data = new NOTIFYICONDATA { Window = _window.Handle, Id = 1, Flags = 7, Callback = WM_TRAY, Icon = _icon, Tip = tip };
            _data.Size = Marshal.SizeOf(typeof(NOTIFYICONDATA));
            Shell_NotifyIconW(0, ref _data);
        }

        public IntPtr Handle { get { return _window.Handle; } }

        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == WM_TRAY)
            {
                int m = (int)l.ToInt64() & 0xFFFF;
                if (m == WM_LBUTTONUP) Raise(LeftClick);
                else if (m == WM_RBUTTONUP) Raise(RightClick);
                handled = true;
            }
            else if (msg == TaskbarCreated) Shell_NotifyIconW(0, ref _data);
            else if (msg == ShowSettingsMessage) Raise(ShowSettingsRequested);
            else if (msg == WM_TIMECHANGE || msg == WM_POWERBROADCAST && w.ToInt64() == PBT_RESUMEAUTOMATIC) Raise(TimeChanged);
            else if (msg == WM_DISPLAYCHANGE) Raise(DisplaysChanged);
            else if (msg == WM_QUERYENDSESSION) Raise(SessionEnding);
            return IntPtr.Zero;
        }

        static void Raise(Action a) { if (a != null) a(); }

        public void Dispose()
        {
            Shell_NotifyIconW(2, ref _data);
            if (_icon != IntPtr.Zero) DestroyIcon(_icon);
            _window.Dispose();
        }
    }
}
