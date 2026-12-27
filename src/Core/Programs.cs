using System;
using System.Collections.Generic;
using System.IO;

namespace FrutigerAero
{
    /// <summary>Which programs "Style other programs" may enter.</summary>
    public static class StyleRules
    {
        /// <summary>Programs of Windows made of standard controls. Programs built with Windows Forms are recognised by their windows; everything else only when the user names it.</summary>
        static readonly HashSet<string> Classic = new HashSet<string> { "explorer", "control", "rundll32", "charmap", "wordpad", "write", "msinfo32", "cleanmgr", "colorcpl", "fontview", "odbcad32", "dxdiag", "sndvol", "mobsync", "iexpress", "winver", "psr", "systempropertiesadvanced" };
        /// <summary>Never entered, whatever the settings say: security prompts and tools, password managers, browsers, games' protection, and our own programs.</summary>
        static readonly HashSet<string> Never = new HashSet<string> { "aerocalculator", "aeronotepad", "aeropaint", "aerophotos", "aerosnip", "aerotasks", "aeroterminal", "aerostore", "aerobrowser", "aeromail", "consent", "credentialuibroker", "logonui", "lockapp", "sechealthui", "securityhealthsystray", "securityhealthservice", "smartscreen", "msmpeng", "keepass", "keepassxc", "1password", "bitwarden", "lastpass", "dashlane", "enpass", "chrome", "msedge", "firefox", "vivaldi", "brave", "opera", "steam", "steamwebhelper", "discord", "easyanticheat", "battleye", "beservice", "vgtray", "riotclientservices", "epicgameslauncher", "dwm", "csrss", "winlogon", "taskmgr", "searchhost", "startmenuexperiencehost", "shellexperiencehost", "textinputhost", "applicationframehost", "frutigeraero", "frutigeraero.agent", "frutigeraero.ctl", "aeroexplorer", "aerostart", "aerosearch", "aerotaskbar", "aerogadgets", "aeroflip", "aeroframes" };

        public static string Clean(string n) { n = n.Trim().ToLowerInvariant(); return n.EndsWith(".exe") ? n.Substring(0, n.Length - 4) : n; }
        /// <summary>The one place that decides. Kept free of side effects, so that tests can go through the rules.</summary>
        public static bool Allowed(string name, string windowClass, ICollection<string> added, ICollection<string> excluded, ICollection<string> bad)
            => name.Length > 0 && !Never.Contains(name) && !excluded.Contains(name) && !bad.Contains(name) && (Classic.Contains(name) || added.Contains(name) || windowClass.StartsWith("WindowsForms10.", StringComparison.Ordinal));
    }

    /// <summary>The command line of Aero Explorer: a folder, a place such as ::{id}, or /select,file, in the forms that Windows and other programs hand over.</summary>
    public static class ExplorerArguments
    {
        public static void Parse(string[] a, out string folder, out string select)
        {
            folder = null; select = null; if (a.Length == 0) return; var t = string.Join(" ", a).Trim(); if (t.StartsWith("/select,", StringComparison.OrdinalIgnoreCase)) { select = t.Substring(8).Trim().Trim('"'); folder = Path.GetDirectoryName(select); return; }
            t = a[0].Trim('"'); if (t.Length > 3 && t.EndsWith("\\.")) t = t.Substring(0, t.Length - 1); if (t.Length > 3 && t.EndsWith("\\")) t = t.TrimEnd('\\'); if (t.Length == 2 && t[1] == ':') t += "\\"; folder = t;
        }
    }
}
