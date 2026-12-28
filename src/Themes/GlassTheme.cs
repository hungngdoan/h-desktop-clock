using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using DesktopClock.Core;
using DesktopClock.Rendering;

namespace DesktopClock.Themes
{
    /// <summary>A tinted glass slab with a bright rim and large numerals, in two layouts.</summary>
    public sealed class GlassTheme : IClockTheme
    {
        const double Mid = Face.UnitHeight / 2;
        /// <summary>Below this height the date would be too small to read, so only the time is shown, larger.</summary>
        const double CompactBelow = 84, LinesCompactBelow = 54;

        public string Id { get { return "glass"; } }
        public string Name { get { return "Glass"; } }

        static readonly Preset[] Looks =
        {
            new Preset("Default", new ClockLook()),
            // Heavier, larger and paler numerals on a darker slab: the easiest to read, above all on a black desktop.
            new Preset("Recommended", new ClockLook { FontWeight = 600, TextScale = 1.12, TextColor = "#FFCBD6", DetailColor = "#FFE9EE", PlateBrightness = 0.13 }),
            new Preset("Floating", new ClockLook { FontWeight = 600, TextScale = 1.15, PlateOpacity = 0 }),
            new Preset("Blossom", new ClockLook { FontWeight = 600, TextColor = "#5A1A2E", DetailColor = "#7A3148", PlateColor = "#FFC4D0", PlateBrightness = 1 }),
            new Preset("Night rose", new ClockLook { FontWeight = 600, TextColor = "#B9485F", DetailColor = "#8F3A4C", PlateColor = "#8A2A40", PlateBrightness = 0.12, Opacity = 0.9 }),
            new Preset("Gold leaf", new ClockLook { FontFamily = "Palatino Linotype", TextColor = "#F0CF8E", DetailColor = "#FBE9C6", PlateColor = "#E2B871", PlateBrightness = 0.16 }),
        };

        public IList<Preset> Presets { get { return Looks; } }

        /// <summary>All positions in design units, worked out once per redraw.</summary>
        struct Plan
        {
            public bool Compact, Column, Lines, DateLine;
            public string DateText;
            public double TimeTop, TimeX, DateX, DateBase, WordGap;
            public double Digit, Cell, Colon, Pad, TimeWidth, DividerX, ColumnX, ColumnWidth, Width, Radius, Seconds, Meridiem, Row;
        }

        static Plan MakePlan(ClockSettings s, double heightDip, ClockReading now)
        {
            if (s.Arrangement == Arrangement.TwoLines) return MakeLines(s, heightDip, now);
            var look = s.Look;
            double k = look.TextScale;
            var p = new Plan { Compact = heightDip < CompactBelow };
            p.Column = !p.Compact && (s.ShowSeconds || s.ShowDay || s.ShowDate || !s.Use24Hour || !string.IsNullOrEmpty(now.City));
            p.Digit = (p.Compact ? 124 : 114) * k;
            p.Pad = p.Compact ? 26 : 36;
            p.Radius = p.Compact ? 46 : 36;
            p.Cell = Numerals.For(look).CellWidth(p.Digit);
            p.Colon = p.Digit * 0.31;
            p.TimeWidth = p.Cell * 4 + p.Colon;
            p.Width = p.Pad * 2 + p.TimeWidth;
            p.Seconds = 44 * k;
            p.Meridiem = (s.ShowSeconds ? 20 : 27) * k;
            p.Row = 24 * k;
            if (!p.Column) return p;

            Func<string, int, double, double> w = (t, extra, em) => Text.Width(t, look, extra) * em;
            double top = s.ShowSeconds ? w("00", 0, p.Seconds) : 0;
            if (!s.Use24Hour) top += (s.ShowSeconds ? 7 * k : 0) + w("AM", 200, p.Meridiem);
            double day = 0, date = 0;
            var inv = CultureInfo.InvariantCulture;
            if (s.ShowDay) day = inv.DateTimeFormat.AbbreviatedDayNames.Max(d => w(WithCity(now.City, d), 200, p.Row));
            else if (!string.IsNullOrEmpty(now.City)) day = w(now.City, 200, p.Row);
            if (s.ShowDate) date = (from m in Enumerable.Range(1, 12) from d in Enumerable.Range(22, 7) select w(new DateTime(2028, m, d).ToString(s.DateFormat, inv), 0, p.Row)).Max();
            p.ColumnWidth = Math.Max(top, Math.Max(day, date));
            p.DividerX = p.Pad + p.TimeWidth + 20;
            p.ColumnX = p.DividerX + 22;
            p.Width = p.ColumnX + p.ColumnWidth + p.Pad - 4;
            return p;
        }

