using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Threading;
using DesktopClock.Core;
using DesktopClock.Native;
using DesktopClock.UI;

namespace DesktopClock
{
    /// <summary>Owns the clocks, the shared timer, the tray icon and saving.</summary>
    public sealed class AppController
    {
        readonly AppSettings _settings;
        readonly DispatcherTimer _ticker = new DispatcherTimer(DispatcherPriority.Render), _saver = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        readonly TrayIcon _tray;
        SettingsWindow _settingsWindow;
        bool _exiting;

        public SettingsStore Store { get; private set; }
        public List<ClockWindow> Clocks { get; private set; }

        /// <summary>Raised when clocks are added, removed, moved or resized, so an open settings window can follow.</summary>
        public event Action Changed;

        public AppController(SettingsStore store)
        {
            Store = store;
            Clocks = new List<ClockWindow>();
            _settings = store.Load();
            _ticker.Tick += (s, e) => Tick();
            _saver.Tick += (s, e) => SaveNow();

            _tray = new TrayIcon(Program.Name);
            _tray.LeftClick += () => ShowSettings(null);
            _tray.ShowSettingsRequested += () => ShowSettings(null);
            _tray.RightClick += ShowTrayMenu;
            _tray.TimeChanged += () => { TimeZoneInfo.ClearCachedData(); foreach (var c in Clocks) c.Refresh(); Tick(); };
            _tray.DisplaysChanged += () => Application.Current.Dispatcher.BeginInvoke(new Action(() => { foreach (var c in Clocks) c.Place(); }), DispatcherPriority.Background);
            _tray.SessionEnding += SaveNow;
        }

        public void Start()
        {
            foreach (var s in _settings.Clocks) Open(s);
            Tick();
        }

        ClockWindow Open(ClockSettings s)
        {
            var w = new ClockWindow(s);
            w.Adjusted += c => { SaveSoon(); RaiseChanged(); };
            w.HideRequested += c => Edit(c, x => x.Hidden = true);
            w.ExitRequested += Exit;
            // Only when another clock would still be visible: the last one is closed with Exit.
            w.MayClose = () => Clocks.Count(c => !c.Settings.Hidden) > 1;
            w.CloseRequested += c => c.Dispatcher.BeginInvoke(new Action(() => { if (Clocks.Contains(c) && c.MayClose()) RemoveClock(c); }));
            w.MouseRightButtonUp += (o, e) => { e.Handled = true; ShowClockMenu(w); };
            Clocks.Add(w);
            w.Open();
            return w;
        }

        /// <summary>One timer serves every clock. It sleeps until the next second, or the next minute if no clock shows seconds.</summary>
        void Tick()
        {
            foreach (var c in Clocks) c.Tick();
            long period = Clocks.Any(c => c.NeedsSeconds) ? TimeSpan.TicksPerSecond : TimeSpan.TicksPerMinute;
            _ticker.Interval = TimeSpan.FromTicks(period - DateTime.UtcNow.Ticks % period + TimeSpan.TicksPerMillisecond * 2);
            _ticker.Start();
        }

        /// <summary>Call after editing a clock's settings.</summary>
        public void Apply(ClockWindow clock)
        {
            clock.Refresh();
            Tick();
            SaveSoon();
        }

        void ApplyAll(Action<ClockSettings> change)
        {
            foreach (var c in Clocks) { change(c.Settings); c.Refresh(); }
            Tick();
            SaveSoon();
            RaiseChanged();
        }

        public ClockWindow AddClock(ClockWindow like)
        {
            var s = like == null ? new ClockSettings() : like.Settings.Clone();
            s.FullScreen = s.ClickThrough = s.Locked = s.Hidden = false;
            if (like != null)
            {
                var spot = Placement.Near(like.HomeBounds(), Win32.MonitorOf(like.Handle).Work, Clocks.Where(c => !c.Settings.Hidden).Select(c => Win32.Bounds(c.Handle)).ToList(), (int)(12 * Win32.ScaleOf(like.Handle)));
                s.HasPosition = true;
                s.Left = spot.X;
                s.Top = spot.Y;
            }
            _settings.Clocks.Add(s);
            var w = Open(s);
            Tick();
            SaveSoon();
            RaiseChanged();
            return w;
        }

        public void RemoveClock(ClockWindow clock)
        {
            if (Clocks.Count < 2) return;
            Clocks.Remove(clock);
            _settings.Clocks.Remove(clock.Settings);
            clock.CloseForGood();
            Tick();
            SaveSoon();
            RaiseChanged();
        }

