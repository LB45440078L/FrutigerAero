using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FrutigerAero.Ui
{
    /// <summary>Design tokens as WPF brushes, generated from the accent colour, in a light and a dark variant.</summary>
    public static class Tokens
    {
        static Color W(Tint t, double a = 1) => Color.FromArgb((byte)(a * 255), t.R, t.G, t.B);
        static SolidColorBrush B(Tint t, double a = 1) { var b = new SolidColorBrush(W(t, a)); b.Freeze(); return b; }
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
            r["NavSel"] = d ? V(W(a.Mix(k, .3), .9), 0, W(a.Mix(k, .55), .9), 1) : V(W(a.Mix(w, .9), .95), 0, W(a.Mix(w, .66), .95), 1); r["NavLine"] = B(d ? a.Mix(w, .2) : a.Mix(w, .32)); r["ScrollTrack"] = B(d ? new Tint(18, 30, 38) : new Tint(228, 238, 243), .8); r["ScrollThumb"] = d ? V(C("#567485"), 0, C("#3B5667"), 1) : V(C("#FFFFFF"), 0, C("#C3D9E4"), 1);
            // Over live glass this is a light wash; without glass the same brush sits on a solid colour and still looks intended.
            double g = s.GlassIntensity / 100.0; r["Wash"] = d ? V(W(a.Mix(k, .55), .55), 0, W(a.Mix(k, .8), .62), 1) : V(W(a.Mix(w, .58), .30 + .3 * g), 0, W(a.Mix(w, .72), .42), .4, W(a.Mix(w, .5), .34 + .2 * g), 1); r["Solid"] = B(d ? new Tint(27, 42, 53) : a.Mix(w, .74));
            r["LinkText"] = B(d ? new Tint(122, 196, 255) : new Tint(0, 92, 184)); r["LinkHot"] = B(d ? new Tint(176, 222, 255) : new Tint(18, 118, 214)); r["HeadText"] = B(d ? new Tint(160, 214, 255) : new Tint(0, 51, 153)); r["CheckMark"] = B(d ? new Tint(150, 220, 255) : new Tint(46, 70, 150));
            r["TaskPane"] = d ? V(C("#1E3242"), 0, C("#17262F"), 1) : V(C("#F4F9FE"), 0, C("#E3EEF9"), .5, C("#D6E6F5"), 1); r["TaskLine"] = B(d ? new Tint(58, 88, 108) : new Tint(176, 202, 226)); r["Page"] = B(d ? new Tint(20, 32, 41) : w);
            r["Warn"] = B(d ? new Tint(255, 204, 110) : new Tint(150, 88, 0)); r["Bad"] = B(d ? new Tint(255, 150, 140) : new Tint(176, 32, 20)); r["Good"] = B(d ? new Tint(150, 226, 130) : new Tint(34, 118, 30));
        }
    }

    /// <summary>A window whose frame glass extends under the whole client area, using documented DWM calls.</summary>
    public class GlassWindow : Window
    {
        protected Settings Look = new Settings(); public bool ForceSolid;
        /// <summary>Glass only this far down, for windows that contain controls drawn by Windows itself: those need a solid ground. 0 means everywhere.</summary>
        public double GlassTop;
        protected void RefreshGlass() => ApplyGlass();
        public GlassWindow() { FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 13; UseLayoutRounding = true; SetResourceReference(ForegroundProperty, "Text"); TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal); SourceInitialized += (s, e) => ApplyGlass(); }
        public void SetLook(Settings s) { Look = s; Tokens.Apply(Application.Current.Resources, s); ApplyGlass(); }
        void ApplyGlass()
        {
            bool glass = !ForceSolid && Look.Transparency && Compatibility.GlassSupported && !Native.IsHighContrast() && Native.GetSystemMetrics(0x1000) == 0; Background = glass ? Brushes.Transparent : (Brush)Application.Current.Resources["Solid"];
            var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return; HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = glass ? Colors.Transparent : ((SolidColorBrush)Application.Current.Resources["Solid"]).Color;
            Native.SetDwm(h, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, Look.DarkApps ? 1 : 0); Native.SetDwm(h, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 2); Native.SetDwm(h, Native.DWMWA_BORDER_COLOR, Tint.Parse(Look.AccentHex).Mix(Tint.White, .55).ColorRef);
            int m = glass ? -1 : 0; var mg = GlassTop > 0 && glass ? new Native.MARGINS { T = (int)Math.Ceiling(GlassTop * VisualTreeHelper.GetDpi(this).DpiScaleY) } : new Native.MARGINS { L = m, R = m, T = m, B = m }; Native.DwmExtendFrameIntoClientArea(h, ref mg); Native.SetDwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, glass ? Native.BackdropAcrylic : Native.BackdropNone);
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
