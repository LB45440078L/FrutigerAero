using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace FrutigerAero
{
    /// <summary>
    /// Glass for Windows Terminal, through its documented "fragment" files: a separate file adds a colour scheme and glass to the
    /// existing profiles, and anything the user has set still wins. Only the glass tab row has no fragment, so that one line goes into settings.json.
    /// </summary>
    public sealed class TerminalFacet : IFacet
    {
        const string Line = "    \"useAcrylicInTabRow\": true,"; readonly string _local, _icon;
        public TerminalFacet(ProductPaths p, string local = null) { _local = local ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); _icon = AppIcons.FileOf(p, "terminal"); }
        public string Id => "Terminal"; public bool Wanted(Settings s) => s.GlassTerminal && SettingsFiles().Any();
        string Fragment => Path.Combine(_local, @"Microsoft\Windows Terminal\Fragments\FrutigerAero\aero.json");
        IEnumerable<string> SettingsFiles() => new[] { @"Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState", @"Packages\Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe\LocalState", @"Microsoft\Windows Terminal" }.Select(d => Path.Combine(_local, d, "settings.json")).Where(File.Exists);
        /// <summary>Remembers in which settings files the user had already made the tab row choice; those are never changed.</summary>
        public Dictionary<string, string> Capture() => SettingsFiles().ToDictionary(f => f, f => HasLine(File.ReadAllText(f)) ? "user" : "none");
        static bool Free(IReadOnlyDictionary<string, string> o, string f) => !o.TryGetValue(f, out var v) || v != "user";

        static readonly string[] BuiltIn = { "{61c54bbd-c2c6-5271-96e7-009a87ff44bf}", "{0caa0dad-35be-5f56-a8ff-afceeeaa6101}" }; // Windows PowerShell, Command Prompt
        public static string Build(IEnumerable<string> profiles, Settings s, string icon)
        {
            var a = Tint.Parse(s.AccentHex); var back = new Tint(4, 22, 34).Mix(a, .10); string J(string x) => "\"" + x.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
            int opacity = s.Transparency ? 88 - (int)Math.Round(s.GlassIntensity * .28) : 100; var b = new StringBuilder("{\n  \"profiles\": [\n");
            b.Append(string.Join(",\n", profiles.Distinct(StringComparer.OrdinalIgnoreCase).Select(g => "    { \"updates\": " + J(g) + ", \"colorScheme\": \"Frutiger Aero\", \"useAcrylic\": " + (s.Transparency ? "true" : "false") + ", \"opacity\": " + opacity + (icon != null && BuiltIn.Contains(g, StringComparer.OrdinalIgnoreCase) ? ", \"icon\": " + J(icon) : "") + " }")));
            var c = new Dictionary<string, string> { ["background"] = back.Hex, ["foreground"] = "#E8F6FC", ["cursorColor"] = a.Mix(Tint.White, .5).Hex, ["selectionBackground"] = a.Mix(Tint.White, .25).Hex, ["black"] = "#12303F", ["red"] = "#FF7B72", ["green"] = "#7FDB6A", ["yellow"] = "#F2CC60", ["blue"] = "#6CB6FF", ["purple"] = "#D2A8FF", ["cyan"] = "#5FD7E8", ["white"] = "#D5E7EF",
                ["brightBlack"] = "#86A3B2", ["brightRed"] = "#FFA198", ["brightGreen"] = "#A6EE93", ["brightYellow"] = "#FFE08A", ["brightBlue"] = "#9CD0FF", ["brightPurple"] = "#E2C5FF", ["brightCyan"] = "#94ECF7", ["brightWhite"] = "#FFFFFF" };
            return b.Append("\n  ],\n  \"schemes\": [\n    { \"name\": \"Frutiger Aero\"").Append(string.Concat(c.Select(x => ", \"" + x.Key + "\": \"" + x.Value + "\""))).Append(" }\n  ]\n}\n").ToString();
        }

        public void Apply(Settings s, IReadOnlyDictionary<string, string> original)
        {
            var ids = BuiltIn.ToList(); foreach (var f in SettingsFiles()) ids.AddRange(Regex.Matches(File.ReadAllText(f), "\"guid\"\\s*:\\s*\"(\\{[0-9a-fA-F-]{36}\\})\"").Cast<Match>().Select(m => m.Groups[1].Value));
            var text = Build(ids, s, s.AppIcons && File.Exists(_icon) ? _icon : null); Directory.CreateDirectory(Path.GetDirectoryName(Fragment)); bool changed = !File.Exists(Fragment) || File.ReadAllText(Fragment) != text; if (changed) File.WriteAllText(Fragment, text);
            foreach (var f in SettingsFiles())
            {
                var now = File.ReadAllText(f); var then = !Free(original, f) ? now : s.Transparency ? AddLine(now) : RemoveLine(now);
                if (then != now) Write(f, then); else if (changed) File.SetLastWriteTimeUtc(f, DateTime.UtcNow); // open Terminal windows read their files again
            }
        }
        public void Restore(IReadOnlyDictionary<string, string> original)
        {
            var dir = Path.GetDirectoryName(Fragment); if (Directory.Exists(dir)) Directory.Delete(dir, true); var parent = Path.GetDirectoryName(dir); if (Directory.Exists(parent) && !Directory.EnumerateFileSystemEntries(parent).Any()) Directory.Delete(parent);
            foreach (var f in SettingsFiles().Where(f => Free(original, f))) { var now = File.ReadAllText(f); var then = RemoveLine(now); if (then != now) Write(f, then); else File.SetLastWriteTimeUtc(f, DateTime.UtcNow); }
        }
        static void Write(string f, string now)
        {
            var bom = File.ReadAllBytes(f).Take(3).SequenceEqual(new byte[] { 0xEF, 0xBB, 0xBF });
            File.WriteAllText(f + ".aero.tmp", now, new UTF8Encoding(bom)); File.Replace(f + ".aero.tmp", f, null);
        }

        public static bool HasLine(string s) => s.Contains("\"useAcrylicInTabRow\"");
        /// <summary>Adds the line right after the opening brace, unless the choice has been made already.</summary>
        public static string AddLine(string s)
        {
            int i = s.IndexOf('{'); if (HasLine(s) || i < 0 || s.Substring(0, i).Trim().Length > 0 || s.Substring(i + 1).TrimStart().StartsWith("}")) return s;
            return s.Substring(0, i + 1) + (s.Contains("\r\n") ? "\r\n" : "\n") + Line + s.Substring(i + 1);
        }
        /// <summary>The exact opposite of AddLine. Also works when Terminal has rewritten the file and moved the line to another place.</summary>
        public static string RemoveLine(string s)
        {
            var r = Regex.Replace(s, "\\r?\\n[ \\t]*\"useAcrylicInTabRow\"\\s*:\\s*true[ \\t]*,", ""); return Regex.Replace(r, ",\\s*\"useAcrylicInTabRow\"\\s*:\\s*true(?=\\s*\\})", "");
        }
    }
}
