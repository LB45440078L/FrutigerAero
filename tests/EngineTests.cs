using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using Xunit;

namespace FrutigerAero.Tests
{
    sealed class FakeEffects : ISystemEffects
    {
        public string Block; public int Notified, Started, Stopped;
        public string Blocker() => Block; public ISet<string> Changed; public void Notify(ISet<string> c) { Notified++; Changed = c; } public void StartAgent() => Started++; public void StopAgent() => Stopped++;
    }
    sealed class FakeFacet : IFacet
    {
        public string Value = "user", Name = "Fake"; public bool FailApply, FailCapture; public string Id => Name; public bool Wanted(Settings s) => s.Cursors;
        public Dictionary<string, string> Capture() { if (FailCapture) throw new InvalidOperationException("no capture"); return new Dictionary<string, string> { ["v"] = Value }; }
        public void Apply(Settings s, IReadOnlyDictionary<string, string> o) { Value = "theme"; if (FailApply) throw new InvalidOperationException("no apply"); }
        public void Restore(IReadOnlyDictionary<string, string> o) => Value = o["v"];
    }
    /// <summary>Real registry store with faults: throws after N writes, or denies chosen names.</summary>
    sealed class Faulty : IRegistryStore
    {
        readonly IRegistryStore _i; public int FailAfter = int.MaxValue; public string Deny; public Exception With = new IOException("disk"); int _n;
        public Faulty(IRegistryStore i) { _i = i; }
        public bool KeyExists(string p) => _i.KeyExists(p); public RegValue Read(string p, string n) => _i.Read(p, n); public void DeleteValue(string p, string n) => _i.DeleteValue(p, n); public bool DeleteKeyIfEmpty(string p) => _i.DeleteKeyIfEmpty(p);
        public void Write(string p, string n, RegValue v) { if (n == Deny) throw new UnauthorizedAccessException(); if (++_n > FailAfter) { FailAfter = int.MaxValue; throw With; } _i.Write(p, n, v); }
    }

    public sealed class EngineTests : IDisposable
    {
        const string Parent = @"Software\FrutigerAeroTests"; readonly string _root = Parent + "\\" + Guid.NewGuid().ToString("N"), _dir = Path.Combine(Path.GetTempPath(), "fa-tests-" + Guid.NewGuid().ToString("N"));
        readonly UserRegistry _reg; readonly FakeEffects _fx = new FakeEffects(); readonly FakeFacet _facet = new FakeFacet(); readonly ProductPaths _p;
        static readonly DriveSlot[] Drives = { new DriveSlot { Letter = "C", IconFile = "drive_system.ico" }, new DriveSlot { Letter = "E", IconFile = "drive_usb.ico" } };

        public EngineTests()
        {
            _reg = new UserRegistry(_root); _p = new ProductPaths(@"C:\Program Files\FrutigerAero", _dir); Directory.CreateDirectory(_dir);
            // A deliberately untidy "existing user": odd types, custom values, partly missing keys.
            _reg.Write(Planner.Personalize, "AppsUseLightTheme", RegValue.Dword(0)); _reg.Write(Planner.Dwm, "AccentColor", RegValue.Dword(0xFFD47800));
            _reg.Write(@"Control Panel\Cursors", "Arrow", RegValue.ExpandSz(@"%SystemRoot%\cursors\aero_arrow.cur")); _reg.Write(@"Control Panel\Cursors", "Help", RegValue.Sz(""));
            _reg.Write(@"Control Panel\Cursors", "", RegValue.Sz("My cursors")); _reg.Write(@"Control Panel\Cursors", "CursorBaseSize", RegValue.Dword(48));
            _reg.Write(Planner.Advanced, "TaskbarAl", RegValue.Sz("wrong type on purpose")); _reg.Write(Planner.Advanced, "Hidden", RegValue.Dword(1));
            _reg.Write(@"Software\Classes\txtfile\DefaultIcon", "", RegValue.Sz(@"C:\mine\notes.ico")); _reg.Write(@"Software\Classes\Folder\shell\mytool", "", RegValue.Sz("Open with my tool"));
            _reg.Write(@"AppEvents\Schemes", "", RegValue.Sz(".Default")); _reg.Write(@"AppEvents\Schemes\Apps\.Default\SystemHand\.Current", "", RegValue.ExpandSz(@"%SystemRoot%\media\Windows Foreground.wav"));
            _reg.Write(Planner.Run, "SomeoneElse", RegValue.Sz("other.exe")); _reg.Write(Planner.Accent, "AccentPalette", RegValue.Binary(Enumerable.Range(0, 32).Select(i => (byte)i).ToArray()));
        }
        public void Dispose() { Registry.CurrentUser.DeleteSubKeyTree(_root, false); try { Registry.CurrentUser.DeleteSubKey(Parent, false); } catch (InvalidOperationException) { } Directory.Delete(_dir, true); }

