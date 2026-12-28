using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.Serialization;
using System.Windows.Media;

namespace DesktopClock.Core
{
    /// <summary>Everything about how a clock looks. This is what a saved custom theme contains.</summary>
    [DataContract]
    public sealed class ClockLook
    {
        [DataMember] public string ThemeId;
        [DataMember] public string FontFamily;
        [DataMember] public int FontWeight;
        [DataMember] public bool Italic;
        [DataMember] public string Effect;
        [DataMember] public double TextScale;
        [DataMember] public string TextColor;
        [DataMember] public string DetailColor;
        [DataMember] public string PlateColor;
        [DataMember] public double PlateBrightness;
        [DataMember] public double PlateOpacity;
        [DataMember] public double Opacity;

        /// <summary>None, Shadow, Outline (a contrasting edge) or Hollow (only the edges of the numerals).</summary>
        public static readonly string[] Effects = { "None", "Shadow", "Outline", "Hollow" };

        public ClockLook() { SetDefaults(); }

        [OnDeserializing] void OnDeserializing(StreamingContext c) { SetDefaults(); }

        void SetDefaults()
        {
            ThemeId = "glass";
            FontFamily = "Segoe UI";
            FontWeight = 400;
            Effect = Effects[0];
            TextScale = 1.0;
            TextColor = "#FFB7C5";
            DetailColor = "#FFDDE4";
            PlateColor = "#FFB7C5";
            PlateBrightness = 0.22;
            PlateOpacity = 1.0;
            Opacity = 1.0;
        }

        public ClockLook Clone() { return (ClockLook)MemberwiseClone(); }

        public void Sanitize()
        {
            var d = new ClockLook();
            if (string.IsNullOrWhiteSpace(ThemeId)) ThemeId = d.ThemeId;
            if (string.IsNullOrWhiteSpace(FontFamily)) FontFamily = d.FontFamily;
            FontWeight = Math.Max(100, Math.Min(900, FontWeight));
            if (Array.IndexOf(Effects, Effect) < 0) Effect = Effects[0];
            TextScale = Num.Clamp(TextScale, 0.6, 1.3, d.TextScale);
            PlateBrightness = Num.Clamp(PlateBrightness, 0, 1, d.PlateBrightness);
            PlateOpacity = Num.Clamp(PlateOpacity, 0, 1, d.PlateOpacity);
            Opacity = Num.Clamp(Opacity, 0.15, 1, d.Opacity);
            if (!Hex.IsValid(TextColor)) TextColor = d.TextColor;
            if (!Hex.IsValid(DetailColor)) DetailColor = d.DetailColor;
            if (!Hex.IsValid(PlateColor)) PlateColor = d.PlateColor;
        }
    }

    public enum Layer { Top, Normal, Bottom }

    /// <summary>TwoLines: the full time on one line, the full date below. Column: large hours and minutes, the rest beside them.</summary>
    public enum Arrangement { TwoLines, Column }

    public enum Align { Left, Center, Right }

    /// <summary>One clock on the desktop. Left and Top are physical pixels, Height is in DPI-independent units.</summary>
    [DataContract]
    public sealed class ClockSettings
    {
        public const double MinHeight = 24;
        public const double MaxHeight = 4320;

        [DataMember] public string Id;
        [DataMember] public ClockLook Look;
        [DataMember] public double Height;
        [DataMember] public bool HasPosition;
        [DataMember] public int Left;
        [DataMember] public int Top;
        [DataMember] public Layer Layer;
        [DataMember] public bool Hidden;
        [DataMember] public bool ClickThrough;
        [DataMember] public bool Locked;
        [DataMember] public bool FullScreen;
        [DataMember] public Arrangement Arrangement;
        [DataMember] public Align Align;
        [DataMember] public bool Use24Hour;
        [DataMember] public bool ShowSeconds;
        [DataMember] public bool ShowDay;
        [DataMember] public bool ShowDate;
        [DataMember] public string DateFormat;
        [DataMember] public string TimeZoneId;
        /// <summary>A name from Cities, or empty. When set, it decides the time zone, so the name shown is always the time shown.</summary>
        [DataMember] public string City;
        [DataMember] public bool ShowCity;

        public static readonly string[] DateFormats = { "MMMM d, yyyy", "d MMMM yyyy", "MMM d", "d MMM", "MM/dd/yyyy", "dd/MM/yyyy", "yyyy-MM-dd" };

