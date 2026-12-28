using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace FrutigerAero.Agent
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            UserEnvironment.Refresh(); var engine = ThemeEngine.CreateDefault(); var log = new Log(Path.Combine(engine.Paths.LogDir, "agent.log"));
            if (args.Length > 0 && args[0] == SignIn.Argument) // started by the task at sign-in, before the desktop is there
            {
                if (SystemInformation.BootMode != BootMode.Normal || !SignIn.Allowed()) return 0; /* safe mode stays plain */ if (!SignIn.WaitForDesktop(TimeSpan.FromMinutes(3))) { log.Warn("The desktop did not come, so the theme starts with the other programs."); return 0; }
                log.Info("Signed in; the desktop is there."); if (SignIn.Bound && SignIn.ThroughExplorer(engine.Paths.AgentExe)) return 0;
            }
            using (var mutex = new Mutex(true, AgentControl.MutexName, out var first))
            {
                if (!first) return 0;
                try
                {
                    // Undo a change that a crash or power loss cut short, before doing anything else.
                    var rec = engine.RecoverIfInterrupted(); if (rec != null) { log.Warn("Recovered: " + rec.Message); return 0; }
                    var state = engine.State; var build = Compatibility.FullBuild;
                    if (state.AgentDisabledOnBuild == build) { log.Warn("Disabled on build " + build + " after repeated failures. Use Repair in the settings app to try again."); return 3; }
                    if (state.Phase == EngineState.Applied && state.Build != build)
                    {
                        log.Info("Windows changed from build " + state.Build + " to " + build + "; reapplying once.");
                        var r = engine.Apply(engine.LoadSettings()); log.Info(r.Message);
                    }
                    if (!CrashGuard.Enter(engine, log)) return 3;
                    AppDomain.CurrentDomain.UnhandledException += (s, e) => log.Error("Unhandled", e.ExceptionObject as Exception);
                    Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                    using (var host = new Host(engine, log)) Application.Run(host);
                    CrashGuard.Leave(engine);
                    return 0;
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
    }

    /// <summary>Counts unclean exits. After three within fifteen minutes the agent stays off until the build changes or the user repairs.</summary>
    static class CrashGuard
    {
        public static bool Enter(ThemeEngine e, Log log)
        {
            int n = 0; var f = e.Paths.AgentMarker;
            try { if (File.Exists(f) && DateTime.UtcNow - File.GetLastWriteTimeUtc(f) < TimeSpan.FromMinutes(15)) int.TryParse(File.ReadAllText(f), out n); } catch (IOException) { }
            if (n >= 3)
            {
                var st = e.State; st.AgentDisabledOnBuild = Compatibility.FullBuild; Json.Save(e.Paths.StateFile, st); File.Delete(f);
                log.Error("Three unclean exits in a row. Glass effects are now off for this Windows build; colours, icons and sounds stay."); return false;
            }
            Directory.CreateDirectory(e.Paths.Data); File.WriteAllText(f, (n + 1).ToString()); return true;
        }
        public static void Leave(ThemeEngine e) { try { File.Delete(e.Paths.AgentMarker); } catch (IOException) { } }
    }

    sealed class Host : ApplicationContext
    {
        sealed class Sink : NativeWindow, IDisposable
        {
            readonly Action _taskbarCreated, _ending; readonly Action<int> _hotkey; readonly int _tb = (int)Win.RegisterWindowMessageW("TaskbarCreated");
            public Sink(Action taskbarCreated, Action<int> hotkey, Action ending) { _taskbarCreated = taskbarCreated; _hotkey = hotkey; _ending = ending; CreateHandle(new CreateParams { Caption = "Frutiger Aero agent", Style = unchecked((int)0x80000000), ExStyle = 0x80 }); }
            protected override void WndProc(ref Message m) { if (m.Msg == _tb) { if (m.WParam != Native.OwnRequest) _taskbarCreated(); } else if (m.Msg == 0x312) _hotkey((int)m.WParam); else if (m.Msg == 0x16 && m.WParam != IntPtr.Zero) _ending(); base.WndProc(ref m); }
            public void Dispose() => DestroyHandle();
        }

        readonly ThemeEngine _engine; readonly Log _log; readonly Sink _sink; readonly EventWaitHandle _reload, _stop; readonly RegisteredWaitHandle _w1, _w2; readonly SynchronizationContext _ui;
        FrameStyler _frames; TaskbarSheen _sheen; ProgramStyler _styler; readonly System.Windows.Forms.Timer _settle = new System.Windows.Forms.Timer { Interval = 1500 };

        public Host(ThemeEngine engine, Log log)
        {
            _engine = engine; _log = log; if (SynchronizationContext.Current == null) SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext()); _ui = SynchronizationContext.Current;
            _sink = new Sink(() => _settle.Start(), OnHotkey, () => CrashGuard.Leave(engine));
            _news.Tick += (s, e) => News(); _news.Start(); _winKey = new WinKey(_sink.Handle, () => Open(Companion.Start)); _shortcuts = new ShortcutWatcher(engine, log);
            _settle.Tick += (s, e) => { _settle.Stop(); Configure(); };
            _reload = new EventWaitHandle(false, EventResetMode.AutoReset, AgentControl.ReloadEvent); _stop = new EventWaitHandle(false, EventResetMode.AutoReset, AgentControl.StopEvent);
            _w1 = ThreadPool.RegisterWaitForSingleObject(_reload, (o, t) => _ui.Post(_ => Configure(), null), null, -1, false);
            _w2 = ThreadPool.RegisterWaitForSingleObject(_stop, (o, t) => _ui.Post(_ => { log.Info("Stop requested"); CrashGuard.Leave(engine); ExitThread(); }, null), null, -1, true);
            SystemEvents.DisplaySettingsChanged += Later; SystemEvents.PowerModeChanged += Power; SystemEvents.UserPreferenceChanged += Prefs;
            log.Info("Agent started on build " + Compatibility.FullBuild); Configure();
            _look.Tick += (s, e) => { _look.Interval = 45000; if (++_looks == 2) _look.Stop(); Missing(_engine.LoadSettings(), true); }; _look.Start();
        }
        /// <summary>While signing in much can go wrong for a program that starts too early. Twice in the first minute the agent makes sure that everything is there.</summary>
        readonly System.Windows.Forms.Timer _look = new System.Windows.Forms.Timer { Interval = 15000 }; int _looks;
        void Missing(Settings s, bool again)
        {
            void Need(bool wanted, string id, string args = "") { if (!wanted || Companion.IsRunning(id)) return; if (again) _log.Warn("Aero " + id + " was missing and has been started."); Open(id, args); }
            Need(s.AeroTaskbar && !_contrast, Companion.Taskbar); Need(s.AppFrames && !_contrast, Companion.Frames); Need(s.AeroStart, Companion.Start, "--ready"); Need(s.Gadgets, Companion.Gadgets); // Start waits unseen, so that the menu opens at once
        }
        // --- the small window of the Control Panel: a new version, or an update that needs one more step ---
        readonly OfferPlan _plan = new OfferPlan(); readonly System.Windows.Forms.Timer _news = new System.Windows.Forms.Timer { Interval = (int)OfferPlan.First.TotalMilliseconds };
        /// <summary>Asks nobody on the network itself. It only decides when the small window has a reason to open, and puts it off while something fills the screen. The window ends at once when there is nothing to say.</summary>
        void News()
        {
            if (_engine.Paths.CustomData) { _news.Stop(); return; }
            var what = _plan.Next(Native.MayDisturb && !Companion.IsRunning("Offer") && !Companion.IsRunning("App"), AgentControl.ExplorerHoldsOldPart, () => UpdateChoice.Load(_engine.Paths).Wake(DateTime.UtcNow)); _news.Interval = (int)_plan.Wait.TotalMilliseconds; if (what != null) Offer(what);
        }
        void Offer(string what) { try { Process.Start(new ProcessStartInfo(_engine.Paths.AppExe, "/offer " + what) { UseShellExecute = true, WorkingDirectory = _engine.Paths.Install })?.Dispose(); } catch (System.ComponentModel.Win32Exception e) { _log.Error("Offer", e); } }
        void OnHotkey(int id) { if (id >= WinKey.FirstId) _winKey.Pressed(); else Open(Keys[id - 1].Item1); }
        readonly WinKey _winKey; readonly ShortcutWatcher _shortcuts;
        void Later(object s, EventArgs e) => _ui.Post(_ => { _settle.Stop(); _settle.Start(); }, null);
        void Power(object s, PowerModeChangedEventArgs e) { if (e.Mode == PowerModes.StatusChange && OnBattery() != _battery) Later(s, e); }
        void Prefs(object s, UserPreferenceChangedEventArgs e) { if (e.Category == UserPreferenceCategory.Accessibility || e.Category == UserPreferenceCategory.Color) { if (Native.IsHighContrast() != _contrast) Later(s, e); } }
        bool _battery, _contrast; static bool OnBattery() => SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline;

        void Configure()
        {
            var s = _engine.LoadSettings(); _battery = OnBattery(); _contrast = Native.IsHighContrast();
            bool frames = !_contrast && (s.FrameStyle != Choice.FrameOff || s.BorderGlow || s.Corners != Choice.CornerDefault), sheen = !_contrast && s.TaskbarSheen;
            if (frames) (_frames ?? (_frames = new FrameStyler())).Configure(s, _battery); else { _frames?.Dispose(); _frames = null; }
            if (sheen) (_sheen ?? (_sheen = new TaskbarSheen())).Configure(s); else { _sheen?.Dispose(); _sheen = null; }
            if (s.StylePrograms && !_contrast) (_styler ?? (_styler = new ProgramStyler(_engine.Paths, _log))).Configure(s); else { _styler?.Dispose(); _styler = null; }
            for (int i = 0; i < Keys.Length; i++)
            {
                var k = Keys[i]; Win.UnregisterHotKey(_sink.Handle, i + 1);
                if (k.Item2(s) && !Win.RegisterHotKey(_sink.Handle, i + 1, 0x4000 | k.Item3, k.Item4)) _log.Warn(k.Item5 + " is used by another program, so Aero " + k.Item1 + " opens from its shortcut only.");
            }
            if (!_winKey.Enable(s.WindowsKey && s.AeroStart && !_contrast)) _log.Warn("The Windows key could not be reserved, so it opens the Windows Start menu.");
            _shortcuts.Enable(s.AppIcons);
            if (!s.AeroTaskbar || _contrast) Companion.Close(Companion.Taskbar, 0);
            if (!s.AppFrames || _contrast) Companion.Close(Companion.Frames, 0);
            if (!s.Gadgets) Companion.Close(Companion.Gadgets, 0);
            Missing(s, false);
            _log.Info($"Configured: profile={s.Profile} frames={(frames ? s.FrameStyle : "off")} windows={_frames?.Count ?? 0} taskbars={_sheen?.Count ?? 0} battery={_battery} contrast={_contrast}");
            Win.TrimMemory();
        }
        /// <summary>Program, setting that turns it on, modifiers (1 Alt, 2 Ctrl, 8 Windows), key, and how the shortcut is called.</summary>
        static readonly Tuple<string, Func<Settings, bool>, uint, uint, string>[] Keys =
        {
            Tuple.Create(Companion.Start, (Func<Settings, bool>)(s => s.AeroStart), 3u, 0x20u, "Ctrl+Alt+Space"),
            Tuple.Create(Companion.Search, (Func<Settings, bool>)(s => s.AeroSearch), 3u, 0x46u, "Ctrl+Alt+F"),
            Tuple.Create(Companion.Flip, (Func<Settings, bool>)(s => s.AeroFlip), 10u, 0x09u, "Ctrl+Windows+Tab"),
        };
        void Open(string id, string args = "") { try { Companion.Open(_engine.Paths, id, args); } catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is FileNotFoundException) { _log.Error("Aero " + id, e); } }

        bool _gone; // Application.Run disposes its context by itself, and the "using" around it does so again
        protected override void Dispose(bool disposing)
        {
            if (disposing && !_gone)
            {
                _gone = true;
                SystemEvents.DisplaySettingsChanged -= Later; SystemEvents.PowerModeChanged -= Power; SystemEvents.UserPreferenceChanged -= Prefs;
                _w1.Unregister(null); _w2.Unregister(null); /* the two events are left to the end of the process: a pool thread may still be looking at them */ _frames?.Dispose(); _sheen?.Dispose(); _styler?.Dispose(); _winKey.Enable(false); _shortcuts.Enable(false); for (int i = 1; i <= Keys.Length; i++) Win.UnregisterHotKey(_sink.Handle, i); _sink.Dispose(); _settle.Dispose(); _news.Dispose(); _look.Dispose(); _log.Info("Agent stopped; window frames reset");
            }
            base.Dispose(disposing);
        }
    }
}
