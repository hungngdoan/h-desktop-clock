using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using DesktopClock.Core;

namespace DesktopClock.Rendering
{
    /// <summary>
    /// A clock face. To add one: implement this interface and list it in ThemeRegistry.
    /// Themes think in design units, where every face is 180 units tall, and convert with Face.
    /// The three layers are separate so that a tick repaints only the layer that changed.
    /// </summary>
    public interface IClockTheme
    {
        string Id { get; }
        string Name { get; }

        /// <summary>Ready-made looks. The first is the default, the second the recommended one.</summary>
        IList<Preset> Presets { get; }

        /// <summary>Size in design units. The height in DIPs is passed so a theme can simplify itself when tiny.</summary>
        Size Measure(ClockSettings settings, double heightDip, ClockReading now);

        void DrawPlate(DrawingContext dc, Face face);
        void DrawTime(DrawingContext dc, Face face, ClockReading now);
        void DrawDetail(DrawingContext dc, Face face, ClockReading now);
    }

    public sealed class Preset
    {
        public readonly string Name;
        readonly ClockLook _look;
        public Preset(string name, ClockLook look) { Name = name; _look = look; }
        public ClockLook Look { get { return _look.Clone(); } }
    }

    /// <summary>Where a clock is being drawn: maps design units to DIPs, and snaps to device pixels to stay sharp.</summary>
    public sealed class Face
    {
        public const double UnitHeight = 180;

        public readonly ClockSettings Settings;
        public readonly ClockReading Now;
        public readonly Size Units;
        public readonly double Scale, Dpi, HeightDip;
        readonly Point _origin;

        public Face(ClockSettings settings, IClockTheme theme, Point origin, double heightDip, double dpi, ClockReading now)
        {
            Settings = settings;
            Now = now;
            HeightDip = heightDip;
            Units = theme.Measure(settings, heightDip, now);
            Scale = heightDip / UnitHeight;
            Dpi = dpi;
            _origin = origin;
        }

        public ClockLook Look { get { return Settings.Look; } }
        public double X(double u) { return _origin.X + u * Scale; }
        public double Y(double u) { return _origin.Y + u * Scale; }
        public double SnapX(double u) { return Math.Round(X(u) * Dpi) / Dpi; }
        public double SnapY(double u) { return Math.Round(Y(u) * Dpi) / Dpi; }
        public double Pixel { get { return 1 / Dpi; } }
    }
}