        /// <summary>Any .NET date pattern is allowed, as long as it produces a short single line.</summary>
        public static bool IsDateFormat(string f)
        {
            if (string.IsNullOrWhiteSpace(f) || f.Length > 40) return false;
            try { var s = new DateTime(2026, 12, 28).ToString(f, CultureInfo.InvariantCulture); return s.Length <= 40 && s.IndexOf('\n') < 0; }
            catch (FormatException) { return false; }
        }

        public ClockSettings() { SetDefaults(); }

        [OnDeserializing] void OnDeserializing(StreamingContext c) { SetDefaults(); }

        void SetDefaults()
        {
            Id = Guid.NewGuid().ToString("N");
            Look = new ClockLook();
            Height = 220;
            Arrangement = Arrangement.TwoLines;
            Align = Align.Right;
            Layer = Layer.Top;
            Use24Hour = CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.IndexOf('H') >= 0;
            ShowSeconds = ShowDay = ShowDate = true;
            DateFormat = DateFormats[0];
            TimeZoneId = City = "";
            ShowCity = true;
        }

        public ClockSettings Clone()
        {
            var c = (ClockSettings)MemberwiseClone();
            c.Id = Guid.NewGuid().ToString("N");
            c.Look = Look.Clone();
            return c;
        }

        public void Sanitize()
        {
            if (string.IsNullOrEmpty(Id)) Id = Guid.NewGuid().ToString("N");
            if (Look == null) Look = new ClockLook();
            Look.Sanitize();
            Height = Num.Clamp(Height, MinHeight, MaxHeight, 220);
            if (!Enum.IsDefined(typeof(Arrangement), Arrangement)) Arrangement = Arrangement.TwoLines;
            if (!Enum.IsDefined(typeof(Align), Align)) Align = Align.Right;
            if (!Enum.IsDefined(typeof(Layer), Layer)) Layer = Layer.Top;
            if (!IsDateFormat(DateFormat)) DateFormat = DateFormats[0];
            if (TimeZoneId == null) TimeZoneId = "";
            if (Cities.Find(City) == null) City = "";
        }

        public TimeZoneInfo ResolveTimeZone()
        {
            var city = Cities.Find(City);
            var zone = city == null ? null : city.Zone();
            if (zone != null) return zone;
            if (string.IsNullOrEmpty(TimeZoneId)) return TimeZoneInfo.Local;
            try { return TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId); }
            catch (TimeZoneNotFoundException) { return TimeZoneInfo.Local; }
            catch (InvalidTimeZoneException) { return TimeZoneInfo.Local; }
        }
    }

    [DataContract]
    public sealed class AppSettings
    {
        [DataMember] public int Version = 1;
        [DataMember] public List<ClockSettings> Clocks = new List<ClockSettings>();

        public void Sanitize()
        {
            if (Clocks == null) Clocks = new List<ClockSettings>();
            Clocks.RemoveAll(c => c == null);
            foreach (var c in Clocks) c.Sanitize();
            if (Clocks.Count == 0) Clocks.Add(new ClockSettings());
        }
    }

    public static class Num
    {
        public static double Clamp(double v, double min, double max, double fallback)
        {
            if (double.IsNaN(v) || double.IsInfinity(v)) return fallback;
            return v < min ? min : v > max ? max : v;
        }
    }

    public static class Hex
    {
        public static bool IsValid(string hex) { Color c; return TryParse(hex, out c); }

        /// <summary>Accepts RRGGBB or RGB, with or without a leading #.</summary>
        public static bool TryParse(string hex, out Color color)
        {
            color = default(Color);
            if (hex == null) return false;
            hex = hex.Trim().TrimStart('#');
            if (hex.Length == 3) hex = "" + hex[0] + hex[0] + hex[1] + hex[1] + hex[2] + hex[2];
            int v;
            if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out v)) return false;
            color = Color.FromRgb((byte)(v >> 16), (byte)(v >> 8), (byte)v);
            return true;
        }

        public static Color Parse(string hex) { Color c; return TryParse(hex, out c) ? c : System.Windows.Media.Colors.White; }

        public static string ToHex(Color c) { return string.Format(CultureInfo.InvariantCulture, "#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B); }

        public static Color Alpha(Color c, double a) { return Color.FromArgb((byte)Math.Round(255 * Num.Clamp(a, 0, 1, 1)), c.R, c.G, c.B); }

        public static Color Scale(Color c, double k) { k = Num.Clamp(k, 0, 1, 1); return Color.FromRgb((byte)Math.Round(c.R * k), (byte)Math.Round(c.G * k), (byte)Math.Round(c.B * k)); }
    }
}
