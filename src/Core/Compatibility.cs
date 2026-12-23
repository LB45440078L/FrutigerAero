using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace FrutigerAero
{
    public enum Level { Ok, Info, Warn, Block }
    public sealed class Check { public string Title, Detail; public Level Level; public Check(string t, Level l, string d) { Title = t; Level = l; Detail = d; } }

    public static class Compatibility
    {
        public const int MinBuild = 22000, GlassBuild = 22621, TestedBuild = 26300;
        static object Hklm(string v) => Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", v, null);
        public static int Build => int.TryParse(Hklm("CurrentBuildNumber") as string, out var b) ? b : Environment.OSVersion.Version.Build;
        public static string Edition => (Hklm("EditionID") as string) ?? "";
        public static string FullBuild => Build + "." + (Hklm("UBR") ?? 0);
        // ProductName still reads "Windows 10" on Windows 11, so the name comes from the build number.
        public static string OsName => (Build >= MinBuild ? "Windows 11 " : "Windows 10 ") + (Edition == "Core" ? "Home" : Edition == "Professional" ? "Pro" : Edition) + " " + (Hklm("DisplayVersion") as string);
        public static bool GlassSupported => Build >= GlassBuild;

        static readonly Dictionary<string, string> Conflicts = new Dictionary<string, string>
        {
            ["windhawk"] = "Windhawk", ["StartAllBackCfg"] = "StartAllBack", ["Start11"] = "Start11", ["Start11_64"] = "Start11", ["TranslucentTB"] = "TranslucentTB",
            ["MicaForEveryone"] = "Mica For Everyone", ["MicaForEveryone.App"] = "Mica For Everyone", ["ep_taskbar"] = "ExplorerPatcher", ["DWMBlurGlass"] = "DWMBlurGlass",
            ["WindowBlinds"] = "WindowBlinds", ["wbcore"] = "WindowBlinds", ["RoundedTB"] = "RoundedTB",
        };

        public static List<string> FindConflicts()
        {
            var found = new HashSet<string>();
            foreach (var pr in Process.GetProcesses()) using (pr) if (Conflicts.TryGetValue(pr.ProcessName, out var n)) found.Add(n);
            if (File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), @"ExplorerPatcher\ep_setup.exe"))) found.Add("ExplorerPatcher");
            return found.OrderBy(x => x).ToList();
        }

        /// <summary>Reasons that stop the theme from being applied at all.</summary>
        public static string Blocker()
        {
            if (Build < MinBuild) return "Frutiger Aero needs Windows 11 (build 22000 or later). This is build " + Build + ".";
            if (Native.IsHighContrast()) return "A contrast theme is active. Frutiger Aero never overrides accessibility settings: turn the contrast theme off first.";
            return null;
        }

        public static List<Check> Run()
        {
            var r = new List<Check>();
            r.Add(Build < MinBuild ? new Check("Windows version", Level.Block, OsName + " is not supported.")
                : Build > TestedBuild ? new Check("Windows version", Level.Warn, OsName + ", build " + FullBuild + ". Newer than the build this version was tested on (" + TestedBuild + ").")
                : new Check("Windows version", Level.Ok, OsName + ", build " + FullBuild));
            r.Add(new Check("Edition", Level.Info, Edition == "Professional" ? "Windows 11 Pro, the target edition." : "This is not Pro. The theme only uses per-user features that every edition has."));
            r.Add(GlassSupported ? new Check("Glass window frames", Level.Ok, "Supported by this build.")
                : new Check("Glass window frames", Level.Warn, "Needs build 22621. Windows get a tinted frame instead."));
            r.Add(new Check("Processor", Level.Ok, RuntimeInformation.OSArchitecture + (RuntimeInformation.OSArchitecture == Architecture.Arm64 ? " (native .NET Framework; not tested on hardware)" : "")));
            r.Add(Native.IsHighContrast() ? new Check("Contrast themes", Level.Block, Blocker()) : new Check("Contrast themes", Level.Ok, "Off."));
            var c = FindConflicts();
            r.Add(c.Count == 0 ? new Check("Other customization software", Level.Ok, "None found.")
                : new Check("Other customization software", Level.Warn, string.Join(", ", c) + " may change the same surfaces. Use one or the other for the taskbar and window frames."));
            if (Native.GetSystemMetrics(0x1000) != 0) r.Add(new Check("Remote session", Level.Warn, "Windows disables glass over Remote Desktop."));
            var pol = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Policies\ActiveDesktop", "NoChangingWallPaper", null);
            if (pol is int i && i != 0) r.Add(new Check("Wallpaper policy", Level.Warn, "Your organisation prevents wallpaper changes."));
            r.Add(new Check("Displays", Level.Info, Native.GetSystemMetrics(80) + " connected."));
            return r;
        }
    }
}
