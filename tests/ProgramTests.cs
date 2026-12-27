using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace FrutigerAero.Tests
{
    public sealed class ProgramTests
    {
        static string Root { get { var d = AppDomain.CurrentDomain.BaseDirectory; while (!File.Exists(Path.Combine(d, "build.ps1"))) d = Path.GetDirectoryName(d); return d; } }
        static readonly string[] None = new string[0];
        static List<RegChange> Plan(Settings s) => Planner.Build(s, new ProductPaths(@"C:\App", @"C:\Data"), new DriveSlot[0]);

        // ---- Aero Explorer ----
        [Fact] public void Folders_open_in_Aero_Explorer_only_when_wanted()
        {
            var on = Plan(new Settings()); var off = Plan(new Settings { AeroExplorer = false }); Assert.DoesNotContain(off, x => x.Path.Contains(Planner.OpenVerb) || x.Value?.Data as string == Planner.OpenVerb || x.Path.Contains("opennewwindow"));
            foreach (var c in new[] { "Directory", "Drive", @"CLSID\" + Planner.Computer, @"CLSID\" + Planner.Recycle }) { var shell = @"Software\Classes\" + c + @"\shell"; Assert.Contains(on, x => x.Path == shell && x.Name == "" && x.Value.Data as string == Planner.OpenVerb); Assert.Contains(on, x => x.Path == shell + "\\" + Planner.OpenVerb + @"\command" && ((string)x.Value.Data).StartsWith("\"C:\\App\\AeroExplorer.exe\" \"")); }
            Assert.Contains(on, x => x.Path.EndsWith(@"opennewwindow\command") && x.Name == "DelegateExecute" && (string)x.Value.Data == ""); Assert.DoesNotContain(on, x => x.Path.EndsWith(@"\shell\open\command")); // "Open" of Windows itself is never replaced
        }
        [Fact] public void The_Windows_look_stays_with_Modern_Aero() => Assert.False(Profiles.Create(Profiles.Modern).AeroExplorer);
        [Theory]
        [InlineData(@"C:\.", @"C:\", null)] [InlineData(@"C:\Users\A B\.", @"C:\Users\A B", null)] [InlineData(@"C:\Users\", @"C:\Users", null)] [InlineData("D:", @"D:\", null)] [InlineData("::{645FF040-5081-101B-9F08-00AA002F954E}", "::{645FF040-5081-101B-9F08-00AA002F954E}", null)]
        [InlineData("shell:Personal", "shell:Personal", null)] [InlineData(@"C:\a.b", @"C:\a.b", null)] [InlineData("/select,\"C:\\x y\\f.txt\"", @"C:\x y", @"C:\x y\f.txt")] [InlineData(@"/select,C:\f.txt", @"C:\", @"C:\f.txt")]
        public void Command_lines_are_understood(string arg, string folder, string select) { ExplorerArguments.Parse(new[] { arg }, out var f, out var s); Assert.Equal(folder, f); Assert.Equal(select, s); }
        [Fact] public void No_arguments_mean_the_start_place() { ExplorerArguments.Parse(None, out var f, out var s); Assert.Null(f); Assert.Null(s); }

        // ---- styling other programs ----
        [Theory]
        [InlineData("explorer", "CabinetWClass", true)] [InlineData("someapp", "WindowsForms10.Window.8.app.0.1", true)] [InlineData("someapp", "Chrome_WidgetWin_1", false)] [InlineData("notepad++", "Notepad++", false)] [InlineData("", "WindowsForms10.Window.8", false)]
        public void Only_known_kinds_of_programs_are_styled(string name, string cls, bool yes) => Assert.Equal(yes, StyleRules.Allowed(name, cls, None, None, None));
        [Theory] [InlineData("consent")] [InlineData("keepass")] [InlineData("discord")] [InlineData("chrome")] [InlineData("easyanticheat")] [InlineData("securityhealthsystray")] [InlineData("aeroexplorer")]
        public void Some_programs_are_never_styled_even_when_asked_for(string name) => Assert.False(StyleRules.Allowed(name, "WindowsForms10.Window.8", new[] { name }, None, None));
        [Fact] public void Added_excluded_and_failed_programs_are_respected()
        {
            Assert.True(StyleRules.Allowed("notepad++", "Notepad++", new[] { StyleRules.Clean(" Notepad++.EXE ") }, None, None)); Assert.False(StyleRules.Allowed("explorer", "Progman", None, new[] { "explorer" }, None)); Assert.False(StyleRules.Allowed("explorer", "Progman", new[] { "explorer" }, None, new[] { "explorer" }));
        }
        [Fact] public void Parts_that_reach_into_other_programs_are_off_until_asked_for() { foreach (var n in Profiles.Names) { var s = Profiles.Create(n); Assert.False(s.StylePrograms); Assert.False(s.AppFrames); } }
        [Fact] public void Settings_from_an_older_version_get_sensible_values() { var s = Json.Read<Settings>("{\"Profile\":\"Custom\"}").Normalize(); Assert.True(s.AeroExplorer); Assert.False(s.StylePrograms); Assert.Contains("Discord", s.FramedApps); Assert.Empty(s.StyledApps); }

        // ---- icons ----
        static IEnumerable<Match> Map() => File.ReadAllLines(Path.Combine(Root, @"assets\Icons\icons.map")).Where(l => l.Trim().Length > 0 && l[0] != '#').Select(l => { var m = Regex.Match(l.Trim(), @"^(\S+) (\S+) = ([^,]+?)(?:,(\d+))?$"); Assert.True(m.Success, "Not understood: " + l); return m; });
        [Fact] public void Every_replacement_icon_exists()
        {
            var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows); foreach (var m in Map()) { var src = m.Groups[3].Value; if (src[0] == '@') Assert.True(File.Exists(Path.Combine(Root, @"assets\Icons", src.Substring(1))), src); else { Assert.True(m.Groups[4].Success, src); Assert.True(File.Exists(Path.Combine(win, "System32", src)) || File.Exists(Path.Combine(win, src)) || Server, src); } }
        }
        /// <summary>Windows Server, on which GitHub runs these tests, lacks some libraries of the desktop editions. An icon whose source is missing stays as it is.</summary>
        static bool Server => "Server".Equals(Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "InstallationType", null));
        [Fact] public void No_icon_is_replaced_twice() { var all = Map().SelectMany(m => m.Groups[2].Value.Split(',').Select(i => m.Groups[1].Value + " " + i)).ToList(); Assert.Equal(all.Count, all.Distinct().Count()); }
        [Fact] public void Security_shields_keep_their_picture() { var shields = new[] { "78", "104", "105", "106", "107" }; Assert.DoesNotContain(Map(), m => m.Groups[1].Value == "imageres.dll" && m.Groups[2].Value.Split(',').Intersect(shields).Any()); }
        [Fact] public void File_type_icons_are_part_of_the_product()
        {
            foreach (var c in Plan(new Settings()).Where(x => x.Component == "Icons" && x.Path.EndsWith("DefaultIcon"))) { var f = ((string)c.Value.Data).Split(',')[0]; Assert.True(File.Exists(Path.Combine(Root, @"assets\Icons", Path.GetFileName(f))), f); }
        }
    }
}
