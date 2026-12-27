using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace FrutigerAero
{
    /// <summary>One icon that a program has put into the notification area.</summary>
    public sealed class TrayIcon
    {
        public IntPtr Window; public uint Id, Callback, Version; public Guid Guid; public string Tip = "", Program = ""; public bool Hidden; public int Changes;
        /// <summary>Our own copy of the picture. The one of the program may be gone a moment later.</summary>
        public IntPtr Picture;
        public string Key => Program.ToLowerInvariant() + "|" + (Guid != Guid.Empty ? Guid.ToString() : Id.ToString());
        public string Name => Tip.Length > 0 ? Tip.Replace("\r", "").Split('\n')[0] : System.IO.Path.GetFileNameWithoutExtension(Program);
    }

    /// <summary>
    /// The icons of the notification area, as the programs announce them (Shell_NotifyIcon). AeroTray.dll passes the announcements on; here they are read and
    /// kept, and clicks are sent to the programs in the same form as Explorer sends them.
    /// </summary>
    public sealed class TrayIcons : IDisposable
    {
        public const uint Mark = 0x34753423; const int Head = 8; public readonly List<TrayIcon> All = new List<TrayIcon>(); public event Action Changed; readonly Func<IntPtr, IntPtr> _copy; readonly Action<IntPtr> _free; readonly Func<IntPtr, bool> _exists; readonly Func<IntPtr, string> _program;
        [DllImport("user32.dll")] static extern IntPtr CopyIcon(IntPtr h); [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h); [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SendNotifyMessageW(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(uint pid);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr p, uint f, StringBuilder b, ref int n);

        public TrayIcons(Func<IntPtr, IntPtr> copy = null, Action<IntPtr> free = null, Func<IntPtr, bool> exists = null, Func<IntPtr, string> program = null) { _copy = copy ?? CopyIcon; _free = free ?? (h => DestroyIcon(h)); _exists = exists ?? IsWindow; _program = program ?? ProgramOf; }
        static string ProgramOf(IntPtr window) { Native.GetWindowThreadProcessId(window, out var pid); var p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return ""; try { int n = 1024; var b = new StringBuilder(n); return QueryFullProcessImageNameW(p, 0, b, ref n) ? b.ToString() : ""; } finally { CloseHandle(p); } }

        static uint U(byte[] b, int at) => at + 4 <= b.Length ? BitConverter.ToUInt32(b, at) : 0;
        static string S(byte[] b, int at, int bytes) { if (at >= b.Length) return ""; var s = Encoding.Unicode.GetString(b, at, Math.Min(bytes, b.Length - at) & ~1); int z = s.IndexOf('\0'); return z < 0 ? s : s.Substring(0, z); }
        /// <summary>Reads one announcement. Numbers in it are 32 bits wide in every program. Returns false when it is not one, or changes nothing.</summary>
        public bool Read(byte[] b)
        {
            if (b == null || b.Length < Head + 24 || U(b, 0) != Mark) return false; uint what = U(b, 4), size = U(b, Head), flags = U(b, Head + 12); if (size < 24 || what > 4) return false; var w = new IntPtr(unchecked((int)U(b, Head + 4))); uint id = U(b, Head + 8);
            var guid = Guid.Empty; if ((flags & 0x20) != 0 && size >= 952 && b.Length >= Head + 952) { var g = new byte[16]; Buffer.BlockCopy(b, Head + 936, g, 0, 16); guid = new Guid(g); }
            var i = All.FirstOrDefault(x => guid != Guid.Empty ? x.Guid == guid : x.Window == w && x.Id == id && x.Guid == Guid.Empty);
            if (what == 2) { if (i == null) return false; Drop(i); Changed?.Invoke(); return true; } if (what == 3) return false; if (what == 4) { if (i != null) i.Version = U(b, Head + 800); return i != null; }
            if (i == null) { if (w == IntPtr.Zero || !_exists(w)) return false; All.Add(i = new TrayIcon { Window = w, Id = id, Guid = guid, Program = _program(w) ?? "" }); } // a change to an unknown icon means that it was there before us
            i.Window = w == IntPtr.Zero ? i.Window : w; if (guid != Guid.Empty) i.Id = id; if ((flags & 1) != 0) i.Callback = U(b, Head + 16); if ((flags & 4) != 0) i.Tip = S(b, Head + 24, size >= 504 ? 256 : 128);
            if ((flags & 2) != 0) { var p = new IntPtr(unchecked((int)U(b, Head + 20))); var mine = p == IntPtr.Zero ? IntPtr.Zero : _copy(p); if (i.Picture != IntPtr.Zero) _free(i.Picture); i.Picture = mine; i.Changes++; } if ((flags & 8) != 0 && (U(b, Head + 284) & 1) != 0) i.Hidden = (U(b, Head + 280) & 1) != 0;
            Changed?.Invoke(); return true;
        }
        void Drop(TrayIcon i) { All.Remove(i); if (i.Picture != IntPtr.Zero) _free(i.Picture); i.Picture = IntPtr.Zero; }
        /// <summary>Forgets icons whose program has ended without saying goodbye.</summary>
        public void Sweep() { var gone = All.Where(i => !_exists(i.Window)).ToList(); foreach (var i in gone) Drop(i); if (gone.Count > 0) Changed?.Invoke(); }
        /// <summary>Volume, network, battery and notifications of Windows itself. The Aero taskbar has buttons of its own for them.</summary>
        static bool OwnButton(Guid g) { var s = g.ToString(); return s.EndsWith("-23e3-4229-82c1-e41cb67d5b9c", StringComparison.Ordinal) && (s.StartsWith("7820ae73", StringComparison.Ordinal) || s.StartsWith("7820ae74", StringComparison.Ordinal) || s.StartsWith("7820ae75", StringComparison.Ordinal) || s.StartsWith("7820ae76", StringComparison.Ordinal)); }
        public IEnumerable<TrayIcon> Visible => All.Where(i => !i.Hidden && i.Picture != IntPtr.Zero && !OwnButton(i.Guid));
        /// <summary>Whether a picture (32 bits per pixel, blue first) is nearly white, as symbols made for a dark taskbar are. It needs something dark behind it then.</summary>
        public static bool IsPale(byte[] p) { double light = 0, all = 0; for (int i = 0; i + 3 < p.Length; i += 4) { double a = p[i + 3] / 255.0; light += a * Math.Min(p[i], Math.Min(p[i + 1], p[i + 2])) / 255; all += a; } return all > 0 && light / all > .8; }

        public enum Click { Left, Double, Right, Middle, Hover }
        /// <summary>The messages a program expects for one click: which ones, and in which form, depends on the version it asked for.</summary>
        public static List<Tuple<uint, IntPtr, IntPtr>> Messages(TrayIcon i, Click c, int x, int y)
        {
            var kinds = c == Click.Hover ? new uint[] { 0x200 } : c == Click.Left ? new uint[] { 0x201, 0x202, 0x400 } : c == Click.Double ? new uint[] { 0x203, 0x202 } : c == Click.Middle ? new uint[] { 0x207, 0x208 } : new uint[] { 0x204, 0x205, 0x7B }; if (i.Version < 3) kinds = kinds.Where(k => k != 0x400 && k != 0x7B).ToArray();
            return kinds.Select(k => i.Version >= 4 ? Tuple.Create(i.Callback, new IntPtr(unchecked((short)x & 0xFFFF | y << 16)), new IntPtr(unchecked((int)(k | i.Id << 16)))) : Tuple.Create(i.Callback, new IntPtr(unchecked((int)i.Id)), new IntPtr((int)k))).ToList();
        }
        public void Send(TrayIcon i, Click c, int x, int y) { if (i.Callback == 0 || !_exists(i.Window)) { Sweep(); return; } if (c != Click.Hover) { Native.GetWindowThreadProcessId(i.Window, out var pid); AllowSetForegroundWindow(pid); } foreach (var m in Messages(i, c, x, y)) SendNotifyMessageW(i.Window, m.Item1, m.Item2, m.Item3); }
        public void Dispose() { foreach (var i in All.ToList()) Drop(i); }
    }
}
