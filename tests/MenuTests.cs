using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace FrutigerAero.Tests
{
    /// <summary>Jump lists, own pins, keyboards, notifications and the entries of the desktop menu.</summary>
    public class MenuTests : IDisposable
    {
        readonly string _dir = Path.Combine(Path.GetTempPath(), "fa-menu-" + Guid.NewGuid().ToString("N")); ProductPaths Paths() { Directory.CreateDirectory(_dir); return new ProductPaths(_dir, _dir); } public void Dispose() { if (Directory.Exists(_dir)) Directory.Delete(_dir, true); }
        [Fact] public void The_file_of_a_jump_list_is_found_by_the_id_of_the_program() => Assert.Equal("f01b4d95cf55d32a", JumpLists.Hash("Microsoft.Windows.Explorer"), true);
        [Fact] public void Damaged_jump_lists_are_ignored() { var r = new Random(3); Assert.Empty(JumpLists.Parse(new byte[0])); for (int n = 0; n < 2000; n++) { var b = new byte[r.Next(0, 400)]; r.NextBytes(b); if (b.Length > 12 && n % 2 == 0) { BitConverter.GetBytes(2).CopyTo(b, 0); BitConverter.GetBytes(1).CopyTo(b, 4); BitConverter.GetBytes(0).CopyTo(b, 8); } Assert.NotNull(JumpLists.Parse(b)); } }

        [Fact] public void Pins_follow_Windows_until_the_user_changes_them_here()
        {
            var p = Paths(); var t = TaskbarPins.Load(p); var win = new List<string> { "a", "b", "c" }; Assert.Null(t.Own); Assert.Equal(win, t.Order(win)); t.Set("d", true, win); Assert.True(t.Has("D", win)); Assert.Equal(new[] { "a", "b", "c", "d" }, t.Order(win).ToArray());
            t.Set("a", false, win); Assert.False(t.Has("a", win)); t.Move("d", "b", win); Assert.Equal(new[] { "d", "b", "c" }, t.Order(win).ToArray()); Assert.Equal(new[] { "d", "b", "c" }, TaskbarPins.Load(p).Order(win).ToArray()); t.Follow(); Assert.Equal(win, TaskbarPins.Load(p).Order(win));
        }

        [Fact] public void Keyboards_are_read_from_the_two_lists_of_Windows()
        {
            var sub = new Dictionary<string, string> { ["00000809"] = "00000410", ["d0010809"] = "00000809" }; var l = Languages.Read(new[] { "00000809", "d0010809", null, "xyz", "00000809" }, k => sub.TryGetValue(k, out var v) ? v : null); Assert.Equal(new[] { "0809:00000410", "0809:00000809" }, l.Select(k => k.Code).ToArray());
        }
        [Fact] public void Windows_has_keyboards_to_add() { var l = Languages.Available(); Assert.Contains(l, k => k.Code == "0407:00000407"); Assert.All(l, k => { Assert.NotEqual("", k.Name); Assert.NotEqual("", k.LanguageName); }); Assert.Equal(l.Count, l.Select(k => k.Code).Distinct().Count()); }
        [Theory] [InlineData("Windows.SystemToast.SecurityAndMaintenance", "Security and maintenance")] [InlineData("Windows.SystemToast.AutoPlay", "Auto play")] [InlineData("Some.Program", null)] public void Senders_of_Windows_get_a_readable_name(string id, string name) => Assert.Equal(name, NoticeRules.Plain(id));

        [Fact] public void The_menu_of_the_desktop_leads_to_the_Aero_pages_with_plain_commands()
        {
            var p = Paths(); List<RegChange> Plan(Settings s) => Planner.Build(s, p, new List<DriveSlot>()).Where(x => x.Path.Contains("DesktopBackground")).ToList(); var l = Plan(new Settings()); Assert.Empty(Plan(new Settings { DesktopMenu = false }));
            Assert.Equal(2, l.Count(x => x.Name == "LegacyDisable")); var run = l.Where(x => x.Path.EndsWith(@"\command")).ToList(); Assert.Equal(2, run.Count); Assert.All(run, x => { Assert.Contains("\"" + p.AppExe + "\" /page ", x.Value.ToString()); Assert.Equal("", x.Name); }); Assert.DoesNotContain(l, x => x.Name == "DelegateExecute"); // nothing that runs inside another program
        }
        [Fact] public void Older_settings_get_the_full_menus_only_with_the_main_look()
        {
            Settings R(string profile, int rev) => Json.Read<Settings>("{\"Profile\":\"" + profile + "\",\"ClassicContextMenu\":false,\"Revision\":" + rev + "}").Normalize(); Assert.True(R(Profiles.Frutiger, 4).ClassicContextMenu); Assert.False(R(Profiles.Frutiger, 5).ClassicContextMenu); Assert.False(R(Profiles.Custom, 4).ClassicContextMenu); Assert.True(R(Profiles.Custom, 4).AeroKeys); Assert.True(Profiles.Create(Profiles.Frutiger).ClassicContextMenu);
        }
    }
}
