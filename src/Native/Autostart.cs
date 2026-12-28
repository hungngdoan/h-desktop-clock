using System;
using System.Reflection;
using Microsoft.Win32;

namespace DesktopClock.Native
{
    /// <summary>Starts with Windows through the current user's Run key. No administrator rights are needed.</summary>
    public static class Autostart
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = Program.Name;

        static string Command { get { return "\"" + Assembly.GetEntryAssembly().Location + "\""; } }

        public static bool Enabled
        {
            get
            {
                using (var k = Registry.CurrentUser.OpenSubKey(Key))
                    return k != null && string.Equals(k.GetValue(Name) as string, Command, StringComparison.OrdinalIgnoreCase);
            }
            set
            {
                using (var k = Registry.CurrentUser.CreateSubKey(Key))
                {
                    if (value) k.SetValue(Name, Command);
                    else k.DeleteValue(Name, false);
                }
            }
        }
    }
}
