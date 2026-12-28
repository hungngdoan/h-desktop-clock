using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using DesktopClock.Core;
using DesktopClock.Native;
using DesktopClock.Rendering;
using DesktopClock.Themes;

namespace DesktopClock.UI
{
    /// <summary>One floating clock. Position and size are handled in physical pixels so that mixed-DPI monitors behave.</summary>
    public sealed class ClockWindow : Window
    {
        const int DragThreshold = 3;

        readonly ClockVisual _visual;
        readonly CloseMark _close = new CloseMark();
        IntPtr _hwnd;
        TimeZoneInfo _zone;
        ClockReading _shape;
        bool _dragging, _moved, _closing;
        Corner _corner;
        PxRect _start;
        Win32.POINT _from;
        double _grabX, _grabY;

        /// <summary>Raised when the user moved or resized the clock directly.</summary>
        public event Action<ClockWindow> Adjusted;

        public event Action<ClockWindow> HideRequested;
        public event Action ExitRequested;

        /// <summary>Raised when the user clicks the X. MayClose says whether the X is offered at all.</summary>
        public event Action<ClockWindow> CloseRequested;
        public Func<bool> MayClose;

        public ClockSettings Settings { get; private set; }

        public ClockWindow(ClockSettings settings)
        {
            Settings = settings;
            _zone = settings.ResolveTimeZone();
            _shape = Read();
            _visual = new ClockVisual(settings, _shape);
            Title = Program.Name;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ShowInTaskbar = false;
            ShowActivated = false;
            var layers = new System.Windows.Controls.Grid();
            layers.Children.Add(_visual);
            layers.Children.Add(_close);
            Content = layers;
            _close.Clicked += () => { if (CloseRequested != null) CloseRequested(this); };
            SizeChanged += (s, e) => _close.Fit(ActualHeight);
        }

        public IntPtr Handle { get { return _hwnd; } }
        public bool NeedsSeconds { get { return Settings.ShowSeconds && !Settings.Hidden; } }
        ClockReading Read() { return ClockReading.Create(DateTime.UtcNow, Settings, _zone); }

        public void Open()
        {
            _hwnd = new WindowInteropHelper(this).EnsureHandle();
            HwndSource.FromHwnd(_hwnd).AddHook(Hook);
            Place();
            Refresh();
        }

        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            const int WM_WINDOWPOSCHANGING = 0x46, WM_CLOSE = 0x10, WM_SYSCOMMAND = 0x112, SC_CLOSE = 0xF060;
            if (msg == WM_WINDOWPOSCHANGING && Settings.Layer == Layer.Bottom && !Settings.FullScreen) Win32.ForceBack(l);

            // Alt+F4 hides the clock, and the tray icon can bring it back. A close request from outside ends the app.
            if (msg == WM_SYSCOMMAND && (w.ToInt64() & 0xFFF0) == SC_CLOSE) { handled = true; if (HideRequested != null) HideRequested(this); }
            // WPF also closes its own windows with WM_CLOSE, so only the first request from outside is intercepted.
            if (msg == WM_CLOSE && !_closing)
            {
                _closing = true;
                if (ExitRequested != null) { handled = true; ExitRequested(); }
            }
            return IntPtr.Zero;
        }

        /// <summary>Closes this clock's window and leaves the app running.</summary>
        public void CloseForGood() { _closing = true; Close(); }

        public void Tick()
        {
            if (Settings.Hidden) return;
            var r = Read();
            if (r.SameShape(_shape)) { _visual.Tick(r); return; }
            Refresh();
            RaiseAdjusted();
        }

        /// <summary>Applies every setting. Call after changing Settings.</summary>
        public void Refresh()
        {
            _zone = Settings.ResolveTimeZone();
            _shape = Read();
            Topmost = Settings.Layer == Layer.Top || Settings.FullScreen;
            Opacity = Settings.Look.Opacity;
            Win32.SetClockStyle(_hwnd, Settings.ClickThrough);
            if (_visual.FullScreen != Settings.FullScreen) Place();
            else if (!Settings.FullScreen)
            {
                double scale = Win32.ScaleOf(_hwnd);
                Settings.Height = Math.Min(Settings.Height, FittingHeight());
                var size = PixelSize(Settings.Height, scale);
                var now = Win32.Bounds(_hwnd);
                if (now.W != (int)size.Width || now.H != (int)size.Height)
                {
                    SetBounds(Placement.KeepEdge(now, (int)size.Width, (int)size.Height, Win32.MonitorOf(_hwnd).Bounds));
                    if (Settings.HasPosition) Remember();
                }
            }
            _visual.Tick(Read());
            _visual.Redraw();
            if (Settings.Hidden) Hide();
            else if (!IsVisible) Show();
            if (Settings.Layer == Layer.Bottom && !Settings.FullScreen) Win32.SendToBack(_hwnd);
        }

