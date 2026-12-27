using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace FrutigerAero.Ui
{
    /// <summary>
    /// The host of the Aero programs (Calculator, Notepad, ...). All windows of a program share one process, which stays ready for two minutes after the last
    /// one was closed, so that opening it again is immediate.
    /// </summary>
    public static class AeroProgram
    {
        /// <param name="stay">Asked before an idle program ends; true keeps it running without a window.</param>
        public static int Run(string id, string title, string icon, string[] args, Func<AeroContext, string[], GlassWindow> make, Action<AeroContext, string> render = null, Func<bool> stay = null)
        {
            return AeroApp.Run(id, title, args, c =>
            {
                int shot = Array.IndexOf(args, "/render"); if (shot >= 0 && render != null) { Motion.Still = true; if (Array.IndexOf(args, "contrast") > shot) Access.ForceContrast = true; if (Array.IndexOf(args, "large") > shot) Access.ForceText = 1.5; render(c, args[shot + 1]); Application.Current.Dispatcher.BeginInvoke(new Action(() => Application.Current.Shutdown())); return a => { }; }
                var idle = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) }; idle.Tick += (s, e) => { if (stay?.Invoke() != true) Application.Current.Shutdown(); };
                return a =>
                {
                    var w = make(c, a); if (w == null) { if (!Application.Current.Windows.OfType<GlassWindow>().Any(x => x.IsVisible)) idle.Start(); return; } idle.Stop(); if (w.Icon == null) w.Icon = Art.Icon(c.Paths.Icons, icon, 32); w.SetLook(c.Settings);
                    w.Closed += (s, e) => { if (Application.Current.Windows.OfType<GlassWindow>().All(x => x == w || !x.IsVisible)) { idle.Stop(); idle.Start(); } }; Cascade(w); AeroApp.Front(w);
                };
            });
        }
        /// <summary>A second window does not hide the first one exactly.</summary>
        public static void Cascade(Window w)
        {
            var last = Application.Current.Windows.OfType<GlassWindow>().LastOrDefault(x => x != w && x.IsVisible && x.WindowState == WindowState.Normal); if (last == null || w.WindowStartupLocation == WindowStartupLocation.Manual || w.IsVisible) return;
            w.WindowStartupLocation = WindowStartupLocation.Manual; var a = Screens.Work; double x = last.Left + 28, y = last.Top + 28; if (x + w.Width > a.Right || y + w.Height > a.Bottom) { x = a.Left + 40; y = a.Top + 40; } w.Left = x; w.Top = y;
        }
        /// <summary>A picture of the window for the documentation.</summary>
        public static void Shot(GlassWindow w, AeroContext c, string icon, string file, Brush behind = null)
        {
            w.Icon = Art.Icon(c.Paths.Icons, icon, 32); w.SetLook(c.Settings); var content = (FrameworkElement)w.Content; w.Content = null; content.Resources.MergedDictionaries.Add(w.Resources); content.DataContext = w.DataContext; AeroApp.Render(w.Picture(content), w.Width, w.Height + CaptionBar.Strip, file, behind ?? new LinearGradientBrush(Color.FromRgb(150, 208, 232), Color.FromRgb(70, 150, 190), 60)); w.Close();
        }

        // --- small builders that every program uses -----------------------------------------------------------------
        public static MenuItem Top(Menu m, string text) { var i = new MenuItem { Header = text, Style = Parts.Style("TopMenu") }; m.Items.Add(i); return i; }
        /// <summary>The light strip with commands below the title bar.</summary>
        public static Border CommandBar(params UIElement[] items)
        {
            var p = new WrapPanel { Margin = new Thickness(6, 1, 6, 1) }; foreach (var i in items) p.Children.Add(i); var b = new Border { Child = p, BorderThickness = new Thickness(0, 0, 0, 1) }; b.SetResourceReference(Border.BackgroundProperty, "CommandBar"); b.SetResourceReference(Border.BorderBrushProperty, "TaskLine"); return b;
        }
        public static T Command<T>(string text, string tip, Action a, ImageSource icon = null) where T : ButtonBase, new()
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal }; if (icon != null) p.Children.Add(new Image { Source = icon, Width = 18, Height = 18, Margin = new Thickness(0, 0, text.Length > 0 ? 6 : 0, 0) }); if (text.Length > 0) p.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.NoWrap, VerticalAlignment = VerticalAlignment.Center });
            var b = new T { Style = Parts.Style("Command"), Content = p, ToolTip = tip }; AutomationProperties.SetName(b, text.Length > 0 ? text.TrimEnd('\u25be', ' ') : tip); if (a != null) b.Click += (s, e) => a(); return b;
        }
        public static Button Command(string text, string tip, Action a, ImageSource icon = null) => Command<Button>(text, tip, a, icon);
        public static UIElement Gap() { var b = new Border { Width = 1, Margin = new Thickness(5, 6, 5, 6) }; b.SetResourceReference(Border.BackgroundProperty, "Line"); return b; }
        public static Border StatusBar(UIElement child) { var b = new Border { Child = child, BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(10, 3, 10, 4) }; b.SetResourceReference(Border.BackgroundProperty, "TaskPane"); b.SetResourceReference(Border.BorderBrushProperty, "TaskLine"); return b; }
        public static void Key(UIElement w, Key k, ModifierKeys m, Action a) => w.InputBindings.Add(new KeyBinding(new Act(a), k, m));
        sealed class Act : ICommand { readonly Action _a; public Act(Action a) { _a = a; } public event EventHandler CanExecuteChanged { add { } remove { } } public bool CanExecute(object p) => true; public void Execute(object p) => _a(); }

        /// <summary>A question in the style of the theme: a short main instruction, an explanation, and buttons that say what they do. Returns the number of the button, or -1.</summary>
        public static int Ask(Window owner, string title, string main, string text, string icon, AeroContext c, params string[] buttons)
        {
            int r = -1; var w = new GlassWindow { Title = title, Width = 440, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner, ShowInTaskbar = false, Icon = Art.Icon(c.Paths.Icons, icon, 32) }; if (owner != null && owner.IsVisible) w.Owner = owner; w.SetLook(c.Settings);
            var words = new StackPanel(); words.Children.Add(new TextBlock { Text = main, Style = Parts.Style("H1"), FontSize = 16 }); if (!string.IsNullOrEmpty(text)) words.Children.Add(new TextBlock { Text = text, Margin = new Thickness(0, 8, 0, 0) }); var top = new DockPanel { Margin = new Thickness(18, 16, 18, 18) }; var pic = new Image { Source = Art.Icon(c.Paths.Icons, icon, 64), Width = 40, Height = 40, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top }; DockPanel.SetDock(pic, Dock.Left); top.Children.Add(pic); top.Children.Add(words);
            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; for (int i = 0; i < buttons.Length; i++) { int n = i; var b = Parts.Button(buttons[i], () => { r = n; w.Close(); }, i == 0); b.IsDefault = i == 0; b.IsCancel = i == buttons.Length - 1; b.MinWidth = 86; b.Margin = new Thickness(8, 0, 0, 0); row.Children.Add(b); if (i == 0) w.Loaded += (s, e) => b.Focus(); }
            var foot = StatusBar(row); foot.Padding = new Thickness(12, 10, 14, 10); var all = new DockPanel(); DockPanel.SetDock(foot, Dock.Bottom); all.Children.Add(foot); var body = new Border { Child = top }; body.SetResourceReference(Border.BackgroundProperty, "Page"); all.Children.Add(body); w.Content = all; w.ShowDialog(); return r;
        }
    }
}
