using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using DesktopClock.Core;
using DesktopClock.Native;
using DesktopClock.Rendering;
using DesktopClock.Themes;
using DesktopClock.UI;

namespace DesktopClock.Tests
{
    /// <summary>Plain test runner. "tests.exe" runs everything; naming suites runs only those, and ThemeFits:2 checks only the third look; "tests.exe sheet out.png" and "tests.exe icon app.ico" make images.</summary>
    public static class Runner
    {
        static int _passed, _failed, _onlyLook = -1;

        [STAThread]
        public static int Main(string[] args)
        {
            RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            if (args.Length == 1 && args[0] == "front") { var f = new Window { Title = "Test window", Width = 200, Height = 80, ShowInTaskbar = false }; f.Show(); f.Activate(); Pump(900); return 0; }
            if (args.Length == 2 && args[0] == "icon") { Images.Icon(args[1]); return 0; }
            if (args.Length == 4 && args[0] == "close") { Images.CloseShot(args[1], int.Parse(args[2]), double.Parse(args[3])); return 0; }
            if (args.Length == 4 && args[0] == "settings") { Images.SettingsShot(args[1], int.Parse(args[2]), int.Parse(args[3])); return 0; }
            if (args.Length == 2 && args[0] == "sheet") { Images.Sheet(args[1]); return 0; }
            foreach (var t in new Action[] { Readings, CityTimes, Storage, Geometry, ThemeFits, CitySettings, Menus, CloseOne, Monitors, DragAndResize, CrossMonitorDrag, ClickThrough, LayersAndFullScreen, OutsideClose, Restart, StartWithWindows })
            {
                var name = t.Method.Name;
                if (args.Length > 0 && !args.Any(a => a.Split(':')[0] == name)) continue;
                var look = args.FirstOrDefault(a => a.StartsWith(name + ":"));
                _onlyLook = look == null ? -1 : int.Parse(look.Split(':')[1]);
                Console.WriteLine(t.Method.Name);
                try { t(); } catch (Exception e) { Check(false, "threw " + e); }
            }
            Console.WriteLine(_passed + " passed, " + _failed + " failed");
            return _failed == 0 ? 0 : 1;
        }

        static void Check(bool ok, string what)
        {
            if (ok) _passed++; else { _failed++; Console.WriteLine("  FAIL " + what); }
        }

        static void Same<T>(T want, T got, string what) { Check(Equals(want, got), what + ": wanted " + want + ", got " + got); }