        /// <summary>The whole time on one line, the date on a second. The slab fits today's text exactly.</summary>
        static Plan MakeLines(ClockSettings s, double heightDip, ClockReading now)
        {
            var look = s.Look;
            var numerals = Numerals.For(look);
            double k = look.TextScale;
            var p = new Plan { Lines = true, Compact = heightDip < LinesCompactBelow };

            // A custom date format may already name the weekday.
            bool named = now.Date != "" && s.DateFormat.Contains("ddd");
            p.DateText = now.Day != "" && !named ? now.Day + (now.Date != "" ? ", " : "") + now.Date : now.Date;
            p.DateText = WithCity(now.City, p.DateText);
            p.DateLine = !p.Compact && p.DateText != "";
            if (p.DateLine) k = Math.Min(k, 1.22);
            p.Digit = (p.DateLine ? 75 : p.Compact ? 118 : 108) * k;
            p.Pad = p.Compact ? 26 : 34;
            p.Radius = p.Compact ? 46 : 36;
            p.Cell = numerals.CellWidth(p.Digit);
            p.Colon = p.Digit * 0.31;
            p.WordGap = p.Digit * 0.30;
            p.Row = 44 * k;

            double left = numerals.GapBefore(now.Hour[0] - '0', p.Digit), right;
            double digits = p.Cell * (now.Hour.Length + 2) + p.Colon;
            if (now.Second != "") digits += p.Cell * 2 + p.Colon;
            if (now.Meridiem != "") right = digits + p.WordGap + Text.Ink(now.Meridiem, look, 0).Width * numerals.EmFor(p.Digit);
            else right = digits - numerals.GapAfter(0, p.Digit);
            double time = right - left, inner = time;
            Rect ink = Rect.Empty;
            if (p.DateLine)
            {
                ink = Text.Ink(p.DateText, look, 0);
                inner = Math.Max(inner, ink.Width * p.Row);
            }
            p.Width = inner + p.Pad * 2;
            double side = s.Align == Align.Left ? 0 : s.Align == Align.Center ? 0.5 : 1;
            p.TimeX = p.Pad + (inner - time) * side - left;
            p.TimeTop = Mid - p.Digit / 2;
            if (p.DateLine)
            {
                double cap = p.Row * 0.7, gap = 22 * k;
                p.DateX = p.Pad + (inner - ink.Width * p.Row) * side - ink.Left * p.Row;
                p.TimeTop = (Face.UnitHeight - p.Digit - gap - cap) / 2 - 1.5;
                p.DateBase = p.TimeTop + p.Digit + gap + cap;
            }
            return p;
        }

        static string WithCity(string city, string text) { return string.IsNullOrEmpty(city) ? text : text == "" ? city : city + " \u00B7 " + text; }

        public Size Measure(ClockSettings s, double heightDip, ClockReading now) { return new Size(MakePlan(s, heightDip, now).Width, Face.UnitHeight); }

