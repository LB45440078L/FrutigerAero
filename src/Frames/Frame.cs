using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroFrames
{
    /// <summary>The frame around one window: a glass title strip with icon, name and the three buttons, and thin glass edges.</summary>
    sealed class Frame : Window
    {
        const double Strip = 30, Side = 7; readonly AeroContext _c; public readonly IntPtr Target; public readonly string App; public readonly uint Pid; IntPtr _me; bool _shown; RECT _last; bool _active;
        readonly TextBlock _name = new TextBlock { VerticalAlignment = VerticalAlignment.Center, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, Margin = new Thickness(6, 1, 8, 0) }; readonly Image _icon = new Image { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center }; readonly Border _tint = new Border(), _edge = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7) }, _hole = new Border { BorderThickness = new Thickness(1), Margin = new Thickness(Side - 1, Strip - 1, Side - 1, Side - 1) }; StackPanel _buttons;

        public Frame(AeroContext c, IntPtr target, string app, uint pid)
        {
            _c = c; Target = target; App = app; Pid = pid; Title = "Aero frame"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Focusable = false; Background = Brushes.Transparent; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); WindowStartupLocation = WindowStartupLocation.Manual; Left = -9000; Top = -9000; Width = 200; Height = 100; Content = Build();
            SourceInitialized += (s, e) =>
            {
                _me = new WindowInteropHelper(this).Handle; Win.SetWindowLongW(_me, -20, Win.GetWindowLongW(_me, -20) | 0x80 | 0x08000000); var src = HwndSource.FromHwnd(_me); src.CompositionTarget.BackgroundColor = Colors.Transparent; src.AddHook(Messages);
                var m = new Native.MARGINS { L = -1, R = -1, T = -1, B = -1 }; Native.DwmExtendFrameIntoClientArea(_me, ref m); Native.SetDwm(_me, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 2); Restyle();
            };
            Name(); LoadIcon(); if (target != IntPtr.Zero) Follow();
        }
        IntPtr Messages(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done) { if (m == 0x21) { done = true; return new IntPtr(3); } return IntPtr.Zero; } // a click never takes the focus from the app

        UIElement Build()
        {
            var strip = new DockPanel { Height = Strip - 1, VerticalAlignment = VerticalAlignment.Top, Background = Brushes.Transparent, Margin = new Thickness(1, 1, 1, 0) }; _buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 6, 0) };
            _buttons.Children.Add(Caption("Minimise", "M0,8 H9", 29, 0xF020, false, new CornerRadius(0, 0, 0, 4))); _buttons.Children.Add(Caption("Maximise", "M0,1 H9 V8.5 H0 Z M0,2.4 H9", 28, 0xF030, false, new CornerRadius(0))); _buttons.Children.Add(Caption("Close", "M0,0 L8.5,8.5 M8.5,0 L0,8.5", 48, 0xF060, true, new CornerRadius(0, 0, 4, 0)));
            DockPanel.SetDock(_buttons, Dock.Right); strip.Children.Add(_buttons); _icon.Margin = new Thickness(9, 0, 0, 0); strip.Children.Add(_icon); strip.Children.Add(new Border { Child = _name }); _name.Effect = new DropShadowEffect { Color = Colors.White, BlurRadius = 9, ShadowDepth = 0, Opacity = 1 };
            strip.MouseLeftButtonDown += (s, e) => { if (Target == IntPtr.Zero) return; if (e.ClickCount == 2) { Do(0xF030); return; } Win.SetForegroundWindow(Target); Win.GetCursorPos(out var p); Win.ReleaseCapture(); Win.PostMessageW(Target, 0xA1, new IntPtr(2), new IntPtr(p.Y << 16 | p.X & 0xFFFF)); }; // the app moves itself, so snapping works as always
            strip.MouseRightButtonUp += (s, e) => { if (Target == IntPtr.Zero) return; Win.SetForegroundWindow(Target); Win.GetCursorPos(out var p); Win.PostMessageW(Target, 0x313, IntPtr.Zero, new IntPtr(p.Y << 16 | p.X & 0xFFFF)); };
            return new Grid { Children = { _tint, new Border { Height = 15, VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(7, 7, 0, 0), Margin = new Thickness(1), Background = new LinearGradientBrush(Color.FromArgb(150, 255, 255, 255), Color.FromArgb(40, 255, 255, 255), 90) }, _edge, _hole, strip } };
        }
        Button Caption(string name, string path, double width, int command, bool red, CornerRadius r)
        {
            Brush G(string a, string b, string c, string d) => new LinearGradientBrush(new GradientStopCollection { new GradientStop(P(a), 0), new GradientStop(P(b), .48), new GradientStop(P(c), .5), new GradientStop(P(d), 1) }, 90);
            var rest = red ? G("#D8E8A99A", "#D0D47A66", "#D8BC4A34", "#D8D0705A") : G("#70FFFFFF", "#40FFFFFF", "#18305070", "#38FFFFFF"); var hot = red ? G("#FFFBB5A2", "#FFF0785C", "#FFDC3A18", "#FFF58A5A") : G("#E0D8F2FF", "#D090D4F8", "#D048A8E0", "#E08CE0FC");
            var shape = new System.Windows.Shapes.Path { Data = Geometry.Parse(path), Stroke = Brushes.White, StrokeThickness = 2, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Effect = new DropShadowEffect { Color = P("#203848"), BlurRadius = 2, ShadowDepth = 0, Opacity = 1 } }; var back = new Border { Background = rest, BorderBrush = new SolidColorBrush(P("#90304860")), BorderThickness = new Thickness(0, 0, 1, 1), CornerRadius = r, Child = shape };
            var b = new Button { Width = width, Height = 18, Content = back, Focusable = false, ToolTip = name, Template = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) } }; b.MouseEnter += (s, e) => back.Background = hot; b.MouseLeave += (s, e) => back.Background = rest; b.Click += (s, e) => Do(command); AutomationProperties.SetName(b, name); return b;
        }
        static Color P(string s) => (Color)ColorConverter.ConvertFromString(s);
        void Do(int command) { if (Target != IntPtr.Zero) Win.PostMessageW(Target, 0x112, new IntPtr(command), IntPtr.Zero); }

        public void Restyle()
        {
            if (_me != IntPtr.Zero) { bool glass = _c.Settings.Transparency && Compatibility.GlassSupported; Native.SetDwm(_me, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, 0); Native.SetDwm(_me, Native.DWMWA_SYSTEMBACKDROP_TYPE, glass ? Native.BackdropAcrylic : Native.BackdropNone); Win.DefWindowProcW(_me, 0x86, new IntPtr(1), IntPtr.Zero); } Shade();
        }
        void Shade()
        {
            var a = Tint.Parse(_c.Settings.AccentHex); double k = _c.Settings.GlassIntensity / 100.0; bool glass = _c.Settings.Transparency && Compatibility.GlassSupported; byte al = glass ? (byte)((_active ? 90 : 40) + 90 * k) : (byte)255; var t = a.Mix(Tint.White, _active ? .35 : .7); _tint.CornerRadius = new CornerRadius(7);
            _tint.Background = new LinearGradientBrush(Color.FromArgb(al, t.R, t.G, t.B), Color.FromArgb((byte)(al * .75), t.R, t.G, t.B), 90); _edge.BorderBrush = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)); var dark = a.Mix(Tint.Black, .55); _hole.BorderBrush = new SolidColorBrush(Color.FromArgb(150, dark.R, dark.G, dark.B)); _name.Foreground = new SolidColorBrush(P(_active ? "#FF0A1C28" : "#FF3C5060")); _buttons.Opacity = _active ? 1 : .72;
        }
        public new void Name() { if (Target == IntPtr.Zero) return; _name.Text = Win.TitleOf(Target); }
        void LoadIcon()
        {
            if (Target == IntPtr.Zero) return; IntPtr i = IntPtr.Zero; foreach (var k in new[] { 2, 0, 1 }) if (i == IntPtr.Zero) Win.SendMessageTimeoutW(Target, 0x7F, new IntPtr(k), IntPtr.Zero, 2, 100, out i); if (i == IntPtr.Zero) i = Win.GetClassLong(Target, -34); if (i == IntPtr.Zero) i = Win.GetClassLong(Target, -14); if (i == IntPtr.Zero) return;
            try { var s = Imaging.CreateBitmapSourceFromHIcon(i, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); _icon.Source = s; RenderOptions.SetBitmapScalingMode(_icon, BitmapScalingMode.HighQuality); } catch (Exception e) when (e is ArgumentException || e is System.Runtime.InteropServices.COMException) { }
        }

        /// <summary>Puts the frame directly behind its window, or hides it when there is no room or nothing to frame.</summary>
        public void Follow()
        {
            if (!Win.IsWindow(Target)) { Off(); return; } bool active = Win.GetForegroundWindow() == Target; if (active != _active) { _active = active; Shade(); }
            if (!Win.IsWindowVisible(Target) || Win.IsIconic(Target) || Win.IsZoomed(Target) || Native.DwmGetWindowAttribute(Target, Native.DWMWA_CLOAKED, out var cloaked, 4) == 0 && cloaked != 0) { Off(); return; }
            var r = Win.Bounds(Target); var mi = new Win.MONITORINFO { Size = System.Runtime.InteropServices.Marshal.SizeOf(typeof(Win.MONITORINFO)) }; var screen = Win.MonitorFromWindow(Target, 2); Win.GetMonitorInfoW(screen, ref mi); double k = Win.GetDpiForMonitor(screen, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1; int top = (int)Math.Round(Strip * k), side = (int)Math.Round(Side * k); // the scale of the screen: old apps report 96 whatever they lie on
            if (r.Top - top < mi.Work.Top || r.Width < 200) { Off(); return; } // at the top edge or snapped there: no room for a title strip
            var f = new RECT { Left = r.Left - side, Top = r.Top - top, Right = r.Right + side, Bottom = r.Bottom + side }; if (!_shown) { if (_me == IntPtr.Zero) Show(); _shown = true; Win.SetWindowPos(_me, Target, f.Left, f.Top, f.Width, f.Height, 0x10 | 0x40); }
            else if (!f.Equals(_last) || Win.GetWindow(Target, 2) != _me) Win.SetWindowPos(_me, Target, f.Left, f.Top, f.Width, f.Height, 0x10); _last = f;
        }
        void Off() { if (!_shown) return; _shown = false; Win.SetWindowPos(_me, IntPtr.Zero, 0, 0, 0, 0, 0x10 | 0x80 | 0x1 | 0x2 | 0x4); }

        public static void RenderTo(AeroContext c, string folder)
        {
            var f = new Frame(c, IntPtr.Zero, "Example", 0) { _active = true }; f.Shade(); f._name.Text = "Example app"; f._icon.Source = ShellImage.Themed("folder", 32); var g = (UIElement)f.Content; f.Content = null; var app = new Border { Margin = new Thickness(Side, Strip, Side, Side), Background = new SolidColorBrush(P("#2B2D31")) };
            AeroApp.Render(new Grid { Children = { g, app } }, 640, 380, Path.Combine(folder, "Frame.png"), new LinearGradientBrush(P("#8FD0EC"), P("#2F8FBE"), 60)); Application.Current.Dispatcher.BeginInvoke(new Action(() => Application.Current.Shutdown()));
        }
    }
}