        ThemeEngine Engine(IRegistryStore r = null) => new ThemeEngine(_p, r ?? _reg, new IFacet[] { _facet }, _fx, new Log(null), () => Drives);
        /// <summary>Every key and value under the test root, with types: used to prove byte-for-byte restoration.</summary>
        string Dump()
        {
            var o = new List<string>(); void Walk(RegistryKey k, string p) { o.Add(p + "\\"); foreach (var n in k.GetValueNames().OrderBy(x => x, StringComparer.Ordinal)) o.Add(p + "|" + n + "=" + RegValue.FromRaw(k.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames), k.GetValueKind(n))); foreach (var s in k.GetSubKeyNames().OrderBy(x => x, StringComparer.Ordinal)) using (var c = k.OpenSubKey(s)) Walk(c, p + "\\" + s); }
            using (var k = Registry.CurrentUser.OpenSubKey(_root)) Walk(k, ""); return string.Join("\n", o);
        }

        [Theory, InlineData(Profiles.Classic), InlineData(Profiles.Vista), InlineData(Profiles.Frutiger), InlineData(Profiles.Modern)]
        public void Restore_returns_the_registry_to_exactly_what_it_was(string profile)
        {
            var before = Dump(); var e = Engine(); var r = e.Apply(Profiles.Create(profile)); Assert.True(r.Success, r.Message); Assert.Empty(r.Problems); Assert.NotEqual(before, Dump()); Assert.Equal("theme", _facet.Value);
            var u = e.Restore(); Assert.True(u.Success, u.Message); Assert.Equal(before, Dump()); Assert.Equal("user", _facet.Value); Assert.False(File.Exists(_p.BaselineFile)); Assert.False(File.Exists(_p.ThemeFile)); Assert.Equal(EngineState.Clean, e.State.Phase);
        }

        [Fact] public void Switching_through_every_profile_still_restores_the_first_original()
        {
            var before = Dump(); var e = Engine(); foreach (var p in new[] { Profiles.Vista, Profiles.Modern, Profiles.Classic, Profiles.Frutiger, Profiles.Classic }) Assert.True(e.Apply(Profiles.Create(p)).Success); Assert.True(e.Restore().Success); Assert.Equal(before, Dump());
        }
        [Fact] public void Values_only_the_previous_profile_wanted_go_back_to_the_original()
        {
            var e = Engine(); e.Apply(Profiles.Create(Profiles.Classic)); Assert.Equal(RegValue.Dword(0), _reg.Read(Planner.Advanced, "TaskbarAl")); Assert.True(_reg.KeyExists(Planner.ClassicMenu));
            e.Apply(Profiles.Create(Profiles.Modern)); Assert.Equal("wrong type on purpose", _reg.Read(Planner.Advanced, "TaskbarAl").Data); Assert.False(_reg.KeyExists(Planner.ClassicMenu));
        }
        [Fact] public void Applying_twice_changes_nothing_the_second_time() { var e = Engine(); e.Apply(Profiles.Create(Profiles.Frutiger)); var a = Dump(); e.Apply(Profiles.Create(Profiles.Frutiger)); Assert.Equal(a, Dump()); Assert.Empty(e.Drift()); Assert.Empty(_fx.Changed); }

        [Theory, InlineData(0), InlineData(1), InlineData(17), InlineData(40), InlineData(70)]
        public void A_failure_part_way_through_rolls_everything_back(int writes)
        {
            var before = Dump(); var e = Engine(new Faulty(_reg) { FailAfter = writes }); var r = e.Apply(Profiles.Create(Profiles.Classic)); Assert.False(r.Success); Assert.Contains("restored", r.Message); Assert.Equal(before, Dump()); Assert.Equal(EngineState.Clean, e.State.Phase);
        }
        [Theory, InlineData(EngineState.Applying), InlineData(EngineState.Restoring)]
        public void A_power_cut_is_undone_on_the_next_start(string phase)
        {
            var before = Dump(); var e = Engine(); e.Apply(Profiles.Create(Profiles.Vista)); var st = e.State; st.Phase = phase; Json.Save(_p.StateFile, st); _reg.DeleteValue(Planner.Dwm, "ColorizationColor");
            var r = Engine().RecoverIfInterrupted(); Assert.NotNull(r); Assert.True(r.Success); Assert.Equal(before, Dump()); Assert.Null(Engine().RecoverIfInterrupted());
        }
        [Fact] public void The_backup_is_on_disk_before_the_first_write()
        {
            var f = new Faulty(_reg) { FailAfter = 0, With = new OutOfMemoryException() }; Baseline seen = null; var e = new ThemeEngine(_p, new Spy(f, () => seen = seen ?? Json.Load<Baseline>(_p.BaselineFile)), new IFacet[0], _fx, new Log(null), () => Drives); e.Apply(Profiles.Create(Profiles.Classic));
            Assert.NotNull(seen); Assert.Equal(Planner.Build(Profiles.Create(Profiles.Classic), _p, Drives).Count, seen.Registry.Count);
        }
        sealed class Spy : IRegistryStore { readonly IRegistryStore _i; readonly Action _a; public Spy(IRegistryStore i, Action a) { _i = i; _a = a; } public bool KeyExists(string p) => _i.KeyExists(p); public RegValue Read(string p, string n) => _i.Read(p, n); public void Write(string p, string n, RegValue v) { _a(); _i.Write(p, n, v); } public void DeleteValue(string p, string n) => _i.DeleteValue(p, n); public bool DeleteKeyIfEmpty(string p) => _i.DeleteKeyIfEmpty(p); }

