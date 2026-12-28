using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace DesktopClock.Core
{
    /// <summary>
    /// Portable storage: a "data" folder beside the exe, or %APPDATA%\H Desktop Clock when that folder is read-only.
    /// Writes go to a temporary file first, and the previous version is kept as .bak.
    /// </summary>
    public sealed class SettingsStore
    {
        readonly string _folder;

        public SettingsStore(string folder) { _folder = folder; }

        public string Folder { get { return _folder; } }
        string SettingsFile { get { return Path.Combine(_folder, "settings.json"); } }
        string ThemesFolder { get { return Path.Combine(_folder, "themes"); } }

        public static SettingsStore OpenDefault()
        {
            var portable = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
            if (IsWritable(portable)) return new SettingsStore(portable);
            var roaming = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Program.Name);
            Directory.CreateDirectory(roaming);
            return new SettingsStore(roaming);
        }

        static bool IsWritable(string folder)
        {
            try
            {
                Directory.CreateDirectory(folder);
                var probe = Path.Combine(folder, ".probe");
                File.WriteAllText(probe, "");
                File.Delete(probe);
                return true;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        public AppSettings Load()
        {
            var s = TryRead<AppSettings>(SettingsFile) ?? TryRead<AppSettings>(SettingsFile + ".bak") ?? new AppSettings();
            s.Sanitize();
            return s;
        }

        public void Save(AppSettings s) { Write(SettingsFile, s); }

        public IList<string> ThemeNames()
        {
            if (!Directory.Exists(ThemesFolder)) return new List<string>();
            return Directory.GetFiles(ThemesFolder, "*.json").Select(Path.GetFileNameWithoutExtension)
                .OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static string CleanThemeName(string name)
        {
            var bad = Path.GetInvalidFileNameChars();
            var clean = new string((name ?? "").Where(c => !bad.Contains(c)).ToArray()).Trim().TrimEnd('.');
            return clean.Length > 60 ? clean.Substring(0, 60).Trim() : clean;
        }

        public bool ThemeExists(string name) { return File.Exists(ThemeFile(name)); }

        public void SaveTheme(string name, ClockLook look) { Write(ThemeFile(name), look); }

        public ClockLook LoadTheme(string name)
        {
            var look = TryRead<ClockLook>(ThemeFile(name));
            if (look != null) look.Sanitize();
            return look;
        }

        public void DeleteTheme(string name)
        {
            File.Delete(ThemeFile(name));
            File.Delete(ThemeFile(name) + ".bak");
        }

        string ThemeFile(string name) { return Path.Combine(ThemesFolder, CleanThemeName(name) + ".json"); }

        public void Log(Exception e)
        {
            try { File.AppendAllText(Path.Combine(_folder, "error.log"), DateTime.Now.ToString("s") + " " + e + Environment.NewLine); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        static T TryRead<T>(string file) where T : class
        {
            try
            {
                if (!File.Exists(file)) return null;
                using (var f = File.OpenRead(file)) return (T)new DataContractJsonSerializer(typeof(T)).ReadObject(f);
            }
            catch (SerializationException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        static void Write<T>(string file, T value)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var temp = file + ".tmp";
            using (var f = File.Create(temp))
            using (var w = JsonReaderWriterFactory.CreateJsonWriter(f, new UTF8Encoding(false), false, true, "  "))
                new DataContractJsonSerializer(typeof(T)).WriteObject(w, value);
            if (File.Exists(file)) File.Replace(temp, file, file + ".bak");
            else File.Move(temp, file);
        }
    }
}