        public void ShowSettings(ClockWindow clock)
        {
            if (_settingsWindow == null)
            {
                _settingsWindow = new SettingsWindow(this);
                _settingsWindow.Closed += (s, e) => _settingsWindow = null;
            }
            _settingsWindow.Select(clock ?? Clocks[0]);
            _settingsWindow.Show();
            if (_settingsWindow.WindowState == WindowState.Minimized) _settingsWindow.WindowState = WindowState.Normal;
            _settingsWindow.Activate();
        }

        public string NameOf(ClockWindow c)
        {
            var zone = c.Settings.City != "" ? c.Settings.City : c.Settings.TimeZoneId == "" ? "local time" : c.Settings.ResolveTimeZone().Id;
            return "Clock " + (Clocks.IndexOf(c) + 1) + ", " + zone;
        }

        void ShowClockMenu(ClockWindow c)
        {
            var s = c.Settings;
            var m = new ContextMenu();
            Item(m, "Settings", null, () => ShowSettings(c));
            Item(m, s.FullScreen ? "Leave full screen" : "Full screen", null, c.ToggleFullScreen);
            m.Items.Add(new Separator());
            Item(m, "Always on top", s.Layer == Layer.Top, () => Edit(c, x => x.Layer = x.Layer == Layer.Top ? Layer.Normal : Layer.Top));
            Item(m, "Behind other windows", s.Layer == Layer.Bottom, () => Edit(c, x => x.Layer = x.Layer == Layer.Bottom ? Layer.Normal : Layer.Bottom));
            Item(m, "Lock position and size", s.Locked, () => Edit(c, x => x.Locked = !x.Locked));
            Item(m, "Click-through", s.ClickThrough, () => Edit(c, x => x.ClickThrough = !x.ClickThrough));
            m.Items.Add(new Separator());
            Item(m, "Duplicate clock", null, () => AddClock(c));
            Item(m, "Hide this clock", null, () => Edit(c, x => x.Hidden = true));
            if (Clocks.Count > 1) Item(m, "Remove this clock", null, () => RemoveClock(c));
            Item(m, "Exit", null, Exit);
            Popup(m, c.Handle);
        }

        void ShowTrayMenu()
        {
            string all = Clocks.Count > 1 ? " (all clocks)" : "";
            var m = new ContextMenu();
            Item(m, "Settings", null, () => ShowSettings(null));
            Item(m, "New clock", null, () => ShowSettings(AddClock(Clocks[Clocks.Count - 1])));
            m.Items.Add(new Separator());
            AllItem(m, "Show" + (all == "" ? " the clock" : all), x => !x.Hidden, (x, v) => x.Hidden = !v);
            AllItem(m, "Always on top" + all, x => x.Layer == Layer.Top, (x, v) => x.Layer = v ? Layer.Top : Layer.Normal);
            AllItem(m, "Lock position and size" + all, x => x.Locked, (x, v) => x.Locked = v);
            AllItem(m, "Click-through" + all, x => x.ClickThrough, (x, v) => x.ClickThrough = v);
            m.Items.Add(new Separator());
            Item(m, "Start with Windows", Autostart.Enabled, () => Autostart.Enabled = !Autostart.Enabled);
            Item(m, "Exit", null, Exit);
            Popup(m, _tray.Handle);
        }

        void Edit(ClockWindow c, Action<ClockSettings> change) { change(c.Settings); Apply(c); RaiseChanged(); }

        void AllItem(ContextMenu m, string text, Func<ClockSettings, bool> get, Action<ClockSettings, bool> set)
        {
            bool on = Clocks.All(c => get(c.Settings));
            Item(m, text, on, () => ApplyAll(s => set(s, !on)));
        }

        static void Item(ContextMenu m, string text, bool? isChecked, Action run)
        {
            var i = new MenuItem { Header = text, IsChecked = isChecked == true };
            i.Click += (s, e) => run();
            m.Items.Add(i);
        }

        static void Popup(ContextMenu m, IntPtr owner)
        {
            m.Placement = PlacementMode.MousePoint;
            // The owner must be in front before the menu opens, or the menu would stay when the user clicks another program.
            // Never do this to the menu itself: it makes WPF let go of the mouse, and the menu closes at once.
            Win32.SetForegroundWindow(owner);
            m.IsOpen = true;
        }

        public void SaveSoon() { _saver.Stop(); _saver.Start(); }

        public void SaveNow()
        {
            _saver.Stop();
            try { Store.Save(_settings); }
            catch (System.IO.IOException e) { Store.Log(e); }
            catch (UnauthorizedAccessException e) { Store.Log(e); }
        }

        void RaiseChanged() { if (Changed != null) Changed(); }

        public void Exit()
        {
            if (_exiting) return;
            _exiting = true;
            SaveNow();
            _ticker.Stop();
            _tray.Dispose();
            foreach (var c in Clocks) c.CloseForGood();
            Application.Current.Shutdown();
        }
    }
}
