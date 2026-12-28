using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using DesktopClock.Core;
using DesktopClock.Native;
using DesktopClock.Rendering;
using DesktopClock.Themes;

namespace DesktopClock.UI
{
    /// <summary>
    /// Edits one clock at a time. Every change shows on the clock immediately, so there is no OK button.
    /// Two panels sit side by side, and the whole page scales with the window, so it only scrolls when very small.
    /// </summary>
    public sealed class SettingsWindow : Window
    {
        sealed class Choice
        {
            public string Text; public object Value;
            public override string ToString() { return Text; }
        }

        readonly AppController _app;
        const double PanelWidth = 490, LabelWidth = 178, MinScale = 0.6, OpenScale = 1.15, MaxScale = 1.8;

        readonly Grid _page = new Grid { Margin = new Thickness(20, 16, 20, 20), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        readonly ScaleTransform _zoom = new ScaleTransform(1, 1);
        readonly ScrollViewer _scroll;
        StackPanel _panel;
        readonly List<Action> _sync = new List<Action>();
        ClockWindow _clock;
        bool _syncing;

        ClockSettings S { get { return _clock.Settings; } }
        ClockLook L { get { return _clock.Settings.Look; } }

        public SettingsWindow(AppController app)
        {
            _app = app;
            _clock = app.Clocks[0];
            Title = Program.Name + " settings";
            MinWidth = 720;
            MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Background = (Brush)Application.Current.Resources["Back"];
            FontFamily = new FontFamily("Segoe UI");
            UseLayoutRounding = true;
            var scaled = new Border { Child = _page, LayoutTransform = _zoom, HorizontalAlignment = HorizontalAlignment.Center };
            _scroll = new ScrollViewer { Content = scaled, VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Focusable = false };
            Content = _scroll;
            SourceInitialized += (s, e) => OpenAtBestSize();
            Build();
            Sync();
            _scroll.SizeChanged += (s, e) => Fit();
            _page.SizeChanged += (s, e) => Fit();
            _app.Changed += Sync;
            Closed += (s, e) => _app.Changed -= Sync;
        }

        Size PageSize() { return new Size(_page.ActualWidth + _page.Margin.Left + _page.Margin.Right, _page.ActualHeight + _page.Margin.Top + _page.Margin.Bottom); }

        /// <summary>Opens on the monitor being used, a little enlarged when there is room and scaled down when there is not.</summary>
        void OpenAtBestSize()
        {
            var h = new WindowInteropHelper(this).Handle;
            Win32.DarkTitleBar(h, 0x151113);
            _page.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var page = _page.DesiredSize;
            var m = Win32.MonitorAtCursor();
            for (int i = 0; i < 2; i++)
            {
                // The second pass matters when the window lands on a monitor with another DPI.
                int fw, fh;
                Win32.Frame(h, out fw, out fh);
                double k = Math.Min(OpenScale, Math.Min((m.Work.H - fh - 40) / (page.Height * m.Scale), (m.Work.W - fw - 40) / (page.Width * m.Scale)));
                int w = (int)Math.Ceiling(page.Width * m.Scale * k) + fw, t = (int)Math.Ceiling(page.Height * m.Scale * k) + fh;
                Win32.SetBounds(h, new PxRect(m.Work.X + (m.Work.W - w) / 2, m.Work.Y + (m.Work.H - t) / 2, w, t));
            }
        }

        void Fit()
        {
            var page = PageSize();
            if (_page.ActualWidth < 1 || _scroll.ActualWidth < 1) return;
            double k = Math.Min(_scroll.ActualWidth / page.Width, _scroll.ActualHeight / page.Height);
            _scroll.VerticalScrollBarVisibility = k < MinScale ? ScrollBarVisibility.Auto : ScrollBarVisibility.Hidden;
            k = Math.Abs(k - 1) < 0.012 ? 1 : Num.Clamp(k, MinScale, MaxScale, 1);
            if (Math.Abs(k - _zoom.ScaleX) < 0.004) return;
            _zoom.ScaleX = _zoom.ScaleY = k;
        }

        public void Select(ClockWindow clock) { _clock = clock; Sync(); }

        void Sync()
        {
            if (!_app.Clocks.Contains(_clock)) _clock = _app.Clocks[0];
            _syncing = true;
            foreach (var a in _sync) a();
            _syncing = false;
        }

        void Change(Action a)
        {
            if (_syncing) return;
            a();
            _app.Apply(_clock);
            Sync();
        }

        void Build()
        {
            _page.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _page.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _page.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            BuildHeader();

            Panel(0);
            Section("Looks");
            PresetTiles();

            Section("Size and position");
            SizeRow();
            PositionRow();
            Toggle("Full screen", () => S.FullScreen, v => S.FullScreen = v);

            Section("Time and date");
            Pick("Layout", () => new[] { new Choice { Text = "Time above, date below", Value = Arrangement.TwoLines }, new Choice { Text = "Date beside the time", Value = Arrangement.Column } }, () => S.Arrangement, v => S.Arrangement = (Arrangement)v);
            Pick("Align lines", () => new[] { new Choice { Text = "Left", Value = Align.Left }, new Choice { Text = "Center", Value = Align.Center }, new Choice { Text = "Right", Value = Align.Right } }, () => S.Align, v => S.Align = (Align)v);
            Toggle("24-hour time", () => S.Use24Hour, v => S.Use24Hour = v);
            Toggle("Seconds", () => S.ShowSeconds, v => S.ShowSeconds = v);
            Toggle("Day of the week", () => S.ShowDay, v => S.ShowDay = v);
            Toggle("Date", () => S.ShowDate, v => S.ShowDate = v);
            var sample = new DateTime(2026, 12, 28);
            Pick("Date format", () => ClockSettings.DateFormats.Select(f => new Choice { Text = sample.ToString(f, CultureInfo.InvariantCulture), Value = f }), () => S.DateFormat, v => S.DateFormat = (string)v);
            CustomDate();
            CityRow();
            Toggle("City name", () => S.ShowCity && S.City != "", v => S.ShowCity = v, () => S.City != "");

            Panel(1);
            Section("Customize the look");
            if (ThemeRegistry.All.Count > 1)
                Pick("Theme", () => ThemeRegistry.All.Select(t => new Choice { Text = t.Name, Value = t.Id }), () => L.ThemeId, v => S.Look = ThemeRegistry.Get((string)v).Presets[0].Look);
            Pick("Font", () => Fonts.SystemFontFamilies.Select(f => f.Source).OrderBy(n => n).Select(n => new Choice { Text = n, Value = n }), () => L.FontFamily, v => L.FontFamily = (string)v);
            Pick("Weight", Weights, () => L.FontWeight, v => L.FontWeight = (int)v);
            Toggle("Italic", () => L.Italic, v => L.Italic = v);
            Pick("Text effect", () => ClockLook.Effects.Select(e => new Choice { Text = e, Value = e }), () => L.Effect, v => L.Effect = (string)v);
            Slide("Text size", 0.6, 1.3, () => L.TextScale, v => L.TextScale = v);
            Swatch("Time color", () => L.TextColor, v => L.TextColor = v);
            Swatch("Date color", () => L.DetailColor, v => L.DetailColor = v);
            Swatch("Glass tint", () => L.PlateColor, v => L.PlateColor = v);
            Slide("Glass brightness", 0, 1, () => L.PlateBrightness, v => L.PlateBrightness = v);
            Slide("Glass opacity", 0, 1, () => L.PlateOpacity, v => L.PlateOpacity = v);
            Slide("Whole clock opacity", 0.15, 1, () => L.Opacity, v => L.Opacity = v);
            BuildThemes();

            Section("Behavior");
            Toggle("Show this clock", () => !S.Hidden, v => S.Hidden = !v);
            Pick("Layer", Layers, () => S.Layer, v => S.Layer = (Layer)v);
            Toggle("Lock position and size", () => S.Locked, v => S.Locked = v);
            Toggle("Click-through", () => S.ClickThrough, v => S.ClickThrough = v);
            Hint("With click-through on, the mouse passes to whatever is behind the clock. Turn it off here or from the tray icon.");
            Toggle("Start with Windows", () => Autostart.Enabled, v => Autostart.Enabled = v);
        }

        /// <summary>Starts a new side panel. Everything added after this goes into it.</summary>
        void Panel(int column)
        {
            _panel = new StackPanel { Width = PanelWidth };
            var box = new Border { Child = _panel, Background = (Brush)Application.Current.Resources["Panel"], CornerRadius = new CornerRadius(12), Padding = new Thickness(22, 18, 22, 18), Margin = new Thickness(column == 0 ? 0 : 16, 0, 0, 0) };
            Grid.SetRow(box, 1);
            Grid.SetColumn(box, column);
            _page.Children.Add(box);
        }

        void BuildHeader()
        {
            var combo = new ComboBox { Width = 330 };
            var add = new Button { Content = "New", Margin = new Thickness(8, 0, 0, 0) };
            var remove = new Button { Content = "Remove", Margin = new Thickness(8, 0, 0, 0) };
            combo.SelectionChanged += (s, e) => { if (!_syncing && combo.SelectedItem != null) Select((ClockWindow)((Choice)combo.SelectedItem).Value); };
            add.Click += (s, e) => Select(_app.AddClock(_clock));
            remove.Click += (s, e) => _app.RemoveClock(_clock);
            _sync.Add(() =>
            {
                combo.ItemsSource = _app.Clocks.Select(c => new Choice { Text = _app.NameOf(c), Value = c }).ToList();
                combo.SelectedIndex = _app.Clocks.IndexOf(_clock);
                remove.IsEnabled = _app.Clocks.Count > 1;
            });
            var exit = new Button { Content = "Exit " + Program.Name };
            exit.Click += (s, e) => _app.Exit();
            var d = new DockPanel { Margin = new Thickness(0, 0, 0, 16), LastChildFill = false };
            DockPanel.SetDock(exit, Dock.Right);
            foreach (var c in new FrameworkElement[] { combo, add, remove, exit }) d.Children.Add(c);
            Grid.SetColumnSpan(d, 2);
            _page.Children.Add(d);
        }

        /// <summary>The slider is logarithmic: the same travel doubles a tiny clock and a huge one.</summary>
        void SizeRow()
        {
            var slider = new Slider { Minimum = 0, Maximum = 1, LargeChange = 0.05, SmallChange = 0.01 };
            var box = new TextBox { Width = 80, Margin = new Thickness(12, 0, 0, 0), TextAlignment = TextAlignment.Right };
            var hint = new TextBlock { Style = Res("Hint"), Margin = new Thickness(0, 0, 0, 6) };
            Func<double> max = () => _clock.FittingHeight();
            slider.ValueChanged += (s, e) => Change(() => S.Height = ClockSettings.MinHeight * Math.Pow(max() / ClockSettings.MinHeight, slider.Value));
            Commit(box, text =>
            {
                double v;
                if (!double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out v) || v <= 0) return false;
                Change(() => S.Height = Num.Clamp(v, ClockSettings.MinHeight, max(), S.Height));
                return true;
            });
            _sync.Add(() =>
            {
                slider.Value = Math.Log(S.Height / ClockSettings.MinHeight) / Math.Log(max() / ClockSettings.MinHeight);
                slider.IsEnabled = box.IsEnabled = !S.FullScreen;
                box.Text = Math.Round(S.Height).ToString(CultureInfo.CurrentCulture);
                var b = Win32.Bounds(_clock.Handle);
                hint.Text = "Now " + b.W + " × " + b.H + " pixels. Height " + ClockSettings.MinHeight + " to " + Math.Floor(max()) + ", or drag a corner.";
            });
            Row("Height", slider, box);
            _panel.Children.Add(hint);
        }

