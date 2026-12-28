using System.Collections.Generic;
using System.Linq;
using DesktopClock.Rendering;

namespace DesktopClock.Themes
{
    /// <summary>Every built-in face. Adding a theme means adding its class here; nothing else needs to change.</summary>
    public static class ThemeRegistry
    {
        public static readonly IList<IClockTheme> All = new IClockTheme[] { new GlassTheme() };

        public static IClockTheme Get(string id) { return All.FirstOrDefault(t => t.Id == id) ?? All[0]; }
    }
}
