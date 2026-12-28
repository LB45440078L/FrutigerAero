using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text;
using System.Threading;

namespace FrutigerAero
{
    [DataContract] public sealed class BaselineEntry
    {
        [DataMember(Order = 0)] public string Component;
        [DataMember(Order = 1)] public string Path;
        [DataMember(Order = 2)] public string Name;
        [DataMember(Order = 3)] public bool Existed;
        [DataMember(Order = 4)] public RegValue Original;
        /// <summary>Topmost key that did not exist before the theme. Only keys at or below it may be removed.</summary>
        [DataMember(Order = 5)] public string CreatedFrom;
        [DataMember(Order = 6)] public RegValue Written;
        public string Key => Path + "\u0001" + Name;
    }
    [DataContract] public sealed class Baseline
    {
        [DataMember(Order = 0)] public int Schema = 1;
        [DataMember(Order = 1)] public string Created;
        [DataMember(Order = 2)] public string Build;
        [DataMember(Order = 3)] public List<BaselineEntry> Registry = new List<BaselineEntry>();
        [DataMember(Order = 4)] public Dictionary<string, Dictionary<string, string>> Facets = new Dictionary<string, Dictionary<string, string>>();
    }
    [DataContract] public sealed class EngineState
    {
        public const string Clean = "Clean", Applying = "Applying", Applied = "Applied", Restoring = "Restoring";
        [DataMember] public string Phase = Clean;
        [DataMember] public string Profile = "";
        [DataMember] public string When = "";
        [DataMember] public string Build = "";
        [DataMember] public string Version = "";
        [DataMember] public bool ExplorerRestartPending;
        [DataMember] public List<string> Problems = new List<string>();
        /// <summary>Set by the agent when a feature stopped working on this build, so it is not retried until the build changes.</summary>
        [DataMember] public string AgentDisabledOnBuild = "";
    }
    public sealed class EngineResult
    {
        public bool Success, NeedsExplorerRestart; public string Message = "";
        public List<string> Problems = new List<string>(); public List<string> Report = new List<string>();
    }

    /// <summary>Side effects that tests replace with fakes.</summary>
    public interface ISystemEffects
    {
        string Blocker();
        /// <param name="changed">Components whose values were actually written, or null for everything.</param>
        void Notify(ISet<string> changed);
        void StartAgent(); void StopAgent();
    }

    public sealed class ThemeEngine
    {
        readonly IRegistryStore _reg; readonly ProductPaths _p; readonly IList<IFacet> _facets; readonly ISystemEffects _fx; readonly Log _log;
        readonly Func<IEnumerable<DriveSlot>> _drives;
        public ThemeEngine(ProductPaths p, IRegistryStore reg, IList<IFacet> facets, ISystemEffects fx, Log log, Func<IEnumerable<DriveSlot>> drives = null)
        { _p = p; _reg = reg; _facets = facets; _fx = fx; _log = log; _drives = drives ?? DriveSlot.Detect; }

        public static ThemeEngine CreateDefault(ProductPaths p = null)
        {
            p = p ?? new ProductPaths(); var reg = new UserRegistry(); var log = new Log(p.MainLog);
            return new ThemeEngine(p, reg, new IFacet[] { new WallpaperFacet(p, reg), new LockScreenFacet(p, reg, log), new EffectsFacet(), new SystemColorsFacet(), new ShortcutFacet(new ShortcutIcons(p, log)), new DesktopLinkFacet(p), new TerminalFacet(p), new VencordFacet(p), new SignInFacet(p, log) }, new SystemEffects(p, log), log);
        }

        public ProductPaths Paths => _p;
        public Log Log => _log;
        public EngineState State => Json.Load<EngineState>(_p.StateFile) ?? new EngineState();
        public Settings LoadSettings() => (Json.Load<Settings>(_p.SettingsFile) ?? Profiles.Create(Profiles.Frutiger)).Normalize();
        public void SaveSettings(Settings s) => Json.Save(_p.SettingsFile, s.Normalize());
        public Baseline LoadBaseline() => Json.Load<Baseline>(_p.BaselineFile);