        /// <summary>Ready-made looks as small working clocks, drawn by the theme itself.</summary>
        void PresetTiles()
        {
            var wrap = new WrapPanel { Margin = new Thickness(-5, 0, -5, 0) };
            _panel.Children.Add(wrap);
            string built = null;
            _sync.Add(() =>
            {
                if (built == L.ThemeId) return;
                built = L.ThemeId;
                wrap.Children.Clear();
                foreach (var preset in ThemeRegistry.Get(built).Presets)
                {
                    var p = preset;
                    var sample = new ClockSettings { Look = p.Look, Use24Hour = true, ShowSeconds = false, ShowDay = false, ShowDate = false };
                    var reading = new ClockReading { Hour = "10", Minute = "08", Second = "", Meridiem = "", Day = "", Date = "" };
                    var u = ThemeRegistry.Get(built).Measure(sample, 40, reading);
                    double h = Math.Min(50, 134 * u.Height / u.Width);
                    var face = new ClockVisual(sample, reading)
                    { Height = h, Width = h * u.Width / u.Height, IsHitTestVisible = false, Opacity = p.Look.Opacity };
                    var text = new TextBlock { Text = p.Name, Style = Res("Label"), FontSize = 15, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 7, 0, 0) };
                    var stack = new StackPanel();
                    var frame = new Grid { Height = 54 };
                    frame.Children.Add(face);
                    stack.Children.Add(frame);
                    stack.Children.Add(text);
                    var tile = new Button { Content = stack, Width = 153, Height = 110, Margin = new Thickness(5), Padding = new Thickness(0), Background = Brushes.Black };
                    System.Windows.Automation.AutomationProperties.SetName(tile, p.Name + " look");
                    tile.Click += (s, e) => Change(() => S.Look = p.Look);
                    wrap.Children.Add(tile);
                }
            });
        }

