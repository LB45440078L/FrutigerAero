using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace FrutigerAero.Tests
{
    public sealed class ModelAndAssetTests
    {
        internal static readonly string Repo = Find(); static string Find() { var d = AppDomain.CurrentDomain.BaseDirectory; while (!File.Exists(Path.Combine(d, "Directory.Build.props"))) d = Path.GetDirectoryName(d); return d; }
        static string Asset(params string[] p) => Path.Combine(new[] { Repo, "assets" }.Concat(p).ToArray());

        [Fact] public void Settings_survive_a_round_trip_and_older_files_get_defaults() { var s = Profiles.Create(Profiles.Deep); s.ExcludedApps.Add("game.exe"); Assert.Equal(Json.Write(s), Json.Write(s.Clone())); var old = Json.Read<Settings>("{\"Profile\":\"Custom\",\"Sounds\":false}"); Assert.False(old.Sounds); Assert.True(old.Cursors); Assert.Equal(60, old.GlassIntensity); }
        [Fact] public void Bad_values_are_corrected() { var s = new Settings { GlassIntensity = 900, AccentHex = "red", FrameStyle = "Lava", SlideshowMinutes = 0, TaskbarAlign = null }.Normalize(); Assert.Equal(100, s.GlassIntensity); Assert.Equal(Tint.Palettes["Aqua"], s.AccentHex); Assert.Equal(Choice.FrameGlass, s.FrameStyle); Assert.Equal(1, s.SlideshowMinutes); Assert.Equal(Choice.Keep, s.TaskbarAlign); }
        [Fact] public void Selected_text_is_readable_in_every_palette() { foreach (var p in Tint.Palettes) Assert.True(Tint.Contrast(Tint.Parse(p.Value).DarkenForWhiteText(4.5), Tint.White) >= 4.5, p.Key); }
        [Fact] public void Windows_receives_colours_in_its_own_byte_order() { var t = Tint.Parse("#112233"); Assert.Equal(0xFF332211u, t.Abgr()); Assert.Equal(0xC4112233u, t.Argb(0xC4)); Assert.Equal(32, t.WindowsPalette().Length); Assert.Equal(new byte[] { 0x11, 0x22, 0x33, 255 }, t.WindowsPalette().Skip(12).Take(4)); }
        [Fact] public void The_consent_prompt_sound_and_policies_are_never_touched() { foreach (var n in Profiles.Names) foreach (var c in Planner.Build(Profiles.Create(n), new ProductPaths("C:\\x", "C:\\y"), DriveSlot.Detect())) { Assert.DoesNotContain("UAC", c.Path + c.Name); Assert.DoesNotContain("Policies", c.Path); } }
        [Fact] public void No_value_is_planned_twice() { foreach (var n in Profiles.Names) { var k = Planner.Build(Profiles.Create(n), new ProductPaths("C:\\x", "C:\\y"), DriveSlot.Detect()).Select(c => c.Key.ToLowerInvariant()).ToList(); Assert.Equal(k.Count, k.Distinct().Count()); } }

        [Fact] public void Every_file_a_profile_refers_to_exists()
        {
            var p = new ProductPaths(Repo, Path.GetTempPath()); foreach (var n in Profiles.Names) { var s = Profiles.Create(n); Assert.True(File.Exists(Asset("Wallpapers", s.Wallpaper)), s.Wallpaper); foreach (var c in Planner.Build(s, p, DriveSlot.Detect())) { var v = c.Value.Data; if (v == null || !v.Contains("\\Assets\\")) continue; if (v.EndsWith(",0")) v = v.Substring(0, v.Length - 2); Assert.True(File.Exists(v), v); } }
        }
        [Fact] public void Every_icon_the_programs_name_exists()
        {
            var own = Directory.GetFiles(Path.Combine(Repo, "src"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains("\\obj\\")).SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), @"Art\.Icon\(\w+(?:\.Icons)?, ""([a-z_]+)""|Icon = ""([a-z_]+)"", Links|\[""(?:\{[0-9A-F-]{36}\}|Fonts)""\] = ""([a-z_]+)""").Cast<System.Text.RegularExpressions.Match>().Select(m => m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value)).Distinct().ToList();
            Assert.True(own.Count > 30, own.Count + " names found"); Assert.Empty(own.Where(n => !File.Exists(Asset("Icons", n + ".ico")) && !File.Exists(Asset("Icons", "Apps", n + ".ico"))));
        }
        [Fact] public void Icons_have_every_size_with_real_pixels()
        {
            foreach (var f in Directory.GetFiles(Asset("Icons"), "*.ico")) { var b = File.ReadAllBytes(f); int n = BitConverter.ToInt16(b, 4); Assert.Equal(9, n); Assert.Equal(1, BitConverter.ToInt16(b, 2)); for (int i = 0; i < n; i++) { int len = BitConverter.ToInt32(b, 6 + i * 16 + 8), off = BitConverter.ToInt32(b, 6 + i * 16 + 12); Assert.True(off + len <= b.Length && len > 100, f); } foreach (var s in new[] { 16, 32, 48 }) using (var ic = new System.Drawing.Icon(f, s, s)) using (var bm = ic.ToBitmap()) { Assert.Equal(s, bm.Width); int solid = 0; for (int y = 0; y < s; y++) for (int x = 0; x < s; x++) if (bm.GetPixel(x, y).A > 200) solid++; Assert.True(solid > s * s / 8, Path.GetFileName(f) + " " + s + ": " + solid); } }
        }
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr LoadImageW(IntPtr i, string f, uint t, int w, int h, uint l);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr h);
        [Fact] public void Windows_loads_every_pointer_at_every_scale() { foreach (var c in Planner.CursorFiles.Values.Distinct()) foreach (var s in new[] { 32, 48, 64, 96, 128 }) { var h = LoadImageW(IntPtr.Zero, Asset("Cursors", c), 2, s, s, 0x10); Assert.True(h != IntPtr.Zero, c + " " + s); DestroyCursor(h); } }
        [Fact] public void Sounds_are_short_undistorted_and_not_silent() { foreach (var f in Planner.SoundFiles.Values.Distinct()) { var b = File.ReadAllBytes(Asset("Sounds", f)); Assert.Equal("RIFF", Encoding.ASCII.GetString(b, 0, 4)); int n = (b.Length - 44) / 2, peak = 0; for (int i = 0; i < n; i++) peak = Math.Max(peak, Math.Abs((int)BitConverter.ToInt16(b, 44 + i * 2))); Assert.InRange(peak, 9000, 24000); Assert.True(n / 88200.0 < 3, f); Assert.Equal(0, BitConverter.ToInt16(b, b.Length - 2)); } }
        [Fact] public void Compatibility_checks_run_here() { var c = Compatibility.Run(); Assert.Contains(c, x => x.Title == "Windows version"); Assert.All(c, x => Assert.False(string.IsNullOrEmpty(x.Detail))); }
    }
}