        [Fact] public void A_value_Windows_protects_is_reported_and_the_rest_still_applies() { var e = Engine(new Faulty(_reg) { Deny = "TaskbarAl" }); var r = e.Apply(Profiles.Create(Profiles.Classic)); Assert.True(r.Success); Assert.Single(r.Problems); Assert.Contains("TaskbarAl", r.Problems[0]); Assert.Equal(RegValue.Dword(1), _reg.Read(Planner.Personalize, "AppsUseLightTheme")); }
        [Fact] public void A_failing_facet_is_undone_and_reported() { _facet.FailApply = true; var r = Engine().Apply(Profiles.Create(Profiles.Frutiger)); Assert.True(r.Success); Assert.Single(r.Problems); Assert.Equal("user", _facet.Value); }
        [Fact] public void A_facet_that_cannot_be_backed_up_is_never_applied() { _facet.FailCapture = true; var r = Engine().Apply(Profiles.Create(Profiles.Frutiger)); Assert.True(r.Success); Assert.Equal("user", _facet.Value); Assert.Contains("left alone", r.Problems[0]); }
        [Fact] public void A_contrast_theme_blocks_everything() { var before = Dump(); _fx.Block = "contrast"; var r = Engine().Apply(Profiles.Create(Profiles.Frutiger)); Assert.False(r.Success); Assert.Equal(before, Dump()); Assert.False(File.Exists(_p.BaselineFile)); }
        [Fact] public void A_damaged_backup_stops_apply_and_restore() { var e = Engine(); e.Apply(Profiles.Create(Profiles.Frutiger)); var a = Dump(); File.WriteAllText(_p.BaselineFile, "{oops"); File.WriteAllText(_p.BaselineFile + ".bak", ""); Assert.False(e.Apply(Profiles.Create(Profiles.Vista)).Success); Assert.False(e.Restore().Success); Assert.Equal(a, Dump()); }
        [Fact] public void The_previous_copy_is_used_when_the_backup_file_is_torn() { var before = Dump(); var e = Engine(); e.Apply(Profiles.Create(Profiles.Frutiger)); Assert.True(File.Exists(_p.BaselineFile + ".bak")); File.WriteAllText(_p.BaselineFile, "{\"Registry\": ["); Assert.True(e.Restore().Success); Assert.Equal(before, Dump()); }
        [Fact] public void Keys_the_user_added_inside_ours_survive() { var e = Engine(); e.Apply(Profiles.Create(Profiles.Classic)); _reg.Write(@"Software\Classes\Directory\shell\mine", "", RegValue.Sz("x")); e.Restore(); Assert.NotNull(_reg.Read(@"Software\Classes\Directory\shell\mine", "")); Assert.False(_reg.KeyExists(@"Software\Classes\Directory\DefaultIcon")); }
        [Fact] public void Restore_without_a_backup_is_harmless() { var before = Dump(); Assert.True(Engine().Restore().Success); Assert.Equal(before, Dump()); }
        [Fact] public void Purge_keeps_the_backup_until_a_restore_succeeded() { var e = Engine(); e.Apply(Profiles.Create(Profiles.Frutiger)); e.Purge(); Assert.True(File.Exists(_p.BaselineFile)); e.Restore(); e.Purge(); Assert.Equal(new[] { "logs" }, Directory.GetFileSystemEntries(_dir).Select(Path.GetFileName)); }
        [Fact] public void Drift_names_what_changed() { var e = Engine(); e.Apply(Profiles.Create(Profiles.Frutiger)); _reg.Write(Planner.Dwm, "AccentColor", RegValue.Dword(1)); Assert.Equal(new[] { "Colors: AccentColor" }, e.Drift()); }
        [Fact] public void The_agent_starts_only_when_a_setting_needs_it() { var s = Profiles.Create(Profiles.Modern); s.FrameStyle = Choice.FrameOff; s.BorderGlow = s.TaskbarSheen = s.AeroStart = s.AeroSearch = s.Gadgets = s.AeroFlip = s.AppIcons = false; s.Corners = Choice.CornerDefault; Engine().Apply(s); Assert.Equal(0, _fx.Started); Assert.Null(_reg.Read(Planner.Run, Planner.RunValue)); Assert.Equal("other.exe", _reg.Read(Planner.Run, "SomeoneElse").Data); }

