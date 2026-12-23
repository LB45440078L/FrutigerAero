using System;
using System.Collections.Generic;
using System.Linq;

namespace FrutigerAero.Agent
{
    /// <summary>
    /// Gives ordinary windows Aero frames through documented DWM attributes. No code runs inside other processes:
    /// the attributes are set from here, and DWM draws the result.
    /// </summary>
    sealed class FrameStyler : IDisposable
    {
        sealed class Styled { public bool NativeCaption, OwnGlass; public int OriginalBackdrop; public bool? Active; }

        // Security prompts keep their authentic look. Shell surfaces draw their own frames.
        static readonly HashSet<string> NeverTouch = new HashSet<string> { "consent", "credentialuibroker", "logonui", "lockapp", "sechealthui", "securityhealthsystray", "smartscreen", "startmenuexperiencehost", "searchhost", "shellexperiencehost", "textinputhost", "aerostart", "aerotaskbar", "aeroframes" };
        static readonly HashSet<string> SkipClasses = new HashSet<string> { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "ForegroundStaging" };

        readonly Dictionary<IntPtr, Styled> _windows = new Dictionary<IntPtr, Styled>();
        readonly Dictionary<uint, string> _names = new Dictionary<uint, string>();
        readonly List<IntPtr> _hooks = new List<IntPtr>();
        readonly Win.WinEventProc _proc; // keeps the delegate alive for the lifetime of the hooks
        HashSet<string> _excluded = new HashSet<string>(); Settings _s; bool _lowPower; IntPtr _active;
        uint _glow, _idle, _tintLight, _tintDark, _solidLight, _solidDark;

        public FrameStyler() { _proc = OnEvent; }
        public int Count => _windows.Count;

        public void Configure(Settings s, bool lowPower)
        {
            _s = s; _lowPower = lowPower && s.BatteryFriendly;
            _excluded = new HashSet<string>(s.ExcludedApps.Select(a => a.Trim().ToLowerInvariant().Replace(".exe", "")).Where(a => a.Length > 0));
            var a0 = Tint.Parse(s.AccentHex); double k = s.GlassIntensity / 100.0;
            _glow = a0.Mix(Tint.White, .62).ColorRef; _idle = a0.Mix(new Tint(200, 210, 218), .72).ColorRef;
            _tintLight = Tint.White.Mix(a0, .10 + .22 * k).ColorRef; _tintDark = new Tint(24, 32, 38).Mix(a0, .10 + .25 * k).ColorRef;
            _solidLight = Tint.White.Mix(a0, .22 + .26 * k).ColorRef; _solidDark = new Tint(24, 32, 38).Mix(a0, .3 + .3 * k).ColorRef;
            Hook();
            foreach (var w in _windows.Values) w.Active = null;
            foreach (var h in _windows.Keys.Where(h => IsExcluded(h)).ToList()) { Reset(h, _windows[h]); _windows.Remove(h); }
            _active = Win.GetAncestor(Win.GetForegroundWindow(), 2);
            Win.EnumWindows((h, l) => { Style(h, h == _active); return true; }, IntPtr.Zero);
        }

        void Hook()
        {
            if (_hooks.Count > 0) return;
            const uint outOfContextSkipOwn = 2;
            _hooks.Add(Win.SetWinEventHook(Win.EVENT_SYSTEM_FOREGROUND, Win.EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _proc, 0, 0, outOfContextSkipOwn));
            _hooks.Add(Win.SetWinEventHook(Win.EVENT_SYSTEM_MINIMIZEEND, Win.EVENT_SYSTEM_MINIMIZEEND, IntPtr.Zero, _proc, 0, 0, outOfContextSkipOwn));
            _hooks.Add(Win.SetWinEventHook(Win.EVENT_OBJECT_SHOW, Win.EVENT_OBJECT_SHOW, IntPtr.Zero, _proc, 0, 0, outOfContextSkipOwn));
        }

        void OnEvent(IntPtr hook, uint ev, IntPtr h, int idObject, int idChild, uint thread, uint time)
        {
            if (h == IntPtr.Zero || idObject != 0 || idChild != 0) return;
            try
            {
                if (ev == Win.EVENT_SYSTEM_FOREGROUND)
                {
                    var prev = _active; _active = Win.GetAncestor(h, 2);
                    if (prev != _active && prev != IntPtr.Zero) Style(prev, false);
                    Style(_active, true);
                    if (_windows.Count > 64) foreach (var dead in _windows.Keys.Where(x => !Win.IsWindow(x)).ToList()) _windows.Remove(dead);
                }
                else Style(h, h == _active);
            }
            catch (Exception e) when (e is ArgumentException || e is System.ComponentModel.Win32Exception) { /* the window vanished between the event and now */ }
        }

        bool IsExcluded(IntPtr h)
        {
            Native.GetWindowThreadProcessId(h, out var pid);
            if (!_names.TryGetValue(pid, out var n)) { if (_names.Count > 400) _names.Clear(); _names[pid] = n = Win.ProcessName(pid); }
            return NeverTouch.Contains(n) || _excluded.Contains(n);
        }

