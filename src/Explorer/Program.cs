using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using FrutigerAero.Ui;

namespace FrutigerAero.Explorer
{
    /// <summary>Usage: AeroExplorer [folder] | /select,file. Without a folder it opens This PC.</summary>
    static class Program
    {
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        static DispatcherTimer _idle; static bool _shown;
        [STAThread]
        static int Main(string[] a)
        {
            try
            {
                ShellApi.SetCurrentProcessExplicitAppUserModelID("Microsoft.Windows.Explorer"); AeroApp.LightOnly = true; // one taskbar button together with the File Explorer of Windows
                int r = AeroApp.Run(Companion.Explorer, "Aero Explorer", a, c =>
                {
                    Skin.Load(); _idle = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) }; _idle.Tick += (s, e) => Application.Current.Shutdown(); // stays ready for a while, so that the next folder opens at once
                    return args => { ExplorerArguments.Parse(args, out var folder, out var select); Open(c, folder, select); };
                });
                if (r != 0 && !_shown) Fallback(a); return r;
            }
            catch (Exception) when (!_shown) { Fallback(a); return 1; }
        }
        /// <summary>Opening a folder must always work, so if this program cannot start, the File Explorer of Windows takes over.</summary>
        static void Fallback(string[] a) => Process.Start(new ProcessStartInfo("explorer.exe", string.Join(" ", a.Select(x => x.StartsWith("/") ? x : "\"" + x + "\""))) { UseShellExecute = false })?.Dispose();

        public static void Open(AeroContext c, string folder, string select)
        {
            _idle?.Stop(); var w = new ExplorerWindow(c, folder ?? ExplorerWindow.Home, select); w.Closed += (s, e) => { if (Application.Current.Windows.OfType<ExplorerWindow>().All(x => x == w)) _idle?.Start(); }; w.Show(); _shown = true; w.Activate(); SetForegroundWindow(new WindowInteropHelper(w).Handle);
        }
    }
}
