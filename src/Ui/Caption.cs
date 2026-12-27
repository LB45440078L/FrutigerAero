using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shell;

namespace FrutigerAero.Ui
{
    /// <summary>The three joined glass buttons of the glass era. They hang from the top edge; Close is red and all of them glow under the pointer.</summary>
    public sealed class CaptionButtons : StackPanel
    {
        public sealed class Item
        {
            public Button Button; internal Border Back, Hot, Down; internal DropShadowEffect Light; internal System.Windows.Shapes.Path Shape; internal bool Red;
            public void Hover(bool on) { Motion.Glow(Hot, on); if (!on) Press(false); } public void Press(bool on) => Down.Opacity = on ? 1 : 0;
        }
        public readonly Item Min, Max, Close; bool _active = true; const string MaxShape = "M0.75,0.75 H9.25 V7.75 H0.75 Z M0.75,2 H9.25", RestoreShape = "M2.75,2.75 V0.75 H9.75 V5.75 H7.75 M0.75,3 H7.25 V8.25 H0.75 Z M0.75,4 H7.25";
        static Color P(string s) => (Color)ColorConverter.ConvertFromString(s);
        static Brush G(string a, string b, string c, string d) { var g = new LinearGradientBrush(new GradientStopCollection { new GradientStop(P(a), 0), new GradientStop(P(b), .48), new GradientStop(P(c), .5), new GradientStop(P(d), 1) }, 90); g.Freeze(); return g; }
        static readonly Brush Plain = G("#90FFFFFF", "#58FFFFFF", "#20406080", "#50D8F0FF"), Red = G("#E8EBB5A8", "#E0D9806C", "#E8BE4A32", "#E8DC7C62"), PlainHot = G("#F0DDF4FF", "#E89AD8F8", "#E83FA4E4", "#F090E6FF"), RedHot = G("#FFFCC4B2", "#FFF48A6C", "#FFE03C16", "#FFFBA068"), Off = G("#60FFFFFF", "#38FFFFFF", "#10406080", "#30FFFFFF");
        static readonly Brush Edge = new SolidColorBrush(P("#A0203C54")), White = Brushes.White;

