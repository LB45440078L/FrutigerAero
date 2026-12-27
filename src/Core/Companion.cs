using System;
using System.Diagnostics;
using System.IO;
using System.Threading;

namespace FrutigerAero
{
    /// <summary>Names and control of the small programs that accompany the theme.</summary>
    public static class Companion
    {
        public const string Start = "Start", Search = "Search", Gadgets = "Gadgets", Flip = "Flip", Taskbar = "Taskbar", Explorer = "Explorer", Frames = "Frames";
        public static readonly string[] All = { Start, Search, Gadgets, Flip, Taskbar, Explorer, Frames };
        /// <summary>Programs of their own. Turning the theme off leaves them open; only an update or removal, which replaces their files, closes them.</summary>
        public static readonly string[] Programs = { "Calculator", "Notepad", "Paint", "Photos", "Snip", "Tasks", "Terminal", "Store", "Mail", "Browser" };
        /// <summary>A build that runs with its own data folder is a world of its own, so trying it never disturbs the installed programs.</summary>
        static readonly string World = Isolated();
        static string Isolated() { var d = Environment.GetEnvironmentVariable("FRUTIGER_AERO_DATA"); if (string.IsNullOrEmpty(d)) return ""; uint h = 2166136261; foreach (var c in d.TrimEnd('\\').ToLowerInvariant()) h = unchecked((h ^ c) * 16777619); return "." + h.ToString("x8"); }
        public static string Mutex(string id) => @"Local\FrutigerAero" + World + "." + id;
        public static string Toggle(string id) => Mutex(id) + ".Toggle";
        public static string Exit(string id) => Mutex(id) + ".Exit";

        public static bool IsRunning(string id) { if (!System.Threading.Mutex.TryOpenExisting(Mutex(id), out var m)) return false; m.Dispose(); return true; }
        public static void Open(ProductPaths p, string id, string args = "")
        {
            var exe = Path.Combine(p.Install, "Aero" + id + ".exe"); if (!File.Exists(exe)) return; Native.PassFocusOn(); if (args.Length == 0 && Wake(p, id)) return; UserEnvironment.Refresh();
            Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true, WorkingDirectory = p.Install })?.Dispose();
        }
        /// <summary>Asks a companion that is already running to show itself. Quicker than starting its file a second time only to pass the same wish on.</summary>
        static bool Wake(ProductPaths p, string id)
        {
            if (!IsRunning(id) || !EventWaitHandle.TryOpenExisting(Toggle(id), out var e)) return false;
            using (e) try { var f = Path.Combine(p.Data, id.ToLowerInvariant() + "." + Guid.NewGuid().ToString("N")); File.WriteAllText(f + ".new", ""); File.Move(f + ".new", f + ".args"); return e.Set(); } catch (IOException) { return false; }
        }
        /// <summary>Asks a companion to close and waits, so that its files can be replaced or removed.</summary>
        public static bool Close(string id, int waitMs = 4000)
        {
            if (!IsRunning(id)) return true;
            if (EventWaitHandle.TryOpenExisting(Exit(id), out var e)) using (e) e.Set();
            for (int t = 0; t < waitMs && IsRunning(id); t += 50) Thread.Sleep(50);
            return !IsRunning(id);
        }
    }
}
