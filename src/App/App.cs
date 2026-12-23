using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace FrutigerAero.App
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c);
        [STAThread]
        static int Main(string[] a)
        {
            var engine = ThemeEngine.CreateDefault();
            if (a.Contains("/quiet")) return CommandRunner.Run(a.Where(x => x != "/quiet").ToArray(), engine, engine.Log.Info); // used by the installer: no window at all
            if (a.Length == 2 && a[0] == "/shared-icons") return SharedIcons.Execute(a[1] == "on", engine.Paths); // started elevated by the button on the Desktop page
            var shot = Array.IndexOf(a, "/render"); // documentation screenshots and UI tests: draws every page off screen, changes nothing
            using (var m = new Mutex(true, @"Local\FrutigerAero.App", out var first))
            {
                if (!first && shot < 0) { var h = Native.FindWindowExW(IntPtr.Zero, IntPtr.Zero, null, MainWindow.WindowTitle); if (h != IntPtr.Zero) { ShowWindow(h, 9); SetForegroundWindow(h); } return 0; }
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; Ui.AeroApp.LoadTheme(app);
                app.DispatcherUnhandledException += (s, e) => { engine.Log.Error("Settings app", e.Exception); MessageBox.Show("Something went wrong: " + e.Exception.Message + "\n\nDetails are in " + engine.Log.FilePath, "Frutiger Aero", MessageBoxButton.OK, MessageBoxImage.Error); e.Handled = true; };
                if (shot >= 0) app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                if (shot >= 0) return MainWindow.RenderAll(engine, a[shot + 1]);
                var rec = engine.RecoverIfInterrupted(); if (rec != null) MessageBox.Show("The last change was interrupted, so your original Windows appearance was restored.\n\n" + rec.Message, "Frutiger Aero", MessageBoxButton.OK, MessageBoxImage.Information);
                var w = new MainWindow(engine); if (a.Contains("/restore")) w.Loaded += (s, e) => w.AskRestore(); return app.Run(w);
            }
        }
    }
}
