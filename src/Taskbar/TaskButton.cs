using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroTaskbar
{
    /// <summary>A program on the taskbar and its open windows.</summary>
    sealed class Group { public string Key, Name; public App App; public List<OpenWindow> Windows = new List<OpenWindow>(); public bool Pinned; }

    /// <summary>A Windows 7 taskbar button: flat while closed, a glass plate while running, and lit in the colour of its own icon under the pointer.</summary>
    sealed class TaskButton : Button
    {
        readonly Border _outer = new Border { CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), SnapsToDevicePixels = true }, _inner = new Border { CornerRadius = new CornerRadius(2), BorderThickness = new Thickness(1) }, _light = new Border { CornerRadius = new CornerRadius(2), Opacity = 0, Margin = new Thickness(1) };
        readonly Border[] _behind = { Edge(), Edge() }; readonly Image _icon = new Image { Width = 32, Height = 32 }; readonly TextBlock _text = new TextBlock { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 6, 0), Foreground = Brushes.White, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, FontSize = 12.5, Effect = Bar.TextShadow };
        readonly RadialGradientBrush _glow = new RadialGradientBrush { RadiusX = .95, RadiusY = 1.25, Center = new Point(.5, 1), GradientOrigin = new Point(.5, 1) }; Color _hue = Color.FromRgb(120, 200, 255); readonly StackPanel _row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        public Group Group; public OpenWindow Only; // Only: with labels every window has a button of its own
        bool _running, _active, _attention;
        static Border Edge() => new Border { CornerRadius = new CornerRadius(0, 3, 3, 0), BorderThickness = new Thickness(0, 1, 1, 1), Width = 5, HorizontalAlignment = HorizontalAlignment.Right, BorderBrush = B(150, 255, 255, 255), Background = B(40, 255, 255, 255), Visibility = Visibility.Collapsed };
        static SolidColorBrush B(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }
        static Brush V(params object[] s) { var g = new GradientStopCollection(); for (int i = 0; i < s.Length; i += 2) g.Add(new GradientStop((Color)s[i], (double)s[i + 1])); var b = new LinearGradientBrush(g, 90); b.Freeze(); return b; } static Color W(byte a) => Color.FromArgb(a, 255, 255, 255);
        static readonly Brush Plate = V(W(92), 0.0, W(48), .48, W(22), .5, W(44), 1.0), Front = V(W(150), 0.0, W(104), .48, W(70), .5, W(118), 1.0), Hover = V(W(70), 0.0, W(26), .5, W(12), .5, W(40), 1.0), Alert = V(Color.FromArgb(200, 255, 214, 130), 0.0, Color.FromArgb(190, 255, 170, 60), .5, Color.FromArgb(200, 240, 130, 20), .5, Color.FromArgb(200, 255, 196, 100), 1.0);

        public TaskButton()
        {
            Focusable = false; Height = 46; Margin = new Thickness(1, 1, 2, 1); var bare = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) }; bare.Seal(); Template = bare; HorizontalContentAlignment = HorizontalAlignment.Stretch; VerticalContentAlignment = VerticalAlignment.Stretch;
            _light.Background = _glow; RenderOptions.SetBitmapScalingMode(_icon, BitmapScalingMode.HighQuality); _row.Children.Add(_icon); _row.Children.Add(_text); var g = new Grid { Background = Brushes.Transparent }; g.Children.Add(_behind[1]); g.Children.Add(_behind[0]); _inner.Child = new Grid { Children = { _light } }; _outer.Child = _inner; g.Children.Add(_outer); g.Children.Add(_row); Content = g;
            MouseEnter += (s, e) => { Light(true); Look(); }; MouseLeave += (s, e) => { Light(false); Look(); }; MouseMove += (s, e) => { double x = e.GetPosition(this).X / Math.Max(1, ActualWidth); _glow.Center = _glow.GradientOrigin = new Point(x, 1); };
            PreviewMouseDown += (s, e) => _row.RenderTransform = new TranslateTransform(1, 1); PreviewMouseUp += (s, e) => _row.RenderTransform = null; Hue(); Look();
        }
        public ImageSource Picture { get => _icon.Source; set { if (_icon.Source == value) return; _icon.Source = value; if (value is BitmapSource b) { _hue = MainColour(b); Hue(); } } }
        void Hue() { _glow.GradientStops = new GradientStopCollection { new GradientStop(Color.FromArgb(235, Up(_hue.R), Up(_hue.G), Up(_hue.B)), 0), new GradientStop(Color.FromArgb(150, _hue.R, _hue.G, _hue.B), .42), new GradientStop(Color.FromArgb(0, _hue.R, _hue.G, _hue.B), 1) }; }
        static byte Up(byte v) => (byte)(v + (255 - v) * .55);
        void Light(bool on) => _light.BeginAnimation(OpacityProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(!SystemParameters.ClientAreaAnimation ? 0 : on ? 120 : 260)));

        /// <param name="label">Null for an icon alone.</param>
        public void Set(string name, bool running, bool active, int count, bool attention, string label, double width)
        {
            Width = width; _running = running; _active = active; _attention = attention; _text.Visibility = label == null ? Visibility.Collapsed : Visibility.Visible; _text.Text = label ?? ""; _icon.Width = _icon.Height = label == null ? 32 : 24; if (label != null) { _text.MaxWidth = Math.Max(0, width - 46); _row.HorizontalAlignment = HorizontalAlignment.Left; _row.Margin = new Thickness(8, 0, 0, 0); } else { _row.HorizontalAlignment = HorizontalAlignment.Center; _row.Margin = new Thickness(0); }
            int more = Math.Min(2, count - 1); _outer.Margin = new Thickness(0, 0, more > 0 ? more * 3 : 0, 0); for (int i = 0; i < 2; i++) { _behind[i].Visibility = i < more ? Visibility.Visible : Visibility.Collapsed; _behind[i].Margin = new Thickness(0, 0, (more - 1 - i) * 3, 0); }
            AutomationProperties.SetName(this, name + (running ? count > 1 ? ", " + count + " open windows" : ", open" : "")); AutomationProperties.SetItemStatus(this, attention ? "Needs attention" : active ? "Active" : ""); Look();
        }
        void Look()
        {
            bool over = IsMouseOver; _outer.BorderBrush = _running || over ? B((byte)(_active ? 200 : 150), 0, 18, 32) : Brushes.Transparent; _inner.BorderBrush = _running || over ? B((byte)(_active ? 210 : over ? 150 : 110), 255, 255, 255) : Brushes.Transparent; _outer.Background = _attention ? Alert : _active ? Front : _running ? Plate : over ? Hover : Brushes.Transparent;
        }
        /// <summary>The most common strong colour of an icon, which Windows 7 used to light the button.</summary>
        static Color MainColour(BitmapSource s)
        {
            var c = new FormatConvertedBitmap(new TransformedBitmap(s, new ScaleTransform(16.0 / s.PixelWidth, 16.0 / s.PixelHeight)), PixelFormats.Bgra32, null, 0); int w = c.PixelWidth, h = c.PixelHeight; var p = new byte[w * h * 4]; c.CopyPixels(p, w * 4, 0); double r = 0, g = 0, b = 0, n = 0;
            for (int i = 0; i < p.Length; i += 4) { int hi = Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])), lo = Math.Min(p[i], Math.Min(p[i + 1], p[i + 2])); double k = (hi - lo) / 255.0 * p[i + 3] / 255.0; k *= k; b += p[i] * k; g += p[i + 1] * k; r += p[i + 2] * k; n += k; }
            return n < .4 ? Color.FromRgb(150, 210, 245) : Color.FromRgb((byte)(r / n), (byte)(g / n), (byte)(b / n));
        }
    }
}