        static void Readings()
        {
            var s = new ClockSettings { Use24Hour = false, DateFormat = "d MMM", Arrangement = Arrangement.Column };
            var r = ClockReading.Create(new DateTime(2026, 12, 28, 0, 5, 9, DateTimeKind.Utc), s, TimeZoneInfo.Utc);
            Same("12 05 09 AM Mon 28 Dec", string.Join(" ", r.Hour, r.Minute, r.Second, r.Meridiem, r.Day, r.Date), "midnight, 12-hour");
            r = ClockReading.Create(new DateTime(2026, 12, 28, 12, 0, 0, DateTimeKind.Utc), s, TimeZoneInfo.Utc);
            Same("12 PM", r.Hour + " " + r.Meridiem, "noon, 12-hour");
            s.Use24Hour = true;
            r = ClockReading.Create(new DateTime(2026, 12, 28, 20, 30, 0, DateTimeKind.Utc), s, TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time"));
            Same("05 30 Tue 29 Dec", string.Join(" ", r.Hour, r.Minute, r.Day, r.Date), "Tokyo crosses midnight");
            r = ClockReading.Create(new DateTime(2026, 12, 28, 20, 30, 0, DateTimeKind.Utc), s, TimeZoneInfo.FindSystemTimeZoneById("India Standard Time"));
            Same("02 00", r.Hour + " " + r.Minute, "half-hour zone");
            s = new ClockSettings { Use24Hour = false };
            r = ClockReading.Create(new DateTime(2026, 12, 28, 1, 41, 6, DateTimeKind.Utc), s, TimeZoneInfo.Utc);
            Same("1:41:06 AM Monday, December 28, 2026", r.Hour + ":" + r.Minute + ":" + r.Second + " " + r.Meridiem + " " + r.Day + ", " + r.Date, "two-line text, the default");
            var next = ClockReading.Create(new DateTime(2026, 12, 28, 10, 0, 0, DateTimeKind.Utc), s, TimeZoneInfo.Utc);
            Check(!r.SameShape(next) && r.SameShape(ClockReading.Create(new DateTime(2026, 12, 28, 2, 0, 0, DateTimeKind.Utc), s, TimeZoneInfo.Utc)), "only a longer hour or a new date refits the slab");
            Check(ClockSettings.IsDateFormat("dddd d MMMM") && !ClockSettings.IsDateFormat("") && !ClockSettings.IsDateFormat("%") && !ClockSettings.IsDateFormat(new string('d', 60)), "date format validation");
        }

        static void CityTimes()
        {
            Check(Cities.All.All(c => c.Zone() != null), "every city has a time zone on this PC");
            foreach (var typed in new[] { "Hanoi", "ha noi", "H\u00E0 N\u1ED9i", "HAN" }) Same(0, Cities.Rank(typed, "Hanoi, Vietnam"), "\"" + typed + "\" finds Hanoi");
            Same("1 2 -1", Cities.Rank("viet", "Hanoi, Vietnam") + " " + Cities.Rank("han", "Shanghai, China") + " " + Cities.Rank("seoul", "Hanoi, Vietnam"), "the best matches come first");
            Check(Cities.Plain("\u0110\u00E0 N\u1EB5ng") == "danang" && Cities.Find("Ho Chi Minh City").Also == "Saigon", "Vietnamese spelling and Saigon are understood");
            Same(Cities.All.Count, Cities.All.Select(c => c.Name).Distinct().Count(), "no city is listed twice");
            Func<string, DateTime, string> at = (name, utc) =>
            {
                var s = new ClockSettings { City = name, Use24Hour = true, DateFormat = "d MMM" };
                var r = ClockReading.Create(utc, s, s.ResolveTimeZone());
                return r.City + " " + r.Hour + ":" + r.Minute + " " + r.Date;
            };
            var winter = new DateTime(2026, 12, 28, 18, 30, 0, DateTimeKind.Utc);
            var summer = new DateTime(2027, 7, 1, 18, 30, 0, DateTimeKind.Utc);
            Same("Hanoi 01:30 29 Dec", at("Hanoi", winter), "Hanoi is 7 hours ahead of UTC");
            Same("Hanoi 01:30 2 Jul", at("Hanoi", summer), "with no summer time");
            Same("Seoul 03:30 29 Dec", at("Seoul", winter), "Seoul is 9 hours ahead");
            Same("Seoul 03:30 2 Jul", at("Seoul", summer), "with no summer time");
            Same("London 18:30 28 Dec", at("London", winter), "London in winter");
            Same("London 19:30 1 Jul", at("London", summer), "London in summer");
            Same("New York 13:30 28 Dec", at("New York", winter), "New York in winter");
            Same("New York 14:30 1 Jul", at("New York", summer), "New York in summer");
            Same("Kathmandu 00:15 29 Dec", at("Kathmandu", winter), "a zone with a 45-minute offset");
            var hidden = new ClockSettings { City = "Hanoi", ShowCity = false };
            Same("", ClockReading.Now(hidden).City, "the city name can be switched off");
            Same("SE Asia Standard Time", hidden.ResolveTimeZone().Id, "without changing the time");
            Same("SE Asia Standard Time", new ClockSettings { City = "Hanoi", TimeZoneId = "Tokyo Standard Time" }.ResolveTimeZone().Id, "the named city always decides the time");
            var gone = new ClockSettings { City = "Atlantis", TimeZoneId = "Tokyo Standard Time" };
            gone.Sanitize();
            Same(" Tokyo Standard Time", gone.City + " " + gone.ResolveTimeZone().Id, "an unknown city falls back to the saved time zone");
        }

        public static T Named<T>(DependencyObject from, string name) where T : FrameworkElement
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
            {
                var c = VisualTreeHelper.GetChild(from, i);
                var t = c as T;
                if (t != null && System.Windows.Automation.AutomationProperties.GetName(t) == name) return t;
                t = Named<T>(c, name);
                if (t != null) return t;
            }
            return null;
        }

