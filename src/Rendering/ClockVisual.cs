using System;
using System.Windows;
using System.Windows.Media;
using DesktopClock.Core;
using DesktopClock.Themes;

namespace DesktopClock.Rendering
{
    /// <summary>Hosts the three layers of a face and repaints only what changed.</summary>
    public sealed class ClockVisual : FrameworkElement
    {
        readonly DrawingVisual _plate = new DrawingVisual(), _time = new DrawingVisual(), _detail = new DrawingVisual();
        readonly VisualCollection _children;
        ClockSettings _settings;
        ClockReading _reading;
        Face _face;

        public ClockVisual(ClockSettings settings, ClockReading reading)
        {
            _children = new VisualCollection(this) { _plate, _time, _detail };
            _settings = settings;
            _reading = reading;
            SizeChanged += (s, e) => Redraw();
        }

        public bool FullScreen { get; set; }

        protected override int VisualChildrenCount { get { return _children.Count; } }
        protected override Visual GetVisualChild(int i) { return _children[i]; }
        protected override HitTestResult HitTestCore(PointHitTestParameters p) { return new PointHitTestResult(this, p.HitPoint); }

        protected override void OnDpiChanged(DpiScale o, DpiScale n) { base.OnDpiChanged(o, n); Redraw(); }

        public void Tick(ClockReading r)
        {
            bool time = !r.SameTime(_reading), detail = !r.SameDetail(_reading);
            _reading = r;
            if (_face == null) return;
            if (time) DrawTime();
            if (detail) DrawDetail();
        }

        public void Redraw()
        {
            if (ActualWidth < 1 || ActualHeight < 1) return;
            var theme = ThemeRegistry.Get(_settings.Look.ThemeId);
            double height = ActualHeight;
            var origin = new Point();
            if (FullScreen)
            {
                var u = theme.Measure(_settings, 1000, _reading);
                height = Math.Min(ActualHeight * 0.72, ActualWidth * 0.86 * u.Height / u.Width);
                origin = new Point((ActualWidth - height * u.Width / u.Height) / 2, (ActualHeight - height) / 2);
            }
            _face = new Face(_settings, theme, origin, height, VisualTreeHelper.GetDpi(this).DpiScaleY, _reading);
            using (var dc = _plate.RenderOpen())
            {
                if (FullScreen) dc.DrawRectangle(Brushes.Black, null, new Rect(RenderSize));
                theme.DrawPlate(dc, _face);
            }
            DrawTime();
            DrawDetail();
        }

        void DrawTime() { using (var dc = _time.RenderOpen()) ThemeRegistry.Get(_settings.Look.ThemeId).DrawTime(dc, _face, _reading); }
        void DrawDetail() { using (var dc = _detail.RenderOpen()) ThemeRegistry.Get(_settings.Look.ThemeId).DrawDetail(dc, _face, _reading); }
    }
}
