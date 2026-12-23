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
        public static string Mutex(string id) => @"Local\FrutigerAero." + id;
        public static string Toggle(string id) => @"Local\FrutigerAero." + id + ".Toggle";
        public static string Exit(string id) => @"Local\FrutigerAero." + id + ".Exit";

        public static bool IsRunning(string id) { if (!System.Threading.Mutex.TryOpenExisting(Mutex(id), out var m)) return false; m.Dispose(); return true; }
        public static void Open(ProductPaths p, string id, string args = "")
        {
            var exe = Path.Combine(p.Install, "Aero" + id + ".exe"); if (!File.Exists(exe)) return; Native.PassFocusOn();
            Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = true, WorkingDirectory = p.Install })?.Dispose();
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
