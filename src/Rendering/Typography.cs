using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using DesktopClock.Core;

namespace DesktopClock.Rendering
{
    /// <summary>
    /// The ten digits of a font as cached outlines, each centred in a cell of equal width so the time never jitters.
    /// Sizing is by visible digit height, so every font fills the clock equally.
    /// </summary>
    public sealed class Numerals
    {
        const double Em = 100;
        static readonly Dictionary<string, Numerals> Cache = new Dictionary<string, Numerals>();

        readonly Geometry[] _digits = new Geometry[10];
        readonly double[] _shift = new double[10];
        readonly Rect[] _ink = new Rect[10];
        readonly double _top, _height, _cell, _baseline;

        public static Numerals For(ClockLook look)
        {
            var key = Text.Key(look, 0);
            Numerals n;
            if (Cache.TryGetValue(key, out n)) return n;
            if (Cache.Count > 12) Cache.Clear();
            return Cache[key] = new Numerals(Text.Face(look, 0));
        }

        Numerals(Typeface face)
        {
            var all = Rect.Empty;
            var advance = new double[10];
            for (int i = 0; i < 10; i++)
            {
                var t = Text.Format(i.ToString(CultureInfo.InvariantCulture), face, Em, Brushes.Black, 1);
                var g = t.BuildGeometry(new Point(0, 0));
                g.Freeze();
                _digits[i] = g;
                _ink[i] = g.Bounds;
                advance[i] = t.WidthIncludingTrailingWhitespace;
                _cell = Math.Max(_cell, advance[i]);
                _baseline = t.Baseline;
                all.Union(g.Bounds);
            }
            for (int i = 0; i < 10; i++) _shift[i] = (_cell - advance[i]) / 2;

            _top = all.Top;
            _height = all.Height;
        }

        public double CellWidth(double digitHeight) { return _cell * digitHeight / _height; }

        /// <summary>The font size at which digits are this tall, so words can match them.</summary>
        public double EmFor(double digitHeight) { return digitHeight * Em / _height; }

        /// <summary>From the top of the digits to the line they stand on.</summary>
        public double BaselineFor(double digitHeight) { return (_baseline - _top) * digitHeight / _height; }

        /// <summary>Empty space inside a digit's cell, before and after its ink.</summary>
        public double GapBefore(int digit, double digitHeight) { return (_shift[digit] + _ink[digit].Left) * digitHeight / _height; }
        public double GapAfter(int digit, double digitHeight) { return (_cell - _shift[digit] - _ink[digit].Right) * digitHeight / _height; }

        /// <summary>How much further in than a zero this digit's ink starts. Used to centre a time that begins with a 1.</summary>
        public double LeadingGap(int digit, double digitHeight)
        {
            return (_shift[digit] + _ink[digit].Left - _shift[0] - _ink[0].Left) * digitHeight / _height;
        }

        public void Draw(DrawingContext dc, int digit, double x, double top, double width, double height, Brush brush, Pen pen)
        {
            double sx = width / _cell, sy = height / _height;
            var m = new Matrix(sx, 0, 0, sy, x + _shift[digit] * sx, top - _top * sy);
            if (pen != null) { pen = pen.Clone(); pen.Thickness /= sy; pen.Freeze(); }
            var t = new MatrixTransform(m);
            t.Freeze();
            dc.PushTransform(t);
            dc.DrawGeometry(brush, pen, _digits[digit]);
            dc.Pop();
        }
    }

    public static class Text
    {
        static readonly Dictionary<string, double> Widths = new Dictionary<string, double>();
        static readonly Dictionary<string, Rect> Inks = new Dictionary<string, Rect>();

        public static string Key(ClockLook look, int extraWeight) { return look.FontFamily + "|" + (look.FontWeight + extraWeight) + (look.Italic ? "i" : ""); }

        public static Typeface Face(ClockLook look, int extraWeight)
        {
            return new Typeface(new FontFamily(look.FontFamily + ", Segoe UI"), look.Italic ? FontStyles.Italic : FontStyles.Normal, FontWeight.FromOpenTypeWeight(Math.Max(look.FontWeight, Math.Min(700, look.FontWeight + extraWeight))), FontStretches.Normal);
        }

        public static FormattedText Format(string s, Typeface face, double em, Brush brush, double dpi)
        {
            return new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, em, brush, dpi);
        }

        /// <summary>Where a string's visible ink starts and ends, per unit of font size. Edges align by ink, not by letter spacing.</summary>
        public static Rect Ink(string s, ClockLook look, int extraWeight)
        {
            var key = Key(look, extraWeight) + "|" + s;
            Rect r;
            if (Inks.TryGetValue(key, out r)) return r;
            if (Inks.Count > 200) Inks.Clear();
            r = Format(s, Face(look, extraWeight), 100, Brushes.Black, 1).BuildGeometry(new Point()).Bounds;
            r.Scale(0.01, 0.01);
            return Inks[key] = r;
        }

        /// <summary>Width of a string at 1 unit per em, cached because layout runs on every step of a resize drag.</summary>
        public static double Width(string s, ClockLook look, int extraWeight)
        {
            var key = Key(look, extraWeight) + "|" + s;
            double w;
            if (Widths.TryGetValue(key, out w)) return w;
            if (Widths.Count > 2000) Widths.Clear();
            return Widths[key] = Format(s, Face(look, extraWeight), 100, Brushes.Black, 1).WidthIncludingTrailingWhitespace / 100;
        }
    }
}
