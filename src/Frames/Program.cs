using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroFrames
{
    static class Win
    {
        public delegate void EventProc(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time); public delegate bool EnumProc(IntPtr h, IntPtr l);
        [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }
        [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr m, EventProc p, uint pid, uint tid, uint f); [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc p, IntPtr l); [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h); [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h); [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, uint c); [DllImport("user32.dll")] public static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32.dll")] public static extern int SetWindowLongW(IntPtr h, int i, int v); [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r); [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f); [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint f); [DllImport("user32.dll")] public static extern bool GetMonitorInfoW(IntPtr m, ref MONITORINFO i); [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] public static extern IntPtr DefWindowProcW(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] public static extern bool GetCursorPos(out System.Drawing.Point p); [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, IntPtr l, uint f, uint ms, out IntPtr r); [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] public static extern IntPtr GetClassLong(IntPtr h, int i);
        [DllImport("dwmapi.dll", EntryPoint = "DwmGetWindowAttribute")] public static extern int DwmRect(IntPtr h, int a, out RECT r, int n);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, uint f, StringBuilder s, ref uint n);
        [DllImport("user32.dll")] public static extern IntPtr SetCapture(IntPtr h); [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k); [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref System.Drawing.Point p); [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(System.Drawing.Point p, uint f); [DllImport("user32.dll")] public static extern int GetDoubleClickTime(); [DllImport("user32.dll")] public static extern bool IsWindowArranged(IntPtr h);
        [StructLayout(LayoutKind.Sequential)] struct PLACEMENT { public int Size, Flags, Show; public System.Drawing.Point Min, Max; public RECT Normal; } [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref PLACEMENT p); [DllImport("user32.dll")] static extern bool SystemParametersInfoW(uint a, uint b, out int v, uint f);
        [StructLayout(LayoutKind.Sequential)] struct MINMAX { public System.Drawing.Point Reserved, MaxSize, MaxPos, MinTrack, MaxTrack; } [DllImport("user32.dll", EntryPoint = "SendMessageTimeoutW")] static extern IntPtr AskSize(IntPtr h, uint m, IntPtr w, ref MINMAX l, uint f, uint ms, out IntPtr r);
        public static bool Setting(uint id) => SystemParametersInfoW(id, 0, out int v, 0) && v != 0;
        /// <summary>The size a snapped window had before. Placements count from the work area, not from the screen.</summary>
        public static RECT NormalOf(IntPtr h, RECT now) { var p = new PLACEMENT { Size = Marshal.SizeOf(typeof(PLACEMENT)) }; if (!GetWindowPlacement(h, ref p) || p.Normal.Width < 50) return now; var mi = new MONITORINFO { Size = Marshal.SizeOf(typeof(MONITORINFO)) }; GetMonitorInfoW(MonitorFromWindow(h, 2), ref mi); int x = mi.Work.Left - mi.Monitor.Left, y = mi.Work.Top - mi.Monitor.Top; var r = p.Normal; r.Left += x; r.Right += x; r.Top += y; r.Bottom += y; return r; }
        /// <summary>The smallest size an app accepts, as it says itself.</summary>
        public static System.Drawing.Size Smallest(IntPtr h) { var m = new MINMAX { MinTrack = new System.Drawing.Point(Native.GetSystemMetrics(34), Native.GetSystemMetrics(35)) }; AskSize(h, 0x24, IntPtr.Zero, ref m, 2, 150, out _); return new System.Drawing.Size(Math.Max(120, m.MinTrack.X), Math.Max(40, m.MinTrack.Y)); }
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr m, int kind, out uint x, out uint y);
        public static string NameOf(uint pid) { var h = OpenProcess(0x1000, false, pid); if (h == IntPtr.Zero) return ""; try { var s = new StringBuilder(1024); uint n = 1024; return QueryFullProcessImageNameW(h, 0, s, ref n) ? Path.GetFileNameWithoutExtension(s.ToString()) : ""; } finally { CloseHandle(h); } }
        public static string TitleOf(IntPtr h) { var s = new StringBuilder(300); GetWindowTextW(h, s, 300); return s.ToString(); }
        public static RECT Bounds(IntPtr h) { if (DwmRect(h, 9, out var r, 16) != 0) Native.GetWindowRect(h, out r); return r; } // without the invisible resize border
    }

    /// <summary>
    /// Draws a glass window frame around apps that paint their own flat title bar. The frame is a window of this program that lies directly behind the app and follows it.
    /// Nothing is loaded into the app and none of its files are touched, so its terms of use and its updates are not affected.
    /// </summary>
    static class Program
    {
        static AeroContext _c; static HashSet<string> _apps; static readonly Dictionary<IntPtr, Frame> Frames = new Dictionary<IntPtr, Frame>(); static readonly Dictionary<uint, IntPtr[]> Hooks = new Dictionary<uint, IntPtr[]>(); static readonly Win.EventProc Global = OnGlobal, Local = OnLocal; static readonly List<IntPtr> Fixed = new List<IntPtr>();
        [STAThread]
        static int Main(string[] args)
        {
            return AeroApp.Run(Companion.Frames, "Aero Frames", args, c =>
            {
                int shot = Array.IndexOf(args, "/render"); if (shot >= 0) { Frame.RenderTo(c, args[shot + 1]); return a => { }; }
                _c = c; Read(); _watch.Tick += (s, e) => Watch(); c.SettingsChanged += () => { Read(); foreach (var f in Frames.Values.ToList()) f.Restyle(); Scan(); };
                Fixed.Add(Win.SetWinEventHook(3, 3, IntPtr.Zero, Global, 0, 0, 2)); Fixed.Add(Win.SetWinEventHook(0x8002, 0x8002, IntPtr.Zero, Global, 0, 0, 2)); Application.Current.Exit += (s, e) => { foreach (var h in Fixed.Concat(Hooks.Values.SelectMany(x => x))) Win.UnhookWinEvent(h); foreach (var f in Frames.Values.ToList()) f.Release(); };
                Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, e) => Application.Current.Dispatcher.BeginInvoke(new Action(() => { foreach (var f in Frames.Values.ToList()) { f.MakeRoom(); f.Follow(); } })); Scan(); return a => { };
            });
        }
        static void Read() => _apps = new HashSet<string>(_c.Settings.FramedApps.Select(a => a.Trim()).Select(a => a.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? a.Substring(0, a.Length - 4) : a).Where(a => a.Length > 0).Except(_c.Settings.ExcludedApps.Select(a => a.Replace(".exe", "")), StringComparer.OrdinalIgnoreCase), StringComparer.OrdinalIgnoreCase);
        static void Scan() { foreach (var f in Frames.Values.Where(x => !_apps.Contains(x.App)).ToList()) Drop(f.Target); Win.EnumWindows((h, l) => { Consider(h); return true; }, IntPtr.Zero); }

        static void Consider(IntPtr h)
        {
            if (h == IntPtr.Zero || Frames.ContainsKey(h) || !Win.IsWindowVisible(h) || Win.GetWindow(h, 4) != IntPtr.Zero) return; int st = Win.GetWindowLongW(h, -16), ex = Win.GetWindowLongW(h, -20); if ((st & 0x40000000) != 0 || (ex & 0x80) != 0 || (st & 0x20000) == 0) return; // main windows only: not a child, not a tool window, can be minimised
            Native.GetWindowThreadProcessId(h, out var pid); var app = Win.NameOf(pid); if (app.Length == 0 || !_apps.Contains(app) || HasOwnFrame(h)) return; if (!Win.PostMessageW(h, 0, IntPtr.Zero, IntPtr.Zero)) return; // an app that runs as administrator accepts nothing from here, so its frame could not move it
            if (!Hooks.ContainsKey(pid)) Hooks[pid] = new[] { Win.SetWinEventHook(0x800B, 0x800C, IntPtr.Zero, Local, pid, 0, 2), Win.SetWinEventHook(0x8001, 0x8003, IntPtr.Zero, Local, pid, 0, 2), Win.SetWinEventHook(0x0A, 0x0B, IntPtr.Zero, Local, pid, 0, 2), Win.SetWinEventHook(0x16, 0x17, IntPtr.Zero, Local, pid, 0, 2), Win.SetWinEventHook(0x8017, 0x8018, IntPtr.Zero, Local, pid, 0, 2) };
            var f = new Frame(_c, h, app, pid) { Lost = () => Drop(h) }; Frames[h] = f; f.Begin(); _watch.Start(); // first into the list, then to work: asking the app for its icon lets further messages of Windows in, and one of them once made a second frame that nobody knew of
        }
        /// <summary>True when Windows draws the title bar, so that the agent's glass is already there.</summary>
        static bool HasOwnFrame(IntPtr h) { if (Win.IsIconic(h) || (Win.GetWindowLongW(h, -16) & 0xC00000) != 0xC00000) return false; Native.GetWindowRect(h, out var w); Win.GetClientRect(h, out var c); return w.Height - c.Height > 24 * Math.Max(96, Win.GetDpiForWindow(h)) / 96; }
        /// <summary>An app that is ended by force does not always say goodbye. No frame may outlive its app.</summary>
        static readonly DispatcherTimer _watch = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        static void Watch() { foreach (var f in Frames.Values.ToList()) if (!f.Alive) Drop(f.Target); if (Frames.Count == 0) _watch.Stop(); }
        static void Drop(IntPtr h) { if (!Frames.TryGetValue(h, out var f)) return; Frames.Remove(h); f.Release(); if (Frames.Values.All(x => x.Pid != f.Pid) && Hooks.TryGetValue(f.Pid, out var hooks)) { Hooks.Remove(f.Pid); foreach (var k in hooks) Win.UnhookWinEvent(k); } }

        static void OnGlobal(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time)
        {
            if (h == IntPtr.Zero || obj != 0 || child != 0) return; if (!Frames.ContainsKey(h)) Consider(h); if (ev == 3) foreach (var f in Frames.Values.ToList()) f.Follow();
        }
        static void OnLocal(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time)
        {
            if (obj != 0 || child != 0) return; if (ev == 0x8001) { Drop(h); return; } if (Frames.TryGetValue(h, out var f)) { if (ev == 0x800C) f.Name(); else { if (ev == 0x0A || ev == 0x0B) f.Moving(ev == 0x0A); f.Follow(); } }
        }
    }
}