        public void DrawPlate(DrawingContext dc, Face f)
        {
            var look = f.Look;
            var p = MakePlan(f.Settings, f.HeightDip, f.Now);
            var tint = Hex.Parse(look.PlateColor);
            double b = look.PlateBrightness, a = look.PlateOpacity, w = p.Width, h = Face.UnitHeight, r = p.Radius * f.Scale;
            var slab = new Rect(f.X(0), f.Y(0), w * f.Scale, h * f.Scale);

            // A layered window ignores the mouse where it is fully transparent, so an invisible plate keeps a trace of alpha.
            double trace = Math.Min(1, 1.6 / 255 / look.Opacity);
            dc.DrawRoundedRectangle(Solid(Hex.Alpha(System.Windows.Media.Colors.Black, trace)), null, slab, r, r);

            if (a > 0)
            {
                // Dark glass has a deep middle; bright glass is close to even, or it would look dirty.
                double mid = b * (0.5 + 0.44 * b * b), end = b * (0.71 + 0.25 * b * b);
                dc.DrawRoundedRectangle(Linear(slab.TopLeft, slab.BottomRight,
                    Hex.Alpha(Hex.Scale(tint, b), a), 0, Hex.Alpha(Hex.Scale(tint, mid), a), 0.5, Hex.Alpha(Hex.Scale(tint, end), a), 1), null, slab, r, r);
                double glow = Math.Min(0.35, b * 0.9) * a;
                var g = new RadialGradientBrush(Hex.Alpha(tint, glow), Hex.Alpha(tint, 0)) { MappingMode = BrushMappingMode.Absolute, RadiusX = 330 * f.Scale, RadiusY = 330 * f.Scale, Center = new Point(f.X(70), f.Y(-30)) };
                g.GradientOrigin = g.Center;
                g.Freeze();
                dc.DrawRoundedRectangle(g, null, slab, r, r);

                var white = System.Windows.Media.Colors.White;
                double line = Math.Max(1.2 * f.Scale, f.Pixel);
                Stroke(dc, slab, r, line / 2, line, Linear(slab.TopLeft, slab.BottomRight,
                    Hex.Alpha(white, 0.95 * a), 0, Hex.Alpha(white, 0.28 * a), 0.28, Hex.Alpha(white, 0.12 * a), 0.68, Hex.Alpha(white, 0.62 * a), 1));
                if (!p.Compact)
                    Stroke(dc, slab, r, 3.4 * f.Scale, 4 * f.Scale, Linear(slab.TopLeft, slab.BottomLeft,
                        Hex.Alpha(white, 0.16 * a), 0, Hex.Alpha(white, 0), 0.4, Hex.Alpha(white, 0.07 * a), 1));
            }

            if (p.Column)
            {
                double x = f.SnapX(p.DividerX), top = f.SnapY(Mid - p.Digit / 2), bottom = f.SnapY(Mid + p.Digit / 2);
                dc.DrawRectangle(Solid(Hex.Alpha(Hex.Parse(look.TextColor), 0.38)), null, new Rect(x, top, Math.Max(f.Pixel, Math.Round(f.Scale * f.Dpi) / f.Dpi), bottom - top));
            }
        }

        /// <summary>Small clocks get slightly heavier strokes, as printed small type does.</summary>
        static Pen Thicken(Face f, double digitPixels, Brush brush)
        {
            double t = Num.Clamp((63 - digitPixels) / 38, 0, 1, 0) * 0.032 * digitPixels;
            return t > 0 ? Line(brush, t) : null;
        }

        static void Colon(DrawingContext dc, Face f, Plan p, double centerX, double middle, Brush fill, Pen outline)
        {
            double dot = Math.Max(p.Digit * 0.062 * f.Scale, f.Pixel * 0.9), spread = p.Digit * 0.215;
            dc.DrawEllipse(fill, outline, new Point(f.X(centerX), f.Y(middle - spread)), dot, dot);
            dc.DrawEllipse(fill, outline, new Point(f.X(centerX), f.Y(middle + spread)), dot, dot);
        }

        /// <summary>Draws digits and colons left to right in even cells and returns where the next character starts.</summary>
        static double Run(DrawingContext dc, Face f, Plan p, string text, double x)
        {
            var numerals = Numerals.For(f.Look);
            var brush = Solid(Hex.Parse(f.Look.TextColor));
            double top = f.SnapY(p.TimeTop), height = f.SnapY(p.TimeTop + p.Digit) - top, end = x;
            Action<Brush, Pen> paint = (fill, outline) =>
            {
                double at = x;
                foreach (char c in text)
                {
                    if (c == ':') { Colon(dc, f, p, at + p.Colon / 2, p.TimeTop + p.Digit / 2, fill, outline); at += p.Colon; }
                    else { numerals.Draw(dc, c - '0', f.X(at), top, p.Cell * f.Scale, height, fill, outline); at += p.Cell; }
                }
                end = at;
            };
            Halo(f, height, paint);
            Paint(dc, f, height, brush, Thicken(f, height, brush), paint);
            return end;
        }

