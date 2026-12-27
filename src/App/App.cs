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
        static readonly string ShowEvent = Companion.Mutex("App.Show"); static string Handover(ThemeEngine e) => Path.Combine(e.Paths.Data, "control.args");
        /// <summary>The page asked for with "/page Sound", or null.</summary>
        static string Page(string[] a) { int i = Array.IndexOf(a, "/page"); return i >= 0 && i + 1 < a.Length && MainWindow.Knows(a[i + 1]) ? a[i + 1] : null; }
        [STAThread]
        static int Main(string[] a)
        {
            var engine = ThemeEngine.CreateDefault();
            if (a.Contains("/quiet")) return CommandRunner.Run(a.Where(x => x != "/quiet").ToArray(), engine, engine.Log.Info); // used by the installer: no window at all
            if (a.Length == 2 && a[0] == "/shared-icons") return SharedIcons.Execute(a[1] == "on", engine.Paths); // started elevated by the button on the Desktop page
            int offer = Array.IndexOf(a, "/offer"); if (offer >= 0) return OfferWindow.Run(engine, offer + 1 < a.Length ? a[offer + 1] : "version"); // the small window, opened by the agent
            var shot = Array.IndexOf(a, "/render"); // documentation screenshots and UI tests: draws every page off screen, changes nothing
            using (var m = new Mutex(true, Companion.Mutex("App"), out var first))
            {
                if (!first && shot < 0) { try { Directory.CreateDirectory(engine.Paths.Data); File.WriteAllText(Handover(engine), Page(a) ?? ""); } catch (IOException) { } Native.PassFocusOn(); if (EventWaitHandle.TryOpenExisting(ShowEvent, out var ev)) using (ev) ev.Set(); return 0; }
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; Ui.AeroApp.LoadTheme(app);
                app.DispatcherUnhandledException += (s, e) => { engine.Log.Error("Settings app", e.Exception); MessageBox.Show("Something went wrong: " + e.Exception.Message + "\n\nDetails are in " + engine.Log.FilePath, "Frutiger Aero", MessageBoxButton.OK, MessageBoxImage.Error); e.Handled = true; };
                if (shot >= 0) app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                if (shot >= 0) return MainWindow.RenderAll(engine, a[shot + 1]);
                var rec = engine.RecoverIfInterrupted(); if (rec != null) MessageBox.Show("The last change was interrupted, so your original Windows appearance was restored.\n\n" + rec.Message, "Frutiger Aero", MessageBoxButton.OK, MessageBoxImage.Information);
                var w = new MainWindow(engine, false, Page(a) ?? "Control");
                using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEvent))
                {
                ThreadPool.RegisterWaitForSingleObject(show, (o, t) => app.Dispatcher.BeginInvoke(new Action(() => { string page = ""; try { page = File.ReadAllText(Handover(engine)); File.Delete(Handover(engine)); } catch (IOException) { } if (page.Length > 0) w.Navigate(page); Ui.AeroApp.Front(w); })), null, -1, false);
                using (var exit = new EventWaitHandle(false, EventResetMode.AutoReset, Companion.Exit("App"))) { ThreadPool.RegisterWaitForSingleObject(exit, (o, t) => app.Dispatcher.BeginInvoke(new Action(() => w.Close())), null, -1, true); // an update replaces this file
                if (a.Contains("/restore")) w.Loaded += (s, e) => w.AskRestore(); return app.Run(w); } }
            }
        }
    }
}