        [Fact] public void The_folder_command_appears_and_goes_without_touching_other_commands()
        {
            const string shell = @"Software\Classes\Directory\shell"; _reg.Write(shell + @"\other", "", RegValue.Sz("Other")); var before = Dump(); var s = Profiles.Create(Profiles.Modern); Assert.True(s.SearchInExplorer); Engine().Apply(s); var cmd = _reg.Read(shell + @"\FrutigerAero.Search\command", "").Data.ToString(); Assert.EndsWith("AeroSearch.exe\" /in \"%V.\"", cmd); Assert.StartsWith("\"", cmd);
            s.SearchInExplorer = false; Engine().Apply(s); Assert.False(_reg.KeyExists(shell + @"\FrutigerAero.Search")); Assert.Equal("Other", _reg.Read(shell + @"\other", "").Data); s.SearchInExplorer = true; Engine().Apply(s); Engine().Restore(); Assert.Equal(before, Dump());
        }
        [Fact] public void Shake_is_written_only_when_asked_and_restored() { var s = Profiles.Create(Profiles.Modern); Engine().Apply(s); Assert.Null(_reg.Read(Planner.Advanced, "DisallowShaking")); s.AeroShake = Choice.On; Engine().Apply(s); Assert.Equal(0, Convert.ToInt32(_reg.Read(Planner.Advanced, "DisallowShaking").Data)); Engine().Restore(); Assert.Null(_reg.Read(Planner.Advanced, "DisallowShaking")); }
        [Fact] public void Upgrading_does_not_bring_gadgets_or_menu_entries_by_itself() { var s = Json.Read<Settings>("{\"Profile\":\"Custom\",\"AeroStart\":true}").Normalize(); Assert.False(s.Gadgets); Assert.False(s.Sidebar); Assert.False(s.SearchInExplorer); Assert.Contains("AppData", s.SearchSkip); }
        [Fact] public void Uninstalling_keeps_notes_and_removes_everything_else()
        {
            var e = Engine(); var f = Gadgets.GadgetLayout.FileOf(_p); var l = new Gadgets.GadgetLayout(); l.Items.Add(new Gadgets.GadgetData { Kind = "notes" }); Json.Save(f, l); e.Purge(); Assert.False(File.Exists(f)); l.Items[0]["note0"] = "keep me"; Json.Save(f, l); File.WriteAllText(Search.SearchService.IndexFile(_p), "x"); e.Purge(); Assert.True(File.Exists(f)); Assert.False(File.Exists(Search.SearchService.IndexFile(_p)));
        }

        [Fact] public void The_standalone_recovery_script_restores_everything_without_our_code()
        {
            var before = Dump(); Assert.True(Engine().Apply(Profiles.Create(Profiles.Classic)).Success); Assert.NotEqual(before, Dump());
            var script = Path.Combine(ModelAndAssetTests.Repo, "recovery", "Restore-WindowsLook.ps1"); var i = new System.Diagnostics.ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + script + "\" -DataFolder \"" + _dir + "\" -RegistryRoot \"" + _root + "\" -RegistryOnly") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
            using (var p = System.Diagnostics.Process.Start(i)) { var o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd(); p.WaitForExit(); Assert.True(p.ExitCode == 0, o); } Assert.Equal(before, Dump());
        }

        [Fact] public void Every_registry_type_survives_a_round_trip()
        {
            using (var k = Registry.CurrentUser.CreateSubKey(_root + "\\types"))
            {
                k.SetValue("d", -1, RegistryValueKind.DWord); k.SetValue("q", long.MinValue, RegistryValueKind.QWord); k.SetValue("m", new[] { "a", "", "é\"" }, RegistryValueKind.MultiString); k.SetValue("m0", new string[0], RegistryValueKind.MultiString); k.SetValue("b", new byte[] { 0, 255 }, RegistryValueKind.Binary); k.SetValue("n", new byte[] { 7 }, RegistryValueKind.None); k.SetValue("x", "%TEMP%\\a", RegistryValueKind.ExpandString); k.SetValue("s", "ünï\"\\\n", RegistryValueKind.String);
                foreach (var n in k.GetValueNames()) { var v = Json.Read<RegValue>(Json.Write(_reg.Read("types", n))); _reg.Write("copy", n, v); Assert.Equal(_reg.Read("types", n), _reg.Read("copy", n)); }
            }
        }
    }
}