        /// <summary>The seconds, AM or PM at full size, and the date line.</summary>
        static void DrawLinesDetail(DrawingContext dc, Face f, Plan p, ClockReading now)
        {
            var look = f.Look;
            double x = p.TimeX + p.Cell * (now.Hour.Length + 2) + p.Colon;
            if (now.Second != "") x = Run(dc, f, p, ":" + now.Second, x);
            if (now.Meridiem != "")
            {
                var brush = Solid(Hex.Parse(look.TextColor));
                double top = f.SnapY(p.TimeTop), height = f.SnapY(p.TimeTop + p.Digit) - top, em = Numerals.For(look).EmFor(height);
                var t = Text.Format(now.Meridiem, Text.Face(look, 0), em, brush, f.Dpi);
                double baseline = Math.Round((top + Numerals.For(look).BaselineFor(height)) * f.Dpi) / f.Dpi;
                var g = t.BuildGeometry(new Point(f.X(x + p.WordGap) - Text.Ink(now.Meridiem, look, 0).Left * em, baseline - t.Baseline));
                Action<Brush, Pen> paint = (fill, outline) => dc.DrawGeometry(fill, outline, g);
                Halo(f, height, paint);
                Paint(dc, f, height, brush, Thicken(f, height, brush), paint);
            }
            if (p.DateLine) Label(dc, f, p.DateText, p.DateX, p.DateBase, p.Row, 0, Solid(Hex.Parse(look.DetailColor)));
        }

        public void DrawTime(DrawingContext dc, Face f, ClockReading now)
        {
            var p = MakePlan(f.Settings, f.HeightDip, f.Now);
            if (p.Lines) { Run(dc, f, p, now.Hour + ":" + now.Minute, p.TimeX); return; }
            var numerals = Numerals.For(f.Look);
            var brush = Solid(Hex.Parse(f.Look.TextColor));

            // Snapping both edges to whole pixels keeps horizontals crisp.
            double top = f.SnapY(Mid - p.Digit / 2), height = f.SnapY(Mid + p.Digit / 2) - top, cell = p.Cell * f.Scale;
            var pen = Thicken(f, height, brush);

            int lead = now.Hour[0] - '0';
            double x = p.Pad;
            if (now.Hour.Length == 1) x += p.Cell / 2 - numerals.LeadingGap(lead, p.Digit) / 2;
            else x -= numerals.LeadingGap(lead, p.Digit) / 2;

            var at = new double[4];
            for (int i = 0; i < 4; i++) at[i] = f.X(x + p.Cell * (i - (2 - now.Hour.Length)) + (i > 1 ? p.Colon : 0));
            double colonX = x + p.Cell * now.Hour.Length + p.Colon / 2;
            var text = now.Hour.PadLeft(2) + now.Minute;

            Action<Brush, Pen> paint = (fill, outline) =>
            {
                for (int i = 0; i < 4; i++)
                    if (text[i] != ' ') numerals.Draw(dc, text[i] - '0', at[i], top, cell, height, fill, outline);
                Colon(dc, f, p, colonX, Mid, fill, outline);
            };
            Halo(f, height, paint);
            Paint(dc, f, height, brush, pen, paint);
        }

        public void DrawDetail(DrawingContext dc, Face f, ClockReading now)
        {
            var p = MakePlan(f.Settings, f.HeightDip, f.Now);
            if (p.Lines) { DrawLinesDetail(dc, f, p, now); return; }
            if (!p.Column) return;
            var main = Solid(Hex.Parse(f.Look.TextColor));
            var soft = Solid(Hex.Parse(f.Look.DetailColor));
            double k = f.Look.TextScale, bottom = Mid + p.Digit / 2, x = p.ColumnX;
            var day = WithCity(now.City, now.Day);
            bool rows = day != "" || now.Date != "";

            string head = now.Second != "" ? now.Second : now.Meridiem;
            if (head != "")
            {
                double em = now.Second != "" ? p.Seconds : p.Meridiem;
                int extra = now.Second != "" ? 0 : 200;
                double baseline = rows ? Mid - p.Digit / 2 + em * 0.71 : bottom;
                Label(dc, f, head, x, baseline, em, extra, main);
                if (now.Second != "" && now.Meridiem != "")
                    Label(dc, f, now.Meridiem, x + Text.Width("00", f.Look, 0) * em + 7 * k, baseline, p.Meridiem, 200, soft);
            }
            if (now.Date != "") Label(dc, f, now.Date, x, bottom, p.Row, 0, soft);
            if (day != "") Label(dc, f, day, x, now.Date != "" ? bottom - p.Row * 1.28 : bottom, p.Row, 200, main);
        }

