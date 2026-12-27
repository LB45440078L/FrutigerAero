using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroFrames
{
    /// <summary>The sheet of glass that shows where a window will go when it is dropped at an edge of the screen, as in Windows 7.</summary>
    sealed class SnapGlass : Window
    {
        readonly Border _glass = new Border { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Margin = new Thickness(6), Opacity = 0 }; RECT _at; bool _on; readonly AeroContext _c;
        public SnapGlass(AeroContext c)
        {
            _c = c; Title = "Aero snap"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Focusable = false; IsHitTestVisible = false; WindowStartupLocation = WindowStartupLocation.Manual; Left = Top = -9000; Width = Height = 50; Content = _glass;
            SourceInitialized += (s, e) => { var h = new WindowInteropHelper(this).Handle; Win.SetWindowLongW(h, -20, Win.GetWindowLongW(h, -20) | 0x80 | 0x20 | 0x08000000); };
        }
        /// <summary>Shows the sheet over this area, directly behind the window that is being moved.</summary>
        public void Show(RECT r, IntPtr behind)
        {
            var a = Tint.Parse(_c.Settings.AccentHex).Mix(Tint.White, .55); _glass.Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(150, 255, 255, 255), 0), new GradientStop(Color.FromArgb(70, a.R, a.G, a.B), .12), new GradientStop(Color.FromArgb(105, a.R, a.G, a.B), 1) }, 90); _glass.BorderBrush = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255));
            if (_on && r.Equals(_at)) return; if (!IsVisible) Show(); var h = new WindowInteropHelper(this).Handle; Win.SetWindowPos(h, behind, r.Left, r.Top, r.Width, r.Height, 0x10 | 0x40); _at = r; _on = true; _glass.BeginAnimation(OpacityProperty, Motion.To(1, Motion.Normal));
        }
        public void Away() { if (!_on) return; _on = false; var f = Motion.To(0, Motion.Normal); f.Completed += (s, e) => { if (!_on) Hide(); }; _glass.BeginAnimation(OpacityProperty, f); }
    }
}