        public CaptionButtons(Action min, Action max, Action close, bool resizable = true)
        {
            Orientation = Orientation.Horizontal; VerticalAlignment = VerticalAlignment.Top; HorizontalAlignment = HorizontalAlignment.Right; Margin = new Thickness(0, 0, 6, 0); SnapsToDevicePixels = true;
            if (resizable) { Min = Make("Minimise", "M0.75,6.5 H9.25 V8.5 H0.75 Z", 29, false, new CornerRadius(0, 0, 0, 5), new Thickness(1, 0, 1, 1), min); Max = Make("Maximise", MaxShape, 27, false, new CornerRadius(0), new Thickness(0, 0, 1, 1), max); }
            Close = Make("Close", "M1,1 L9,8 M9,1 L1,8", 47, true, new CornerRadius(0, 0, 5, resizable ? 0 : 5), new Thickness(resizable ? 0 : 1, 0, 1, 1), close);
        }
        Item Make(string name, string path, double width, bool red, CornerRadius r, Thickness line, Action click)
        {
            var i = new Item { Red = red }; i.Light = new DropShadowEffect { Color = red ? P("#FF6A3A") : P("#58C8FF"), BlurRadius = 14, ShadowDepth = 0, Opacity = .95 };
            i.Shape = new System.Windows.Shapes.Path { Data = Geometry.Parse(path), Stroke = White, StrokeThickness = red ? 2.2 : 1.5, Fill = name == "Minimise" ? White : null, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Effect = new DropShadowEffect { Color = P("#14283A"), BlurRadius = 2.5, ShadowDepth = 0, Opacity = 1 } };
            i.Back = new Border { Background = red ? Red : Plain, BorderBrush = Edge, BorderThickness = line, CornerRadius = r }; i.Hot = new Border { Background = red ? RedHot : PlainHot, BorderBrush = Edge, BorderThickness = line, CornerRadius = r, Opacity = 0, Effect = i.Light }; i.Down = new Border { Background = new SolidColorBrush(P("#58001828")), CornerRadius = r, Opacity = 0 };
            var shine = new Border { BorderBrush = new SolidColorBrush(P("#90FFFFFF")), BorderThickness = new Thickness(1, 0, 1, 1), CornerRadius = new CornerRadius(0, 0, Math.Max(0, r.BottomRight - 1), Math.Max(0, r.BottomLeft - 1)), Margin = new Thickness(line.Left, 0, line.Right, 1) };
            var t = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) }; i.Button = new Button { Width = width, Height = 20, MinHeight = 0, Padding = new Thickness(0), Focusable = false, IsTabStop = false, Template = t, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch, ToolTip = name, Content = new Grid { Children = { i.Back, i.Hot, i.Down, shine, i.Shape } } };
            AutomationProperties.SetName(i.Button, name); i.Button.Click += (s, e) => click(); i.Button.MouseEnter += (s, e) => { SetZIndex(i.Button, 1); i.Hover(true); }; i.Button.MouseLeave += (s, e) => { SetZIndex(i.Button, 0); i.Hover(false); }; i.Button.PreviewMouseLeftButtonDown += (s, e) => i.Press(true); i.Button.PreviewMouseLeftButtonUp += (s, e) => i.Press(false); WindowChrome.SetIsHitTestVisibleInChrome(i.Button, true); Children.Add(i.Button); return i;
        }
        /// <summary>Windows in the background have pale buttons, without the red.</summary>
        public void Active(bool on) { if (_active == on) return; _active = on; foreach (var i in new[] { Min, Max, Close }) if (i != null) { i.Back.Background = !on ? Off : i.Red ? Red : Plain; i.Shape.Opacity = on ? 1 : .8; } }
        public void Maximised(bool on) { if (Max == null) return; Max.Shape.Data = Geometry.Parse(on ? RestoreShape : MaxShape); Max.Button.ToolTip = on ? "Restore" : "Maximise"; AutomationProperties.SetName(Max.Button, on ? "Restore" : "Maximise"); }
    }

    /// <summary>Icon, name on a soft glow, and the buttons. The same strip on every window of the theme.</summary>
    public sealed class CaptionBar : Grid
    {
        public const double Strip = 30; public readonly TextBlock Name1 = new TextBlock { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, Margin = new Thickness(7, 0, 12, 1) }; public readonly Image Picture = new Image { Width = 16, Height = 16, Margin = new Thickness(9, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; public CaptionButtons Buttons;
        readonly Border _glow = new Border { Height = 20, CornerRadius = new CornerRadius(10), VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-6, 0, 0, 0), IsHitTestVisible = false }; readonly StackPanel _left = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left };
        public CaptionBar()
        {
            Height = Strip; Background = Brushes.Transparent; ColumnDefinitions.Add(new ColumnDefinition()); ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); _glow.Effect = new BlurEffect { Radius = 9 };
            var text = new Grid { Children = { _glow, Name1 } }; _glow.SetBinding(WidthProperty, new Binding("ActualWidth") { Source = Name1, Converter = new Wider() }); var row = new DockPanel(); DockPanel.SetDock(Picture, Dock.Left); row.Children.Add(Picture); row.Children.Add(text); Children.Add(row); RenderOptions.SetBitmapScalingMode(Picture, BitmapScalingMode.HighQuality);
            Loaded += (s, e) => { if (Buttons == null && Window.GetWindow(this) is GlassWindow w) Attach(w); };
        }
        sealed class Wider : IValueConverter { public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c) => (double)v < 1 ? 0.0 : (double)v + 26; public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) => throw new NotSupportedException(); }
        public void Put(CaptionButtons b) { if (Buttons != null) Children.Remove(Buttons); Buttons = b; SetColumn(b, 1); Children.Add(b); }
        public void Shade(bool active, bool dark) { if (Access.Contrast) { Name1.Foreground = active ? SystemColors.WindowTextBrush : SystemColors.GrayTextBrush; _glow.Background = Brushes.Transparent; Buttons?.Active(active); return; } Name1.Foreground = new SolidColorBrush(dark ? Color.FromRgb(236, 246, 251) : active ? Color.FromRgb(8, 24, 36) : Color.FromRgb(70, 88, 102)); _glow.Background = new SolidColorBrush(dark ? Color.FromArgb(90, 0, 10, 18) : Color.FromArgb((byte)(active ? 150 : 90), 255, 255, 255)); Buttons?.Active(active); Picture.Opacity = active ? 1 : .75; }
        void Attach(GlassWindow w)
        {
            bool sizes = w.ResizeMode == ResizeMode.CanResize || w.ResizeMode == ResizeMode.CanResizeWithGrip; Put(new CaptionButtons(() => SystemCommands.MinimizeWindow(w), () => { if (w.WindowState == WindowState.Maximized) SystemCommands.RestoreWindow(w); else SystemCommands.MaximizeWindow(w); }, () => SystemCommands.CloseWindow(w), sizes));
            Name1.SetBinding(TextBlock.TextProperty, new Binding("Title") { Source = w }); Picture.SetBinding(Image.SourceProperty, new Binding("Icon") { Source = w }); if (w.HideTitle) { Name1.Visibility = Picture.Visibility = _glow.Visibility = Visibility.Collapsed; }
            void Now() { Shade(w.IsActive, w.IsDark); Buttons.Maximised(w.WindowState == WindowState.Maximized); } w.Activated += (s, e) => Now(); w.Deactivated += (s, e) => Now(); w.StateChanged += (s, e) => Now(); w.LookChanged += Now; Now();
            WindowChrome.SetIsHitTestVisibleInChrome(Picture, true); Picture.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) w.Close(); else w.ShowMenu(); e.Handled = true; }; w.Caption = this;
        }
    }
}