        T Exclusive<T>(Func<T> f)
        {
            using (var m = new Mutex(false, @"Local\FrutigerAero.Engine." + (_p.Data.ToLowerInvariant().GetHashCode() & 0x7fffffff)))
            {
                bool own; try { own = m.WaitOne(TimeSpan.FromSeconds(30)); } catch (AbandonedMutexException) { own = true; }
                if (!own) throw new TimeoutException("Another Frutiger Aero operation is still running.");
                try { return f(); } finally { m.ReleaseMutex(); }
            }
        }

        public EngineResult Apply(Settings settings, Action<string> progress = null) => Exclusive(() => ApplyCore(settings.Clone().Normalize(), progress ?? (_ => { })));
        public EngineResult Restore(Action<string> progress = null) => Exclusive(() => RestoreCore(progress ?? (_ => { }), "Restore requested"));

        /// <summary>Undoes a change that was cut short by a crash or power loss. Returns null when there was nothing to undo.</summary>
        public EngineResult RecoverIfInterrupted() => Exclusive(() =>
        {
            var ph = State.Phase;
            if (ph != EngineState.Applying && ph != EngineState.Restoring) return null;
            _log.Warn("Found an interrupted operation (" + ph + "); restoring the original settings.");
            return RestoreCore(_ => { }, "Recovery after interruption");
        });

        EngineResult ApplyCore(Settings s, Action<string> progress)
        {
            var res = new EngineResult();
            var block = _fx.Blocker();
            if (block != null) { res.Message = block; _log.Warn("Apply refused: " + block); return res; }

            var state = State;
            if (state.Phase == EngineState.Applying || state.Phase == EngineState.Restoring) { RestoreCore(progress, "Recovery before apply"); state = State; }
            _log.Info("Applying profile " + s.Profile);
            var plan = Planner.Build(s, _p, _drives());
            var b = LoadBaseline() ?? new Baseline { Created = DateTime.Now.ToString("s"), Build = Compatibility.FullBuild };
            if (File.Exists(_p.BaselineFile) && LoadBaseline() == null)
            {
                res.Message = "The backup file is damaged, so nothing was changed: " + _p.BaselineFile; _log.Error(res.Message); return res;
            }

            // 1. Record every original first and flush it to disk. Nothing is modified before this succeeds.
            progress("Backing up your current settings");
            var known = b.Registry.ToDictionary(e => e.Key);
            foreach (var c in plan.Where(c => !known.ContainsKey(c.Key)))
            {
                var e = Snapshot(c); b.Registry.Add(e); known[c.Key] = e;
            }
            var usable = new List<IFacet>();
            foreach (var f in _facets)
            {
                if (!b.Facets.ContainsKey(f.Id))
                {
                    if (!f.Wanted(s)) continue;
                    try { b.Facets[f.Id] = f.Capture(); }
                    catch (Exception e) { res.Problems.Add(f.Id + ": could not be backed up, so it was left alone (" + e.Message + ")"); _log.Error("Capture " + f.Id, e); continue; }
                }
                usable.Add(f);
            }
            Json.Save(_p.BaselineFile, b);
            state.Phase = EngineState.Applying; Json.Save(_p.StateFile, state);

            try
            {
                // 2. Values an earlier profile set and this one does not want go back to their originals.
                progress("Applying colours, icons, pointers and sounds");
                var wanted = new HashSet<string>(plan.Select(c => c.Key)); var restart = false; var changed = new HashSet<string>();
                foreach (var e in b.Registry.Where(e => e.Written != null && !wanted.Contains(e.Key)))
                {
                    if (e.Path == Planner.ClassicMenu) restart = true;
                    RestoreEntry(e, res); e.Written = null; changed.Add(e.Component);
                }
                foreach (var c in plan)
                {
                    var e = known[c.Key];
                    try
                    {
                        if (!c.Value.Equals(_reg.Read(c.Path, c.Name))) { _reg.Write(c.Path, c.Name, c.Value); restart |= c.NeedsExplorerRestart; changed.Add(c.Component); }
                        e.Written = c.Value;
                    }
                    catch (Exception x) when (x is UnauthorizedAccessException || x is System.Security.SecurityException)
                    { res.Problems.Add(c.Component + ": Windows blocked " + c.Name + " (" + c.Path + ")"); _log.Warn("Blocked: HKCU\\" + c.Path + " " + c.Name); }
                }
                Json.Save(_p.BaselineFile, b);

                // 3. State that needs an API.
                foreach (var f in usable)
                {
                    progress("Applying " + f.Id.ToLowerInvariant());
                    try { if (f.Wanted(s)) f.Apply(s, b.Facets[f.Id]); else f.Restore(b.Facets[f.Id]); }
                    catch (Exception e)
                    {
                        res.Problems.Add(f.Id + ": " + e.Message); _log.Error("Apply " + f.Id, e);
                        try { f.Restore(b.Facets[f.Id]); } catch (Exception e2) { _log.Error("Undo " + f.Id, e2); }
                    }
                }
                WriteThemeFile(s);
                SaveSettings(s);

                state.Phase = EngineState.Applied; state.Profile = s.Profile; state.When = DateTime.Now.ToString("s"); state.Build = Compatibility.FullBuild;
                state.Version = typeof(ThemeEngine).Assembly.GetName().Version.ToString(3); state.Problems = res.Problems; state.ExplorerRestartPending |= restart;
                Json.Save(_p.StateFile, state);
                progress("Refreshing the desktop");
                _fx.Notify(changed);
                if (s.NeedsAgent) _fx.StartAgent(); else _fx.StopAgent();
                res.Success = true; res.NeedsExplorerRestart = state.ExplorerRestartPending;
                res.Message = s.Profile + " is active." + (res.Problems.Count > 0 ? " " + res.Problems.Count + " item(s) could not be applied." : "");
                _log.Info(res.Message);
                return res;
            }
            catch (Exception e)
            {
                _log.Error("Apply failed, rolling back", e);
                var undo = RestoreCore(progress, "Rollback after failed apply");
                res.Success = false; res.Problems.AddRange(undo.Problems);
                res.Message = "The theme could not be applied (" + e.Message + "). Your original settings were restored.";
                return res;
            }
        }

