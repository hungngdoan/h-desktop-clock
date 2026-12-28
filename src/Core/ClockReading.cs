using System;
using System.Globalization;

namespace DesktopClock.Core
{
    /// <summary>The strings a clock face shows for one moment, already formatted for the clock's options.</summary>
    public struct ClockReading
    {
        public string Hour, Minute, Second, Meridiem, Day, Date, City;

        public static ClockReading Create(DateTime utc, ClockSettings s, TimeZoneInfo zone)
        {
            var t = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
            var inv = CultureInfo.InvariantCulture;
            int h12 = t.Hour % 12 == 0 ? 12 : t.Hour % 12;
            return new ClockReading
            {
                Hour = s.Use24Hour ? t.Hour.ToString("00", inv) : h12.ToString(inv),
                Minute = t.Minute.ToString("00", inv),
                Second = s.ShowSeconds ? t.Second.ToString("00", inv) : "",
                Meridiem = s.Use24Hour ? "" : t.Hour < 12 ? "AM" : "PM",
                Day = s.ShowDay ? t.ToString(s.Arrangement == Arrangement.TwoLines ? "dddd" : "ddd", inv) : "",
                Date = s.ShowDate ? t.ToString(s.DateFormat, inv) : "",
                City = s.ShowCity ? s.City : ""
            };
        }

        /// <summary>False when the clock's own width may need to change: a new date or city, or an hour with more digits.</summary>
        public bool SameShape(ClockReading o) { return Hour.Length == o.Hour.Length && Day == o.Day && Date == o.Date && City == o.City; }

        public static ClockReading Now(ClockSettings s) { return Create(DateTime.UtcNow, s, s.ResolveTimeZone()); }

        public bool SameTime(ClockReading o) { return Hour == o.Hour && Minute == o.Minute; }

        public bool SameDetail(ClockReading o) { return Second == o.Second && Meridiem == o.Meridiem && Day == o.Day && Date == o.Date && City == o.City; }
    }
}