        static System.Windows.Controls.ListBoxItem Row(DependencyObject from, string text)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
            {
                var c = VisualTreeHelper.GetChild(from, i);
                var r = c as System.Windows.Controls.ListBoxItem;
                if (r != null && r.Content.ToString() == text) return r;
                r = Row(c, text);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>This suite types, so it needs the keyboard focus. If another program takes the focus meanwhile, the attempt does not count and it starts again.</summary>
        static void CitySettings()
        {
            for (int attempt = 1; attempt <= 8; attempt++)
            {
                int passed = _passed, failed = _failed;
                var said = Console.Out;
                var held = new StringWriter();
                Console.SetOut(held);
                bool whole;
                try { whole = PickCities(); } finally { Console.SetOut(said); }
                if (whole) { Console.Write(held); return; }
                _passed = passed;
                _failed = failed;
                Console.WriteLine("  another program took the focus, starting again");
                Pump(400);
            }
            Check(false, "could not finish: other programs kept taking the focus");
        }

        /// <summary>Adds a second clock and picks cities for it through the real settings window. Returns false if the window lost the focus.</summary>
        static bool PickCities()
        {
            bool whole = true;
            var folder = TempFolder();
            Application.Current.Resources = Program.LoadStyles();
            var app = new AppController(new SettingsStore(folder));
            app.Start();
            app.ShowSettings(null);
            Pump(300);
            SettingsWindow win = null;
            foreach (Window x in Application.Current.Windows) if (x is SettingsWindow) win = (SettingsWindow)x;
            var first = app.Clocks[0];
            var second = app.AddClock(first);
            win.Select(second);
            win.Activate();
            Pump(100);
            whole = win.IsActive;
            win.Deactivated += (o, e) => whole = false;
            PxRect a = Win32.Bounds(first.Handle), b = Win32.Bounds(second.Handle);
            Check(b.Y >= a.Bottom && b.Right == a.Right, "a new clock opens below the first, not over it: " + a + " and " + b);

            var box = Named<System.Windows.Controls.TextBox>(win, "City or time zone");
            var hwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
            // The messages Windows sends for real key presses, posted to the settings window.
            Action<int> key = code => { Win32.PostMessageW(hwnd, 0x100, (IntPtr)code, (IntPtr)1); Win32.PostMessageW(hwnd, 0x101, (IntPtr)code, (IntPtr)unchecked((int)0xC0000001)); Pump(40); };
            Action<string> type = text => { foreach (char c in text) { Win32.PostMessageW(hwnd, 0x100, (IntPtr)char.ToUpperInvariant(c), (IntPtr)1); Win32.PostMessageW(hwnd, 0x101, (IntPtr)char.ToUpperInvariant(c), (IntPtr)unchecked((int)0xC0000001)); Pump(20); } };
            const int Enter = 13, Esc = 27, Up = 38, Down = 40, Back = 8;
            var label = Named<System.Windows.Controls.CheckBox>(win, "City name");
            Check(!label.IsEnabled && label.IsChecked == false, "no city name to show for local time");
            Action click = () => { box.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent }); Pump(60); };
            click();
            Check(box.IsKeyboardFocused && box.SelectedText == "Local time", "a click puts the cursor in the box, ready to type over the text");
            type("hanoi");
            Same("hanoi", box.Text, "typing goes into the box");
            key(Enter);
            Check(second.Settings.City == "Hanoi" && second.Settings.TimeZoneId == "SE Asia Standard Time" && first.Settings.City == "", "picking Hanoi changes only the second clock");
            Same("Clock 2, Hanoi", app.NameOf(second), "the clock is listed by its city");
            Same("Hanoi, Vietnam", box.Text, "the box shows the choice");
            Check(label.IsEnabled && label.IsChecked == true, "and its name is shown");
            var named = Win32.Bounds(second.Handle);
            Check(named.W > b.W && named.Right == b.Right, "the clock widens for the name and keeps its right edge: " + named);
            label.IsChecked = false;
            Pump(80);
            Same(b.ToString(), Win32.Bounds(second.Handle).ToString(), "switching the name off restores the size");
            label.IsChecked = true;

            click();
            type("seo");
            key(Esc);
            Check(box.Text == "Hanoi, Vietnam" && second.Settings.City == "Hanoi", "Esc puts the old choice back");
            type("tehran");
            key(Down);
            key(Enter);
            Check(second.Settings.City == "" && second.Settings.TimeZoneId == "Iran Standard Time", "the arrow keys reach the Windows time zones");
            type("xyzq");
            key(Enter);
            Same("Iran Standard Time", second.Settings.TimeZoneId, "Enter without a match changes nothing");
            for (int i = 0; i < 4; i++) key(Back);
            type("korea");
            key(Down);
            key(Up);
            key(Enter);
            Same("Busan", second.Settings.City, "a country lists its cities");
            type("Seoul");
            Named<System.Windows.Controls.TextBox>(win, "Custom format").Focus();
            Pump(60);
            Same("Seoul", second.Settings.City, "leaving the box with a full city name typed picks it");
            app.SaveNow();
            var saved = new SettingsStore(folder).Load().Clocks;
            Check(saved.Count == 2 && saved[1].City == "Seoul" && saved[1].ShowCity && saved[0].City == "", "the city is saved");
            click();
            type("local");
            key(Enter);
            Check(second.Settings.City == "" && second.Settings.TimeZoneId == "", "and local time comes back");

