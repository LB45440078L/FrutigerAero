using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FrutigerAero.Ui
{
    /// <summary>What a companion program gets when it starts.</summary>
    public sealed class AeroContext
    {
        public ThemeEngine Engine; public ProductPaths Paths; public Settings Settings; public string[] Args;
        /// <summary>Raised on the UI thread after the user changed something in the settings app.</summary>
        public event Action SettingsChanged;
        internal void Raise() => SettingsChanged?.Invoke();

        readonly DispatcherTimer _idle = new DispatcherTimer();
        /// <summary>Ends the program once it has been out of use for a while, so that nothing stays resident needlessly.</summary>
        public void ExitWhenIdle(Window w, TimeSpan after)
        {
            _idle.Interval = after; _idle.Tick += (s, e) => Application.Current.Shutdown();
            w.IsVisibleChanged += (s, e) => { if (w.IsVisible) _idle.Stop(); else _idle.Start(); };
        }
    }

    /// <summary>
    /// The common life cycle of Aero Start, Aero Search, Aero Gadgets and Aero Flip: one instance per user, a second start
    /// activates the first, the agent and the installer can ask it to close, and colours follow the settings app live.
    /// </summary>
    public static class AeroApp
    {
        /// <summary>For interface tests: windows open behind all others and never take the focus, so that whoever uses the PC is not disturbed.</summary>
        public static readonly bool Quiet = Environment.GetEnvironmentVariable("FRUTIGER_AERO_QUIET") == "1";
        /// <summary>True from the moment the program has to end: nobody may be asked anything any more.</summary>
        public static bool Ending { get; private set; }
        /// <summary>Raised before the program is closed from outside (an update, or signing out), to put unsaved work in a safe place.</summary>
        public static event Action Rescue;
        static void End() { if (Ending) return; Ending = true; foreach (Action a in Rescue?.GetInvocationList() ?? new Delegate[0]) try { a(); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is NotSupportedException || e is System.Runtime.InteropServices.ExternalException) { } }
        /// <summary>A free file name in Documents for work that was not saved.</summary>
        public static string RescueFile(string name, string ending) { var d = Quiet ? Path.Combine(Environment.GetEnvironmentVariable("FRUTIGER_AERO_DATA") ?? Path.GetTempPath(), "Rescued") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Rescued by Frutiger Aero"); Directory.CreateDirectory(d); var b = string.Concat(Path.GetFileNameWithoutExtension(name ?? "Untitled").Split(Path.GetInvalidFileNameChars())); for (int i = 1; ; i++) { var f = Path.Combine(d, b + (i > 1 ? " (" + i + ")" : "") + ending); if (!File.Exists(f)) return f; } }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        /// <summary>Shows a window in front, wherever it was before.</summary>
        public static void Front(Window w)
        {
            if (!w.IsVisible) w.Show(); if (Quiet) return; if (w.WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(w); w.Activate(); SetForegroundWindow(new System.Windows.Interop.WindowInteropHelper(w).Handle);
        }
        /// <summary>For programs that contain light Windows controls and therefore stay light themselves.</summary>
        public static bool LightOnly;
        static Settings Read(ThemeEngine e) { var s = e.LoadSettings(); if (LightOnly) s.DarkApps = false; return s; }
        public static void LoadTheme(Application app) => app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/FrutigerAero.UI;component/Theme.xaml", UriKind.Relative) });

        /// <param name="create">Builds the program and returns what to do on every activation, the first included.</param>
        public static int Run(string id, string title, string[] args, Func<AeroContext, Action<string[]>> create)
        {
            // The parts that are always there are small windows with much standing still. Drawn without the graphics card they need half the memory and no driver threads.
            if (id == Companion.Taskbar || id == Companion.Gadgets || id == Companion.Start) System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
            UserEnvironment.Refresh(); var c = new AeroContext { Engine = ThemeEngine.CreateDefault(), Args = args }; c.Paths = c.Engine.Paths; var handover = id.ToLowerInvariant() + ".*.args";
            using (var mutex = new Mutex(true, Companion.Mutex(id), out var first))
            using (var toggle = new EventWaitHandle(false, EventResetMode.AutoReset, Companion.Toggle(id)))
            using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, Companion.Exit(id)))
            {
                if (!first)
                {
                    try { Directory.CreateDirectory(c.Paths.Data); var mine = Path.Combine(c.Paths.Data, id.ToLowerInvariant() + "." + Guid.NewGuid().ToString("N")); File.WriteAllLines(mine + ".new", args); File.Move(mine + ".new", mine + ".args"); } catch (IOException) { }
                    Native.PassFocusOn(); toggle.Set(); return 0;
                }
                quit.Reset(); c.Settings = Read(c.Engine); ShellImage.Use(c.Paths, c.Settings);
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; LoadTheme(app); Tokens.Apply(app.Resources, c.Settings);
                app.SessionEnding += (s, x) => End();
                app.DispatcherUnhandledException += (s, x) => { c.Engine.Log.Error(title, x.Exception); x.Handled = true; End(); app.Shutdown(1); };
                System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, x) => c.Engine.Log.Error(title + ", in the background", x.Exception); // nobody waits for these, but they must not vanish
                app.Startup += (s, x) => // inside the message loop, so that errors are logged and background results find their way back
                {
                    var activate = create(c);
                    ThreadPool.RegisterWaitForSingleObject(toggle, (o, t) => app.Dispatcher.BeginInvoke(new Action(() => { UserEnvironment.Refresh(); foreach (var x in TakeArgs(c.Paths.Data, handover)) activate(x); })), null, -1, false);
                    ThreadPool.RegisterWaitForSingleObject(quit, (o, t) => app.Dispatcher.BeginInvoke(new Action(() => { End(); app.Shutdown(); })), null, -1, true); activate(args);
                };
                using (Follow(c, app)) return app.Run();
            }
        }

        /// <summary>One set of arguments per start since the last look, so that opening several folders at once opens all of them.</summary>
        static List<string[]> TakeArgs(string folder, string pattern)
        {
            var l = new List<string[]>(); try { foreach (var f in new DirectoryInfo(folder).GetFiles(pattern).OrderBy(x => x.LastWriteTimeUtc)) try { var a = File.ReadAllLines(f.FullName); f.Delete(); if (DateTime.UtcNow - f.LastWriteTimeUtc < TimeSpan.FromMinutes(1)) l.Add(a); } catch (IOException) { } } catch (IOException) { }
            return l;
        }

        static IDisposable Follow(AeroContext c, Application app)
        {
            Directory.CreateDirectory(c.Paths.Data); var settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            settle.Tick += (s, e) =>
            {
                settle.Stop(); c.Settings = Read(c.Engine); ShellImage.Use(c.Paths, c.Settings); Tokens.Apply(app.Resources, GlassWindow.Adapt?.Invoke(c.Settings) ?? c.Settings);
                foreach (var w in app.Windows.OfType<GlassWindow>()) w.SetLook(c.Settings); c.Raise();
            };
            var f = new FileSystemWatcher(c.Paths.Data, Path.GetFileName(c.Paths.SettingsFile)) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName };
            void Later(object s, EventArgs e) => app.Dispatcher.BeginInvoke(new Action(() => { settle.Stop(); settle.Start(); }));
            SystemParameters.StaticPropertyChanged += (s, e) => { if (e.PropertyName == nameof(SystemParameters.HighContrast)) Later(s, e); }; // a contrast theme was turned on or off
            f.Changed += Later; f.Created += Later; f.Renamed += Later; f.EnableRaisingEvents = true; return f;
        }

        /// <summary>Draws an element to a PNG without showing it. Used for documentation pictures and interface tests.</summary>
        public static void Render(FrameworkElement e, double w, double h, string file, Brush background = null, double scale = 1.5)
        {
            var host = new Border { Child = e, Width = w, Height = h, Background = background ?? Brushes.Transparent }; TextOptions.SetTextFormattingMode(host, TextFormattingMode.Ideal);
            System.Windows.Documents.TextElement.SetFontFamily(host, new FontFamily("Segoe UI Variable Text, Segoe UI")); System.Windows.Documents.TextElement.SetFontSize(host, 13); System.Windows.Documents.TextElement.SetForeground(host, (Brush)Application.Current.Resources["Text"]);
            host.Measure(new Size(w, h)); host.Arrange(new Rect(0, 0, w, h)); host.UpdateLayout(); host.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle); host.UpdateLayout();
            var b = new RenderTargetBitmap((int)(w * scale), (int)(h * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32); b.Render(host);
            var en = new PngBitmapEncoder(); en.Frames.Add(BitmapFrame.Create(b)); Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))); using (var f = File.Create(file)) en.Save(f); host.Child = null;
        }
    }
}
