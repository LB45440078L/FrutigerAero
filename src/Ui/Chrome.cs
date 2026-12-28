using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace FrutigerAero.Ui
{
    /// <summary>The glass strip shared by Aero Explorer and the Aero Control Panel: round buttons, address and search fields, links.</summary>
    public static class Chrome
    {
        static ResourceDictionary _art; public static ResourceDictionary Art => _art ?? (_art = new ResourceDictionary { Source = new Uri("/FrutigerAero.UI;component/Chrome.xaml", UriKind.Relative) });
        public static Brush Brush(string key) => Access.Contrast ? key.StartsWith("Strip") ? Brushes.Transparent : SystemColors.WindowBrush : (Brush)Art[key]; public static Style Style(string key) => (Style)Art[key];
        public static Brush Solid(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
        /// <summary>For a program whose strip of glass follows dark mode. Its text brushes stay the same objects and change their colour, so that nothing has to be built again. Only for programs with one thread for all windows.</summary>
        public static void Night(bool on)
        {
            if (_night == on) return; _night = on; Color C(string k) => (Color)Art[k + (on ? "Night" : "Day")]; if (_ink == null || _ink.IsFrozen) { _ink = new SolidColorBrush(); _soft = new SolidColorBrush(); _white = new SolidColorBrush(); } _ink.Color = C("Ink"); _soft.Color = C("Soft"); _white.Color = C("Ground");
            foreach (var k in new[] { "FieldGlass", "StripGlass", "BarGlass", "TabOn", "TabOff", "CrumbHot" }) { if (!Art.Contains(k + "Day")) Art[k + "Day"] = Art[k]; Art[k] = Art[k + (on ? "Night" : "Day")]; }
        }
        static bool? _night; static SolidColorBrush _ink, _soft, _white, _day; static SolidColorBrush Day(string k) { var b = new SolidColorBrush((Color)Art[k + "Day"]); b.Freeze(); return b; }
        /// <summary>Dark ink that stays dark, for text on a ground that is always light.</summary>
        public static Brush DayInk => _day ?? (_day = Day("Ink")); public static Brush Ink => Access.Contrast ? SystemColors.WindowTextBrush : _ink ?? (_ink = Day("Ink")); public static Brush Soft => Access.Contrast ? SystemColors.WindowTextBrush : _soft ?? (_soft = Day("Soft"));
        public const string Back = "M8,0 L0,7 L8,14 L8,10 L16,10 L16,4 L8,4 Z", Forward = "M8,0 L16,7 L8,14 L8,10 L0,10 L0,4 L8,4 Z", Down = "M0,0 L8,0 L4,5 Z", Right = "M0,0 L4.5,4 L0,8 Z", Refresh = "M9,1 A5.5,5.5 0 1 0 11.6,6.6 L9.6,6.6 A3.6,3.6 0 1 1 8,3 L6.6,4.6 L12,4.8 L12,0 Z";

        static Button Named(Button b, string name, Action a) { b.ToolTip = name; AutomationProperties.SetName(b, name); if (a != null) b.Click += (s, e) => a(); return b; }
        public static Button Orb(string path, string name, Action a) => Named(new Button { Style = Style("Orb"), Tag = Geometry.Parse(path), IsEnabled = false }, name, a);
        public static Button Small(string path, string name, Action a) => Named(new Button { Style = Style("Crumb"), Height = 26, Content = new System.Windows.Shapes.Path { Data = Geometry.Parse(path), Fill = Ink } }, name, a);
        public static Button Crumb(string text, string tip, Action a) { var b = new Button { Style = Style("Crumb"), Height = 26, Content = new TextBlock { Text = text, MaxWidth = 260, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap }, ToolTip = tip }; AutomationProperties.SetName(b, text); b.Click += (s, e) => a(); return b; }
        /// <summary>A field of white glass that turns solid while it is being typed in.</summary>
        public static Border Field(UIElement child, Thickness margin)
        {
            var b = new Border { Height = 28, CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), BorderBrush = Solid("#5C7F9A"), Background = Brush("FieldGlass"), Margin = margin, Child = child, VerticalAlignment = VerticalAlignment.Center, SnapsToDevicePixels = true };
            b.IsKeyboardFocusWithinChanged += (s, e) => { b.BorderBrush = Solid(b.IsKeyboardFocusWithin ? "#2E88C8" : "#5C7F9A"); b.Background = b.IsKeyboardFocusWithin ? Access.Contrast ? SystemColors.WindowBrush : _white ?? (_white = Day("Ground")) : Brush("FieldGlass"); }; return b;
        }
        public static Grid Search(TextBox box, string hint, ProductPaths p)
        {
            var g = new Grid(); box.BorderThickness = new Thickness(0); box.Background = Brushes.Transparent; box.Foreground = Ink; box.VerticalContentAlignment = VerticalAlignment.Center; box.Padding = new Thickness(6, 0, 28, 0); box.FontSize = 13; AutomationProperties.SetName(box, hint); g.Children.Add(box);
            var h = new TextBlock { Text = hint, Foreground = Soft, FontStyle = FontStyles.Italic, Margin = new Thickness(9, 0, 26, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis }; box.TextChanged += (s, e) => h.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; g.Children.Add(h);
            g.Children.Add(new Image { Source = Ui.Art.Icon(p.Icons, "search", 32), Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 7, 0), IsHitTestVisible = false }); return g;
        }
        public static Button Link(string text, Action a, string tip = null, bool heading = false) { var b = new Button { Style = Style(heading ? "HeadLink" : "Link"), Content = text, ToolTip = tip, HorizontalAlignment = HorizontalAlignment.Left }; AutomationProperties.SetName(b, text); b.Click += (s, e) => a(); return b; }
    }
}
