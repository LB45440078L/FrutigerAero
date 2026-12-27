using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FrutigerAero.Agent
{
    /// <summary>
    /// The taskbar highlight of the glass era: a click-through, never-activated layer placed directly above each taskbar.
    /// Explorer is neither modified nor hooked into; if this process ends, the layer simply disappears.
    /// </summary>
    sealed class TaskbarSheen : IDisposable
    {
        sealed class Layer : NativeWindow
        {
            public IntPtr Bar; public RECT Rect; public bool Shown; int _w, _h, _look;
            public Layer(IntPtr bar)
            {
                Bar = bar;
                CreateHandle(new CreateParams { Caption = "Frutiger Aero taskbar highlight", Style = unchecked((int)0x80000000), ExStyle = 0x80000 | 0x20 | 0x8 | 0x80 | 0x08000000 }); // layered, transparent, topmost, tool, no-activate
            }
            public void Hide() { if (Shown) { Win.ShowWindow(Handle, 0); Shown = false; } }
            public void Place(RECT r, Settings s)
            {
                int look = (s.GlassIntensity + "|" + s.AccentHex + "|" + s.TaskbarTone).GetHashCode();
                bool redraw = r.Width != _w || r.Height != _h || look != _look, moved = !r.Equals(Rect);
                if (redraw || moved) { Rect = r; Paint(r, s); _w = r.Width; _h = r.Height; _look = look; }
                var above = Win.GetWindow(Bar, 3); // next window above the taskbar
                if (!Shown || above != Handle) Win.SetWindowPos(Handle, above == IntPtr.Zero || above == Handle ? new IntPtr(-1) : above, 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010 | 0x0040);
                Shown = true;
            }
            void Paint(RECT r, Settings s)
            {
                using (var bmp = Render(r.Width, r.Height, s))
                {
                    IntPtr screen = Win.GetDC(IntPtr.Zero), dc = Win.CreateCompatibleDC(screen), hb = bmp.GetHbitmap(Color.FromArgb(0)), old = Win.SelectObject(dc, hb);
                    try
                    {
                        var pos = new Win.POINT { X = r.Left, Y = r.Top }; var zero = new Win.POINT(); var size = new Win.SIZE { W = r.Width, H = r.Height };
                        var b = new Win.BLENDFUNCTION { Alpha = 255, Format = 1 };
                        Win.UpdateLayeredWindow(Handle, screen, ref pos, ref size, dc, ref zero, 0, ref b, 2);
                    }
                    finally { Win.SelectObject(dc, old); Win.DeleteObject(hb); Win.DeleteDC(dc); Win.ReleaseDC(IntPtr.Zero, screen); }
                }
            }
        }

        /// <summary>Draws the highlight as a premultiplied bitmap. Kept low enough over the icons to preserve text contrast.</summary>
        public static Bitmap Render(int w, int h, Settings s)
        {
            double k = .35 + .65 * s.GlassIntensity / 100.0; var glow = Tint.Parse(s.AccentHex).Mix(Tint.White, .55);
            bool light = s.TaskbarTone == Choice.BarLight; if (light) k *= 1.5;
            var px = new int[w * h];
            for (int y = 0; y < h; y++)
            {
                double t = (y + .5) / h;
                for (int x = 0; x < w; x++)
                {
                    double white = y == 0 ? .5 : y == 1 ? .22 : t < .46 ? .17 - .11 * (t / .46) : .012;
                    // broad diagonal reflections, as on the original Superbar
                    double u = (x + y * 1.6) / Math.Max(600.0, w), band = Math.Pow(Math.Max(0, Math.Sin(u * 9.4 + 1.1)), 14) * .05 + Math.Pow(Math.Max(0, Math.Sin(u * 23 + 4)), 26) * .035;
                    white = Math.Min(.6, (white + band) * k); double g = Math.Pow(Math.Max(0, (t - .55) / .45), 2.2) * .2 * k;
                    double a = white + g * (1 - white);
                    double R = 255 * white + glow.R * g * (1 - white), G = 255 * white + glow.G * g * (1 - white), B = 255 * white + glow.B * g * (1 - white);
                    px[y * w + x] = (int)(a * 255 + .5) << 24 | (int)(R + .5) << 16 | (int)(G + .5) << 8 | (int)(B + .5);
                }
            }
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb); var d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            Marshal.Copy(px, 0, d.Scan0, px.Length); bmp.UnlockBits(d); return bmp;
        }

        readonly List<Layer> _layers = new List<Layer>(); readonly List<IntPtr> _hooks = new List<IntPtr>(); readonly Win.WinEventProc _barProc, _fgProc;
        IntPtr _fgHook, _fg; uint _fgThread; Settings _s;
        public TaskbarSheen() { _barProc = OnBar; _fgProc = OnForegroundMoved; }
        public int Count => _layers.Count(l => l.Shown);

        public void Configure(Settings s)
        {
            _s = s; Clear();
            var bars = new List<IntPtr>(); var main = Native.FindWindowExW(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null); if (main != IntPtr.Zero && !s.AeroTaskbar) bars.Add(main); // the Aero taskbar has a shine of its own
            for (var h = IntPtr.Zero; (h = Native.FindWindowExW(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero;) bars.Add(h);
            foreach (var g in bars.GroupBy(b => Native.GetWindowThreadProcessId(b, out _)))
            {
                Native.GetWindowThreadProcessId(g.First(), out var pid);
                _hooks.Add(Win.SetWinEventHook(Win.EVENT_OBJECT_LOCATIONCHANGE, Win.EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, _barProc, pid, g.Key, 0));
                foreach (var b in g) _layers.Add(new Layer(b));
            }
            _hooks.Add(Win.SetWinEventHook(Win.EVENT_SYSTEM_FOREGROUND, Win.EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _barProc, 0, 0, 0));
            Refresh();
        }

        void OnBar(IntPtr hook, uint ev, IntPtr h, int idObject, int idChild, uint thread, uint time)
        {
            if (idObject != 0) return;
            if (ev == Win.EVENT_SYSTEM_FOREGROUND || _layers.Any(l => l.Bar == h)) Refresh();
        }
        /// <summary>Covers F11 and video full screen, where the foreground window grows without a focus change.</summary>
        void OnForegroundMoved(IntPtr hook, uint ev, IntPtr h, int idObject, int idChild, uint thread, uint time) { if (idObject == 0 && h == _fg) Refresh(); }

        void TrackForeground()
        {
            _fg = Win.GetForegroundWindow(); var t = _fg == IntPtr.Zero ? 0 : Native.GetWindowThreadProcessId(_fg, out _);
            if (t == _fgThread) return; if (_fgHook != IntPtr.Zero) Win.UnhookWinEvent(_fgHook); _fgHook = IntPtr.Zero; _fgThread = t;
            if (t != 0) { Native.GetWindowThreadProcessId(_fg, out var pid); _fgHook = Win.SetWinEventHook(Win.EVENT_OBJECT_LOCATIONCHANGE, Win.EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, _fgProc, pid, t, 2); }
        }

        public void Refresh()
        {
            TrackForeground(); var full = FullScreenMonitor();
            foreach (var l in _layers)
            {
                var mon = Win.MonitorFromWindow(l.Bar, 2); var mi = new Win.MONITORINFO { cbSize = Marshal.SizeOf(typeof(Win.MONITORINFO)) };
                if (!Win.IsWindowVisible(l.Bar) || !Native.GetWindowRect(l.Bar, out var r) || r.Width < 100 || r.Height < 8 || !Win.GetMonitorInfoW(mon, ref mi) || mon == full) { l.Hide(); continue; }
                int visible = Math.Min(r.Bottom, mi.rcMonitor.Bottom) - Math.Max(r.Top, mi.rcMonitor.Top);
                if (visible < r.Height * .9) { l.Hide(); continue; } // auto-hidden, or sliding
                l.Place(r, _s);
            }
        }

        IntPtr FullScreenMonitor()
        {
            if (_fg == IntPtr.Zero) return IntPtr.Zero; var c = Native.ClassOf(_fg); if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "XamlExplorerHostIslandWindow" || c == "Windows.UI.Core.CoreWindow") return IntPtr.Zero;
            var m = Win.MonitorFromWindow(_fg, 2); var mi = new Win.MONITORINFO { cbSize = Marshal.SizeOf(typeof(Win.MONITORINFO)) }; if (!Win.GetMonitorInfoW(m, ref mi) || !Native.GetWindowRect(_fg, out var r)) return IntPtr.Zero;
            return r.Left <= mi.rcMonitor.Left && r.Top <= mi.rcMonitor.Top && r.Right >= mi.rcMonitor.Right && r.Bottom >= mi.rcMonitor.Bottom ? m : IntPtr.Zero;
        }

        void Clear() { foreach (var h in _hooks) Win.UnhookWinEvent(h); _hooks.Clear(); if (_fgHook != IntPtr.Zero) Win.UnhookWinEvent(_fgHook); _fgHook = IntPtr.Zero; _fgThread = 0; foreach (var l in _layers) l.DestroyHandle(); _layers.Clear(); }
        public void Dispose() => Clear();
    }
}