        /// <summary>Moves to one of nine spots on the monitor the clock is on.</summary>
        public void DockTo(int column, int row)
        {
            if (Settings.FullScreen) return;
            var m = Win32.MonitorOf(_hwnd);
            SetBounds(Placement.Dock(Win32.Bounds(_hwnd), m.Work, column, row, (int)(32 * m.Scale)));
            Remember();
            RaiseAdjusted();
        }

        /// <summary>Moves by single pixels.</summary>
        public void Nudge(int dx, int dy)
        {
            if (Settings.FullScreen) return;
            var b = Win32.Bounds(_hwnd);
            Win32.Move(_hwnd, b.X + dx, b.Y + dy);
            Remember();
            RaiseAdjusted();
        }

        /// <summary>Puts the clock where it was saved. If that monitor is gone it borrows the primary one, without forgetting its place.</summary>
        public void Place()
        {
            _visual.FullScreen = Settings.FullScreen;
            var monitors = Win32.Monitors();
            var primary = monitors.FirstOrDefault(m => m.Primary) ?? monitors[0];
            var home = monitors.FirstOrDefault(m => Settings.HasPosition && Placement.IsReachable(RectAt(Settings.Left, Settings.Top, m.Scale), m.Bounds));
            if (Settings.FullScreen) { SetBounds((home ?? primary).Bounds); return; }
            if (home != null) { SetBounds(RectAt(Settings.Left, Settings.Top, home.Scale)); return; }
            var size = PixelSize(Settings.Height, primary.Scale);
            int gap = (int)(32 * primary.Scale);
            SetBounds(new PxRect(primary.Work.Right - (int)size.Width - gap, primary.Work.Y + gap, (int)size.Width, (int)size.Height));
        }

        /// <summary>Where the clock is, or where it returns to when it leaves full screen.</summary>
        public PxRect HomeBounds() { return Settings.FullScreen && Settings.HasPosition ? RectAt(Settings.Left, Settings.Top, Win32.ScaleOf(_hwnd)) : Win32.Bounds(_hwnd); }

        PxRect RectAt(int x, int y, double scale)
        {
            var s = PixelSize(Settings.Height, scale);
            return new PxRect(x, y, (int)s.Width, (int)s.Height);
        }

        Size PixelSize(double heightDip, double scale)
        {
            var u = ThemeRegistry.Get(Settings.Look.ThemeId).Measure(Settings, heightDip, _shape);
            return new Size(Math.Round(heightDip * u.Width / u.Height * scale), Math.Round(heightDip * scale));
        }

        /// <summary>The tallest this clock can be, in DIPs, and still fit its monitor.</summary>
        public double FittingHeight()
        {
            var m = Win32.MonitorOf(_hwnd);
            var u = ThemeRegistry.Get(Settings.Look.ThemeId).Measure(Settings, 1000, _shape);
            return Math.Max(ClockSettings.MinHeight, Math.Min(m.Bounds.H, m.Bounds.W * u.Height / u.Width) / m.Scale);
        }

        void SetBounds(PxRect r)
        {
            // Crossing to a monitor with another DPI makes Windows rescale the window once, so ask again if needed.
            for (int i = 0; i < 3; i++)
            {
                Win32.SetBounds(_hwnd, r);
                var now = Win32.Bounds(_hwnd);
                if (now.X == r.X && now.Y == r.Y && now.W == r.W && now.H == r.H) return;
            }
        }

        void Remember()
        {
            var b = Win32.Bounds(_hwnd);
            Settings.Left = b.X;
            Settings.Top = b.Y;
            Settings.HasPosition = true;
        }

        void RaiseAdjusted() { if (Adjusted != null) Adjusted(this); }

        // Dragging. The three steps take a cursor position so that tests can drive them without a real mouse.

        public void BeginDrag(Corner corner, Win32.POINT at)
        {
            _corner = corner;
            _from = at;
            _start = Win32.Bounds(_hwnd);
            _grabX = (at.X - _start.X) / (double)_start.W;
            _grabY = (at.Y - _start.Y) / (double)_start.H;
            _dragging = true;
            _moved = false;
        }

