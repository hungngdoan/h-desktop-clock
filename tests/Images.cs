using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DesktopClock.Core;
using DesktopClock.Rendering;
using DesktopClock.Themes;

namespace DesktopClock.Tests
{
    public sealed class PixelData { public int Width, Height; public byte[] Data; }

    public static class Images
    {
        static readonly ClockReading Sample = new ClockReading { Hour = "10", Minute = "08", Second = "49", Meridiem = "", Day = "Mon", Date = "28 Dec" };

        static void Draw(DrawingContext dc, ClockSettings s, Point at, double height, double dpi, ClockReading r)
        {
            var t = ThemeRegistry.Get(s.Look.ThemeId);
            var f = new Face(s, t, at, height, dpi, r);
            dc.PushOpacity(s.Look.Opacity);
            t.DrawPlate(dc, f);
            t.DrawTime(dc, f, r);
            t.DrawDetail(dc, f, r);
            dc.Pop();
        }

        static RenderTargetBitmap Render(double w, double h, double dpi, Action<DrawingContext> draw)
        {
            var v = new DrawingVisual();
            using (var dc = v.RenderOpen()) draw(dc);
            var b = new RenderTargetBitmap((int)Math.Round(w * dpi), (int)Math.Round(h * dpi), 96 * dpi, 96 * dpi, PixelFormats.Pbgra32);
            b.Render(v);
            return b;
        }

        public static PixelData Pixels(ClockSettings s, double height, double dpi, ClockReading r)
        {
            var u = ThemeRegistry.Get(s.Look.ThemeId).Measure(s, height, r);
            var b = Render(height * u.Width / u.Height, height, dpi, dc => Draw(dc, s, new Point(), height, dpi, r));
            var p = new PixelData { Width = b.PixelWidth, Height = b.PixelHeight, Data = new byte[b.PixelWidth * b.PixelHeight * 4] };
            b.CopyPixels(p.Data, p.Width * 4, 0);
            return p;
        }

        static void SavePng(BitmapSource b, string file)
        {
            var e = new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(b));
            using (var f = File.Create(file)) e.Save(f);
        }

        public static void Sheet(string file)
        {
            const double w = 1240, h = 2000;
            SavePng(Render(w, h, 1, dc =>
            {
                dc.DrawRectangle(Brushes.Black, null, new Rect(0, 0, w, h));
                int i = 0;
                foreach (var p in ThemeRegistry.All[0].Presets)
                {
                    double x = 30 + i % 2 * 610, y = 24 + i / 2 * 250;
                    var s = new ClockSettings { Look = p.Look, Use24Hour = true, Arrangement = Arrangement.Column, DateFormat = "d MMM" };
                    Draw(dc, s, new Point(x, y), 170, 1, Sample);
                    Draw(dc, s, new Point(x, y + 186), 40, 1, Sample);
                    Draw(dc, s, new Point(x + 110, y + 194), 26, 1, Sample);
                    Draw(dc, s, new Point(x + 190, y + 184), 62, 1, Sample);
                    i++;
                }
                // The two-line layout: every look, each alignment, tiny sizes, 24-hour, and options switched off.
                var am = new ClockReading { Hour = "1", Minute = "41", Second = "06", Meridiem = "AM", Day = "Monday", Date = "December 28, 2026" };
                i = 0;
                foreach (var p in ThemeRegistry.All[0].Presets)
                    Draw(dc, new ClockSettings { Look = p.Look, Align = (Align)(2 - i % 3) }, new Point(30 + i % 2 * 610, 1120 + i++ / 2 * 150), 136, 1, am);
                var t2 = new ClockSettings();
                Draw(dc, t2, new Point(30, 1575), 24, 1, am);
                Draw(dc, t2, new Point(150, 1575), 40, 1, am);
                Draw(dc, t2, new Point(340, 1575), 54, 1, am);
                Draw(dc, t2, new Point(550, 1575), 64, 1, am);
                var pm = am; pm.Hour = "12"; pm.Meridiem = ""; pm.Date = pm.Day = "";
                Draw(dc, t2, new Point(800, 1575), 100, 1, pm);
                var city = am; city.City = "Hanoi";
                Draw(dc, new ClockSettings { Look = ThemeRegistry.All[0].Presets[2].Look }, new Point(30, 1700), 130, 1, city);
                city.City = "Ho Chi Minh City"; city.Second = "";
                Draw(dc, new ClockSettings(), new Point(620, 1700), 110, 1, city);
                city.City = "Seoul"; city.Date = city.Day = "";
                Draw(dc, new ClockSettings(), new Point(30, 1850), 130, 1, city);
                var side = Sample; side.City = "Seoul";
                Draw(dc, new ClockSettings { Use24Hour = true, Arrangement = Arrangement.Column, DateFormat = "d MMM" }, new Point(620, 1850), 130, 1, side);
                double ex = 30;
                foreach (var effect in new[] { "Shadow", "Outline", "Hollow" })
                {
                    var s = new ClockSettings { Use24Hour = false, ShowDay = false, ShowDate = false, Arrangement = Arrangement.Column };
                    s.Look.Effect = effect;
                    s.Look.FontWeight = 700;
                    s.Look.Italic = effect == "Shadow";
                    s.Look.PlateBrightness = effect == "Outline" ? 0.7 : 0.3;
                    var r = Sample;
                    r.Hour = "9"; r.Meridiem = "PM"; r.Day = r.Date = "";
                    Draw(dc, s, new Point(ex, 800), 120, 1, r);
                    ex += 390;
                }
                var c = new ClockSettings { Use24Hour = false, DateFormat = "dddd d MMMM", ShowDay = false, Arrangement = Arrangement.Column };
                Draw(dc, c, new Point(30, 940), 130, 1, new ClockReading { Hour = "1", Minute = "11", Second = "20", Meridiem = "AM", Day = "", Date = "Wednesday 28 October" });
                dc.DrawRectangle(new LinearGradientBrush(System.Windows.Media.Colors.White, System.Windows.Media.Colors.SkyBlue, 0), null, new Rect(700, 930, 510, 160));
                var fl = new ClockSettings { Look = ThemeRegistry.All[0].Presets[2].Look, Use24Hour = true, Arrangement = Arrangement.Column, DateFormat = "d MMM" };
                Draw(dc, fl, new Point(730, 945), 130, 1, Sample);
            }), file);
        }