        static void Label(DrawingContext dc, Face f, string s, double x, double baseline, double em, int extraWeight, Brush brush)
        {
            var t = Text.Format(s, Text.Face(f.Look, extraWeight), em * f.Scale, brush, f.Dpi);
            var at = new Point(f.X(x), f.SnapY(baseline) - t.Baseline);
            bool effect = f.Look.Effect == "Shadow" || f.Look.Effect == "Outline";
            if (f.Look.PlateOpacity >= 0.75 && !effect) { dc.DrawText(t, at); return; }
            var g = t.BuildGeometry(at);
            Action<Brush, Pen> paint = (fill, outline) => dc.DrawGeometry(fill, outline, g);
            Halo(f, em * f.Scale * 1.6, paint);
            if (effect) Paint(dc, f, em * f.Scale, brush, null, paint);
            else dc.DrawText(t, at);
        }

        /// <summary>Draws text with the chosen effect.</summary>
        static void Paint(DrawingContext dc, Face f, double size, Brush brush, Pen pen, Action<Brush, Pen> paint)
        {
            if (f.Look.Effect == "Hollow") { paint(null, Line(brush, Math.Max(size * 0.03, f.Pixel * 1.2))); return; }
            if (f.Look.Effect == "Shadow")
            {
                for (int i = 1; i <= 3; i++)
                {
                    dc.PushTransform(new TranslateTransform(size * 0.012 * i, size * 0.018 * i));
                    var b = Solid(Hex.Alpha(System.Windows.Media.Colors.Black, 0.3));
                    paint(b, Line(b, size * 0.012 * i));
                    dc.Pop();
                }
            }
            if (f.Look.Effect == "Outline")
            {
                var c = Hex.Parse(f.Look.TextColor);
                bool light = c.R * 0.299 + c.G * 0.587 + c.B * 0.114 > 128;
                var edge = Solid(light ? System.Windows.Media.Colors.Black : System.Windows.Media.Colors.White);
                paint(edge, Line(edge, Math.Max(size * 0.07, f.Pixel * 2)));
            }
            paint(brush, pen);
        }

        /// <summary>A soft dark edge that fades in as the plate fades out, so the text stays readable on any wallpaper.</summary>
        static void Halo(Face f, double size, Action<Brush, Pen> paint)
        {
            double need = (0.75 - f.Look.PlateOpacity) / 0.75;
            if (need <= 0) return;
            for (int i = 3; i >= 1; i--)
            {
                var b = Solid(Hex.Alpha(System.Windows.Media.Colors.Black, 0.16 * need));
                paint(b, Line(b, size * 0.028 * i));
            }
        }

        static void Stroke(DrawingContext dc, Rect slab, double r, double inset, double width, Brush brush)
        {
            var rect = slab;
            rect.Inflate(-inset, -inset);
            dc.DrawRoundedRectangle(null, Line(brush, width), rect, r - inset, r - inset);
        }

        static Pen Line(Brush b, double width)
        {
            var p = new Pen(b, width) { LineJoin = PenLineJoin.Round };
            p.Freeze();
            return p;
        }

        static Brush Solid(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

        static Brush Linear(Point from, Point to, params object[] stops)
        {
            var b = new LinearGradientBrush { MappingMode = BrushMappingMode.Absolute, StartPoint = from, EndPoint = to };
            for (int i = 0; i < stops.Length; i += 2) b.GradientStops.Add(new GradientStop((Color)stops[i], Convert.ToDouble(stops[i + 1])));
            b.Freeze();
            return b;
        }
    }
}