        void PositionRow()
        {
            var spots = new System.Windows.Controls.Primitives.UniformGrid { Rows = 3, Columns = 3, Width = 126, Height = 84, HorizontalAlignment = HorizontalAlignment.Left };
            string[] rows = { "Top", "Middle", "Bottom" }, columns = { "left", "center", "right" };
            for (int i = 0; i < 9; i++)
            {
                int column = i % 3, row = i / 3;
                var b = new Button { Height = double.NaN, Margin = new Thickness(1.5), Padding = new Thickness(0), ToolTip = rows[row] + " " + columns[column] };
                System.Windows.Automation.AutomationProperties.SetName(b, rows[row] + " " + columns[column]);
                b.Click += (s, e) => _clock.DockTo(column, row);
                spots.Children.Add(b);
            }
            var arrows = new StackPanel { Orientation = Orientation.Horizontal };
            Action<string, string, int, int> arrow = (path, name, dx, dy) =>
            {
                var icon = new System.Windows.Shapes.Path { Data = Geometry.Parse(path), Stroke = (Brush)Application.Current.Resources["Ink"], StrokeThickness = 1.6 };
                var b = new Button { Content = icon, Width = 38, Margin = new Thickness(4, 0, 0, 0), Padding = new Thickness(0), ToolTip = name + ". Hold Shift for 10 pixels." };
                System.Windows.Automation.AutomationProperties.SetName(b, name);
                b.Click += (s, e) => { int step = Keyboard.Modifiers == ModifierKeys.Shift ? 10 : 1; _clock.Nudge(dx * step, dy * step); };
                arrows.Children.Add(b);
            };
            arrow("M5,0 L0,5 L5,10", "Move left", -1, 0);
            arrow("M0,0 L5,5 L0,10", "Move right", 1, 0);
            arrow("M0,5 L5,0 L10,5", "Move up", 0, -1);
            arrow("M0,0 L5,5 L10,0", "Move down", 0, 1);
            Row("Position", spots, arrows);
        }

