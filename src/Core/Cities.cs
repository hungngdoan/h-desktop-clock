using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace DesktopClock.Core
{
    public sealed class City
    {
        public string Name, Country;
        /// <summary>Another name people may type, or empty.</summary>
        public string Also;
        internal string[] ZoneIds;

        public override string ToString() { return Name + ", " + Country; }

        /// <summary>This city's time zone, or null if this copy of Windows has none of its ids.</summary>
        public TimeZoneInfo Zone()
        {
            foreach (var id in ZoneIds)
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }
            return null;
        }
    }

    /// <summary>Major cities and the Windows time zone each one uses. Daylight saving comes from Windows, so its updates apply here too.</summary>
    public static class Cities
    {
        // To add a city, put it on the line of its zone. A second name to search by goes after a slash. Where a newer zone id may be missing from an older Windows, the next id is used.
        static readonly string[] Table =
        {
            "Hawaiian Standard Time: Honolulu, USA",
            "Alaskan Standard Time: Anchorage, USA",
            "Pacific Standard Time: Las Vegas, USA; Los Angeles, USA; San Diego, USA; San Francisco, USA; Seattle, USA",
            "British Columbia Standard Time|Pacific Standard Time: Vancouver, Canada",
            "US Mountain Standard Time: Phoenix, USA",
            "Mountain Standard Time: Denver, USA",
            "Alberta Standard Time|Mountain Standard Time: Calgary, Canada",
            "Central Standard Time: Austin, USA; Chicago, USA; Dallas, USA; Houston, USA",
            "Central Standard Time (Mexico): Mexico City, Mexico",
            "Eastern Standard Time: Atlanta, USA; Boston, USA; Miami, USA; Montreal, Canada; New York, USA; Philadelphia, USA; Toronto, Canada; Washington DC, USA",
            "Cuba Standard Time: Havana, Cuba",
            "SA Pacific Standard Time: Bogota, Colombia; Lima, Peru",
            "Venezuela Standard Time: Caracas, Venezuela",
            "Pacific SA Standard Time: Santiago, Chile",
            "Argentina Standard Time: Buenos Aires, Argentina",
            "E. South America Standard Time: Rio de Janeiro, Brazil; Sao Paulo, Brazil",
            "Greenwich Standard Time: Accra, Ghana; Reykjavik, Iceland",
            "GMT Standard Time: Dublin, Ireland; Edinburgh, UK; Lisbon, Portugal; London, UK; Manchester, UK",
            "Morocco Standard Time: Casablanca, Morocco",
            "W. Central Africa Standard Time: Algiers, Algeria; Lagos, Nigeria",
            "W. Europe Standard Time: Amsterdam, Netherlands; Berlin, Germany; Frankfurt, Germany; Geneva, Switzerland; Milan, Italy; Munich, Germany; Oslo, Norway; Rome, Italy; Stockholm, Sweden; Vienna, Austria; Zurich, Switzerland",
            "Romance Standard Time: Barcelona, Spain; Brussels, Belgium; Copenhagen, Denmark; Madrid, Spain; Paris, France",
            "Central Europe Standard Time: Budapest, Hungary; Prague, Czechia",
            "Central European Standard Time: Warsaw, Poland",
            "GTB Standard Time: Athens, Greece; Bucharest, Romania",
            "FLE Standard Time: Helsinki, Finland; Kyiv, Ukraine",
            "Egypt Standard Time: Cairo, Egypt",
            "Middle East Standard Time: Beirut, Lebanon",
            "Israel Standard Time: Jerusalem, Israel; Tel Aviv, Israel",
            "South Africa Standard Time: Cape Town, South Africa; Johannesburg, South Africa",
            "Turkey Standard Time: Istanbul, Turkey",
            "Russian Standard Time: Moscow, Russia",
            "Arabic Standard Time: Baghdad, Iraq",
            "Arab Standard Time: Doha, Qatar; Riyadh, Saudi Arabia",
            "E. Africa Standard Time: Addis Ababa, Ethiopia; Nairobi, Kenya",
            "Iran Standard Time: Tehran, Iran",
            "Arabian Standard Time: Abu Dhabi, UAE; Dubai, UAE",
            "Azerbaijan Standard Time: Baku, Azerbaijan",
            "Afghanistan Standard Time: Kabul, Afghanistan",
            "Pakistan Standard Time: Karachi, Pakistan; Lahore, Pakistan",
            "West Asia Standard Time: Tashkent, Uzbekistan",
            "India Standard Time: Bangalore, India; Delhi, India; Kolkata, India; Mumbai, India",
            "Sri Lanka Standard Time: Colombo, Sri Lanka",
            "Nepal Standard Time: Kathmandu, Nepal",
            "Bangladesh Standard Time: Dhaka, Bangladesh",
            "Myanmar Standard Time: Yangon, Myanmar",
            "SE Asia Standard Time: Bangkok, Thailand; Da Nang, Vietnam; Hanoi, Vietnam; Ho Chi Minh City/Saigon, Vietnam; Jakarta, Indonesia; Phnom Penh, Cambodia; Vientiane, Laos",
            "China Standard Time: Beijing, China; Guangzhou, China; Hong Kong, China; Shanghai, China; Shenzhen, China",
            "Singapore Standard Time: Kuala Lumpur, Malaysia; Manila, Philippines; Singapore, Singapore",
            "Taipei Standard Time: Taipei, Taiwan",
            "W. Australia Standard Time: Perth, Australia",
            "Korea Standard Time: Busan, South Korea; Seoul, South Korea",
            "Tokyo Standard Time: Osaka, Japan; Tokyo, Japan",
            "E. Australia Standard Time: Brisbane, Australia",
            "AUS Eastern Standard Time: Melbourne, Australia; Sydney, Australia",
            "New Zealand Standard Time: Auckland, New Zealand; Wellington, New Zealand",
        };

        static List<City> _all;

        /// <summary>Every city, in alphabetical order.</summary>
        public static IList<City> All
        {
            get
            {
                if (_all == null)
                    _all = (from line in Table
                            let zone = line.Split(new[] { ": " }, StringSplitOptions.None)
                            from place in zone[1].Split(';')
                            let part = place.Split(',')
                            let names = part[0].Split('/')
                            select new City { Name = names[0].Trim(), Also = names.Length > 1 ? names[1].Trim() : "", Country = part[1].Trim(), ZoneIds = zone[0].Split('|') }).OrderBy(c => c.Name, StringComparer.Ordinal).ToList();
                return _all;
            }
        }

        /// <summary>Lower case letters and digits only, without accents, so that "Hà Nội", "ha noi" and "Hanoi" are the same.</summary>
        public static string Plain(string text)
        {
            var b = new StringBuilder();
            foreach (char c in text.Normalize(NormalizationForm.FormD))
                if (c == '\u0111' || c == '\u0110') b.Append('d');
                else if (char.IsLetterOrDigit(c)) b.Append(char.ToLowerInvariant(c));
            return b.ToString();
        }

        /// <summary>How well typed text matches: 0 when text starts with it, 1 when a later word does, 2 when it is inside a word, -1 when it is absent.</summary>
        public static int Rank(string typed, string text)
        {
            typed = Plain(typed);
            if (Plain(text).StartsWith(typed, StringComparison.Ordinal)) return 0;
            for (int i = 1; i < text.Length; i++)
                if (char.IsLetterOrDigit(text[i]) && !char.IsLetterOrDigit(text[i - 1]) && Plain(text.Substring(i)).StartsWith(typed, StringComparison.Ordinal)) return 1;
            return Plain(text).IndexOf(typed, StringComparison.Ordinal) >= 0 ? 2 : -1;
        }

        public static City Find(string name) { return string.IsNullOrEmpty(name) ? null : All.FirstOrDefault(c => c.Name == name); }
    }
}
