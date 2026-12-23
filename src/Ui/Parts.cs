using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace FrutigerAero.Ui
{
    /// <summary>Small builders used by every window, so that the same thing looks and behaves the same everywhere.</summary>
    public static class Parts
    {
        public static T Colour<T>(T e, DependencyProperty p, string token) where T : FrameworkElement { e.SetResourceReference(p, token); return e; }
        public static Style Style(string key) => (Style)Application.Current.FindResource(key);
        public static TextBlock Text(string t, string token = null, double size = 0, FontWeight? weight = null)
        {
            var b = new TextBlock { Text = t, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis }; if (token != null) b.SetResourceReference(TextBlock.ForegroundProperty, token); if (size > 0) b.FontSize = size; if (weight != null) b.FontWeight = weight.Value; return b;
        }
        public static Border Panel(UIElement child, Thickness margin) { var b = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = margin, Child = child }; b.SetResourceReference(Border.BackgroundProperty, "Panel"); b.SetResourceReference(Border.BorderBrushProperty, "NavLine"); return b; }
        public static Button Button(string text, Action a, bool primary = false, string tip = null) { var b = new Button { Content = text, ToolTip = tip }; if (primary) b.Style = Style("PrimaryButton"); b.Click += (s, e) => a(); return b; }
        public static MenuItem Item(ItemsControl menu, string text, Action a, bool? on = null, string keys = null)
        {
            var i = new MenuItem { Header = text, InputGestureText = keys ?? "", IsChecked = on == true }; if (a != null) i.Click += (s, e) => { if (e.OriginalSource == i) a(); }; menu.Items.Add(i); return i;
        }

        /// <summary>The search box shared by Aero Start and Aero Search: magnifier, hint text and the box itself.</summary>
        public static Grid SearchBox(TextBox box, string hint, ProductPaths p, double size = 13)
        {
            var g = new Grid(); double pad = size < 15 ? 7 : 9, icon = size < 15 ? 18 : 22; box.FontSize = size; box.Padding = new Thickness(icon + 13, pad, 8, pad); AutomationProperties.SetName(box, hint);
            var h = Text(hint, "TextSoft", size); h.IsHitTestVisible = false; h.FontStyle = FontStyles.Italic; h.Margin = new Thickness(icon + 17, 0, 0, 0); h.VerticalAlignment = VerticalAlignment.Center; box.TextChanged += (s, e) => h.Visibility = box.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            g.Children.Add(box); g.Children.Add(new Image { Source = Art.Icon(p.Icons, "search", 48), Width = icon, Height = icon, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(9, 0, 0, 0), IsHitTestVisible = false }); g.Children.Add(h); return g;
        }
        public static string Bytes(long n) => n < 1024 ? n + " bytes" : n < 1 << 20 ? (n / 1024.0).ToString("0.#") + " KB" : n < 1L << 30 ? (n / 1048576.0).ToString("0.#") + " MB" : (n / 1073741824.0).ToString("0.##") + " GB";
    }
}
