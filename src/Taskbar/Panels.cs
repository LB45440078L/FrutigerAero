using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroTaskbar
{
    /// <summary>Small building blocks that every panel shares, so that they look and behave alike.</summary>
    static class Bits
    {
        public static readonly Thickness Edge = new Thickness(14, 12, 14, 12);
        public static TextBlock Head(string t) { var b = Parts.Text(t, "Heading", 15); Access.SetHeading(b, 1); return b; }
        public static TextBlock Soft(string t) { var b = Parts.Text(t, "TextSoft"); b.TextWrapping = TextWrapping.Wrap; return b; }
        public static Border Rule() { var b = new Border { Height = 1, Margin = new Thickness(0, 10, 0, 10) }; b.SetResourceReference(Border.BackgroundProperty, "Line"); return b; }
        public static Image Art(ImageSource s, double size) => new Image { Source = s, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
        /// <summary>The tray symbols are white glass. On paper they stand on a small blue pane.</summary>
        public static FrameworkElement Tile(ImageSource s, double size = 36) => new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size / 7), BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center, Child = Art(s, size * .72) }.Token(Border.BackgroundProperty, "Primary").Token(Border.BorderBrushProperty, "PrimaryLine");
        public static T Token<T>(this T e, DependencyProperty p, string token) where T : FrameworkElement { e.SetResourceReference(p, token); return e; }
        public static T Named<T>(this T e, string name) where T : FrameworkElement { AutomationProperties.SetName(e, name); return e; }
        public static DockPanel Row(UIElement left, UIElement right, UIElement middle) { var d = new DockPanel(); if (left != null) { DockPanel.SetDock(left, Dock.Left); d.Children.Add(left); } if (right != null) { DockPanel.SetDock(right, Dock.Right); d.Children.Add(right); } d.Children.Add(middle); return d; }
        /// <summary>A line that lights up under the pointer and can be reached with Tab.</summary>
        public static Button Line(UIElement content, string name, Action click)
        {
            var t = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'><Border x:Name='b' CornerRadius='4' BorderThickness='1' Padding='{TemplateBinding Padding}' Background='Transparent' BorderBrush='Transparent'><ContentPresenter/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Hover}'/><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource HoverLine}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
            var b = new Button { Template = t, Content = content, Padding = new Thickness(8, 6, 8, 6), HorizontalContentAlignment = HorizontalAlignment.Stretch, FocusVisualStyle = null }.Token(Control.ForegroundProperty, "Text").Named(name); b.Click += (s, e) => click(); return b;
        }
        /// <summary>A small symbol button. The panels follow light and dark, so its colour does too.</summary>
        public static Button Small(string path, string name, Action click) { var b = Chrome.Small(path, name, click); if (b.Content is System.Windows.Shapes.Path p) p.Token(System.Windows.Shapes.Shape.FillProperty, "Text"); return b; }
        public static CheckBox Check(string text, bool on, Action<bool> set) { var c = new CheckBox { Content = text, IsChecked = on }; c.Click += (s, e) => set(c.IsChecked == true); return c; }
        public static StackPanel Stack(params UIElement[] what) { var s = new StackPanel(); foreach (var w in what) if (w != null) s.Children.Add(w); return s; }
        public static T With<T>(this T e, double left, double top, double right, double bottom) where T : FrameworkElement { e.Margin = new Thickness(left, top, right, bottom); return e; }
    }

    /// <summary>All icons that programs keep in the notification area. They are the real ones: every click goes to the program.</summary>
    sealed class HiddenPanel : Panel1
    {
        readonly TrayIcons _icons; readonly WrapPanel _grid = new WrapPanel { Width = 176, HorizontalAlignment = HorizontalAlignment.Center }; readonly Dictionary<TrayIcon, int> _shown = new Dictionary<TrayIcon, int>(); UIElement _first; public HiddenPanel(TrayIcons i) { _icons = i; }
        public override string Name => "Hidden icons"; public override double Width => 200; public override UIElement First => _first;
        public override FrameworkElement Build()
        {
            _icons.Sweep(); _icons.Changed -= News; _icons.Changed += News; Fill(); return new ScrollViewer { Content = _grid, MaxHeight = 264, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0), Margin = new Thickness(0, 10, 0, 10) };
        }
        public override void Closed() => _icons.Changed -= News; void News() => _grid.Dispatcher.BeginInvoke(new Action(Fill));
        void Fill()
        {
            var now = _icons.Visible.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList(); if (now.Count == _shown.Count && now.All(i => _shown.TryGetValue(i, out var c) && c == i.Changes) && _grid.Children.Count > 0) return; _shown.Clear(); _grid.Children.Clear(); _first = null;
            foreach (var i in now) { _shown[i] = i.Changes; var b = Make(i); _first = _first ?? b; _grid.Children.Add(b); } if (now.Count == 0) _grid.Children.Add(Bits.Soft("No program shows an icon here at the moment.").With(8, 4, 8, 4));
        }
        Button Make(TrayIcon i)
        {
            var pic = new Image { Width = 20, Height = 20, HorizontalAlignment = HorizontalAlignment.Center }; try { pic.Source = Imaging.CreateBitmapSourceFromHIcon(i.Picture, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); } catch (COMException) { } RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); FrameworkElement show = pic;
            if (pic.Source is BitmapSource bits) { var c = new FormatConvertedBitmap(bits, PixelFormats.Bgra32, null, 0); var px = new byte[c.PixelWidth * c.PixelHeight * 4]; c.CopyPixels(px, c.PixelWidth * 4, 0); if (TrayIcons.IsPale(px)) show = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), HorizontalAlignment = HorizontalAlignment.Center, Child = pic }.Token(Border.BackgroundProperty, "Primary").Token(Border.BorderBrushProperty, "PrimaryLine"); }
            var b = Bits.Line(show, i.Name, () => { }); b.Width = 44; b.Height = 40; b.ToolTip = i.Tip.Length > 0 ? i.Tip : i.Name; void Do(TrayIcons.Click c) { var p = b.PointToScreen(new Point(b.ActualWidth / 2, b.ActualHeight / 2)); _icons.Send(i, c, (int)p.X, (int)p.Y); }
            b.Click += (s, e) => Do(TrayIcons.Click.Left); b.MouseDoubleClick += (s, e) => { if (e.ChangedButton == MouseButton.Left) Do(TrayIcons.Click.Double); }; b.MouseUp += (s, e) => { if (e.ChangedButton == MouseButton.Middle) Do(TrayIcons.Click.Middle); };
            b.MouseRightButtonUp += (s, e) => { e.Handled = true; Do(TrayIcons.Click.Right); }; b.PreviewKeyDown += (s, e) => { if (e.Key == Key.Apps || e.Key == Key.F10 && (Keyboard.Modifiers & ModifierKeys.Shift) != 0 || e.Key == Key.System && e.SystemKey == Key.F10 && (Keyboard.Modifiers & ModifierKeys.Shift) != 0) { e.Handled = true; Do(TrayIcons.Click.Right); } }; return b;
        }
        public override FrameworkElement Foot() => Link("Icons kept by Windows...", () => { Host.Leave(); if (!AeroApp.Quiet) WindowsBar.Press(WindowsBar.Part.Hidden); });
    }

    /// <summary>Networks in reach, as in Windows 7: what is connected on top, the list below, everything done in place.</summary>
    sealed class NetworkPanel : Panel1
    {
        public static List<Wireless.Network> SampleNetworks; readonly StackPanel _top = new StackPanel(), _list = new StackPanel(); readonly WrapPanel _radio = new WrapPanel(); readonly TextBlock _say = Access.Live(Bits.Soft("")); string _open, _state = ""; string _waiting; DateTime _since; bool _new, _busy; List<Wireless.Network> _now; int _ticks;
        public override string Name => "Networks"; public override double Width => 300; public override TimeSpan? Every => TimeSpan.FromSeconds(2);
        public override FrameworkElement Build()
        {
            _say.Margin = new Thickness(0, 6, 0, 0); _say.Visibility = Visibility.Collapsed; if (SampleNetworks == null) { Task.Run(() => Wireless.Scan()); Radios(); } else { _now = SampleNetworks; Fill(); Switches(new List<Modern.Radio> { new Modern.Radio { Kind = "WiFi", On = true }, new Modern.Radio { Kind = "Bluetooth", On = true } }); }
            return Bits.Stack(_top, _say, _radio.With(0, 10, 0, 0), Bits.Rule().With(0, 10, 0, 4), new ScrollViewer { Content = _list, MaxHeight = 286, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(-6, 0, -6, 0) }).With(14, 12, 14, 8);
        }
        async void Radios() => Switches(await Modern.Radios());
        void Switches(List<Modern.Radio> all)
        {
            _radio.Children.Clear(); foreach (var r in all.OrderByDescending(x => x.Kind)) { var c = Bits.Check(r.Kind == "WiFi" ? "Wi-Fi" : "Bluetooth", r.On, on => { }); c.Margin = new Thickness(0, 0, 18, 0); c.Click += async (s, e) => { bool on = c.IsChecked == true; c.IsEnabled = false; bool ok = await Modern.Switch(r, on); c.IsEnabled = true; if (!ok) { c.IsChecked = !on; Say("Windows did not allow this change."); } else { _state = ""; Tick(); } }; _radio.Children.Add(c); }
        }
        void Say(string t) { _say.Text = t; _say.Visibility = t.Length > 0 ? Visibility.Visible : Visibility.Collapsed; }
        public override async void Tick()
        {
            if (_busy || SampleNetworks != null) return; _busy = true; if (++_ticks % 6 == 0) _ = Task.Run(() => Wireless.Scan());
            try { var l = await Task.Run(() => Wireless.Present ? Wireless.List() : null); _now = l; } catch (Wireless.NotAllowed) { _busy = false; _now = null; Refused(); return; } catch (Win32Exception) { _now = null; } finally { _busy = false; } Watch(); Fill();
        }
        void Refused() { if (_state == "refused") return; _state = "refused"; Header(null); _list.Children.Clear(); _list.Children.Add(Bits.Soft("The names of networks give away where this PC is. Windows shows them only while location is allowed for desktop programs.").With(6, 6, 6, 6)); _list.Children.Add(Windows("Open the location setting", "ms-settings:privacy-location").With(0, 2, 0, 6)); }
        void Watch()
        {
            if (_waiting == null) return; var n = _now?.FirstOrDefault(x => x.Name == _waiting); if (n != null && n.Connected) { Say(""); Access.Tell(_say, "Connected to " + n.Name); _waiting = null; _open = null; return; } if (DateTime.UtcNow - _since < TimeSpan.FromSeconds(20)) return;
            if (_new && n != null) { var bad = n; Task.Run(() => { try { Wireless.Forget(bad); } catch (Win32Exception) { } }); Say("Could not connect to " + _waiting + ". The key may be wrong."); } else Say("Could not connect to " + _waiting + "."); _waiting = null;
        }
        void Header(Wireless.Network on)
        {
            _top.Children.Clear(); bool wire = on == null && SampleNetworks == null && System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces().Any(n => n.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up && n.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Ethernet && n.GetIPProperties().GatewayAddresses.Count > 0);
            var name = Bits.Head(on != null ? on.Name : wire ? "Connected by cable" : "Not connected"); _top.Children.Add(Bits.Row(Bits.Tile(on != null ? TrayArt.Wireless(on.Bars) : TrayArt.Wired(wire)).With(0, 0, 10, 0), null, Bits.Stack(Bits.Soft(on != null || wire ? "Currently connected to:" : "Network"), name)));
        }
        void Fill()
        {
            var st = string.Join("|", (_now ?? new List<Wireless.Network>()).Select(n => n.Name + n.Bars + n.Connected)) + "#" + _open + "#" + _waiting; if (st == _state) return; if (_list.IsKeyboardFocusWithin && _open != null && _state.EndsWith("#" + _open + "#" + _waiting)) return; _state = st; // a key being typed is not taken away
            Header(_now?.FirstOrDefault(n => n.Connected)); _list.Children.Clear(); if (_now == null || _now.Count == 0) { _list.Children.Add(Bits.Soft(_now == null ? "This PC has no wireless card, or it is switched off." : "No wireless network in reach.").With(6, 6, 6, 6)); return; }
            _list.Children.Add(Parts.Text("Wireless networks", "TextSoft").With(6, 2, 0, 4)); foreach (var n in _now) _list.Children.Add(Line(n));
        }
        FrameworkElement Line(Wireless.Network n)
        {
            var title = Parts.Text(n.Name, null, 12, n.Connected ? FontWeights.SemiBold : FontWeights.Normal); title.VerticalAlignment = VerticalAlignment.Center; var state = Parts.Text(n.Connected ? "Connected" : _waiting == n.Name ? "Connecting..." : n.Lock == Wireless.Lock.Open ? "Open" : "", "TextSoft"); state.VerticalAlignment = VerticalAlignment.Center; var right = new StackPanel { Orientation = Orientation.Horizontal, Children = { state.With(8, 0, 8, 0), Bits.Tile(TrayArt.Wireless(n.Bars), 22) } };
            var b = Bits.Line(Bits.Row(null, right, title), n.Name + ", signal " + n.Bars + " of 5" + (n.Connected ? ", connected" : n.Lock == Wireless.Lock.Open ? ", open, others can read what is sent" : ", secured"), () => { _open = _open == n.Name ? null : n.Name; _state = ""; Fill(); }); if (_open != n.Name) return b;
            var box = new StackPanel { Margin = new Thickness(8, 2, 8, 8) }; if (n.Connected) { var off = Parts.Button("Disconnect", () => Act(n, () => Wireless.Disconnect(n), false)); off.HorizontalAlignment = HorizontalAlignment.Right; box.Children.Add(off); return Bits.Stack(b, box); }
            if (n.Lock == Wireless.Lock.Other && !n.Known) { box.Children.Add(Bits.Soft("This network asks for an account or a certificate. Windows has to set it up.")); box.Children.Add(Windows("Set up in Windows", "ms-settings:network-wifi")); return Bits.Stack(b, box); }
            PasswordBox key = null; var auto = Bits.Check("Connect automatically", true, v => { }); var go = Parts.Button("Connect", null, true); go.HorizontalAlignment = HorizontalAlignment.Right; if (n.Lock == Wireless.Lock.Open && !n.Known) box.Children.Add(Bits.Soft("What is sent over an open network can be read by others.").With(0, 0, 0, 6));
            if (!n.Known && n.Lock != Wireless.Lock.Open) { box.Children.Add(Parts.Text("Security key", "TextSoft").With(0, 0, 0, 3)); key = new PasswordBox { MaxLength = 64 }.Named("Security key for " + n.Name); box.Children.Add(key.With(0, 0, 0, 8)); go.IsEnabled = false; key.PasswordChanged += (s, e) => go.IsEnabled = Wireless.KeyFits(key.Password); key.KeyDown += (s, e) => { if (e.Key == Key.Enter && go.IsEnabled) { e.Handled = true; Start(); } }; key.Loaded += (s, e) => key.Focus(); }
            void Start() { var k = key?.Password; bool a = auto.IsChecked == true; _new = !n.Known; Act(n, () => Wireless.Connect(n, k, a), true); } go.Click += (s, e) => Start(); box.Children.Add(Bits.Row(null, go, n.Known ? (UIElement)new Border() : auto)); return Bits.Stack(b, box);
        }
        async void Act(Wireless.Network n, Action a, bool wait)
        {
            if (AeroApp.Quiet) return; if (wait) { _waiting = n.Name; _since = DateTime.UtcNow; } Say(""); _state = ""; Fill(); try { await Task.Run(a); if (!wait) _open = null; } catch (Win32Exception e) { _waiting = null; Say(e.Message); } catch (Wireless.NotAllowed) { _waiting = null; Refused(); return; } _state = ""; Tick();
        }
        public override FrameworkElement Foot() => Page("Network status and settings", "Network");
    }

    /// <summary>Sound: the device, how loud it is, and every program that is playing.</summary>
    sealed class SoundPanel : Panel1
    {
        public static bool Sample; Slider _main; ToggleButton _mute; bool _own; Image _pic; readonly StackPanel _mix = new StackPanel(); string _state = ""; readonly List<Tuple<Sound.Program, Slider>> _rows = new List<Tuple<Sound.Program, Slider>>();
        public override string Name => "Volume"; public override double Width => 310; public override TimeSpan? Every => TimeSpan.FromSeconds(1); public override UIElement First => _main;
        static ImageSource Pic(int v, bool m) => TrayArt.Speaker(m || v < 0 ? -1 : v == 0 ? 0 : v < 34 ? 1 : v < 67 ? 2 : 3);
        static ToggleButton Mute(string of, UIElement pic, bool on, Action<bool> set) { var b = new ToggleButton { Content = pic, IsChecked = on, Width = 40, Height = 40, Padding = new Thickness(0), Background = Brushes.Transparent, BorderThickness = new Thickness(0), Template = Plain, ToolTip = on ? "Unmute" : "Mute" }.Named("Mute " + of); b.Click += (s, e) => { set(b.IsChecked == true); b.ToolTip = b.IsChecked == true ? "Unmute" : "Mute"; }; return b; }
        static readonly ControlTemplate Plain = (ControlTemplate)System.Windows.Markup.XamlReader.Parse("<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ToggleButton'><Border x:Name='b' CornerRadius='5' BorderThickness='1' Background='Transparent' BorderBrush='Transparent'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource Hover}'/><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource HoverLine}'/></Trigger><Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource Accent}'/></Trigger></ControlTemplate.Triggers></ControlTemplate>");
        public override FrameworkElement Build()
        {
            int v = Sample ? 64 : Sound.Volume; bool m = !Sample && Sound.Mute; var devices = Sample ? new List<Sound.Device> { new Sound.Device { Name = "Speakers", Default = true }, new Sound.Device { Name = "Headphones" } } : Sound.Devices(); if (v < 0 || devices.Count == 0) return Bits.Stack(Bits.Head("Volume"), Bits.Soft("No playback device is connected.")).With(14, 12, 14, 14);
            _pic = Bits.Art(Pic(v, m), 26); var tile = new Border { Width = 36, Height = 36, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Child = _pic }.Token(Border.BackgroundProperty, "Primary").Token(Border.BorderBrushProperty, "PrimaryLine"); _mute = Mute("everything", tile, m, on => { if (!Sample) Sound.Mute = on; Show(); });
            var number = Parts.Text(v.ToString(), "Heading", 18); number.Width = 34; number.TextAlignment = TextAlignment.Right; number.VerticalAlignment = VerticalAlignment.Center; _main = new Slider { Minimum = 0, Maximum = 100, Value = v, SmallChange = 2, LargeChange = 10, Width = double.NaN, IsSnapToTickEnabled = true, TickFrequency = 1, VerticalAlignment = VerticalAlignment.Center }.Named("Volume"); _main.ValueChanged += (s, e) => { number.Text = ((int)e.NewValue).ToString(); if (_own) return; if (!Sample) { Sound.Volume = (int)e.NewValue; if (e.NewValue > 0 && Sound.Mute) Sound.Mute = false; } Show(); }; _main.PreviewMouseLeftButtonUp += (s, e) => { if (!Sample && !AeroApp.Quiet) System.Media.SystemSounds.Beep.Play(); };
            FrameworkElement device; if (devices.Count == 1) device = Bits.Soft(devices[0].Name); else { var pick = new ComboBox { ItemsSource = devices.Select(d => d.Name).ToList(), SelectedIndex = Math.Max(0, devices.FindIndex(d => d.Default)) }.Named("Playback device"); pick.SelectionChanged += (s, e) => { if (Sample || pick.SelectedIndex < 0) return; Sound.Use(devices[pick.SelectedIndex]); _state = ""; Tick(); }; device = pick; }
            _state = ""; if (Sample) Rows(new[] { "System Sounds", "Media Player", "Web browser" }.Select((n, i) => Tuple.Create(n, 100 - i * 24, (Sound.Program)null)).ToList()); return Bits.Stack(device, Bits.Row(_mute, number, _main.With(8, 0, 4, 0)).With(0, 12, 0, 0), Bits.Rule(), new ScrollViewer { Content = _mix, MaxHeight = 230, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }).With(14, 12, 14, 10);
        }
        void Show() { if (_pic != null) _pic.Source = Pic((int)_main.Value, _mute.IsChecked == true); }
        public override async void Tick()
        {
            if (Sample || _main == null) return; int v = Sound.Volume; bool m = Sound.Mute; _own = true; if (v >= 0 && !_main.IsMouseCaptureWithin) _main.Value = v; _own = false; _mute.IsChecked = m; Show(); await Task.Yield(); var p = Sound.Programs(); var st = string.Join("|", p.Select(x => x.Name + x.Pid)); if (st != _state) { _state = st; Rows(p.Select(x => Tuple.Create(x.Name, x.Volume, x)).ToList()); return; }
            _own = true; for (int i = 0; i < Math.Min(p.Count, _rows.Count); i++) if (!_rows[i].Item2.IsMouseCaptureWithin) _rows[i].Item2.Value = p[i].Volume; _own = false;
        }
        void Rows(List<Tuple<string, int, Sound.Program>> l)
        {
            _mix.Children.Clear(); _rows.Clear(); _mix.Children.Add(Parts.Text("Programs", "TextSoft").With(0, 0, 0, 2)); foreach (var x in l)
            {
                var p = x.Item3; var pic = new Image { Width = 24, Height = 24 }; pic.Source = Art.Icon(Host.Context.Paths.Icons, p == null && x.Item1 == "Media Player" ? "Apps\\mediaplayer" : p == null && x.Item1 == "Web browser" ? "Apps\\edge" : p == null || p.System ? "computer" : "application", 48); if (p?.File != null) { var themed = ShellImage.Themed(AppIcons.Find(null, p.File), 48); if (themed != null) pic.Source = themed; else ShellImage.Load(p.File, 48, false, i => { if (i != null) pic.Source = i; }); }
                bool off = p != null && p.Mute; pic.Opacity = off ? .4 : 1; var mute = Mute(x.Item1, pic, off, on => { if (p != null) p.Mute = on; pic.Opacity = on ? .4 : 1; }); mute.Height = 34; var s = new Slider { Minimum = 0, Maximum = 100, Value = x.Item2, SmallChange = 2, LargeChange = 10, Width = double.NaN, Height = 22 }.Named("Volume of " + x.Item1); s.ValueChanged += (o, e) => { if (!_own && p != null) p.Volume = (int)e.NewValue; }; _rows.Add(Tuple.Create(p, s)); _mix.Children.Add(Bits.Row(mute, null, Bits.Stack(Parts.Text(x.Item1), s).With(8, 0, 4, 0)).With(0, 4, 0, 2));
            }
        }
        public override FrameworkElement Foot() => Page("Sound settings", "Sound");
    }

    /// <summary>Charge, time left, power plan and, where the screen allows it, brightness.</summary>
    sealed class BatteryPanel : Panel1
    {
        public static bool Sample; TextBlock _line, _time; Border _pic; public override string Name => "Battery"; public override double Width => 270; public override TimeSpan? Every => TimeSpan.FromSeconds(5);
        public static string Left(int seconds) { if (seconds <= 0) return ""; int m = seconds / 60; return m < 60 ? m + " min remaining" : m / 60 + " h " + (m % 60).ToString("00") + " min remaining"; }
        public override FrameworkElement Build()
        {
            _line = Bits.Head(""); _time = Bits.Soft(""); _pic = new Border { Width = 54, Height = 54, Margin = new Thickness(0, 0, 12, 0) }; Tick(); var plans = new StackPanel(); var now = Sample ? Guid.Empty : Power.Active(); var all = Sample ? new List<KeyValuePair<Guid, string>> { new KeyValuePair<Guid, string>(Guid.Empty, "Balanced"), new KeyValuePair<Guid, string>(Guid.NewGuid(), "Power saver") } : Power.Plans();
            foreach (var p in all) { var g = p.Key; var r = new RadioButton { Content = p.Value, GroupName = "plan", IsChecked = g == now, Margin = new Thickness(0, 4, 0, 4) }.Token(Control.ForegroundProperty, "Text"); r.Click += (s, e) => { if (!Sample) Power.Activate(g); }; plans.Children.Add(r); }
            var bright = new StackPanel(); if (Sample) Bright(bright, 70); else Task.Run(() => Backlight.Get()).ContinueWith(t => bright.Dispatcher.BeginInvoke(new Action(() => { if (t.Status == TaskStatus.RanToCompletion && t.Result >= 0) Bright(bright, t.Result); }))); return Bits.Stack(Bits.Row(_pic, null, Bits.Stack(_line, _time).Middle()), Bits.Rule(), Parts.Text("Power plan", "TextSoft").With(0, 0, 0, 2), plans, bright).With(14, 12, 14, 10);
        }
        void Bright(StackPanel at, int v) { var s = new Slider { Minimum = 0, Maximum = 100, Value = v, SmallChange = 5, LargeChange = 10, Width = double.NaN }.Named("Screen brightness"); var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; wait.Tick += (o, e) => { wait.Stop(); int x = (int)s.Value; Task.Run(() => Backlight.Set(x)); }; s.ValueChanged += (o, e) => { if (Sample) return; wait.Stop(); wait.Start(); }; at.Children.Add(Bits.Rule()); at.Children.Add(Parts.Text("Screen brightness", "TextSoft")); at.Children.Add(s); }
        public override void Tick()
        {
            var p = System.Windows.Forms.SystemInformation.PowerStatus; int pc = Sample ? 82 : (int)Math.Round(p.BatteryLifePercent * 100); bool plug = !Sample && p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online; _line.Text = pc + "% available"; _time.Text = plug ? pc >= 99 ? "Fully charged, plugged in" : (p.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.Charging) != 0 ? "Plugged in, charging" : "Plugged in" : Left(Sample ? 12240 : p.BatteryLifeRemaining); _pic.Child = Bits.Tile(TrayArt.Battery(pc, plug), 54);
        }
        public override FrameworkElement Foot() => Page("More power options", "Power");
    }

    /// <summary>The month, with a clock beside it.</summary>
    sealed class ClockPanel : Panel1
    {
        public static DateTime? Sample; static DateTime Now => Sample ?? DateTime.Now; DateTime _month, _pick; readonly Grid _days = new Grid(); readonly TextBlock _title = Bits.Head(""), _time = Parts.Text("", "Heading", 15); Dial _dial; Border _focus; public override string Name => "Date and time"; public override double Width => 400; public override TimeSpan? Every => TimeSpan.FromMilliseconds(500); public override UIElement First => _focus;
        /// <summary>The first day shown: the start of the week in which the month begins.</summary>
        public static DateTime Start(DateTime month, DayOfWeek first) { var d = new DateTime(month.Year, month.Month, 1); return d.AddDays(-(((int)d.DayOfWeek - (int)first + 7) % 7)); }
        public override FrameworkElement Build()
        {
            _pick = Now.Date; _month = new DateTime(_pick.Year, _pick.Month, 1); _dial = new Dial { Width = 124, Height = 124, Now = Now }; _time.TextAlignment = TextAlignment.Center; _title.TextAlignment = TextAlignment.Center; _title.VerticalAlignment = VerticalAlignment.Center; _focus = new Border { Child = _days, Focusable = true, Background = Brushes.Transparent, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), BorderBrush = Brushes.Transparent, FocusVisualStyle = null }; _focus.PreviewKeyDown += Keys; _focus.MouseWheel += (s, e) => Move(_month.AddMonths(e.Delta > 0 ? -1 : 1));
            var back = Bits.Small("M8,1 L2,6 L8,11 Z", "Previous month", () => Move(_month.AddMonths(-1))); var on = Bits.Small("M2,1 L8,6 L2,11 Z", "Next month", () => Move(_month.AddMonths(1))); back.IsEnabled = on.IsEnabled = true; Fill(); var left = Bits.Stack(Bits.Row(back, on, _title), _focus.With(0, 6, 0, 0)); left.Width = 218; var right = Bits.Stack(_dial, _time.With(0, 8, 0, 0)); right.VerticalAlignment = VerticalAlignment.Center;
            var today = Link(Now.ToString("D"), () => { _pick = Now.Date; Move(_pick); }); today.ToolTip = "Go to today"; today.Margin = new Thickness(0, 0, 0, 10); Tick(); return Bits.Stack(today, Bits.Row(left, null, right)).With(14, 12, 14, 12);
        }
        void Move(DateTime m) { if (m.Year < 1900 || m.Year > 2200) return; _month = new DateTime(m.Year, m.Month, 1); if (_pick.Month != m.Month || _pick.Year != m.Year) _pick = _month; Fill(); }
        void Keys(object s, KeyEventArgs e) { int d = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : e.Key == Key.Up ? -7 : e.Key == Key.Down ? 7 : 0; if (d != 0) { _pick = _pick.AddDays(d); Move(_pick); } else if (e.Key == Key.PageUp || e.Key == Key.PageDown) { _pick = _pick.AddMonths(e.Key == Key.PageUp ? -1 : 1); Move(_pick); } else if (e.Key == Key.Home) { _pick = Now.Date; Move(_pick); } else return; e.Handled = true; Access.Tell(_focus, _pick.ToString("D")); }
        void Fill()
        {
            var c = CultureInfo.CurrentCulture; _title.Text = _month.ToString("MMMM yyyy", c); _days.Children.Clear(); _days.RowDefinitions.Clear(); _days.ColumnDefinitions.Clear(); for (int i = 0; i < 7; i++) { _days.ColumnDefinitions.Add(new ColumnDefinition()); _days.RowDefinitions.Add(new RowDefinition { Height = new GridLength(i == 0 ? 20 : 24) }); }
            void Put(UIElement e, int x, int y) { Grid.SetColumn(e, x); Grid.SetRow(e, y); _days.Children.Add(e); } var first = c.DateTimeFormat.FirstDayOfWeek; for (int i = 0; i < 7; i++) { var h = Parts.Text(c.DateTimeFormat.ShortestDayNames[((int)first + i) % 7], "TextSoft", 11); h.HorizontalAlignment = HorizontalAlignment.Center; Put(h, i, 0); }
            var d = Start(_month, first); for (int i = 0; i < 42; i++, d = d.AddDays(1)) { bool now = d == Now.Date, pick = d == _pick; var day = d; var t = Parts.Text(d.Day.ToString(), now ? null : d.Month == _month.Month ? "Text" : "TextSoft", 12, now ? FontWeights.Bold : FontWeights.Normal); t.HorizontalAlignment = HorizontalAlignment.Center; t.VerticalAlignment = VerticalAlignment.Center; if (d.Month != _month.Month && !now) t.Opacity = .75; var b = new Border { Child = t, Margin = new Thickness(1), CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), Background = Brushes.Transparent, BorderBrush = Brushes.Transparent }; if (now) { b.Token(Border.BackgroundProperty, "Primary"); b.Token(Border.BorderBrushProperty, "PrimaryLine"); t.Foreground = Brushes.White; } else if (pick) { b.Token(Border.BackgroundProperty, "Hover"); b.Token(Border.BorderBrushProperty, "HoverLine"); } b.MouseLeftButtonDown += (s, e) => { _pick = day; if (day.Month != _month.Month) Move(day); else Fill(); _focus.Focus(); }; b.ToolTip = d.ToString("D", c); Put(b, i % 7, 1 + i / 7); }
            _focus?.Named("Calendar, " + _title.Text + ". Arrow keys move by day, Page Up and Page Down by month.");
        }
        public override void Tick() { var n = Now; _time.Text = n.ToString("T"); if (_dial != null && _dial.Now.Second != n.Second) { _dial.Now = n; _dial.InvalidateVisual(); } }
        public override FrameworkElement Foot() => Windows("Change date and time settings...", "timedate.cpl");

        /// <summary>The round clock of the panel: porcelain face, steel rim, light from the top left.</summary>
        sealed class Dial : FrameworkElement
        {
            public DateTime Now; static Brush V(params object[] a) { var s = new GradientStopCollection(); for (int i = 0; i < a.Length; i += 2) s.Add(new GradientStop((Color)ColorConverter.ConvertFromString((string)a[i]), Convert.ToDouble(a[i + 1]))); var b = new LinearGradientBrush(s, new Point(.25, 0), new Point(.75, 1)); b.Freeze(); return b; } static readonly Brush Rim = V("#FFFFFF", 0, "#C5D3DC", .45, "#7D939F", .55, "#E9F0F4", 1), Face = V("#FFFFFF", 0, "#E3ECF1", 1), Ink = V("#16303F", 0, "#16303F", 1);
            protected override void OnRender(DrawingContext d)
            {
                double c = Width / 2, r = c - 2; Point P(double deg, double len) => new Point(c + Math.Sin(deg * Math.PI / 180) * len, c - Math.Cos(deg * Math.PI / 180) * len); Pen Line(Brush b, double w) => new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; d.DrawEllipse(Rim, new Pen(new SolidColorBrush(Color.FromArgb(140, 40, 70, 90)), 1), new Point(c, c), r, r); d.DrawEllipse(Face, new Pen(new SolidColorBrush(Color.FromArgb(110, 40, 70, 90)), 1), new Point(c, c), r - 6, r - 6);
                for (int i = 0; i < 60; i++) d.DrawLine(Line(Ink, i % 5 == 0 ? 1.8 : .6), P(i * 6, r - (i % 5 == 0 ? 14 : 11)), P(i * 6, r - 9)); double h = Now.Hour % 12 * 30 + Now.Minute * .5, m = Now.Minute * 6 + Now.Second * .1, s = Now.Second * 6; d.DrawLine(Line(Ink, 4), P(h + 180, 6), P(h, r * .5)); d.DrawLine(Line(Ink, 2.6), P(m + 180, 8), P(m, r * .72)); d.DrawLine(Line(new SolidColorBrush(Color.FromRgb(210, 70, 34)), 1.1), P(s + 180, 12), P(s, r * .76)); d.DrawEllipse(Rim, new Pen(Ink, .8), new Point(c, c), 3.6, 3.6);
            }
            protected override System.Windows.Automation.Peers.AutomationPeer OnCreateAutomationPeer() => null;
        }
    }

    /// <summary>What programs have reported, by program, newest first.</summary>
    sealed class NoticePanel : Panel1
    {
        public static List<Modern.Notice> Sample; readonly StackPanel _list = new StackPanel(); string _state; bool _busy; public Action<int> Counted; public override string Name => "Action centre"; public override double Width => 330; public override TimeSpan? Every => TimeSpan.FromSeconds(3); readonly TextBlock _count = Bits.Soft(""); Button _clear;
        public override FrameworkElement Build() { _state = null; _clear = Parts.Button("Clear all", async () => { if (Sample == null) await Task.Run(() => Modern.RemoveAll()); Tick(); }); _clear.VerticalAlignment = VerticalAlignment.Center; _clear.Visibility = Visibility.Collapsed; if (Sample != null) Fill(Sample); return Bits.Stack(Bits.Row(Bits.Tile(TrayArt.Flag(0)).With(0, 0, 10, 0), _clear, Bits.Stack(Bits.Head("Action centre"), _count).Middle()), Bits.Rule().With(0, 10, 0, 6), new ScrollViewer { Content = _list, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(-6, 0, -6, 0) }).With(14, 12, 14, 10); }
        public override async void Tick()
        {
            if (Sample != null || _busy) return; _busy = true; try
            {
                var may = await Task.Run(() => Modern.MayRead()); if (may == Modern.Permission.Allowed) { Fill(await Modern.Notices()); return; } if (_state == "ask") return; _state = "ask"; _list.Children.Clear(); _count.Text = ""; if (may == Modern.Permission.Missing) { _list.Children.Add(Bits.Soft("This version of Windows does not hand out its notifications.").With(6, 2, 6, 8)); return; }
                _list.Children.Add(Bits.Soft("Windows gives the text of notifications only to programs that you allow. They are shown here, and neither stored nor sent anywhere.").With(6, 2, 6, 8)); _list.Children.Add(may == Modern.Permission.Unknown ? (UIElement)Parts.Button("Show notifications here", async () => { await Modern.AskToRead(); _state = null; Tick(); }, true).With(6, 0, 6, 4) : Windows("Open the setting in Windows", "ms-settings:privacy-notifications"));
            }
            finally { _busy = false; }
        }
        public static string Ago(DateTime t, DateTime now) { var d = now - t; return d < TimeSpan.FromMinutes(1) ? "now" : d < TimeSpan.FromHours(1) ? (int)d.TotalMinutes + " min ago" : t.Date == now.Date ? t.ToString("t") : t.ToString("d"); }
        void Fill(List<Modern.Notice> l)
        {
            Counted?.Invoke(l.Count); var st = l.Count + ":" + string.Join(",", l.Select(n => n.Id)); if (st == _state) return; _state = st; _list.Children.Clear(); _clear.Visibility = l.Count > 0 ? Visibility.Visible : Visibility.Collapsed; _count.Text = l.Count == 0 ? "No new notifications" : l.Count == 1 ? "1 notification" : l.Count + " notifications"; var now = Sample != null ? Sample.Max(n => n.When).AddMinutes(4) : DateTime.Now;
            foreach (var g in l.GroupBy(n => n.Program)) { var h = Parts.Text(g.Key.Length > 0 ? g.Key : "Windows", "LinkText", 12, FontWeights.SemiBold); Access.SetHeading(h, 2); _list.Children.Add(h.With(8, 6, 8, 2)); foreach (var n in g) _list.Children.Add(One(n, now)); }
        }
        FrameworkElement One(Modern.Notice n, DateTime now)
        {
            var text = Bits.Soft(n.Text); text.MaxHeight = 50; text.TextTrimming = TextTrimming.CharacterEllipsis; if (n.Text.Length == 0) text.Visibility = Visibility.Collapsed; var x = Bits.Small("M1,1 L9,9 M9,1 L1,9", "Dismiss " + n.Title, async () => { if (Sample == null) { await Task.Run(() => Modern.Remove(n.Id)); Tick(); } }); x.IsEnabled = true; if (x.Content is System.Windows.Shapes.Path p) { p.Token(System.Windows.Shapes.Shape.StrokeProperty, "TextSoft"); p.StrokeThickness = 1.6; } x.VerticalAlignment = VerticalAlignment.Top; var title = Parts.Text(n.Title, null, 12, FontWeights.SemiBold);
            var open = Bits.Line(Bits.Stack(Bits.Row(null, Parts.Text(Ago(n.When, now), "TextSoft", 11).With(8, 0, 0, 0), title), text), n.Title + ". " + n.Text + ". " + Ago(n.When, now), () => { if (Sample != null || n.ProgramId.Length == 0) return; Host.Leave(); Native.PassFocusOn(); if (!AeroApp.Quiet) ShellImage.Open("explorer.exe", "\"shell:AppsFolder\\" + n.ProgramId + "\""); Task.Run(() => Modern.Remove(n.Id)); }); return Bits.Row(null, x, open);
        }
        public override FrameworkElement Foot() => Windows("Choose which programs may notify you", "ms-settings:notifications");
    }

    /// <summary>The keyboard languages. The window that was in use before gets the change.</summary>
    sealed class LanguagePanel : Panel1
    {
        [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, uint m, IntPtr w, IntPtr l); [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h); readonly IntPtr _before; readonly int _now; public static bool Sample; UIElement _first; public LanguagePanel(IntPtr before, int now) { _before = before; _now = now; }
        public override string Name => "Keyboard language"; public override double Width => 310; public override UIElement First => _first;
        public override FrameworkElement Build()
        {
            var s = new StackPanel { Margin = new Thickness(8, 8, 8, 8) }; var all = Sample ? new[] { "en-GB", "it-IT" }.Select(n => Tuple.Create(CultureInfo.GetCultureInfo(n), "Keyboard", IntPtr.Zero)).ToList() : System.Windows.Forms.InputLanguage.InstalledInputLanguages.Cast<System.Windows.Forms.InputLanguage>().Select(l => Tuple.Create(l.Culture, l.LayoutName, l.Handle)).ToList(); int at = Sample ? all[0].Item1.LCID : _now;
            foreach (var l in all)
            {
                bool on = (l.Item1.LCID & 0xFFFF) == (at & 0xFFFF); var code = new Border { Width = 38, Height = 24, CornerRadius = new CornerRadius(4), BorderThickness = new Thickness(1), Child = new TextBlock { Text = l.Item1.ThreeLetterISOLanguageName.ToUpperInvariant(), Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }.Token(Border.BackgroundProperty, "Primary").Token(Border.BorderBrushProperty, "PrimaryLine");
                var b = Bits.Line(Bits.Row(code.With(0, 0, 10, 0), on ? Parts.Text("In use", "TextSoft").Middle().With(8, 0, 0, 0) : null, Bits.Stack(Parts.Text(l.Item1.NativeName, null, 12, on ? FontWeights.SemiBold : FontWeights.Normal), Parts.Text(l.Item2, "TextSoft", 11))), l.Item1.EnglishName + (on ? ", in use" : ""), () => { Host.Leave(); if (Sample || AeroApp.Quiet || _before == IntPtr.Zero) return; SetForegroundWindow(_before); PostMessageW(_before, 0x50, IntPtr.Zero, l.Item3); }); if (on || _first == null) _first = b; s.Children.Add(b);
            }
            return s;
        }
        public override FrameworkElement Foot() => Windows("Language settings", "ms-settings:regionlanguage");
    }

    static class MoreBits { public static T Middle<T>(this T e) where T : FrameworkElement { e.VerticalAlignment = VerticalAlignment.Center; return e; } }
}