            // A mouse click on a city in the list: both halves of the click, on the row itself.
            box.Focus();
            click();
            type("viet");
            System.Windows.Controls.ListBoxItem row = null;
            foreach (PresentationSource p in PresentationSource.CurrentSources)
                if (p.RootVisual != null && p.RootVisual.GetType().Name == "PopupRoot") row = Row(p.RootVisual, "Hanoi, Vietnam") ?? row;
            Check(row != null, "the list shows Hanoi for \"viet\"");
            if (row != null)
            {
                var spot = (UIElement)VisualTreeHelper.GetChild(row, 0);
                foreach (var part in new[] { UIElement.PreviewMouseDownEvent, UIElement.MouseDownEvent, UIElement.PreviewMouseUpEvent, UIElement.MouseUpEvent })
                    spot.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = part });
                Pump(80);
                Check(second.Settings.City == "Hanoi" && box.Text == "Hanoi, Vietnam", "clicking a city in the list picks it");
            }
            var fonts = Named<System.Windows.Controls.ComboBox>(win, "Font");
            fonts.Focus();
            type("georgia");
            Same("Georgia", second.Settings.Look.FontFamily, "typing finds a font in the closed list");
            Pump(1200);
            fonts.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent });
            fonts.IsDropDownOpen = true;
            Pump(150);
            type("verd");
            key(Enter);
            Same("Verdana", second.Settings.Look.FontFamily, "and in the open list");
            bool finished = whole;
            win.Close();
            app.RemoveClock(second);
            first.CloseForGood();
            Directory.Delete(folder, true);
            return finished;
        }

        static void Mouse(UIElement on, RoutedEvent what) { on.RaiseEvent(what == System.Windows.Input.Mouse.MouseEnterEvent || what == System.Windows.Input.Mouse.MouseLeaveEvent ? new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = what } : new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = what }); }

        /// <summary>The X in the corner: offered only when another clock stays visible, reachable at every size, and it closes just its own clock.</summary>
        static void CloseOne()
        {
            var enter = System.Windows.Input.Mouse.MouseEnterEvent;
            var leave = System.Windows.Input.Mouse.MouseLeaveEvent;
            var folder = TempFolder();
            var app = new AppController(new SettingsStore(folder));
            app.Start();
            Pump(200);
            var first = app.Clocks[0];
            var x = Named<CloseMark>(first, "Close this clock");
            Mouse(first, enter);
            Check(!x.IsVisible, "a single clock has no X");
            var second = app.AddClock(first);
            Pump(100);
            x = Named<CloseMark>(second, "Close this clock");
            Check(!x.IsVisible, "no X until the mouse is over the clock");
            var primary = Win32.Monitors().First(q => q.Primary);
            foreach (var arrangement in new[] { Arrangement.TwoLines, Arrangement.Column })
                foreach (double height in new[] { 24.0, 50, 90, 220, 336, 600 })
                {
                    second.Settings.Arrangement = arrangement;
                    second.Settings.Height = height;
                    second.Settings.Look.PlateOpacity = 0;
                    second.Settings.Look.PlateBrightness = 0;
                    second.Settings.Left = primary.Work.X + 60;
                    second.Settings.Top = primary.Work.Y + 60;
                    second.Refresh();
                    second.Place();
                    Pump(40);
                    Mouse(second, enter);
                    Pump(120);
                    var b = Win32.Bounds(second.Handle);
                    var c = x.PointToScreen(new Point(x.ActualWidth / 2, x.ActualHeight / 2));
                    int half = (int)(x.ActualWidth / 2 * VisualTreeHelper.GetDpi(x).DpiScaleX);
                    Check(x.IsVisible && c.X - half >= b.X && c.X + half <= b.Right && c.Y - half >= b.Y && c.Y + half <= b.Bottom, arrangement + " " + height + ": the X is whole and inside the clock");
                    bool path = true;
                    for (int i = 0; i <= 20; i++)
                        if (WindowFromPoint(At((int)(b.X + b.W / 2 + (c.X - b.X - b.W / 2) * i / 20), (int)(b.Y + b.H / 2 + (c.Y - b.Y - b.H / 2) * i / 20))) != second.Handle) path = false;
                    Check(path, arrangement + " " + height + ": the mouse can reach the X without leaving the clock");
                    Mouse(second, leave);
                    Check(!x.IsVisible, "and it goes away with the mouse");
                }
            Mouse(second, enter);
            var place = Win32.Bounds(second.Handle).ToString();
            Mouse(x, UIElement.MouseLeftButtonDownEvent);
            Mouse(x, leave);
            Mouse(x, UIElement.MouseLeftButtonUpEvent);
            Pump(100);
            Check(app.Clocks.Count == 2 && Win32.Bounds(second.Handle).ToString() == place, "pressing the X and moving off it changes nothing");
            first.Settings.Hidden = true;
            first.Refresh();
            Mouse(second, enter);
            Check(!x.IsVisible, "no X when the only other clock is hidden");
            first.Settings.Hidden = false;
            first.Refresh();
            Mouse(second, enter);
            var gone = second.Handle;
            Mouse(x, UIElement.MouseLeftButtonDownEvent);
            Mouse(x, UIElement.MouseLeftButtonUpEvent);
            Pump(150);
            Check(app.Clocks.Count == 1 && app.Clocks[0] == first && !IsWindow(gone) && first.IsVisible, "clicking the X closes only that clock");
            app.SaveNow();
            Same(1, new SettingsStore(folder).Load().Clocks.Count, "and it stays closed after a restart");
            Mouse(first, enter);
            Check(!Named<CloseMark>(first, "Close this clock").IsVisible, "the last clock has no X");
            first.CloseForGood();
            Directory.Delete(folder, true);
        }

        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint id);
        static bool InFront() { uint id; GetWindowThreadProcessId(GetForegroundWindow(), out id); return id == System.Diagnostics.Process.GetCurrentProcess().Id; }

        static HwndSource OpenMenu() { return PresentationSource.CurrentSources.OfType<HwndSource>().FirstOrDefault(p => p.RootVisual != null && p.RootVisual.GetType().Name == "PopupRoot" && ((UIElement)p.RootVisual).IsVisible); }

        /// <summary>The clock's own menu and the tray menu: they stay open, take keys, and close when the user turns to another program.</summary>
        static void Menus()
        {
            var folder = TempFolder();
            Application.Current.Resources = Program.LoadStyles();
            // Programs may only come to the front right after they start, or after a click, so a window claims that right first.
            var helper = new Window { Width = 200, Height = 80, ShowInTaskbar = false };
            helper.Show();
            helper.Activate();
            var app = new AppController(new SettingsStore(folder));
            app.Start();
            Pump(200);
            var clock = app.Clocks[0];
            var tray = ((TrayIcon)typeof(AppController).GetField("_tray", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(app)).Handle;
            Action rightClick = () => clock.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Right) { RoutedEvent = UIElement.MouseRightButtonUpEvent });
            Action trayClick = () => Win32.PostMessageW(tray, 0x8001, IntPtr.Zero, (IntPtr)0x205);
            foreach (var name in new[] { "clock", "tray" })
            {
                var open = name == "clock" ? rightClick : trayClick;
                helper.Activate();
                Pump(100);
                bool front = InFront();
                Console.WriteLine("  " + name + " menu, test in front: " + front);
                open();
                Pump(1500);
                Check(OpenMenu() != null, name + " menu is still open after 1.5 seconds");
                if (OpenMenu() == null) continue;
                Action<int> key = code => { var f = GetForegroundWindow(); var to = InFront() ? f : OpenMenu().Handle; Win32.PostMessageW(to, 0x100, (IntPtr)code, (IntPtr)1); Win32.PostMessageW(to, 0x101, (IntPtr)code, (IntPtr)unchecked((int)0xC0000001)); Pump(150); };
                key(27);
                Check(OpenMenu() == null, name + " menu closes on Esc");
                helper.Activate();
                open();
                Pump(400);
                Check(OpenMenu() != null, name + " menu opens again");
                bool before = InFront();
                var other = System.Diagnostics.Process.Start(System.Reflection.Assembly.GetExecutingAssembly().Location, "front");
                Pump(700);
                Console.WriteLine("  was in front: " + before + ", another program is now: " + !InFront());
                Check(OpenMenu() == null, name + " menu closes when another program comes to the front");
                other.WaitForExit(3000);
                Pump(200);
            }
            helper.Close();
            clock.CloseForGood();
            Directory.Delete(folder, true);
        }

        static string TempFolder()
        {
            var f = Path.Combine(Path.GetTempPath(), "DesktopClockTests-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(f);
            return f;
        }

        static void Storage()
        {
            var folder = TempFolder();
            var store = new SettingsStore(folder);
            Same(1, store.Load().Clocks.Count, "first run gives one clock");
            var a = new AppSettings();
            a.Clocks.Add(new ClockSettings { Height = 321.5, Left = -3000, Top = 77, HasPosition = true, Layer = Layer.Bottom, TimeZoneId = "Tokyo Standard Time", Locked = true });
            a.Clocks.Add(new ClockSettings { Look = new ClockLook { TextColor = "#123456", Italic = true, Effect = "Hollow", PlateOpacity = 0 } });
            store.Save(a);
            var b = store.Load();
            var c = b.Clocks[0];
            Check(b.Clocks.Count == 2 && c.Height == 321.5 && c.Left == -3000 && c.Top == 77 && c.HasPosition && c.Layer == Layer.Bottom && c.TimeZoneId == "Tokyo Standard Time" && c.Locked, "clock survives a round trip");
            var l = b.Clocks[1].Look;
            Check(l.TextColor == "#123456" && l.Italic && l.Effect == "Hollow" && l.PlateOpacity == 0, "look survives a round trip");
            store.Save(a);
            var file = Path.Combine(folder, "settings.json");
            File.WriteAllText(file, "{ broken");
            Same(2, store.Load().Clocks.Count, "corrupt file falls back to the backup");
            File.WriteAllText(file, "{\"Clocks\":[{\"Height\":-5,\"DateFormat\":\"%\",\"Look\":{\"TextColor\":\"pink\",\"TextScale\":99}}]}");
            c = store.Load().Clocks[0];
            Check(c.Height == ClockSettings.MinHeight && c.DateFormat == "MMMM d, yyyy" && c.Look.TextColor == "#FFB7C5" && c.Look.TextScale == 1.3 && c.Look.FontFamily == "Segoe UI" && c.ShowDate, "bad and missing values are repaired");
            Same("....evil", SettingsStore.CleanThemeName("..\\..\\evil"), "theme names cannot leave the folder");
            store.SaveTheme("My pink", l);
            Check(store.ThemeNames().Single() == "My pink" && store.LoadTheme("My pink").Effect == "Hollow", "custom theme saves and loads");
            store.DeleteTheme("My pink");
            Same(0, store.ThemeNames().Count, "custom theme deletes");
            Directory.Delete(folder, true);
        }

        static void Geometry()
        {
            var start = new PxRect(1000, 500, 600, 200);
            foreach (Corner corner in new[] { Corner.TopLeft, Corner.TopRight, Corner.BottomLeft, Corner.BottomRight })
            {
                double h;
                bool left = corner == Corner.TopLeft || corner == Corner.BottomLeft, top = corner == Corner.TopLeft || corner == Corner.TopRight;
                var r = Placement.Resize(start, corner, left ? -300 : 300, top ? -10 : 10, 24, 2000, x => x * 3, out h);
                Same("900x300", r.W + "x" + r.H, corner + " size");
                Check((left ? r.Right == start.Right : r.X == start.X) && (top ? r.Bottom == start.Bottom : r.Y == start.Y), corner + " keeps the opposite corner still");
                r = Placement.Resize(start, corner, left ? 5000 : -5000, top ? 5000 : -5000, 24, 2000, x => x * 3, out h);
                Same(24, r.H, corner + " stops at the minimum");
            }
            Same(Corner.BottomRight, Placement.HitCorner(598, 198, 600, 200), "corner grip");
            Same(Corner.None, Placement.HitCorner(300, 100, 600, 200), "middle is for moving");
            Same(Corner.None, Placement.HitCorner(25, 12, 50, 24), "a tiny clock can still be moved");
            Same(1100, Placement.KeepEdge(new PxRect(1500, 0, 400, 100), 800, 200, new PxRect(0, 0, 1920, 1080)).X, "a clock on the right grows to the left");
            Same(120, Placement.KeepEdge(new PxRect(200, 0, 1400, 100), 1800, 100, new PxRect(0, 0, 1920, 1080)).X, "a clock near the middle stays on the screen when it grows");
            var d = Placement.Dock(new PxRect(0, 0, 200, 100), new PxRect(-3840, -720, 3840, 2160), 2, 2, 40);
            Same("-240,1300", d.X + "," + d.Y, "dock bottom right on a monitor left of the primary");
            var screen = new PxRect(0, 0, 1000, 400);
            var one = new PxRect(700, 10, 200, 100);
            var two = Placement.Near(one, screen, new[] { one }, 12);
            Same("700,122", two.X + "," + two.Y, "a new clock goes below");
            Same("700,234", "700," + Placement.Near(one, screen, new[] { one, two }, 12).Y, "the next one below that");
            Same("178", Placement.Near(new PxRect(700, 290, 200, 100), screen, new[] { new PxRect(700, 290, 200, 100) }, 12).Y.ToString(), "above when there is no room below");
            Same("664,46", Placement.Near(new PxRect(700, 10, 200, 300), screen, new[] { new PxRect(700, 10, 200, 300) }, 12).ToString().Split(' ')[0], "offset when there is no room at all");
        }

        /// <summary>Every look, at every size, keeps its ink inside the slab with even top and bottom margins.</summary>
        static void ThemeFits()
        {
            foreach (var p in ThemeRegistry.All[0].Presets.Where((x, i) => _onlyLook < 0 || i == _onlyLook))
                foreach (double h in new[] { 24.0, 53, 54, 83, 84, 170, 600 })
                    foreach (double dpi in new[] { 1.0, 1.25, 1.5, 2, 3 })
                        foreach (var hour in new[] { "10", "1", "23" })
                        foreach (var arrangement in new[] { Arrangement.TwoLines, Arrangement.Column })
                        {
                            bool lines = arrangement == Arrangement.TwoLines;
                            if (h * dpi > 1300 || h == 600 && (hour != "10" || dpi > 1.25)) continue;
                            var s = new ClockSettings { Look = p.Look, Use24Hour = hour == "23", Arrangement = arrangement, Align = hour == "10" ? Align.Left : Align.Right };
                            s.Look.PlateOpacity = 0;
                            s.Look.Opacity = 1;
                            var px = Images.Pixels(s, h, dpi, new ClockReading { Hour = hour, Minute = "58", Second = "48", Meridiem = s.Use24Hour ? "" : "PM", Day = lines ? "Wednesday" : "Wed", Date = lines ? "September 28, 2026" : "28 Dec", City = hour == "1" ? "Hanoi" : "" });
                            int l = px.Width, t = px.Height, r = 0, b = 0;
                            for (int y = 0; y < px.Height; y++) for (int x = 0; x < px.Width; x++)
                                    if (px.Data[(y * px.Width + x) * 4 + 3] > 200) { l = Math.Min(l, x); r = Math.Max(r, x); t = Math.Min(t, y); b = Math.Max(b, y); }
                            int bottom = px.Height - 1 - b, right = px.Width - 1 - r;
                            string where = arrangement + " " + p.Name + " " + h + "@" + dpi + " " + hour;
                            Check(l > px.Height * 0.06 && right > px.Height * 0.06 && t > px.Height * 0.06, where + " margins l" + l + " r" + right + " t" + t + " of " + px.Width + "x" + px.Height);
                            Check(Math.Abs(t - bottom) <= Math.Max(2, px.Height * (lines ? 0.075 : 0.025)), where + " is centred: top " + t + ", bottom " + bottom);
                        }
        }

        public static void Pump(int ms)
        {
            var frame = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (s, e) => { t.Stop(); frame.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(frame);
        }

        static ClockWindow Open(ClockSettings s) { var w = new ClockWindow(s); w.Open(); Pump(60); return w; }

        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);

        static void Shut(ClockWindow w) { var h = w.Handle; w.CloseForGood(); Check(!IsWindow(h), "closing a clock really removes its window"); }

        static void OutsideClose()
        {
            var w = Open(new ClockSettings { Height = 100 });
            int asked = 0;
            w.ExitRequested += () => asked++;
            Win32.PostMessageW(w.Handle, 0x10, IntPtr.Zero, IntPtr.Zero);
            Pump(60);
            Same(1, asked, "a close request from outside asks the app to exit");
            Shut(w);
            w = Open(new ClockSettings { Height = 100 });
            w.ExitRequested += () => asked++;
            Shut(w);
            Same(1, asked, "removing a clock does not exit the app");
        }

        static Win32.POINT At(int x, int y) { return new Win32.POINT { X = x, Y = y }; }

        static PxRect Expected(ClockSettings s, double scale)
        {
            var u = ThemeRegistry.All[0].Measure(s, s.Height, ClockReading.Now(s));
            return new PxRect(0, 0, (int)Math.Round(s.Height * u.Width / u.Height * scale), (int)Math.Round(s.Height * scale));
        }

        static void Monitors()
        {
            var monitors = Win32.Monitors();
            foreach (var m in monitors)
            {
                var s = new ClockSettings { Height = 120, HasPosition = true, Left = m.Bounds.X + 200, Top = m.Bounds.Y + 150 };
                var w = Open(s);
                var b = Win32.Bounds(w.Handle);
                var e = Expected(s, m.Scale);
                Console.WriteLine("  monitor " + m.Bounds + " at " + m.Scale * 100 + "%: clock " + b);
                Same(s.Left + "," + s.Top + " " + e.W + "x" + e.H, b.ToString(), "opens in place at the right size");
                Same(m.Scale, Win32.ScaleOf(w.Handle), "window uses the monitor's DPI");
                w.DockTo(1, 1);
                b = Win32.Bounds(w.Handle);
                Check(Math.Abs(b.X + b.W / 2 - (m.Work.X + m.Work.W / 2)) <= 1, "docks to the centre");
                Shut(w);
            }
            var lost = new ClockSettings { HasPosition = true, Left = 90000, Top = 90000 };
            var x = Open(lost);
            var primary = monitors.First(m => m.Primary);
            Check(Placement.IsReachable(Win32.Bounds(x.Handle), primary.Bounds), "a clock from a missing monitor comes back into view");
            Same(90000, lost.Left, "and remembers its home for when the monitor returns");
            Shut(x);
        }

        static void DragAndResize()
        {
            var m = Win32.Monitors().First(q => q.Primary);
            var w = Open(new ClockSettings { Height = 100, HasPosition = true, Left = m.Work.X + 400, Top = m.Work.Y + 300 });
            var a = Win32.Bounds(w.Handle);
            w.BeginDrag(Corner.None, At(a.X + 50, a.Y + 20));
            w.ContinueDrag(At(a.X + 51, a.Y + 21));
            Same(a.ToString(), Win32.Bounds(w.Handle).ToString(), "a click does not nudge the clock");
            w.ContinueDrag(At(a.X + 250, a.Y + 120));
            w.EndDrag();
            var b = Win32.Bounds(w.Handle);
            Same((a.X + 200) + "," + (a.Y + 100), b.X + "," + b.Y, "drag moves");
            Check(w.Settings.Left == b.X && w.Settings.Top == b.Y, "drag is remembered");

            w.BeginDrag(Corner.TopLeft, At(b.X, b.Y));
            for (int i = 1; i <= 20; i++) { w.ContinueDrag(At(b.X - i * 10, b.Y - i * 4)); Pump(5); }
            w.EndDrag();
            var c = Win32.Bounds(w.Handle);
            Check(c.W > b.W + 150 && Math.Abs(c.Right - b.Right) <= 1 && Math.Abs(c.Bottom - b.Bottom) <= 1, "corner drag grows and keeps the far corner: " + b + " to " + c);
            var e = Expected(w.Settings, m.Scale);
            Same(e.W + "x" + e.H, c.W + "x" + c.H, "proportions stay exact");

            for (int i = 0; i < 60; i++) w.Zoom(-1);
            var tiny = Win32.Bounds(w.Handle);
            Same((int)Math.Round(24 * m.Scale), tiny.H, "wheel stops at tiny");
            for (int i = 0; i < 90; i++) w.Zoom(1);
            var big = Win32.Bounds(w.Handle);
            Check(big.W <= m.Bounds.W + 1 && big.W > m.Bounds.W * 0.97, "wheel stops at the width of the screen: " + big);
            Check(Math.Abs(big.X + big.W / 2 - tiny.X - tiny.W / 2) <= 60, "wheel zoom stays centred");
            w.Settings.Locked = true;
            w.Zoom(-3);
            Same(big.ToString(), Win32.Bounds(w.Handle).ToString(), "locked ignores the wheel");
            Shut(w);
        }

        static void CrossMonitorDrag()
        {
            var ms = Win32.Monitors();
            var from = ms.First(q => q.Primary);
            var to = ms.FirstOrDefault(q => q.Scale != from.Scale);
            if (to == null) { Console.WriteLine("  skipped: all monitors have the same scale"); return; }
            var s = new ClockSettings { Height = 150, HasPosition = true, Left = from.Bounds.X + 300, Top = from.Bounds.Y + 300 };
            var w = Open(s);
            var a = Win32.Bounds(w.Handle);
            int gx = a.W / 4, gy = a.H / 2, x0 = a.X + gx, y0 = a.Y + gy, x1 = to.Bounds.X + to.Bounds.W / 2, y1 = to.Bounds.Y + to.Bounds.H / 2;
            w.BeginDrag(Corner.None, At(x0, y0));
            for (int i = 1; i <= 40; i++) { w.ContinueDrag(At(x0 + (x1 - x0) * i / 40, y0 + (y1 - y0) * i / 40)); Pump(3); }
            w.EndDrag();
            var b = Win32.Bounds(w.Handle);
            var e = Expected(s, to.Scale);
            Console.WriteLine("  " + a + " at " + from.Scale + " to " + b + " at " + to.Scale);
            Same(e.W + "x" + e.H, b.W + "x" + b.H, "rescales for the new monitor");
            Check(Math.Abs(b.X + b.W / 4 - x1) <= 3 && Math.Abs(b.Y + b.H / 2 - y1) <= 3, "stays under the cursor");
            Same(150.0, s.Height, "logical size is unchanged");
            Shut(w);
        }

        [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Win32.POINT p);
        [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int cmd);

        static void ClickThrough()
        {
            var m = Win32.Monitors().First(q => q.Primary);
            foreach (double plate in new[] { 1.0, 0.0 })
            {
                var s = new ClockSettings { Height = 200, HasPosition = true, Left = m.Work.X + 500, Top = m.Work.Y + 400 };
                s.Look.PlateOpacity = plate;
                var w = Open(s);
                Pump(200);
                var b = Win32.Bounds(w.Handle);
                var empty = At(b.X + b.W / 2, b.Y + 12);
                Same(w.Handle, WindowFromPoint(empty), "glass at " + plate * 100 + "% catches the mouse");
                s.ClickThrough = true;
                w.Refresh();
                Pump(60);
                Check(WindowFromPoint(empty) != w.Handle && WindowFromPoint(At(b.X + b.W / 4, b.Y + b.H / 2)) != w.Handle, "click-through lets the mouse pass, even on the numerals");
                s.ClickThrough = false;
                w.Refresh();
                Pump(60);
                Same(w.Handle, WindowFromPoint(empty), "and can be turned off again");
                Shut(w);
            }
        }

        static void LayersAndFullScreen()
        {
            var m = Win32.Monitors().First(q => q.Primary);
            var s = new ClockSettings { Height = 200, HasPosition = true, Left = m.Work.X + 500, Top = m.Work.Y + 400 };
            var w = Open(s);
            var home = Win32.Bounds(w.Handle);
            w.ToggleFullScreen();
            Pump(150);
            Same(m.Bounds.ToString(), Win32.Bounds(w.Handle).ToString(), "full screen covers the monitor");
            w.ToggleFullScreen();
            Pump(60);
            Same(home.ToString(), Win32.Bounds(w.Handle).ToString(), "and returns to where it was");
            var other = Open(new ClockSettings { Height = 200, HasPosition = true, Left = s.Left, Top = s.Top, Layer = Layer.Normal });
            s.Layer = Layer.Bottom;
            w.Refresh();
            Pump(60);
            bool behind = false;
            for (var h = GetWindow(other.Handle, 2); h != IntPtr.Zero; h = GetWindow(h, 2)) if (h == w.Handle) behind = true;
            Check(behind, "the bottom layer sits behind other windows");
            s.Hidden = true;
            w.Refresh();
            Check(!w.IsVisible, "hidden clock is hidden");
            s.Hidden = false;
            w.Refresh();
            Check(w.IsVisible, "and shows again");
            Shut(other);
            Shut(w);
        }

        static void StartWithWindows()
        {
            const string run = @"Software\Microsoft\Windows\CurrentVersion\Run";
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(run))
                if (k != null && k.GetValue(Program.Name) != null) { Console.WriteLine("  skipped: the user already has it switched on"); return; }
            Autostart.Enabled = true;
            Check(Autostart.Enabled, "the entry is written with this exe's path");
            Autostart.Enabled = false;
            Check(!Autostart.Enabled, "and removed again");
        }

        static void Restart()
        {
            var folder = TempFolder();
            var store = new SettingsStore(folder);
            var set = store.Load();
            var target = Win32.Monitors().Last();
            set.Clocks[0].HasPosition = true;
            set.Clocks[0].Left = target.Bounds.X + 333;
            set.Clocks[0].Top = target.Bounds.Y + 222;
            var w = Open(set.Clocks[0]);
            w.Zoom(4);
            var before = Win32.Bounds(w.Handle);
            store.Save(set);
            Shut(w);
            var again = Open(new SettingsStore(folder).Load().Clocks[0]);
            Same(before.ToString(), Win32.Bounds(again.Handle).ToString(), "same place and size after a restart");
            Shut(again);
            Directory.Delete(folder, true);
        }
    }
}
