using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace FrutigerAero.Tests
{
    public sealed class VencordTests : IDisposable
    {
        readonly string _dir = Path.Combine(Path.GetTempPath(), "fa-vencord-" + Guid.NewGuid().ToString("N")); readonly ProductPaths _p; readonly VencordFacet _f; readonly Settings _on = new Settings { VencordTheme = true };
        static readonly string Css = File.ReadAllText(Path.Combine(Root(), "assets", "Vencord", VencordFacet.FileName)); static readonly string Code = Regex.Replace(Css, @"/\*.*?\*/", "", RegexOptions.Singleline);
        static string Root() { var d = AppContext.BaseDirectory; while (!File.Exists(Path.Combine(d, "Directory.Build.props"))) d = Path.GetDirectoryName(d); return d; }
        public VencordTests() { _p = new ProductPaths(Path.Combine(_dir, "app"), Path.Combine(_dir, "data")); Directory.CreateDirectory(Path.Combine(_p.Assets, "Vencord")); File.WriteAllText(Path.Combine(_p.Assets, "Vencord", VencordFacet.FileName), Css); _f = new VencordFacet(_p, Path.Combine(_dir, "roaming")); }
        public void Dispose() => Directory.Delete(_dir, true);
        void Install() => Directory.CreateDirectory(Path.Combine(_dir, "roaming", "Vencord"));

        [Fact] public void Off_by_default_in_every_profile_and_never_without_Vencord()
        {
            foreach (var n in Profiles.Names) Assert.False(Profiles.Create(n).VencordTheme); Assert.False(_f.Wanted(_on)); Install(); Assert.True(_f.Wanted(_on)); Assert.False(_f.Wanted(new Settings()));
        }
        [Fact] public void The_theme_comes_and_goes_without_a_trace()
        {
            Install(); var o = _f.Capture(); _f.Apply(_on, o); var t = File.ReadAllText(_f.Target); Assert.True(VencordFacet.Ours(t)); Assert.StartsWith("/**", t); _f.Apply(_on, o); Assert.Equal(t, File.ReadAllText(_f.Target));
            _f.Apply(new Settings { VencordTheme = true, AccentHex = "#7F78C8" }, o); Assert.Contains("--fa-accent: #7F78C8;", File.ReadAllText(_f.Target)); _f.Restore(o); Assert.False(Directory.Exists(_f.Folder)); _f.Restore(o);
        }
        [Fact] public void Other_themes_and_an_empty_folder_of_the_user_stay()
        {
            Install(); Directory.CreateDirectory(_f.Folder); var o = _f.Capture(); _f.Apply(_on, o); _f.Restore(o); Assert.True(Directory.Exists(_f.Folder)); var mine = Path.Combine(_f.Folder, "mine.theme.css"); File.WriteAllText(mine, "x"); _f.Apply(_on, o); _f.Restore(new Dictionary<string, string> { ["folder"] = "none" }); Assert.Equal("x", File.ReadAllText(mine));
        }
        [Fact] public void A_file_the_user_edited_is_neither_updated_nor_removed()
        {
            Install(); var o = _f.Capture(); _f.Apply(_on, o); var t = File.ReadAllText(_f.Target).Replace("#7CC243", "#FF0000"); File.WriteAllText(_f.Target, t); Assert.False(VencordFacet.Ours(t)); _f.Apply(new Settings { VencordTheme = true, AccentHex = "#0E8C97" }, o); _f.Restore(o); Assert.Equal(t, File.ReadAllText(_f.Target));
        }

        [Fact] public void The_theme_is_complete_and_loads_nothing_from_elsewhere()
        {
            foreach (var h in new[] { "@name", "@author", "@description", "@version" }) Assert.Matches(@"^ \* " + h + " \\S", Regex.Match(Css.Replace("\r", ""), @"^ \* " + h + ".*$", RegexOptions.Multiline).Value);
            Assert.Equal(Code.Count(c => c == '{'), Code.Count(c => c == '}')); Assert.Equal(Code.Count(c => c == '('), Code.Count(c => c == ')')); foreach (var bad in new[] { "url(", "@import", "@font-face", "http", "javascript:", "!important" }) Assert.DoesNotContain(bad, Code);
            var set = new HashSet<string>(Regex.Matches(Code, @"(--fa-[\w-]+)\s*:").Cast<Match>().Select(m => m.Groups[1].Value)); Assert.All(Regex.Matches(Code, @"var\((--fa-[\w-]+)").Cast<Match>().Select(m => m.Groups[1].Value), v => Assert.Contains(v, set));
        }
        [Fact] public void No_class_name_depends_on_a_part_that_Discord_changes() => Assert.All(Regex.Matches(Code, @"\[class\*=""([^""]+)""\]").Cast<Match>(), m => Assert.Matches(@"^[A-Za-z-]+_?$", m.Groups[1].Value));

        static Dictionary<string, string> Look(string theme) => Regex.Matches(Regex.Match(Code, @"\." + theme + @":not\([^{]*\{(.*?)\n\}", RegexOptions.Singleline).Groups[1].Value, @"(--[\w-]+):\s*([^;]+);").Cast<Match>().ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);
        /// <summary>A colour of the theme as it looks on top of another one. Understands #RRGGBB and rgb(r g b / a).</summary>
        static Tint On(string v, Tint below)
        {
            if (Tint.TryParse(v, out var t)) return t; var m = Regex.Match(v, @"^rgb\((\d+) (\d+) (\d+) / (\.\d+)\)$"); Assert.True(m.Success, v); double a = double.Parse("0" + m.Groups[4].Value, System.Globalization.CultureInfo.InvariantCulture);
            return below.Mix(new Tint(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)), a);
        }
        // the sky at its darkest and lightest, so that every place on the panes is covered
        [Theory, InlineData("theme-light", "#8FC48A", "#FFFFFF"), InlineData("theme-dark", "#04182A", "#2A7FA0")]
        public void Text_stays_readable_on_every_surface(string theme, string low, string high)
        {
            var v = Look(theme); var solid = new[] { "--background-base-lowest", "--background-base-lower", "--background-base-low", "--background-surface-high", "--background-surface-higher", "--background-surface-highest", "--modal-background", "--card-background-default", "--embed-background", "--chat-background-default" };
            var under = solid.Select(n => (n, c: On(v[n], Tint.White))).ToList(); foreach (var sky in new[] { low, high }) foreach (var pane in new[] { "--fa-chat", "--fa-pane", "--fa-menu" }) under.Add((pane + " over " + sky, On(v[pane], Tint.Parse(sky))));
            foreach (var u in under) foreach (var text in new[] { "--text-strong", "--text-default", "--text-subtle", "--text-muted", "--text-link", "--channels-default", "--interactive-text-default", "--interactive-text-active" })
                { var c = Tint.Contrast(On(v[text], u.c), u.c); Assert.True(c >= 4.5, theme + ": " + text + " on " + u.n + " is only " + c.ToString("0.00")); }
            foreach (var n in new[] { "default", "hover", "active" }) Assert.True(Tint.Contrast(Tint.Parse(v["--control-secondary-text-" + n]), Tint.Parse(v["--control-secondary-background-" + n])) >= 4.5, n);
        }
        [Fact] public void White_text_is_readable_on_main_buttons_with_every_accent()
        {
            foreach (var hex in Tint.Palettes.Values.Concat(new[] { "#FFFFFF", "#000000", "#FFFF00" })) { var b = VencordFacet.Button(Tint.Parse(hex)); Assert.True(Tint.Contrast(b, Tint.White) >= 4.5, hex); var css = VencordFacet.Build(Css, new Settings { AccentHex = hex }); Assert.Contains("--fa-button: " + b.Hex + ";", css); Assert.Matches(@"--fa-button-hsl: [\d.]+ [\d.]+% [\d.]+%;", css); }
        }
    }
}
