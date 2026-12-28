using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Xunit;

namespace FrutigerAero.Tests
{
    /// <summary>The rules of docs/DESIGN-SYSTEM.md that a computer can check. The numbers in the names are the numbers of the rules there.</summary>
    public sealed class DesignTests
    {
        /// <summary>One size of one icon as numbers from 0 to 1.</summary>
        sealed class Pic
        {
            public string Name; public int N; public double[] A, R, G, B; public double L(int i) => .2126 * R[i] + .7152 * G[i] + .0722 * B[i];
        }
        static readonly Lazy<List<Dictionary<int, Pic>>> Icons = new Lazy<List<Dictionary<int, Pic>>>(() => Directory.GetFiles(Path.Combine(ModelAndAssetTests.Repo, "assets", "Icons"), "*.ico", SearchOption.AllDirectories).AsParallel().WithDegreeOfParallelism(3).Select(Load).ToList());
        static Dictionary<int, Pic> Load(string file)
        {
            var b = File.ReadAllBytes(file); var all = new Dictionary<int, Pic>();
            for (int i = 0; i < BitConverter.ToInt16(b, 4); i++)
            {
                int e = 6 + 16 * i, n = b[e] == 0 ? 256 : b[e], size = BitConverter.ToInt32(b, e + 8), at = BitConverter.ToInt32(b, e + 12); var raw = new byte[n * n * 4];
                if (b[at] == 0x89) using (var m = new MemoryStream(b, at, size)) using (var p = new Bitmap(m)) { var d = p.LockBits(new Rectangle(0, 0, n, n), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb); Marshal.Copy(d.Scan0, raw, 0, raw.Length); p.UnlockBits(d); }
                else for (int y = 0; y < n; y++) Array.Copy(b, at + 40 + (n - 1 - y) * n * 4, raw, y * n * 4, n * 4);
                double[] C(int c) => Enumerable.Range(0, n * n).Select(k => raw[k * 4 + c] / 255.0).ToArray(); all[n] = new Pic { Name = Path.GetFileNameWithoutExtension(file), N = n, B = C(0), G = C(1), R = C(2), A = C(3) };
            }
            return all;
        }
        static void None(IEnumerable<string> faults) { var l = faults.ToList(); Assert.True(l.Count == 0, l.Count + " against the rule:\n" + string.Join("\n", l)); }
        static string F(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        [Fact] public void I2_nothing_is_cut_off_at_the_edge_of_an_icon()
        {
            None(from i in Icons.Value let p = i[256] let n = p.N let most = new[] { Enumerable.Range(0, n).Count(k => p.A[k] > .6), Enumerable.Range(0, n).Count(k => p.A[(n - 1) * n + k] > .6), Enumerable.Range(0, n).Count(k => p.A[k * n] > .6), Enumerable.Range(0, n).Count(k => p.A[k * n + n - 1] > .6) }.Max() where most > 3 select p.Name + ": " + most + " pixels at one edge");
        }
        static void Sta(Action a) { Exception e = null; var t = new System.Threading.Thread(() => { try { a(); } catch (Exception x) { e = x; } finally { System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown(); } }); t.SetApartmentState(System.Threading.ApartmentState.STA); t.Start(); t.Join(); if (e != null) throw new Exception(e.Message, e); }
        [Fact] public void I3_the_lamp_stands_above_and_light_that_went_through_glass_keeps_its_colour() => Sta(() =>
        {
            // One ball of every material under the lamp that all icons share (rule I1 sees to that).
            foreach (var m in new Dictionary<string, AssetForge.Mat> { ["glass"] = AssetForge.Mat.Glass, ["lacquer"] = AssetForge.Mat.Lacquer, ["porcelain"] = AssetForge.Mat.Porcelain, ["satin"] = AssetForge.Mat.Satin, ["chrome"] = AssetForge.Mat.Chrome })
            {
                const int N = 128; var b = AssetForge.Draw.Raster(AssetForge.Scene.Of(s => s.Add(AssetForge.Draw.El(128, 128, 100, 100), m.Value, "#5FC0F0", "#0B4F9E", 100)), N);
                double[] At(double x0, double x1, double y0, double y1) { double r = 0, g = 0, l = 0, high = 0; int c = 0; for (int y = (int)(y0 * N); y < y1 * N; y++) for (int x = (int)(x0 * N); x < x1 * N; x++) { int o = (y * N + x) * 4; r += b[o + 2]; g += b[o]; double v = (.2126 * b[o + 2] + .7152 * b[o + 1] + .0722 * b[o]) / 255; l += v; high = Math.Max(high, v); c++; } return new[] { r / c / 255, g / c / 255, l / c, high }; }
                var up = At(.3, .6, .14, .34); var mid = At(.4, .6, .52, .64); var low = At(.4, .6, .78, .88); Assert.True(up[2] > mid[2] + .03, m.Key + ": upper part " + F(up[2]) + ", middle " + F(mid[2]));
                if (m.Key == "glass") { Assert.True(low[2] > mid[2] + .05, "light gathers at the bottom of glass: " + F(low[2]) + " against " + F(mid[2])); Assert.True(low[1] - low[0] > .15, "and is blue in blue glass: red " + F(low[0]) + ", blue " + F(low[1])); }
                else if (m.Key != "chrome") Assert.True(low[2] < up[2], m.Key + ": the underside " + F(low[2]) + " is not lighter than the top " + F(up[2]));
                var left = At(.2, .34, .3, .5); var right = At(.66, .8, .3, .5); Assert.True(left[2] > right[2] - .01, m.Key + ": left " + F(left[2]) + ", right " + F(right[2]));
            }
        });
        [Fact] public void I4_an_object_stands_on_a_soft_shadow()
        {
            None(from i in Icons.Value let p = i[256] let n = p.N let low = Enumerable.Range(0, n).Where(y => Enumerable.Range(0, n).Any(x => p.A[y * n + x] > .95)).Max() let soft = Enumerable.Range(Math.Max(0, low - 24) * n, (n - Math.Max(0, low - 24)) * n).Count(k => p.A[k] > .04 && p.A[k] < .8 && p.L(k) < .5) where soft < 120 select p.Name + ": " + soft + " soft pixels below");
        }
        [Fact] public void I5_no_icon_has_pure_black()
        {
            None(from i in Icons.Value let p = i[256] let share = Enumerable.Range(0, p.N * p.N).Count(k => p.A[k] > .95 && p.R[k] < .012 && p.G[k] < .012 && p.B[k] < .012) / (double)Enumerable.Range(0, p.N * p.N).Count(k => p.A[k] > .95) where share > .002 select p.Name + ": " + F(share * 100) + " %");
        }
        [Fact] public void I6_the_smallest_size_is_seen_on_light_and_on_dark()
        {
            var bad = new List<string>(); foreach (var i in Icons.Value) foreach (var ground in new[] { 1.0, .12 }) { var p = i[16]; int seen = Enumerable.Range(0, 256).Count(k => Math.Abs((p.L(k) - ground) * p.A[k]) > .1); if (seen < 46) bad.Add(p.Name + " on " + (ground > .5 ? "white" : "dark") + ": " + seen + " of 256 pixels differ"); }
            None(bad);
        }

        static IEnumerable<KeyValuePair<string, string>> Sources(string folder, params string[] kinds) => kinds.SelectMany(k => Directory.GetFiles(Path.Combine(ModelAndAssetTests.Repo, folder), k, SearchOption.AllDirectories)).Where(f => !f.Contains("\\obj\\") && !f.Contains("\\bin\\")).Select(f => new KeyValuePair<string, string>(f.Substring(ModelAndAssetTests.Repo.Length + 1).Replace('\\', '/'), File.ReadAllText(f)));

        [Fact] public void I1_icons_are_built_of_materials_and_never_paint_their_own_shine_or_shadow()
        {
            None(from s in Sources("tools/AssetForge", "Icons.cs", "AppArt.cs", "MoreArt.cs") from Match m in Regex.Matches(s.Value, @"\.Shadow\(|DropShadow|#FFFFFF@") let line = s.Value.Substring(0, m.Index).Count(c => c == '\n') + 1 select s.Key + ":" + line + " " + m.Value);
        }
        /// <summary>Not corners but pictures: the curved reflection on a banner and on a gadget, and the curled leaf of a note.</summary>
        static readonly string[] Curves = { "8, 8, 60, 60", "7, 7, 40, 40", "2, 2, 12, 2" };
        [Fact] public void S1_corners_follow_one_scale()
        {
            var scale = new[] { 0.0, 2, 3, 4, 5, 7, 8 }; None(from s in Sources("src", "*.cs", "*.xaml") from Match m in Regex.Matches(s.Value, @"CornerRadius(?:\(|="")([0-9., ]+)[)""]") where !Curves.Contains(m.Groups[1].Value) from v in m.Groups[1].Value.Split(',') where !scale.Contains(double.Parse(v.Trim(), System.Globalization.CultureInfo.InvariantCulture)) select s.Key + ": " + m.Value);
        }
        [Fact] public void T1_only_the_typefaces_of_the_design_are_named()
        {
            var ok = new[] { "Segoe Print", "Segoe UI", "Segoe UI Variable Text", "Segoe UI Variable Display", "Segoe UI Symbol", "Segoe UI Emoji", "Segoe Fluent Icons", "Segoe MDL2 Assets", "Microsoft YaHei UI", "Consolas" };
            None(from s in Sources("src", "*.cs", "*.xaml") from Match m in Regex.Matches(s.Value, @"(?:FontFamily\(|FontFamily="")""?([^"")]+)""") from f in m.Groups[1].Value.Split(',').Select(x => x.Trim()) where f.Length > 0 && !f.StartsWith("{") && f != "host" && !f.StartsWith("new ") && !ok.Contains(f) select s.Key + ": " + f);
        }
        /// <summary>Files that draw pictures, or whose colours are data, with the number of colours they hold. Everything else takes its colours from the palette. A number may fall but not rise without a reason.</summary>
        static readonly Dictionary<string, int> Colours = new Dictionary<string, int>
        {
            ["src/Core/Settings.cs"] = 11, ["src/Ui/GlassWindow.cs"] = 85, ["src/Ui/Theme.xaml"] = 13, ["src/Ui/Chrome.xaml"] = 64, ["src/Ui/Chrome.cs"] = 3, ["src/Ui/Caption.cs"] = 26, // the palette and the shared parts
            ["src/Mail/Glyph.cs"] = 167, ["src/Gadgets/Offline.cs"] = 80, ["src/Gadgets/Online.cs"] = 26, ["src/Taskbar/TrayArt.cs"] = 10, ["src/Taskbar/Panels.cs"] = 8, ["src/Taskbar/Menus.cs"] = 16, ["src/Screensaver/Program.cs"] = 16, ["src/Frames/Frame.cs"] = 3, // pictures
            ["src/Core/Terminal.cs"] = 17, ["src/Mail/Compose.cs"] = 32, ["src/Mail/Accounts.cs"] = 10, ["src/Mail/Flow.cs"] = 2, // data: colours of a terminal, inks for a letter, marks of accounts
            ["src/Mail/Program.cs"] = 3, ["src/Browser/PageTab.cs"] = 4 /* the yellow bar for messages of a page */, ["src/Explorer/ExplorerWindow.cs"] = 1, ["src/Terminal/Program.cs"] = 1, // edges beside the shared strip
        };
        [Fact] public void C1_colours_come_from_the_palette()
        {
            None(from s in Sources("src", "*.cs", "*.xaml") let n = Regex.Matches(s.Value, "\"#(?:[0-9A-Fa-f]{8}|[0-9A-Fa-f]{6})\"").Count let most = Colours.TryGetValue(s.Key, out var c) ? c : 0 where n > most select s.Key + ": " + n + " colours, " + most + " allowed");
        }
        [Fact] public void M1_movement_goes_through_one_place()
        {
            var own = new[] { "src/Ui/Motion.cs" }; None(from s in Sources("src", "*.cs") where !own.Contains(s.Key) from Match m in Regex.Matches(s.Value, @"new (Double|Thickness|Color)Animation\w*\(") let line = s.Value.Substring(0, m.Index).Count(c => c == '\n') + 1 select s.Key + ":" + line);
        }
    }
}