        BaselineEntry Snapshot(RegChange c)
        {
            var e = new BaselineEntry { Component = c.Component, Path = c.Path, Name = c.Name, Original = _reg.Read(c.Path, c.Name) };
            e.Existed = e.Original != null;
            if (!_reg.KeyExists(c.Path))
            {
                var parts = c.Path.Split('\\'); var cur = "";
                foreach (var part in parts) { cur = cur.Length == 0 ? part : cur + "\\" + part; if (!_reg.KeyExists(cur)) { e.CreatedFrom = cur; break; } }
            }
            return e;
        }

        bool RestoreEntry(BaselineEntry e, EngineResult res)
        {
            try
            {
                if (e.Existed) _reg.Write(e.Path, e.Name, e.Original); else _reg.DeleteValue(e.Path, e.Name);
                if (e.CreatedFrom != null)
                    for (var k = e.Path; k.Length >= e.CreatedFrom.Length; k = k.Substring(0, k.LastIndexOf('\\')))
                    {
                        if (!_reg.DeleteKeyIfEmpty(k) || k.LastIndexOf('\\') < 0) break;
                    }
                return true;
            }
            catch (Exception x) when (x is UnauthorizedAccessException || x is System.Security.SecurityException || x is IOException)
            { res.Problems.Add("Could not restore " + e.Name + " in HKCU\\" + e.Path + ": " + x.Message); _log.Error("Restore HKCU\\" + e.Path, x); return false; }
        }

