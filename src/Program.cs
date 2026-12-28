using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using DesktopClock.Core;
using DesktopClock.Native;

[assembly: AssemblyTitle(DesktopClock.Program.Name)]
[assembly: AssemblyProduct(DesktopClock.Program.Name)]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8")]

namespace DesktopClock
{
    public static class Program
    {
        /// <summary>The name people see: windows, tray, startup entry and fallback settings folder.</summary>
        public const string Name = "H Desktop Clock";

        [STAThread]
        public static void Main()
        {
            bool first;
            using (var once = new Mutex(true, @"Local\DesktopClock.7C1E", out first))
            {
                if (!first)
                {
                    // Already running: bring up its settings. This is also the way back if every clock is click-through.
                    Win32.AllowSetForegroundWindow(-1);
                    Win32.PostMessageW(new IntPtr(0xFFFF), TrayIcon.ShowSettingsMessage, IntPtr.Zero, IntPtr.Zero);
                    return;
                }
                AppContext.SetSwitch("Switch.System.Windows.Input.Stylus.DisableStylusAndTouchSupport", true);
                Run();
                GC.KeepAlive(once);
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Run()
        {
            // A clock repaints a few small shapes once a second. Drawing them on the CPU costs almost nothing
            // and avoids loading a graphics driver and its memory into the process.
            RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;

            var store = SettingsStore.OpenDefault();
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown, Resources = LoadStyles() };
            int errors = 0;
            app.DispatcherUnhandledException += (s, e) => { store.Log(e.Exception); e.Handled = ++errors < 5; };
            new AppController(store).Start();
            app.Run();
        }

        public static ResourceDictionary LoadStyles()
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Styles.xaml"))
                return (ResourceDictionary)XamlReader.Load(s);
        }
    }
}
