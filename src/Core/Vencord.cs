using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace FrutigerAero
{
    /// <summary>
    /// The Frutiger Aero theme for people who already use Vencord, a modified Discord. One style sheet is put in the themes folder of Vencord.
    /// Discord, Vencord and their settings are never touched. The last line of the file holds a checksum: a file the user has edited no longer matches it and is left alone.
    /// </summary>
    public sealed class VencordFacet : IFacet
    {
        public const string FileName = "FrutigerAero.theme.css"; const string Mark = "/* Written by Frutiger Aero. Change anything above and the file is yours: it is not updated or removed any more. ";
        readonly string _source, _root;
        public VencordFacet(ProductPaths p, string roaming = null) { _source = Path.Combine(p.Assets, "Vencord", FileName); _root = Path.Combine(roaming ?? Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Vencord"); }
        public string Id => "Vencord"; public bool Present => Directory.Exists(_root); public string Folder => Path.Combine(_root, "themes"); public string Target => Path.Combine(Folder, FileName);
        public bool Wanted(Settings s) => s.VencordTheme && Present;
        public Dictionary<string, string> Capture() => new Dictionary<string, string> { ["folder"] = Directory.Exists(Folder) ? "existed" : "none" };

        static string Sum(string s) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(s))).Replace("-", "").ToLowerInvariant(); }
        /// <summary>True for a file this product wrote and nobody has changed since.</summary>
        public static bool Ours(string text) { int i = text.LastIndexOf(Mark, StringComparison.Ordinal); return i >= 0 && text.Substring(i + Mark.Length).Trim() == Sum(text.Substring(0, i)) + " */"; }

        /// <summary>The accent, darkened until white text is easy to read on it, also under the gloss of a button.</summary>
        public static Tint Button(Tint accent) { var t = accent; while (Tint.Contrast(t.Mix(Tint.White, .10), Tint.White) < 4.5) t = t.Mix(Tint.Black, .04); return t; }
        static string Hsl(Tint t)
        {
            double r = t.R / 255.0, g = t.G / 255.0, b = t.B / 255.0, hi = Math.Max(r, Math.Max(g, b)), lo = Math.Min(r, Math.Min(g, b)), l = (hi + lo) / 2, d = hi - lo, h = 0, s = d == 0 ? 0 : d / (1 - Math.Abs(2 * l - 1));
            if (d > 0) h = 60 * (hi == r ? ((g - b) / d + 6) % 6 : hi == g ? (b - r) / d + 2 : (r - g) / d + 4);
            return FormattableString.Invariant($"{h:0.###} {s * 100:0.###}% {l * 100:0.###}%");
        }
        public static string Build(string css, Settings s)
        {
            var a = Tint.Parse(s.AccentHex); var b = Button(a); css = css.Replace("\r\n", "\n");
            foreach (var x in new Dictionary<string, string> { ["--fa-accent"] = a.Hex, ["--fa-button"] = b.Hex, ["--fa-button-hsl"] = Hsl(b) }) css = new Regex("(" + x.Key + ":\\s*)[^;]+;").Replace(css, m => m.Groups[1].Value + x.Value + ";", 1);
            return css + Mark + Sum(css) + " */\n";
        }

        public void Apply(Settings s, IReadOnlyDictionary<string, string> original)
        {
            if (File.Exists(Target) && !Ours(File.ReadAllText(Target))) return;
            var text = Build(File.ReadAllText(_source), s); if (File.Exists(Target) && File.ReadAllText(Target) == text) return;
            Directory.CreateDirectory(Folder); File.WriteAllText(Target, text, new UTF8Encoding(false));
        }
        public void Restore(IReadOnlyDictionary<string, string> original)
        {
            if (File.Exists(Target) && Ours(File.ReadAllText(Target))) File.Delete(Target);
            if (original.TryGetValue("folder", out var f) && f == "none" && Directory.Exists(Folder) && !Directory.EnumerateFileSystemEntries(Folder).Any()) Directory.Delete(Folder);
        }
    }
}