        void Style(IntPtr h, bool active)
        {
            if (!Win.IsWindow(h)) { _windows.Remove(h); return; }
            if (!_windows.TryGetValue(h, out var w))
            {
                if (!Win.IsWindowVisible(h)) return;
                int st = Win.GetWindowLongW(h, Win.GWL_STYLE);
                if ((st & Win.WS_CHILD) != 0) return;
                var cls = Native.ClassOf(h);
                if (cls == "#32768") { StyleMenu(h); return; }
                if ((st & Win.WS_CAPTION) != Win.WS_CAPTION || SkipClasses.Contains(cls) || IsExcluded(h)) return;
                if (Native.DwmGetWindowAttribute(h, Native.DWMWA_CLOAKED, out var cloaked, 4) == 0 && cloaked != 0) return;
                if ((st & Win.WS_MINIMIZE) != 0) return; // geometry is meaningless now; handled when it is restored
                Native.DwmGetWindowAttribute(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, out var bd, 4);
                w = new Styled { OriginalBackdrop = bd, NativeCaption = HasNativeCaption(h) && bd <= Native.BackdropNone };
                w.OwnGlass = !w.NativeCaption && (bd == Native.BackdropMica || bd == Native.BackdropTabbed); // File Explorer, Notepad and the like: they leave the material to Windows
                _windows[h] = w;
                if (_s.Corners != Choice.CornerDefault) Native.SetDwm(h, Native.DWMWA_WINDOW_CORNER_PREFERENCE, Corner());
            }
            if (w.Active == active) return;
            w.Active = active;
            if (_s.BorderGlow) Native.SetDwm(h, Native.DWMWA_BORDER_COLOR, active ? _glow : _idle); else Native.SetDwm(h, Native.DWMWA_BORDER_COLOR, Native.DWMWA_COLOR_DEFAULT);
            Native.SetDwm(h, Native.DWMWA_WINDOW_CORNER_PREFERENCE, Corner());
            if (w.OwnGlass)
            {
                bool glass = _s.AppGlass && _s.FrameStyle == Choice.FrameGlass && _s.Transparency && !_lowPower && Compatibility.GlassSupported;
                Native.SetDwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, glass ? Native.BackdropAcrylic : w.OriginalBackdrop);
            }
            if (!w.NativeCaption) return; // the app paints its own title bar (browsers, Explorer tabs, Office): border and corners only

            bool dark = Native.DwmGetWindowAttribute(h, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, out var dm, 4) == 0 && dm != 0;
            var style = _s.FrameStyle;
            if ((style == Choice.FrameGlass || style == Choice.FrameMica) && (_lowPower || !_s.Transparency || !Compatibility.GlassSupported)) style = "Solid";
            switch (style)
            {
                case Choice.FrameGlass:
                case Choice.FrameMica:
                    Native.SetDwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, style == Choice.FrameGlass ? Native.BackdropAcrylic : Native.BackdropMica);
                    // DWM turns the material off for inactive windows, so they get a matching pale tint instead of plain grey.
                    Native.SetDwm(h, Native.DWMWA_CAPTION_COLOR, active ? Native.DWMWA_COLOR_DEFAULT : dark ? _tintDark : _tintLight);
                    break;
                case "Solid":
                    Native.SetDwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, w.OriginalBackdrop);
                    Native.SetDwm(h, Native.DWMWA_CAPTION_COLOR, active ? (dark ? _solidDark : _solidLight) : (dark ? _tintDark : _tintLight));
                    break;
                case Choice.FrameTint: // Windows itself paints the active title bar in the accent colour
                    Native.SetDwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, w.OriginalBackdrop);
                    Native.SetDwm(h, Native.DWMWA_CAPTION_COLOR, active ? Native.DWMWA_COLOR_DEFAULT : dark ? _tintDark : _tintLight);
                    break;
                default:
                    Native.SetDwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, w.OriginalBackdrop);
                    Native.SetDwm(h, Native.DWMWA_CAPTION_COLOR, Native.DWMWA_COLOR_DEFAULT);
                    break;
            }
        }

        void StyleMenu(IntPtr h)
        {
            if (_s.Corners != Choice.CornerDefault) Native.SetDwm(h, Native.DWMWA_WINDOW_CORNER_PREFERENCE, Corner());
            if (_s.BorderGlow) Native.SetDwm(h, Native.DWMWA_BORDER_COLOR, _glow);
        }

        int Corner() => _s.Corners == Choice.CornerRound ? 2 : _s.Corners == Choice.CornerSmall ? 3 : _s.Corners == Choice.CornerSquare ? 1 : 0;

        /// <summary>True when Windows draws the title bar, judged by how far the client area starts below the window's top edge.</summary>
        static bool HasNativeCaption(IntPtr h)
        {
            if (!Native.GetWindowRect(h, out var r)) return false;
            var p = new Win.POINT(); if (!Win.ClientToScreen(h, ref p)) return false;
            return p.Y - r.Top >= Win.GetSystemMetricsForDpi(4, Win.GetDpiForWindow(h)) * .8;
        }

        static void Reset(IntPtr h, Styled w)
        {
            if (!Win.IsWindow(h)) return;
            Native.SetDwm(h, Native.DWMWA_BORDER_COLOR, Native.DWMWA_COLOR_DEFAULT);
            Native.SetDwm(h, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 0);
            if (w.OwnGlass) Native.SetDwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, w.OriginalBackdrop);
            if (!w.NativeCaption) return;
            Native.SetDwm(h, Native.DWMWA_CAPTION_COLOR, Native.DWMWA_COLOR_DEFAULT);
            Native.SetDwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, w.OriginalBackdrop);
        }

        public void Dispose()
        {
            foreach (var h in _hooks) Win.UnhookWinEvent(h); _hooks.Clear();
            foreach (var w in _windows) Reset(w.Key, w.Value); _windows.Clear();
        }
    }
}