        void CustomDate()
        {
            var box = new TextBox();
            Commit(box, text => { if (!ClockSettings.IsDateFormat(text)) return false; Change(() => S.DateFormat = text); return true; });
            _sync.Add(() => box.Text = S.DateFormat);
            Row("Custom format", box);
            Hint("d day, dddd weekday, MMMM month, yyyy year, as in MMMM d, yyyy");
        }

        void BuildThemes()
        {
            var combo = new ComboBox();
            var load = new Button { Content = "Load", Margin = new Thickness(8, 0, 0, 0) };
            var delete = new Button { Content = "Delete", Margin = new Thickness(8, 0, 0, 0) };
            var name = new TextBox();
            var save = new Button { Content = "Save", Margin = new Thickness(8, 0, 0, 0) };
            var note = new TextBlock { Style = Res("Hint"), Margin = new Thickness(0, 2, 0, 0), MinHeight = 20 };
            Action<string> fill = pick =>
            {
                var names = _app.Store.ThemeNames();
                combo.ItemsSource = names;
                combo.SelectedItem = pick != null && names.Contains(pick) ? pick : names.FirstOrDefault();
                combo.IsEnabled = load.IsEnabled = delete.IsEnabled = names.Count > 0;
            };
            load.Click += (s, e) =>
            {
                var look = _app.Store.LoadTheme((string)combo.SelectedItem);
                if (look == null) { note.Text = "That theme file could not be read."; return; }
                Change(() => S.Look = look);
                note.Text = "Loaded " + combo.SelectedItem + ".";
            };
            delete.Click += (s, e) =>
            {
                var n = (string)combo.SelectedItem;
                if (MessageBox.Show(this, "Delete the theme \"" + n + "\"? This cannot be undone.", "Delete theme", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;
                _app.Store.DeleteTheme(n);
                fill(null);
                note.Text = "Deleted " + n + ".";
            };
            save.Click += (s, e) =>
            {
                var n = SettingsStore.CleanThemeName(name.Text);
                if (n == "") { note.Text = "Type a name for the theme first."; name.Focus(); return; }
                if (_app.Store.ThemeExists(n) && MessageBox.Show(this, "Replace the theme \"" + n + "\"?", "Save theme", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return;
                _app.Store.SaveTheme(n, L);
                name.Text = "";
                fill(n);
                note.Text = "Saved " + n + " in " + _app.Store.Folder + "\\themes.";
            };

            Section("My themes");
            Row("Saved", combo, load, delete);
            Row("Save this look as", name, save);
            _panel.Children.Add(note);
            fill(null);
        }

        static IEnumerable<Choice> Layers()
        {
            yield return new Choice { Text = "Always on top", Value = Layer.Top };
            yield return new Choice { Text = "Normal window", Value = Layer.Normal };
            yield return new Choice { Text = "Behind other windows", Value = Layer.Bottom };
        }

        void CityRow()
        {
            List<Choice> all = null;
            var box = new SearchBox("City or time zone", "Nothing found. Try a larger city nearby, or the country.", typed =>
            {
                if (all == null) all = Zones().ToList();
                if (Cities.Plain(typed) == "") return all.ToArray();
                Func<Choice, int> rank = c =>
                {
                    var city = c.Value as City;
                    int r = Cities.Rank(typed, c.Text);
                    return r != 0 && city != null && city.Also != "" && Cities.Rank(typed, city.Also) == 0 ? 0 : r;
                };
                return (from c in all let r = rank(c) where r >= 0 orderby r select c).ToArray();
            });
            box.Picked += item =>
            {
                var v = ((Choice)item).Value;
                var city = v as City;
                Change(() =>
                {
                    S.City = city == null ? "" : city.Name;
                    S.TimeZoneId = city == null ? (string)v : city.Zone().Id;
                });
            };
            _sync.Add(() =>
            {
                var city = Cities.Find(S.City);
                box.Show(city != null ? city.ToString() : S.TimeZoneId == "" ? "Local time" : S.ResolveTimeZone().DisplayName);
            });
            Row("City or time zone", box);
        }

        static IEnumerable<Choice> Zones()
        {
            yield return new Choice { Text = "Local time", Value = "" };
            foreach (var c in Cities.All.Where(c => c.Zone() != null)) yield return new Choice { Text = c.ToString(), Value = c };
            foreach (var z in TimeZoneInfo.GetSystemTimeZones()) yield return new Choice { Text = z.DisplayName, Value = z.Id };
        }

        static IEnumerable<Choice> Weights()
        {
            yield return new Choice { Text = "Light", Value = 300 };
            yield return new Choice { Text = "Regular", Value = 400 };
            yield return new Choice { Text = "Semibold", Value = 600 };
            yield return new Choice { Text = "Bold", Value = 700 };
        }

        // Row builders

        static Style Res(string key) { return (Style)Application.Current.Resources[key]; }

        void Section(string text)
        {
            var t = new TextBlock { Text = text, Style = Res("Section") };
            if (_panel.Children.Count == 0) t.Margin = new Thickness(0, 0, 0, 8);
            _panel.Children.Add(t);
        }

        void Hint(string text) { _panel.Children.Add(new TextBlock { Text = text, Style = Res("Hint"), Margin = new Thickness(0, 0, 0, 6) }); }

        void Row(string label, FrameworkElement main, params FrameworkElement[] rest)
        {
            var g = new Grid { MinHeight = 46 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(LabelWidth) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new TextBlock { Text = label, Style = Res("Label") });
            System.Windows.Automation.AutomationProperties.SetName(main, label);
            main.VerticalAlignment = VerticalAlignment.Center;
            var d = new DockPanel();
            foreach (var r in rest.Reverse()) { DockPanel.SetDock(r, Dock.Right); r.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(r); }
            d.Children.Add(main);
            Grid.SetColumn(d, 1);
            g.Children.Add(d);
            _panel.Children.Add(g);
        }

        void Toggle(string label, Func<bool> get, Action<bool> set, Func<bool> enabled = null)
        {
            var c = new CheckBox();
            c.Checked += (s, e) => Change(() => set(true));
            c.Unchecked += (s, e) => Change(() => set(false));
            _sync.Add(() => { c.IsChecked = get(); c.IsEnabled = enabled == null || enabled(); });
            Row(label, c);
        }

        void Slide(string label, double min, double max, Func<double> get, Action<double> set)
        {
            var slider = new Slider { Minimum = min, Maximum = max, SmallChange = 0.01, LargeChange = 0.05 };
            var value = new TextBlock { Style = Res("Label"), Width = 54, TextAlignment = TextAlignment.Right };
            slider.ValueChanged += (s, e) => Change(() => set(Math.Round(slider.Value, 2)));
            _sync.Add(() => { slider.Value = get(); value.Text = Math.Round(get() * 100) + "%"; });
            Row(label, slider, value);
        }

        /// <summary>A list that is filled only when first opened: fonts are slow and heavy to load.</summary>
        void Pick(string label, Func<IEnumerable<Choice>> all, Func<object> get, Action<object> set)
        {
            var combo = new ComboBox();
            List<Choice> items = null;
            Action load = () => { if (items == null) items = all().ToList(); };
            Action show = () =>
            {
                var v = get();
                var one = items == null ? null : items.FirstOrDefault(i => Equals(i.Value, v));
                if (items != null && one != null) { if (combo.ItemsSource != items) combo.ItemsSource = items; combo.SelectedItem = one; return; }
                combo.ItemsSource = new[] { new Choice { Text = Describe(all, v), Value = v } };
                combo.SelectedIndex = 0;
            };
            combo.PreviewMouseLeftButtonDown += (s, e) => { load(); _syncing = true; show(); _syncing = false; };
            combo.PreviewKeyDown += (s, e) => { if (e.Key != Key.Tab) { load(); _syncing = true; show(); _syncing = false; } };
            combo.SelectionChanged += (s, e) => { var c = combo.SelectedItem as Choice; if (!_syncing && c != null) Change(() => set(c.Value)); };
            _sync.Add(show);
            Row(label, combo);
        }

        static string Describe(Func<IEnumerable<Choice>> all, object value)
        {
            var text = value as string;
            if (text != null && Array.IndexOf(ClockSettings.DateFormats, text) < 0) return text;
            var c = all().FirstOrDefault(i => Equals(i.Value, value));
            return c == null ? Convert.ToString(value, CultureInfo.CurrentCulture) : c.Text;
        }

        void Swatch(string label, Func<string> get, Action<string> set)
        {
            var box = new TextBox();
            var chip = new Button { Width = 54, Margin = new Thickness(8, 0, 0, 0), ToolTip = "Pick a color" };
            Commit(box, text => { Color c; if (!Hex.TryParse(text, out c)) return false; Change(() => set(Hex.ToHex(c))); return true; });
            chip.Click += (s, e) =>
            {
                var c = Hex.Parse(get());
                if (Win32.PickColor(new WindowInteropHelper(this).Handle, ref c)) Change(() => set(Hex.ToHex(c)));
            };
            _sync.Add(() => { box.Text = get(); chip.Background = new SolidColorBrush(Hex.Parse(get())); });
            Row(label, box, chip);
        }

        /// <summary>Applies a text box on Enter or when it loses focus. Bad input gets a red edge, then reverts.</summary>
        void Commit(TextBox box, Func<string, bool> apply)
        {
            var normal = (Brush)Application.Current.Resources["Edge"];
            Action<bool> run = leaving =>
            {
                if (_syncing) return;
                bool ok = apply(box.Text);
                box.BorderBrush = ok || leaving ? normal : Brushes.Tomato;
                if (!ok && leaving) Sync();
            };
            box.KeyDown += (s, e) => { if (e.Key == Key.Enter) { run(false); box.SelectAll(); } };
            box.LostKeyboardFocus += (s, e) => run(true);
        }
    }
}