        public void ContinueDrag(Win32.POINT at)
        {
            if (!_dragging) return;
            int dx = at.X - _from.X, dy = at.Y - _from.Y;
            if (!_moved && Math.Abs(dx) < DragThreshold && Math.Abs(dy) < DragThreshold) return;
            _moved = true;
            if (_corner == Corner.None)
            {
                var now = Win32.Bounds(_hwnd);
                Win32.Move(_hwnd, at.X - (int)Math.Round(_grabX * now.W), at.Y - (int)Math.Round(_grabY * now.H));
                return;
            }
            double scale = Win32.ScaleOf(_hwnd), height;
            var r = Placement.Resize(_start, _corner, dx, dy, ClockSettings.MinHeight * scale, FittingHeight() * scale, h => PixelSize(h / scale, scale).Width, out height);
            Settings.Height = height / scale;
            Win32.SetBounds(_hwnd, r);
        }

        public void EndDrag()
        {
            if (!_dragging) return;
            _dragging = false;
            if (!_moved) return;
            var size = PixelSize(Settings.Height, Win32.ScaleOf(_hwnd));
            var now = Win32.Bounds(_hwnd);
            if (now.W != (int)size.Width || now.H != (int)size.Height) SetBounds(new PxRect(now.X, now.Y, (int)size.Width, (int)size.Height));
            Remember();
            RaiseAdjusted();
        }

        /// <summary>Resizes around the centre, one step per wheel notch.</summary>
        public void Zoom(double notches)
        {
            if (Settings.Locked || Settings.FullScreen) return;
            double scale = Win32.ScaleOf(_hwnd);
            Settings.Height = Num.Clamp(Settings.Height * Math.Pow(1.07, notches), ClockSettings.MinHeight, FittingHeight(), Settings.Height);
            var size = PixelSize(Settings.Height, scale);
            SetBounds(Placement.AroundCenter(Win32.Bounds(_hwnd), (int)size.Width, (int)size.Height));
            Remember();
            RaiseAdjusted();
        }

        public void ToggleFullScreen()
        {
            Settings.FullScreen = !Settings.FullScreen;
            _close.Visibility = Visibility.Collapsed;
            Refresh();
            RaiseAdjusted();
        }

        Corner CornerAt(Point p) { return Settings.Locked || Settings.FullScreen ? Corner.None : Placement.HitCorner(p.X, p.Y, ActualWidth, ActualHeight); }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (e.ClickCount == 2 && (!Settings.Locked || Settings.FullScreen)) { EndDrag(); ReleaseMouseCapture(); ToggleFullScreen(); return; }
            if (Settings.Locked || Settings.FullScreen) return;
            BeginDrag(CornerAt(e.GetPosition(this)), Win32.Cursor());
            CaptureMouse();
        }

        protected override void OnMouseEnter(MouseEventArgs e)
        {
            base.OnMouseEnter(e);
            _close.Fit(ActualHeight);
            _close.Visibility = !Settings.FullScreen && MayClose != null && MayClose() ? Visibility.Visible : Visibility.Collapsed;
        }

        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); _close.Visibility = Visibility.Collapsed; }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging) { ContinueDrag(Win32.Cursor()); return; }
            var c = CornerAt(e.GetPosition(this));
            Cursor = c == Corner.None ? Cursors.Arrow : c == Corner.TopLeft || c == Corner.BottomRight ? Cursors.SizeNWSE : Cursors.SizeNESW;
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { base.OnMouseLeftButtonUp(e); EndDrag(); ReleaseMouseCapture(); }

        protected override void OnLostMouseCapture(MouseEventArgs e) { base.OnLostMouseCapture(e); EndDrag(); }

        protected override void OnMouseWheel(MouseWheelEventArgs e) { base.OnMouseWheel(e); if (!_dragging) Zoom(e.Delta / 120.0); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.Key == Key.Escape && Settings.FullScreen) ToggleFullScreen();
            if (Settings.Locked) return;
            int step = Keyboard.Modifiers == ModifierKeys.Shift ? 10 : 1;
            if (e.Key == Key.Left) Nudge(-step, 0);
            if (e.Key == Key.Right) Nudge(step, 0);
            if (e.Key == Key.Up) Nudge(0, -step);
            if (e.Key == Key.Down) Nudge(0, step);
        }
    }
}
