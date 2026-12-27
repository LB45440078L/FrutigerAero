using System;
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
    /// <summary>What a panel shows: a body, and up to two links in the band below it.</summary>
    abstract class Panel1
    {
        public Flyout Host; public abstract string Name { get; } public virtual double Width => 270; public virtual TimeSpan? Every => null; public abstract FrameworkElement Build(); public virtual FrameworkElement Foot() => null; public virtual void Tick() { } public virtual void Closed() { } public virtual UIElement First => null;
        protected static Button Link(string text, Action a) { var b = Chrome.Link(text, a); b.HorizontalAlignment = HorizontalAlignment.Center; b.Margin = new Thickness(0); return b; }
        /// <summary>Opens a page of the Aero Control Panel and closes the panel.</summary>
        protected Button Page(string text, string page) => Link(text, () => { Host.Leave(); Native.PassFocusOn(); if (!AeroApp.Quiet) ShellImage.Open(System.IO.Path.Combine(Host.Context.Paths.Install, "FrutigerAero.exe"), "/page " + page); });
        protected Button Windows(string text, string address) => Link(text, () => { Host.Leave(); Native.PassFocusOn(); if (!AeroApp.Quiet) ShellImage.Open(address); });
    }

    /// <summary>The panel that grows out of a button at the right end of the taskbar: a thin glass edge, paper inside, and a pale band with links, as in Windows 7.</summary>
    sealed class Flyout : Window
    {
        public readonly AeroContext Context; readonly Bar _bar; Panel1 _what; Button _from; readonly DispatcherTimer _tick = new DispatcherTimer(); bool _leaving; public Panel1 What => IsVisible ? _what : null;
        [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h, int i, int v); [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
        public Flyout(AeroContext c, Bar bar)
        {
            Context = c; _bar = bar; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; ShowActivated = false; SizeToContent = SizeToContent.WidthAndHeight; WindowStartupLocation = WindowStartupLocation.Manual; FontFamily = new FontFamily("Segoe UI"); FontSize = 12; UseLayoutRounding = true; Background = Brushes.Transparent; this.SetResourceReference(ForegroundProperty, "Text");
            SourceInitialized += (s, e) => Glass(); Deactivated += (s, e) => { if (AeroApp.Quiet || !IsVisible) return; _lost = _from; _lostAt = Environment.TickCount; Leave(); }; PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; Leave(); } }; _tick.Tick += (s, e) => _what?.Tick(); SizeChanged += (s, e) => Put(); KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        }
        void Glass()
        {
            var h = new WindowInteropHelper(this).Handle; SetWindowLongW(h, -20, GetWindowLongW(h, -20) | 0x80); bool on = Context.Settings.Transparency && Compatibility.GlassSupported && !Access.Contrast; HwndSource.FromHwnd(h).CompositionTarget.BackgroundColor = on ? Colors.Transparent : SystemColors.WindowColor; var mg = new Native.MARGINS { L = -1, R = -1, T = -1, B = -1 }; if (on) Native.DwmExtendFrameIntoClientArea(h, ref mg);
            Native.SetDwm(h, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 2); Native.SetDwm(h, Native.DWMWA_SYSTEMBACKDROP_TYPE, on ? Native.BackdropAcrylic : Native.BackdropNone); Native.SetDwm(h, Native.DWMWA_BORDER_COLOR, Tint.Parse(Context.Settings.AccentHex).Mix(Tint.Black, .45).ColorRef);
        }
        Button _lost; int _lostAt;
        /// <summary>The same button opens and closes its panel. A panel that lost the focus an instant before its button was pressed is already closed, and stays so.</summary>
        public void Toggle(Panel1 p, Button from) { bool same = IsVisible ? _from == from : _lost == from && unchecked(Environment.TickCount - _lostAt) < 350; _lost = null; Leave(); if (!same) Open(p, from); }
        public void Open(Panel1 p, Button from)
        {
            _what = p; _from = from; p.Host = this; Title = p.Name; AutomationProperties.SetName(this, p.Name); Content = Frame(p, Context.Settings); Left = Top = -5000; if (!IsVisible) Show(); Glass(); UpdateLayout(); Put(); if (AeroApp.Quiet) SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(1), 0, 0, 0, 0, 0x13); else { AeroApp.Front(this); (p.First ?? this).Focus(); }
            Motion.Enter((FrameworkElement)Content); if (p.Every != null) { _tick.Interval = p.Every.Value; _tick.Start(); } p.Tick();
        }
        /// <summary>From one panel to another one, at the same place.</summary>
        public void Go(Panel1 p) { var from = _from; Leave(); Open(p, from); }
        /// <summary>Builds the panel again, after something in it has changed.</summary>
        public void Renew() { if (!IsVisible || _what == null) return; bool inside = IsKeyboardFocusWithin; Content = Frame(_what, Context.Settings); UpdateLayout(); Put(); if (inside) (_what.First ?? this).Focus(); }
        public void Leave() { if (_leaving) return; _leaving = true; try { _tick.Stop(); var was = _what; _what = null; if (IsVisible) Hide(); Content = null; was?.Closed(); } finally { _leaving = false; } }
        void Put()
        {
            if (_from == null || !IsVisible) return; if (!_from.IsVisible) { var w = Screens.All; Left = w.Right - ActualWidth - 6; Top = w.Bottom - ActualHeight - 6; return; } // a program fills the screen and the taskbar is out of sight
            var at = _from.TranslatePoint(new Point(_from.ActualWidth / 2, 0), _bar); double wide = Screens.All.Width; Left = Math.Max(6, Math.Min(wide - ActualWidth - 6, _bar.Left + at.X - ActualWidth / 2)); Top = Math.Max(6, _bar.Top - ActualHeight - 6);
        }

        public static FrameworkElement Frame(Panel1 p, Settings s)
        {
            var body = p.Build(); var foot = p.Foot(); var d = new DockPanel { Width = p.Width }; if (foot != null) { var band = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(10, 9, 10, 9), Child = foot, CornerRadius = new CornerRadius(0, 0, 3, 3) }; band.SetResourceReference(Border.BackgroundProperty, "TaskPane"); band.SetResourceReference(Border.BorderBrushProperty, "TaskLine"); DockPanel.SetDock(band, Dock.Bottom); d.Children.Add(band); } d.Children.Add(body);
            var paper = new Border { CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Child = d }; paper.SetResourceReference(Border.BackgroundProperty, "Page"); paper.SetResourceReference(Border.BorderBrushProperty, "TaskLine"); Access.Sized(paper); var a = Tint.Parse(s.AccentHex); byte al = (byte)(s.Transparency ? 96 : 255); Color C(Tint t) => Color.FromArgb(al, t.R, t.G, t.B);
            var edge = new Border { Padding = new Thickness(6), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(7), Child = paper, BorderBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), Background = new LinearGradientBrush(C(a.Mix(Tint.White, .55)), C(a.Mix(Tint.White, .2)), 90) }; if (Access.Contrast) { edge.Background = SystemColors.WindowBrush; edge.BorderBrush = SystemColors.WindowTextBrush; } return edge;
        }
    }
}
