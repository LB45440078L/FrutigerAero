using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroTaskbar
{
    /// <summary>The glass panel with small live pictures of a program's windows. Windows itself draws the pictures; nothing is copied or saved.</summary>
    sealed class Preview : Window
    {
        [StructLayout(LayoutKind.Sequential)] struct THUMB { public int Flags; public RECT Dest, Source; public byte Opacity; public bool Visible, ClientOnly; } [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
        [DllImport("dwmapi.dll")] static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr t); [DllImport("dwmapi.dll")] static extern int DwmUnregisterThumbnail(IntPtr t); [DllImport("dwmapi.dll")] static extern int DwmQueryThumbnailSourceSize(IntPtr t, out SIZE s); [DllImport("dwmapi.dll")] static extern int DwmUpdateThumbnailProperties(IntPtr t, ref THUMB p);
        [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h, int i, int v);
        readonly AeroContext _c; readonly Bar _bar; readonly StackPanel _row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(7) }; readonly Border _frame = new Border { BorderThickness = new Thickness(1) }; readonly List<Tuple<IntPtr, FrameworkElement>> _thumbs = new List<Tuple<IntPtr, FrameworkElement>>();
        readonly DispatcherTimer _open = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(380) }, _shut = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(280) }; TaskButton _for, _next; string _shown = ""; const double ThumbW = 190, ThumbH = 118;

        public Preview(AeroContext c, Bar bar)
        {
            _c = c; _bar = bar; Title = "Aero taskbar preview"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Focusable = false; SizeToContent = SizeToContent.WidthAndHeight; WindowStartupLocation = WindowStartupLocation.Manual; FontFamily = new FontFamily("Segoe UI"); FontSize = 12; Foreground = Brushes.White; Background = Brushes.Transparent; _frame.Child = _row; Content = _frame;
            SourceInitialized += (s, e) => { var h = new WindowInteropHelper(this).Handle; SetWindowLongW(h, -20, GetWindowLongW(h, -20) | 0x80 | 0x08000000); var src = HwndSource.FromHwnd(h); src.AddHook((IntPtr w, int m, IntPtr a, IntPtr b, ref bool done) => { if (m == 0x21) { done = true; return new IntPtr(3); } return IntPtr.Zero; }); src.CompositionTarget.BackgroundColor = Colors.Transparent; var mg = new Native.MARGINS { L = -1, R = -1, T = -1, B = -1 }; Native.DwmExtendFrameIntoClientArea(h, ref mg); Native.SetDwm(h, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 2); Blur(h); };
            _open.Tick += (s, e) => { _open.Stop(); if (_next != null) Open(_next); }; _shut.Tick += (s, e) => { _shut.Stop(); if (!IsMouseOver) Close(true); }; MouseEnter += (s, e) => _shut.Stop(); MouseLeave += (s, e) => _shut.Start();
        }
        [DllImport("user32.dll")] static extern IntPtr DefWindowProcW(IntPtr h, int m, IntPtr w, IntPtr l);
        /// <summary>Windows blurs only behind windows that look active. This panel never takes the focus, so its frame is told to look active.</summary>
        void Blur(IntPtr h) { bool on = _c.Settings.Transparency && Compatibility.GlassSupported; Native.SetDwm(h, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, 1); Native.SetDwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, on ? Native.BackdropAcrylic : Native.BackdropNone); DefWindowProcW(h, 0x86, new IntPtr(1), IntPtr.Zero); }
        public void Over(TaskButton b) { _shut.Stop(); _next = b; if (Bar.Windows(b).Count == 0) { _open.Stop(); if (IsVisible) _shut.Start(); return; } if (IsVisible && _for != b) Open(b); else if (!IsVisible) _open.Start(); }
        public void Out() { _open.Stop(); if (IsVisible) _shut.Start(); }
        public void Toggle(TaskButton b) { _open.Stop(); if (IsVisible && _for == b) Close(true); else Open(b); }
        public void Close(bool now) { _open.Stop(); _shut.Stop(); _shown = ""; _for = null; Clear(); if (IsVisible) Hide(); }
        void Clear() { foreach (var t in _thumbs) DwmUnregisterThumbnail(t.Item1); _thumbs.Clear(); _row.Children.Clear(); }
        /// <summary>Windows may have opened or closed while the panel is up.</summary>
        public void Update() { if (!IsVisible || _for == null) return; var w = Bar.Windows(_for); if (w.Count == 0) Close(true); else if (Sign(w) != _shown) Open(_for); }
        static string Sign(List<OpenWindow> w) => string.Join("|", w.Select(x => x.Handle + x.Title));

        void Open(TaskButton b)
        {
            var w = Bar.Windows(b); if (w.Count == 0) return; Clear(); _for = b; _shown = Sign(w); var a = Tint.Parse(_c.Settings.AccentHex); var t1 = a.Mix(new Tint(0, 26, 46), .55); byte al = (byte)(_c.Settings.Transparency ? 120 : 255);
            _frame.BorderBrush = new SolidColorBrush(Color.FromArgb(170, 255, 255, 255)); _frame.CornerRadius = new CornerRadius(7); _frame.Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Mixed(t1, .32, al), 0), new GradientStop(Mixed(t1, .1, al), .3), new GradientStop(Mixed(t1, 0, al), .3), new GradientStop(Mixed(t1, .12, al), 1) }, 90);
            double wide = SystemParameters.PrimaryScreenWidth; bool pictures = w.Count * (ThumbW + 22) < wide - 40; _row.Orientation = pictures ? Orientation.Horizontal : Orientation.Vertical; foreach (var x in w) _row.Children.Add(Card(x, b, pictures));
            if (!IsVisible) { Left = -5000; Top = -5000; Show(); Blur(new WindowInteropHelper(this).Handle); } UpdateLayout(); var at = b.TranslatePoint(new Point(b.ActualWidth / 2, 0), _bar); Left = Math.Max(4, Math.Min(wide - ActualWidth - 4, _bar.Left + at.X - ActualWidth / 2)); Top = _bar.Top - ActualHeight - 5; if (pictures) Draw(w);
        }
        static Color Mixed(Tint t, double white, byte a) { var m = t.Mix(Tint.White, white); return Color.FromArgb(a, m.R, m.G, m.B); }
        FrameworkElement Card(OpenWindow x, TaskButton b, bool picture)
        {
            var hot = new Border { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)), Background = new LinearGradientBrush(Color.FromArgb(120, 210, 242, 255), Color.FromArgb(50, 130, 210, 250), 90), Visibility = Visibility.Hidden }; var close = Bar.Bare(); close.Width = 20; close.Height = 18; close.Visibility = Visibility.Hidden; close.ToolTip = "Close"; AutomationProperties.SetName(close, "Close " + x.Title);
            close.Content = new Border { CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), BorderBrush = Brushes.White, Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromRgb(240, 160, 145), 0), new GradientStop(Color.FromRgb(214, 82, 62), .5), new GradientStop(Color.FromRgb(182, 36, 20), .5), new GradientStop(Color.FromRgb(230, 110, 80), 1) }, 90), Child = new TextBlock { Text = "\uE8BB", FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 8, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, picture ? 6 : 0) }; DockPanel.SetDock(close, Dock.Right); head.Children.Add(close); var pic = new Image { Source = b.Picture, Width = 16, Height = 16, Margin = new Thickness(0, 0, 6, 0) }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); head.Children.Add(pic); head.Children.Add(new TextBlock { Text = x.Title, Foreground = Brushes.White, Effect = Bar.TextShadow, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            var body = new StackPanel { Margin = new Thickness(8, 6, 8, 8), Width = ThumbW, Children = { head } }; if (picture) body.Children.Add(new Border { Height = ThumbH, Tag = x.Handle }); var btn = Bar.Bare(); btn.Content = new Grid { Background = Brushes.Transparent, Children = { hot, body } }; AutomationProperties.SetName(btn, x.Title);
            btn.MouseEnter += (s, e) => hot.Visibility = close.Visibility = Visibility.Visible; btn.MouseLeave += (s, e) => hot.Visibility = close.Visibility = Visibility.Hidden; btn.Click += (s, e) => { Desk.Activate(x.Handle); Close(true); }; close.Click += (s, e) => { e.Handled = true; Desk.Close(x.Handle); }; btn.MouseDown += (s, e) => { if (e.ChangedButton == MouseButton.Middle) Desk.Close(x.Handle); }; return btn;
        }
        void Draw(List<OpenWindow> w)
        {
            var me = new WindowInteropHelper(this).Handle; double k = PresentationSource.FromVisual(this)?.CompositionTarget.TransformToDevice.M11 ?? 1; var places = Find(_row).ToDictionary(p => (IntPtr)p.Tag);
            foreach (var x in w)
            {
                if (DwmRegisterThumbnail(me, x.Handle, out var t) != 0) continue; var box = places[x.Handle]; _thumbs.Add(Tuple.Create(t, (FrameworkElement)box)); if (DwmQueryThumbnailSourceSize(t, out var s) != 0 || s.W < 1 || s.H < 1) continue; var p = box.TranslatePoint(new Point(0, 0), this); double z = Math.Min(1 / k, Math.Min(ThumbW / s.W, ThumbH / s.H)), tw = s.W * z, th = s.H * z, l = p.X + (ThumbW - tw) / 2, top = p.Y + (ThumbH - th) / 2;
                var d = new THUMB { Flags = 1 | 4 | 8, Dest = new RECT { Left = (int)(l * k), Top = (int)(top * k), Right = (int)((l + tw) * k), Bottom = (int)((top + th) * k) }, Opacity = 255, Visible = true }; DwmUpdateThumbnailProperties(t, ref d);
            }
        }
        static IEnumerable<Border> Find(DependencyObject o) { for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) { var c = VisualTreeHelper.GetChild(o, i); if (c is Border b && b.Tag is IntPtr) yield return b; foreach (var x in Find(c)) yield return x; } }
    }
}