        EngineResult RestoreCore(Action<string> progress, string reason)
        {
            var res = new EngineResult(); _log.Info(reason);
            res.Report.Add("Frutiger Aero restore report - " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")); res.Report.Add("Reason: " + reason);
            progress("Stopping the glass agent"); _fx.StopAgent();
            var b = LoadBaseline();
            if (b == null)
            {
                res.Success = !File.Exists(_p.BaselineFile);
                res.Message = res.Success ? "There is nothing to restore." : "The backup file is damaged: " + _p.BaselineFile;
                res.Report.Add(res.Message); if (res.Success) Json.Save(_p.StateFile, new EngineState());
                return res;
            }
            var state = State; state.Phase = EngineState.Restoring; Json.Save(_p.StateFile, state);
            progress("Restoring original registry values");
            var restart = state.ExplorerRestartPending || b.Registry.Any(e => e.Path == Planner.ClassicMenu && e.Written != null);
            // Reverse order, so child keys go before the parents that were created for them.
            foreach (var e in Enumerable.Reverse(b.Registry))
            {
                var now = e.Written == null ? null : _reg.Read(e.Path, e.Name);
                var changed = e.Written != null && !e.Written.Equals(now);
                var ok = RestoreEntry(e, res);
                res.Report.Add((ok ? "  ok      " : "  FAILED  ") + @"HKCU\" + e.Path + " [" + (e.Name.Length == 0 ? "(default)" : e.Name) + "] -> " +
                    (e.Existed ? e.Original.Kind : "removed, did not exist before") + (changed ? "  (had been changed since the theme was applied)" : ""));
            }
            foreach (var f in _facets.Where(f => b.Facets.ContainsKey(f.Id)))
            {
                progress("Restoring " + f.Id.ToLowerInvariant());
                try { f.Restore(b.Facets[f.Id]); res.Report.Add("  ok      " + f.Id); }
                catch (Exception e) { res.Problems.Add(f.Id + ": " + e.Message); res.Report.Add("  FAILED  " + f.Id + ": " + e.Message); _log.Error("Restore " + f.Id, e); }
            }
            try { File.Delete(_p.ThemeFile); } catch (IOException e) { _log.Error("Delete theme file", e); }
            _fx.Notify(null);

            res.Success = res.Problems.Count == 0; res.NeedsExplorerRestart = restart;
            if (res.Success)
            {
                foreach (var f in new[] { _p.BaselineFile, _p.BaselineFile + ".bak" }) File.Delete(f);
                Json.Save(_p.StateFile, new EngineState { AgentDisabledOnBuild = state.AgentDisabledOnBuild, ExplorerRestartPending = restart });
                res.Message = "Your original Windows appearance is back.";
            }
            else
            {
                // The backup is kept, so the restore can be retried.
                state.Phase = EngineState.Applied; state.Problems = res.Problems; Json.Save(_p.StateFile, state);
                res.Message = "Restored, except for " + res.Problems.Count + " item(s). The backup was kept so you can try again.";
            }
            res.Report.Add(res.Message);
            var file = Path.Combine(_p.LogDir, "restore-report-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt");
            Directory.CreateDirectory(_p.LogDir); File.WriteAllLines(file, res.Report); _log.Info(res.Message + " Report: " + file);
            return res;
        }

        /// <summary>Clears the crash guard and applies the saved settings again.</summary>
        public EngineResult Repair(Action<string> progress = null)
        {
            var st = State; st.AgentDisabledOnBuild = ""; Json.Save(_p.StateFile, st); File.Delete(_p.AgentMarker); File.Delete(Path.Combine(_p.Data, "unstyled.json"));
            return Apply(LoadSettings(), progress);
        }

        /// <summary>Removes the product's own per-user files after a successful restore. Reports are kept.</summary>
        public void Purge()
        {
            if (LoadBaseline() != null) return;
            foreach (var f in new[] { _p.SettingsFile, _p.StateFile, _p.AgentMarker, Path.Combine(_p.Data, "start.json"), Search.SearchService.IndexFile(_p), Path.Combine(_p.Data, "start.args"), Path.Combine(_p.Data, "search.args"), Path.Combine(_p.Data, "unstyled.json"), Path.Combine(_p.Data, "control.args"), Path.Combine(_p.Data, "explorer.window"), Path.Combine(_p.Data, "gadgets.args"), Path.Combine(_p.Data, "flip.args"), Path.Combine(_p.Data, "taskbar.args"), Path.Combine(_p.Data, "updates.json") }) foreach (var x in new[] { f, f + ".bak", f + ".tmp" }) File.Delete(x);
            if (Directory.Exists(_p.Data)) foreach (var f in Directory.GetFiles(_p.Data, "*.args")) File.Delete(f); // starts that were handed over but never read
            // Notes are something the user wrote: the file stays when there are any.
            var gadgets = Gadgets.GadgetLayout.FileOf(_p); if (!Gadgets.GadgetLayout.Load(_p).HasNotes) foreach (var x in new[] { gadgets, gadgets + ".bak", gadgets + ".tmp" }) File.Delete(x);
            if (Directory.Exists(_p.BackupDir)) Directory.Delete(_p.BackupDir, true); var packages = Path.Combine(_p.Data, "updates"); if (Directory.Exists(packages)) try { Directory.Delete(packages, true); } catch (IOException) { }
        }

        /// <summary>Values the theme wrote that something else has changed since.</summary>
        public List<string> Drift()
        {
            var b = LoadBaseline(); if (b == null) return new List<string>();
            return b.Registry.Where(e => e.Written != null && !(e.Name.Length == 0 && e.Path.Contains(Planner.Recycle)) && !e.Written.Equals(_reg.Read(e.Path, e.Name))).Select(e => e.Component + ": " + (e.Name.Length == 0 ? e.Path.Split('\\').Last() : e.Name)).ToList();
        }

        /// <summary>Adds the theme to Settings > Personalization > Themes, using the documented .theme format.</summary>
        void WriteThemeFile(Settings s)
        {
            var t = new StringBuilder();
            void L(string x) => t.Append(x).Append("\r\n");
            string wall = Path.IsPathRooted(s.Wallpaper ?? "") ? s.Wallpaper : Path.Combine(_p.Wallpapers, s.Wallpaper ?? "");
            L("[Theme]"); L("DisplayName=Frutiger Aero");
            L(@"[CLSID\" + Planner.Computer + @"\DefaultIcon]"); L("DefaultValue=" + Path.Combine(_p.Icons, "computer.ico") + ",0");
            L(@"[CLSID\" + Planner.UserFiles + @"\DefaultIcon]"); L("DefaultValue=" + Path.Combine(_p.Icons, "user_folder.ico") + ",0");
            L(@"[CLSID\" + Planner.Network + @"\DefaultIcon]"); L("DefaultValue=" + Path.Combine(_p.Icons, "network.ico") + ",0");
            L(@"[CLSID\" + Planner.Recycle + @"\DefaultIcon]"); L("Full=" + Path.Combine(_p.Icons, "recycle_full.ico") + ",0"); L("Empty=" + Path.Combine(_p.Icons, "recycle_empty.ico") + ",0");
            L(@"[Control Panel\Cursors]"); foreach (var c in Planner.CursorFiles) L(c.Key + "=" + Path.Combine(_p.Cursors, c.Value)); L("DefaultValue=Frutiger Aero");
            L(@"[Control Panel\Desktop]"); L("Wallpaper=" + wall); L("TileWallpaper=0"); L("WallpaperStyle=10");
            L("[VisualStyles]"); L(@"Path=%SystemRoot%\resources\themes\Aero\Aero.msstyles"); L("ColorStyle=NormalColor"); L("Size=NormalSize");
            L("AutoColorization=0"); L("ColorizationColor=0X" + Tint.Parse(s.AccentHex).Argb(0xC4).ToString("X8"));
            L("SystemMode=" + (s.TaskbarTone == Choice.BarLight ? "Light" : "Dark")); L("AppMode=" + (s.DarkApps ? "Dark" : "Light"));
            L("[MasterThemeSelector]"); L("MTSM=DABJDKT");
            try { Directory.CreateDirectory(Path.GetDirectoryName(_p.ThemeFile)); File.WriteAllText(_p.ThemeFile, t.ToString(), Encoding.Unicode); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { _log.Error("Write theme file", e); }
        }
    }

    public sealed class SystemEffects : ISystemEffects
    {
        readonly ProductPaths _p; readonly Log _log;
        public SystemEffects(ProductPaths p, Log log) { _p = p; _log = log; }
        public string Blocker() => Compatibility.Blocker();
        public void Notify(ISet<string> changed)
        {
            bool Did(string c) => changed == null || changed.Contains(c);
            if (Did("Cursors")) Native.ReloadCursors();
            if (Did("Screensaver")) using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Control Panel\Desktop"))
            {
                int.TryParse(k?.GetValue("ScreenSaveTimeOut") as string, out var t);
                if (string.IsNullOrEmpty(k?.GetValue("SCRNSAVE.EXE") as string)) Native.SetScreenSaver(false, 0); // none any more: also for this session, not only after signing in again
                else if (t > 0) Native.SetScreenSaver((k?.GetValue("ScreenSaveActive") as string) == "1", t);
            }
            if (Did("Colors")) using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Planner.Dwm)) if (k?.GetValue("ColorizationColor") is int c) Native.ThemeColorsChanged(unchecked((uint)c));
            if (Did("Colors")) { Native.SettingChange("ImmersiveColorSet"); Native.SettingChange("WindowsThemeElement"); RefreshTaskbarAccent(); }
            if (Did("Taskbar") || Did("Explorer")) Native.SettingChange("TraySettings");
            if (Did("Taskbar")) RefreshButtonSize();
            if (Did("Icons") || Did("Explorer")) Native.IconsChanged();
        }
        /// <summary>
        /// Explorer does not notice when IconSizePreference is deleted and keeps small buttons until it restarts.
        /// When the value is absent, show it the Windows default for a moment and then take the value away again.
        /// </summary>
        static void RefreshButtonSize()
        {
            const string name = "IconSizePreference";
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Planner.Advanced, true))
            {
                if (k == null || k.GetValue(name) != null) return;
                try { k.SetValue(name, 1, Microsoft.Win32.RegistryValueKind.DWord); Native.SettingChange("TraySettings"); Thread.Sleep(400); }
                finally { k.DeleteValue(name, false); }
            }
        }
        /// <summary>
        /// Explorer re-reads the taskbar colour only when AccentColorMenu changes while the accent taskbar is already on.
        /// When both change in one step it keeps the old colour, so move the value by one unit and straight back.
        /// </summary>
        static void RefreshTaskbarAccent()
        {
            using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Planner.Accent, true))
            {
                if (!(k?.GetValue("AccentColorMenu") is int v)) return;
                try { k.SetValue("AccentColorMenu", v ^ 1, Microsoft.Win32.RegistryValueKind.DWord); Native.SettingChange("ImmersiveColorSet"); Thread.Sleep(250); }
                finally { k.SetValue("AccentColorMenu", v, Microsoft.Win32.RegistryValueKind.DWord); }
                Native.SettingChange("ImmersiveColorSet");
            }
        }
        public void StartAgent() => AgentControl.StartOrReload(_p, _log);
        public void StopAgent() => AgentControl.Stop(_log);
    }

    public static class AgentControl
    {
        public const string MutexName = @"Local\FrutigerAero.Agent", ReloadEvent = @"Local\FrutigerAero.Agent.Reload", StopEvent = @"Local\FrutigerAero.Agent.Stop";
        /// <summary>Exists while File Explorer still holds the library of an earlier version, so that ordinary folders have the look of Windows until it restarts.</summary>
        public const string LeftoverEvent = @"Local\FrutigerAero.Skin.Leftover"; public static bool ExplorerHoldsOldPart { get { if (!EventWaitHandle.TryOpenExisting(LeftoverEvent, out var e)) return false; e.Dispose(); return true; } }
        public static bool IsRunning { get { if (!Mutex.TryOpenExisting(MutexName, out var m)) return false; m.Dispose(); return true; } }
        static bool Signal(string name) { if (!EventWaitHandle.TryOpenExisting(name, out var e)) return false; using (e) return e.Set(); }
        public static void StartOrReload(ProductPaths p, Log log)
        {
            if (IsRunning) { Signal(ReloadEvent); return; }
            if (!File.Exists(p.AgentExe)) { log.Warn("Agent not found: " + p.AgentExe); return; }
            UserEnvironment.Refresh(); // the agent hands its environment down to every program opened from Start, the taskbar and Explorer
            // Through the shell, so the long-lived agent does not inherit the caller's console or pipes.
            Process.Start(new ProcessStartInfo(p.AgentExe) { UseShellExecute = true, WorkingDirectory = p.Install })?.Dispose();
        }
        /// <param name="programs">Also closes Notepad, Paint and the others, because their files are about to be replaced or removed.</param>
        public static void Stop(Log log, bool programs = false)
        {
            foreach (var id in programs ? Companion.All.Concat(Companion.Programs).Concat(new[] { "App", "Offer" }) : Companion.All) if (!Companion.Close(id)) log.Warn("Aero " + id + " did not close in time.");
            if (!Signal(StopEvent)) return;
            for (int i = 0; i < 50 && IsRunning; i++) Thread.Sleep(100);
            if (IsRunning) log.Warn("The agent did not stop within 5 seconds.");
            foreach (var id in Companion.All) if (Companion.IsRunning(id)) Companion.Close(id); // soon after signing in the agent may have brought one back in the meantime
        }
    }

    public static class ExplorerControl
    {
        static bool Taskbar => Native.FindWindowExW(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null) != IntPtr.Zero; static string Exe => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        /// <summary>False on a PC that was set up with another shell; there nothing is started.</summary>
        static bool Usual() { foreach (var root in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine }) using (var k = root.OpenSubKey(@"Software\Microsoft\Windows NT\CurrentVersion\Winlogon")) if (k?.GetValue("Shell") is string s && s.Trim().Length > 0) return s.Trim().EndsWith("explorer.exe", StringComparison.OrdinalIgnoreCase); return true; }
        /// <summary>
        /// Without Explorer there is no desktop, only black. While and after an update this looks after it, and starts it when it has been gone for longer than
        /// Windows needs to bring it back by itself. Returns how often it had to.
        /// </summary>
        public static int KeepAlive(Log log, TimeSpan watch, Func<bool> there = null, Action start = null, int patience = 3000)
        {
            if (there == null && !Usual()) return 0; there = there ?? (() => Taskbar); start = start ?? (() => Process.Start(Exe)?.Dispose()); int started = 0; var clock = Stopwatch.StartNew(); long gone = -1;
            while (true)
            {
                if (there()) { gone = -1; if (clock.Elapsed >= watch) return started; } else if (gone < 0) gone = clock.ElapsedMilliseconds; else if (clock.ElapsedMilliseconds - gone >= patience) { if (started == 3) return started; log.Warn("Explorer was not running. It has been started."); start(); started++; gone = clock.ElapsedMilliseconds + patience; }
                Thread.Sleep(Math.Min(250, patience / 4 + 1));
            }
        }
        /// <summary>Restarts only this session's shell. Only ever called after the user asks for it.</summary>
        public static bool Restart(ThemeEngine engine)
        {
            var tray = Native.FindWindowExW(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null);
            if (tray != IntPtr.Zero)
            {
                Native.GetWindowThreadProcessId(tray, out var pid);
                try { using (var pr = Process.GetProcessById((int)pid)) { pr.Kill(); pr.WaitForExit(5000); } }
                catch (Exception e) when (e is InvalidOperationException || e is ArgumentException || e is System.ComponentModel.Win32Exception) { engine.Log.Error("Explorer restart", e); return false; }
            }
            for (int i = 0; i < 30; i++)
            {
                Thread.Sleep(200); // Winlogon normally brings the shell back by itself
                if (Native.FindWindowExW(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null) != IntPtr.Zero) break;
                if (i == 15) Process.Start(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe"))?.Dispose();
            }
            var st = engine.State; st.ExplorerRestartPending = false; Json.Save(engine.Paths.StateFile, st);
            return true;
        }
    }
}