        /// <summary>A clock as it looks with the mouse over it and a second clock open.</summary>
        public static void CloseShot(string file, int look, double height)
        {
            var w = new UI.ClockWindow(new ClockSettings { Look = ThemeRegistry.All[0].Presets[look].Look, Height = height, City = "Hanoi" }) { MayClose = () => true };
            w.Open();
            Runner.Pump(100);
            w.RaiseEvent(new System.Windows.Input.MouseEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0) { RoutedEvent = System.Windows.Input.Mouse.MouseEnterEvent });
            Runner.Pump(100);
            var all = (FrameworkElement)w.Content;
            SavePng(Render(all.ActualWidth, all.ActualHeight, VisualTreeHelper.GetDpi(w).DpiScaleX, dc => { dc.DrawRectangle(Brushes.Black, null, new Rect(all.RenderSize)); dc.DrawRectangle(new VisualBrush(all) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(all.RenderSize) }, null, new Rect(all.RenderSize)); }), file);
            w.CloseForGood();
        }

        static System.Windows.Controls.ComboBox FirstCombo(DependencyObject from)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(from); i++)
            {
                var c = VisualTreeHelper.GetChild(from, i);
                var found = c as System.Windows.Controls.ComboBox ?? FirstCombo(c);
                if (found != null) return found;
            }
            return null;
        }

        static PxRect _popupAt;

        /// <summary>Saves whichever list or menu is open and returns its width in pixels, or 0 when none is.</summary>
        static double PopupShot(string file)
        {
            foreach (PresentationSource s in PresentationSource.CurrentSources)
            {
                var root = s.RootVisual as FrameworkElement;
                if (root == null || root.GetType().Name != "PopupRoot" || !root.IsVisible) continue;
                root.UpdateLayout();
                double dpi = VisualTreeHelper.GetDpi(root).DpiScaleX;
                var box = new Rect(root.RenderSize);
                SavePng(Render(box.Width, box.Height, dpi, dc => dc.DrawRectangle(new VisualBrush(root) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = box }, null, box)), file);
                _popupAt = Native.Win32.Bounds(((System.Windows.Interop.HwndSource)s).Handle);
                return _popupAt.W;
            }
            return 0;
        }

        /// <summary>The real settings window for a throwaway clock. Pass 0 0 for its natural size, or a window size in pixels.</summary>
        public static void SettingsShot(string file, int w, int h)
        {
            var folder = Path.Combine(Path.GetTempPath(), "HClockShot-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Application.Current.Resources = Program.LoadStyles();
            var app = new AppController(new SettingsStore(folder));
            app.Start();
            app.ShowSettings(null);
            Runner.Pump(400);
            Window win = null;
            foreach (Window x in Application.Current.Windows) if (x is UI.SettingsWindow) win = x;
            var hwnd = new System.Windows.Interop.WindowInteropHelper(win).Handle;
            if (w > 0) { var b = Native.Win32.Bounds(hwnd); Native.Win32.SetBounds(hwnd, new PxRect(b.X, b.Y, w, h)); Runner.Pump(300); }
            var scroll = (System.Windows.Controls.ScrollViewer)win.Content;
            Console.WriteLine("window " + Native.Win32.Bounds(hwnd) + ", scrolling needed: " + (scroll.ExtentHeight > scroll.ViewportHeight + 1));
            double dpi = VisualTreeHelper.GetDpi(win).DpiScaleX;
            SavePng(Render(scroll.ActualWidth, scroll.ActualHeight, dpi, dc => { dc.DrawRectangle(win.Background, null, new Rect(scroll.RenderSize)); dc.DrawRectangle(new VisualBrush(scroll) { Stretch = Stretch.None, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(scroll.RenderSize) }, null, new Rect(scroll.RenderSize)); }), file);

            var combo = FirstCombo(scroll);
            combo.IsDropDownOpen = true;
            Runner.Pump(400);
            double listed = PopupShot(Path.ChangeExtension(file, ".list.png")), shown = combo.PointToScreen(new Point(combo.ActualWidth, 0)).X - combo.PointToScreen(new Point()).X;
            Console.WriteLine("combo box " + shown.ToString("0") + " px wide, its list " + listed.ToString("0") + " px");
            combo.IsDropDownOpen = false;
            Runner.Pump(300);
            foreach (var typed in new[] { "", "han", "viet", "zzz" })
            {
                var box = Runner.Named<System.Windows.Controls.TextBox>(scroll, "City or time zone");
                box.Text = typed == "" ? " " : typed;
                Runner.Pump(250);
                double w2 = PopupShot(Path.ChangeExtension(file, ".city" + typed + ".png")), left = box.PointToScreen(new Point()).X, right = box.PointToScreen(new Point(box.ActualWidth, 0)).X;
                Console.WriteLine("typed '" + typed + "': box " + (right - left).ToString("0") + " px wide, its list " + w2.ToString("0") + " px, box top at " + box.PointToScreen(new Point()).Y.ToString("0") + ", list " + _popupAt);
            }
            foreach (Window x in Application.Current.Windows)
                if (x is UI.ClockWindow) { x.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Right) { RoutedEvent = UIElement.MouseRightButtonUpEvent }); break; }
            Console.WriteLine("menu " + PopupShot(Path.ChangeExtension(file, ".menu.png")).ToString("0") + " px wide");
            app.Exit();
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        public static void Icon(string file)
        {
            var sizes = new[] { 16, 20, 24, 32, 40, 48, 64, 256 };
            var pngs = new List<byte[]>();
            foreach (int n in sizes)
            {
                double k = n / 64.0;
                var b = Render(n, n, 1, dc =>
                {
                    var plate = new LinearGradientBrush(Color.FromRgb(0x5E, 0x33, 0x40), Color.FromRgb(0x24, 0x13, 0x19), 50);
                    double line = Math.Max(1, 2.2 * k);
                    dc.DrawRoundedRectangle(plate, null, new Rect(0, 0, n, n), 17 * k, 17 * k);
                    dc.DrawRoundedRectangle(null, new Pen(new LinearGradientBrush(Color.FromArgb(240, 255, 225, 232), Color.FromArgb(70, 255, 225, 232), 50), line), new Rect(line / 2, line / 2, n - line, n - line), 16 * k, 16 * k);
                    var pen = new Pen(new SolidColorBrush(Color.FromRgb(0xFF, 0xB7, 0xC5)), Math.Max(1.8, 6 * k)) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                    var g = new StreamGeometry();
                    using (var c = g.Open()) { c.BeginFigure(new Point(18.5 * k, 23.5 * k), false, false); c.LineTo(new Point(32 * k, 36 * k), true, true); c.LineTo(new Point(47 * k, 16.5 * k), true, true); }
                    dc.DrawGeometry(null, pen, g);
                    if (n >= 32) dc.DrawEllipse(Brushes.White, null, new Point(32 * k, 48.5 * k), 2.6 * k, 2.6 * k);
                });
                var e = new PngBitmapEncoder();
                e.Frames.Add(BitmapFrame.Create(b));
                using (var m = new MemoryStream()) { e.Save(m); pngs.Add(m.ToArray()); }
            }
            using (var w = new BinaryWriter(File.Create(file)))
            {
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int at = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    w.Write((byte)sizes[i]); w.Write((byte)sizes[i]); w.Write((short)0); w.Write((short)1); w.Write((short)32);
                    w.Write(pngs[i].Length); w.Write(at);
                    at += pngs[i].Length;
                }
                foreach (var p in pngs) w.Write(p);
            }
        }
    }
}
