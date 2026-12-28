using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace FrutigerAero.Ui
{
    /// <summary>Design tokens as WPF brushes, generated from the accent colour, in a light and a dark variant.</summary>
    public static class Tokens
    {
        static Color W(Tint t, double a = 1) => Color.FromArgb((byte)(a * 255), t.R, t.G, t.B);
        static SolidColorBrush B(Tint t, double a = 1) { var b = new SolidColorBrush(W(t, a)); b.Freeze(); return b; }
        /// <summary>The same from left to right.</summary>
        static LinearGradientBrush Across(object[] s) { var b = V(s).Clone(); b.StartPoint = new Point(0, .5); b.EndPoint = new Point(1, .5); b.Freeze(); return b; }
        static LinearGradientBrush V(params object[] s) { var g = new GradientStopCollection(); for (int i = 0; i < s.Length; i += 2) g.Add(new GradientStop((Color)s[i], Convert.ToDouble(s[i + 1]))); var b = new LinearGradientBrush(g, 90); b.Freeze(); return b; }
        public static void Apply(ResourceDictionary r, Settings s)
        {
            bool d = s.DarkApps; var a = Tint.Parse(s.AccentHex); Tint w = Tint.White, k = new Tint(16, 26, 34); Color C(string h, double al = 1) => W(Tint.Parse(h), al);
            r["AccentTint"] = a; r["Accent"] = B(d ? a.Mix(w, .35) : a);
            r["Text"] = B(d ? new Tint(236, 246, 251) : new Tint(20, 38, 50)); r["TextSoft"] = B(d ? new Tint(168, 192, 206) : new Tint(76, 98, 112)); r["Heading"] = B(d ? a.Mix(w, .66) : a.Mix(new Tint(0, 40, 90), .55));
            r["Panel"] = d ? V(C("#1C2C38", .97), 0, C("#15222C", .97), 1) : V(C("#FFFFFF", .97), 0, C("#F3FAFD", .96), 1); r["Menu"] = B(d ? new Tint(30, 46, 58) : new Tint(250, 253, 255));
            r["Line"] = B(d ? new Tint(62, 88, 104) : new Tint(196, 218, 230)); r["Field"] = B(d ? new Tint(14, 24, 32) : w);
            r["Btn"] = d ? V(C("#3C5666"), 0, C("#2A4050"), .5, C("#213542"), .5, C("#2E4858"), 1) : V(C("#FBFDFE"), 0, C("#EDF3F6"), .49, C("#DEE9EF"), .5, C("#EEF5F9"), 1);
            r["BtnHot"] = d ? V(W(a.Mix(k, .35)), 0, W(a.Mix(k, .5)), .5, W(a.Mix(k, .62)), .5, W(a.Mix(k, .3)), 1) : V(W(a.Mix(w, .93)), 0, W(a.Mix(w, .82)), .49, W(a.Mix(w, .68)), .5, W(a.Mix(w, .84)), 1);
            r["BtnDown"] = d ? V(W(a.Mix(k, .7)), 0, W(a.Mix(k, .5)), 1) : V(W(a.Mix(w, .6)), 0, W(a.Mix(w, .78)), 1); r["BtnLine"] = B(d ? new Tint(84, 112, 128) : new Tint(134, 160, 174)); r["Inner"] = B(w, d ? .14 : .85); r["Gloss"] = V(W(w, d ? .16 : .72), 0, W(w, d ? .04 : .18), .48, W(w, 0), .5); r["GlossSoft"] = V(W(w, .42), 0, W(w, .14), .48, W(w, 0), .5);
            var p = a.DarkenForWhiteText(4.6); r["Primary"] = V(W(p.Mix(w, .1)), 0, W(p), .5, W(p.Mix(Tint.Black, .14)), .5, W(p.Mix(w, .04)), 1); r["PrimaryLine"] = B(p.Mix(Tint.Black, .35));
            r["Green"] = V(C("#C4F29A"), 0, C("#6CCB45"), .49, C("#3FAE2A"), .5, C("#83DB57"), 1); r["GreenLine"] = B(new Tint(44, 120, 32)); r["Track"] = d ? V(C("#0E1920"), 0, C("#22333F"), 1) : V(C("#BCCBD4"), 0, C("#E7EFF3"), 1); r["Knob"] = V(C("#FFFFFF"), 0, C("#D3E1E9"), .5, C("#AFC5D1"), .5, C("#E3EEF4"), 1);
            r["NavSel"] = d ? V(W(a.Mix(k, .3), .9), 0, W(a.Mix(k, .55), .9), 1) : V(W(a.Mix(w, .9), .95), 0, W(a.Mix(w, .66), .95), 1); r["NavLine"] = B(d ? a.Mix(w, .2) : a.Mix(w, .32));
            object[] track = d ? new object[] { C("#16242D"), 0, C("#1F313C"), 1 } : new object[] { C("#E3E8EC"), 0, C("#F2F5F7"), .3, C("#F6F8FA"), 1 }, thumb = d ? new object[] { C("#5E7D8F"), 0, C("#4A6778"), .49, C("#38515F"), .5, C("#456070"), 1 } : new object[] { C("#F8FAFB"), 0, C("#E8EDF1"), .49, C("#CFD9E0"), .5, C("#DCE5EA"), 1 }, hot = d ? new object[] { W(a.Mix(w, .25), 1), 0, W(a.Mix(k, .1), 1), .49, W(a.Mix(k, .35), 1), .5, W(a.Mix(k, .15), 1), 1 } : new object[] { C("#E9F8FF"), 0, C("#CDEEFC"), .49, C("#9FDBF6"), .5, C("#BDE8FA"), 1 };
            r["ScrollTrack"] = Across(track); r["ScrollTrackH"] = V(track); r["ScrollThumb"] = Across(thumb); r["ScrollThumbH"] = V(thumb); r["ScrollThumbHot"] = Across(hot); r["ScrollThumbHHot"] = V(hot);
            // Over live glass this is a light wash; without glass the same brush sits on a solid colour and still looks intended.
            double g = s.GlassIntensity / 100.0; r["Wash"] = d ? V(W(a.Mix(k, .55), .55), 0, W(a.Mix(k, .8), .62), 1) : V(W(a.Mix(w, .58), .30 + .3 * g), 0, W(a.Mix(w, .72), .42), .4, W(a.Mix(w, .5), .34 + .2 * g), 1); r["Solid"] = B(d ? new Tint(27, 42, 53) : a.Mix(w, .74));
            r["LinkText"] = B(d ? new Tint(122, 196, 255) : new Tint(0, 92, 184)); r["LinkHot"] = B(d ? new Tint(176, 222, 255) : new Tint(18, 118, 214)); r["HeadText"] = B(d ? new Tint(160, 214, 255) : new Tint(0, 51, 153)); r["CheckMark"] = B(d ? new Tint(150, 220, 255) : new Tint(46, 70, 150));
            r["TaskPane"] = d ? V(C("#1E3242"), 0, C("#17262F"), 1) : V(C("#F4F9FE"), 0, C("#E3EEF9"), .5, C("#D6E6F5"), 1); r["TaskLine"] = B(d ? new Tint(58, 88, 108) : new Tint(176, 202, 226)); r["Page"] = B(d ? new Tint(20, 32, 41) : w);
            r["Hover"] = d ? V(W(a.Mix(k, .45), .75), 0, W(a.Mix(k, .62), .75), 1) : V(C("#F9FCFF"), 0, C("#E9F4FD"), 1); r["HoverLine"] = B(d ? a.Mix(k, .2) : new Tint(184, 214, 251)); r["Header"] = d ? V(C("#24384A"), 0, C("#1C2D3A"), 1) : V(C("#FFFFFF"), 0, C("#FFFFFF"), .45, C("#F5F8FB"), .46, C("#EFF4F9"), 1);
            r["MenuBar"] = d ? V(C("#2A3F4F"), 0, C("#1E303D"), 1) : V(C("#FDFEFF"), 0, C("#E9EFF8"), .45, C("#DAE4F2"), .46, C("#E2EAF6"), 1); r["CommandBar"] = d ? V(C("#2C4456"), 0, C("#1F3341"), .5, C("#1A2C39"), .5, C("#24394A"), 1) : V(C("#FAFCFF"), 0, C("#EAF2FB"), .5, C("#DCE7F5"), .5, C("#E4EEF9"), 1);
            r["Desk"] = d ? V(C("#1C2B36"), 0, C("#14212A"), 1) : V(C("#DCE6F2"), 0, C("#C5D3E4"), 1); r["Photo"] = d ? V(C("#1B2A34"), 0, C("#0F1A21"), 1) : V(C("#EEF5FC"), 0, C("#F8FBFE"), .5, C("#E4EEF8"), 1);
            r["KeyFace"] = d ? V(C("#4A6678"), 0, C("#38505F"), .5, C("#2C414F"), .5, C("#3C5666"), 1) : V(C("#FFFFFF"), 0, C("#FBFDFE"), .49, C("#EDF4F8"), .5, C("#F8FBFD"), 1);
            r["Warn"] = B(d ? new Tint(255, 204, 110) : new Tint(150, 88, 0)); r["Bad"] = B(d ? new Tint(255, 150, 140) : new Tint(176, 32, 20)); r["Good"] = B(d ? new Tint(150, 226, 130) : new Tint(34, 118, 30)); Access.Apply(r);
        }
    }

    /// <summary>A window made of glass, with the title bar of the glass era. The glass comes from documented DWM calls; snapping, shadows and window animation stay those of Windows.</summary>
    public class GlassWindow : Window
    {
        protected Settings Look = new Settings(); public bool ForceSolid;
        /// <summary>Glass only this far down (below the title bar), for windows that contain controls drawn by Windows itself: those need a solid ground. 0 means everywhere.</summary>
        public double GlassTop;
        /// <summary>File Explorer of the period showed no name in its title bar, because the address says it already.</summary>
        public bool HideTitle; public bool IsDark => Look.DarkApps; internal CaptionBar Caption; public event Action LookChanged; WindowChrome _chrome; HwndSource _source; bool _pressed;
        protected void RefreshGlass() => ApplyGlass();
        public GlassWindow() { FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 13; UseLayoutRounding = true; SetResourceReference(ForegroundProperty, "Text"); TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); if (AeroApp.Quiet) ShowActivated = false; }
        /// <summary>A program with a look of its own, such as a browser that is dark by itself, changes the settings here before its windows use them.</summary>
        public static Func<Settings, Settings> Adapt;
        public void SetLook(Settings s) { s = Adapt?.Invoke(s) ?? s; Look = s; Tokens.Apply(Application.Current.Resources, s); ApplyGlass(); LookChanged?.Invoke(); }
        [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h, int i, int v); [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int i, uint dpi); [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f);
        [DllImport("user32.dll")] static extern IntPtr GetSystemMenu(IntPtr h, bool revert); [DllImport("user32.dll")] static extern int TrackPopupMenuEx(IntPtr m, uint f, int x, int y, IntPtr h, IntPtr r); [DllImport("user32.dll")] static extern bool EnableMenuItem(IntPtr m, uint id, uint f); [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, int m, IntPtr w, IntPtr l);

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e); var h = new WindowInteropHelper(this).Handle; _source = HwndSource.FromHwnd(h);
            if (WindowStyle == WindowStyle.SingleBorderWindow)
            {
                _chrome = new WindowChrome { CaptionHeight = CaptionBar.Strip, CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(-1), UseAeroCaptionButtons = false, ResizeBorderThickness = new Thickness(ResizeMode == ResizeMode.NoResize ? 0 : 7) }; WindowChrome.SetWindowChrome(this, _chrome);
                Template = (ControlTemplate)Application.Current.FindResource("AeroWindow"); SetWindowLongW(h, -16, GetWindowLongW(h, -16) & ~0x80000); // without WS_SYSMENU Windows does not paint its own buttons on the glass; the menu itself still works
                _source.AddHook(Messages); StateChanged += (s, a) => Edges(); DpiChanged += (s, a) => { Edges(); ApplyGlass(); }; Edges(); SetWindowPos(h, IntPtr.Zero, 0, 0, 0, 0, 0x37);
            }
            ApplyGlass(); if (AeroApp.Quiet) { void Back() => SetWindowPos(h, new IntPtr(1), 0, 0, 0, 0, 0x13); Back(); ContentRendered += (s, a) => Back(); }
        }
        [StructLayout(LayoutKind.Sequential)] struct SCREEN { public int Size; public RECT All, Work; public uint Flags; } [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f); [DllImport("user32.dll")] static extern bool GetMonitorInfoW(IntPtr m, ref SCREEN i); Rect _before; WindowState _state; bool _fills;
        /// <summary>The content alone on the whole screen that the window is on, without title bar and border.</summary>
        public bool FullScreen
        {
            get => _fills;
            set
            {
                if (_fills == value || _chrome == null) return; _fills = value; var h = _source.Handle; if (Caption != null) Caption.Visibility = value ? Visibility.Collapsed : Visibility.Visible;
                if (value) { _state = WindowState; _before = RestoreBounds; WindowState = WindowState.Normal; _chrome.CaptionHeight = 0; _chrome.ResizeBorderThickness = new Thickness(0); Topmost = true; var i = new SCREEN { Size = Marshal.SizeOf(typeof(SCREEN)) }; GetMonitorInfoW(MonitorFromWindow(h, 2), ref i); SetWindowPos(h, new IntPtr(-1), i.All.Left, i.All.Top, i.All.Width, i.All.Height, 0x20); Native.SetDwm(h, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 1); }
                else { Topmost = false; _chrome.CaptionHeight = CaptionBar.Strip; _chrome.ResizeBorderThickness = new Thickness(7); if (!_before.IsEmpty) { Left = _before.Left; Top = _before.Top; Width = _before.Width; Height = _before.Height; } WindowState = _state; ApplyGlass(); }
            }
        }
        /// <summary>A maximised window reaches a few pixels beyond the screen; its content must not.</summary>
        void Edges() { if (_source == null) return; var k = VisualTreeHelper.GetDpi(this).DpiScaleX; var d = (uint)Math.Round(k * 96); double m = WindowState == WindowState.Maximized ? (GetSystemMetricsForDpi(32, d) + GetSystemMetricsForDpi(92, d)) / k : 0; Padding = new Thickness(m); }
        IntPtr Messages(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
        {
            // The Maximise button answers as the real one, so that pointing at it still opens the snap layouts of Windows 11.
            var b = Caption?.Buttons?.Max; if (b == null) return IntPtr.Zero; const int MaxButton = 9;
            if (m == 0x84) { var p = new Point((short)(l.ToInt64() & 0xFFFF), (short)(l.ToInt64() >> 16 & 0xFFFF)); if (b.Button.IsVisible && new Rect(b.Button.PointToScreen(new Point(0, 0)), b.Button.PointToScreen(new Point(b.Button.ActualWidth, b.Button.ActualHeight))).Contains(p)) { done = true; if (!_over) { _over = true; b.Hover(true); } return new IntPtr(MaxButton); } Out(b); }
            else if (m == 0x2A2 || m == 0x2A3) Out(b);
            else if (m == 0xA1 && w.ToInt32() == MaxButton) { done = _pressed = true; b.Press(true); }
            else if (m == 0xA2 && w.ToInt32() == MaxButton) { done = true; b.Press(false); if (_pressed) { _pressed = false; if (WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(this); else SystemCommands.MaximizeWindow(this); } }
            else if (m == 0xA5 && w.ToInt32() == 2 || m == 0x112 && (w.ToInt32() & 0xFFF0) == 0xF100 && l.ToInt64() == 0x20) { done = true; ShowMenu(m == 0xA5); } // right click on the title bar, Alt+Space
            return IntPtr.Zero;
        }
        bool _over; void Out(CaptionButtons.Item b) { if (!_over) return; _over = _pressed = false; b.Hover(false); }
        /// <summary>The window menu of Windows: Restore, Move, Size, Close.</summary>
        internal void ShowMenu(bool atPointer = false)
        {
            var h = new WindowInteropHelper(this).Handle; var menu = GetSystemMenu(h, false); if (menu == IntPtr.Zero) return; bool max = WindowState == WindowState.Maximized, fix = ResizeMode == ResizeMode.NoResize; void On(uint id, bool on) => EnableMenuItem(menu, id, on ? 0u : 1u); On(0xF120, max); On(0xF010, !max); On(0xF000, !max && !fix); On(0xF030, !max && !fix); On(0xF020, !fix);
            var p = atPointer ? PointToScreen(Mouse.GetPosition(this)) : PointToScreen(new Point(Padding.Left, Padding.Top + CaptionBar.Strip)); int c = TrackPopupMenuEx(menu, 0x100, (int)p.X, (int)p.Y, h, IntPtr.Zero); if (c != 0) PostMessageW(h, 0x112, new IntPtr(c), IntPtr.Zero);
        }
        void ApplyGlass()
        {
            bool glass = !ForceSolid && Look.Transparency && Compatibility.GlassSupported && !Access.Contrast && Native.GetSystemMetrics(0x1000) == 0; Background = glass ? Brushes.Transparent : (Brush)Application.Current.Resources["Solid"];
            var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return; bool part = GlassTop > 0 && glass; double top = GlassTop + (_chrome != null ? CaptionBar.Strip + Padding.Top : 0); if (_chrome != null) _chrome.GlassFrameThickness = part ? new Thickness(0, top, 0, 0) : glass ? new Thickness(-1) : new Thickness(0, 1, 0, 0);
            HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = glass ? Colors.Transparent : ((SolidColorBrush)Application.Current.Resources["Solid"]).Color;
            Native.SetDwm(h, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, Look.DarkApps ? 1 : 0); Native.SetDwm(h, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 2); Native.SetDwm(h, Native.DWMWA_BORDER_COLOR, Tint.Parse(Look.AccentHex).Mix(Tint.White, .55).ColorRef);
            int m = glass ? -1 : 0; var mg = part ? new Native.MARGINS { T = (int)Math.Ceiling(top * VisualTreeHelper.GetDpi(this).DpiScaleY) } : new Native.MARGINS { L = m, R = m, T = glass ? m : _chrome != null ? 1 : 0, B = m }; Native.DwmExtendFrameIntoClientArea(h, ref mg); Native.SetDwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, glass ? Native.BackdropAcrylic : Native.BackdropNone);
        }
        /// <summary>The window as a picture, for the documentation: title bar and content without a screen.</summary>
        public FrameworkElement Picture(FrameworkElement content, bool active = true)
        {
            var c = new CaptionBar(); c.Put(new CaptionButtons(() => { }, () => { }, () => { }, ResizeMode != ResizeMode.NoResize)); c.Name1.Text = HideTitle ? "" : Title; c.Picture.Source = HideTitle ? null : Icon; c.Shade(active, IsDark); var d = new DockPanel(); DockPanel.SetDock(c, Dock.Top); d.Children.Add(c); d.Children.Add(content);
            var edge = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)) }; return new Grid { Children = { d, edge } };
        }
    }

    public static class Art
    {
        public static ImageSource Icon(string icons, string name, int size)
        {
            var f = Path.Combine(icons, name + ".ico"); if (!File.Exists(f)) return null;
            using (var s = File.OpenRead(f)) { var fr = new IconBitmapDecoder(s, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.OrderBy(x => x.PixelWidth); var b = fr.FirstOrDefault(x => x.PixelWidth >= size) ?? fr.Last(); b.Freeze(); return b; }
        }
        public static ImageSource Thumb(string file, int width) { if (!File.Exists(file)) return null; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.DecodePixelWidth = width; b.UriSource = new Uri(file); b.EndInit(); b.Freeze(); return b; }
    }
}
