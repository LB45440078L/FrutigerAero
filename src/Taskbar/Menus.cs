using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroTaskbar
{
    /// <summary>What Windows+A opens: the things one changes most often, side by side, as in the mobility centre of the period.</summary>
    sealed class QuickPanel : Panel1
    {
        public static bool Sample; readonly WrapPanel _tiles = new WrapPanel(); readonly StackPanel _bars = new StackPanel(); UIElement _first; Slider _sound; TextBlock _level; bool _own; TextBlock _net, _plan, _shown; readonly Func<string> _network; readonly Action<Panel1> _go; readonly Action<int> _counted; readonly int _language; readonly IntPtr _before;
        public QuickPanel(Func<string> network, Action<Panel1> go, IntPtr before, int language, Action<int> counted = null) { _counted = counted; _network = network; _go = go; _before = before; _language = language; }
        public override string Name => "Quick settings"; public override double Width => 340; public override TimeSpan? Every => TimeSpan.FromSeconds(1.5); public override UIElement First => _first;
        public override FrameworkElement Build()
        {
            _tiles.Children.Clear(); _bars.Children.Clear(); _first = Tile("network", "Networks", out _net, () => _go(new NetworkPanel())); var blue = Tile("headset", "Bluetooth", out var b, null); blue.Visibility = Visibility.Collapsed; Tile("battery", "Power plan", out _plan, () => _go(new BatteryPanel())); Tile("computer", "Displays", out _shown, () => _go(new ProjectPanel()));
            Tile("language", "Language", out var l, () => _go(new LanguagePanel(_before, _language))); try { l.Text = Sample ? "English" : System.Globalization.CultureInfo.GetCultureInfo(_language).Parent.NativeName; } catch (ArgumentException) { } Tile("bell", "Notifications", out var n, () => _go(new NoticePanel { Counted = _counted })); n.Text = "Action centre"; Tile(@"Apps\snip", "Snipping Tool", out var s, () => Start("AeroSnip.exe", "")); s.Text = "Picture of the screen"; Tile("access", "Ease of Access", out var e, () => Start("control.exe", "/name Microsoft.EaseOfAccessCenter")); e.Text = "Text, contrast, keys";
            if (Sample) { blue.Visibility = Visibility.Visible; b.Text = "On"; } else Blue(blue, b); Sound1(); if (Sample) Bright(70); else Task.Run(() => Backlight.Get()).ContinueWith(t => _bars.Dispatcher.BeginInvoke(new Action(() => { if (t.Status == TaskStatus.RanToCompletion && t.Result >= 0) Bright(t.Result); }))); Tick();
            return Bits.Stack(Bits.Head("Quick settings").With(6, 0, 0, 8), _tiles, Bits.Rule().With(6, 8, 6, 8), _bars.With(6, 0, 6, 0)).With(8, 12, 8, 12);
        }
        Button Tile(string icon, string name, out TextBlock state, Action click)
        {
            state = Parts.Text(" ", "TextSoft", 11); var t = Bits.Stack(Parts.Text(name, null, 12, FontWeights.SemiBold), state).Middle(); var b = Bits.Line(Bits.Row(Bits.Art(Art.Icon(Host.Context.Paths.Icons, icon, 48), 32).With(0, 0, 9, 0), null, t), name, () => click?.Invoke()); b.Width = 160; b.Height = 50; _tiles.Children.Add(b); return b;
        }
        async void Blue(Button tile, TextBlock state)
        {
            var r = (await Modern.Radios()).FirstOrDefault(x => x.Kind == "Bluetooth"); if (r == null) return; void Say() { state.Text = r.On ? "On" : "Off"; AutomationProperties.SetName(tile, "Bluetooth, " + state.Text); } Say(); tile.Visibility = Visibility.Visible;
            tile.Click += async (s, e) => { tile.IsEnabled = false; if (await Modern.Switch(r, !r.On)) { r.On = !r.On; Say(); } else state.Text = "Not allowed by Windows"; tile.IsEnabled = true; tile.Focus(); };
        }
        Slider Bar1(string icon, string name, int value, out TextBlock number) { number = Parts.Text(value.ToString(), "TextSoft"); number.Width = 26; number.TextAlignment = TextAlignment.Right; number.VerticalAlignment = VerticalAlignment.Center; var s = new Slider { Minimum = 0, Maximum = 100, Value = value, SmallChange = 2, LargeChange = 10, Width = double.NaN, IsSnapToTickEnabled = true, TickFrequency = 1 }.Named(name); var n = number; s.ValueChanged += (o, e) => n.Text = ((int)e.NewValue).ToString(); var i = Bits.Art(Art.Icon(Host.Context.Paths.Icons, icon, 48), 24); i.ToolTip = name; _bars.Children.Add(Bits.Row(i.With(0, 0, 10, 0), number, s).With(0, 4, 0, 4)); return s; }
        void Sound1() { int v = Sample ? 64 : Sound.Volume; if (v < 0) { _bars.Children.Add(Bits.Soft("No playback device is connected.")); return; } _sound = Bar1("sound", "Volume", v, out _level); _sound.ValueChanged += (s, e) => { if (_own || Sample) return; Sound.Volume = (int)e.NewValue; if (e.NewValue > 0 && Sound.Mute) Sound.Mute = false; }; }
        void Bright(int v) { var s = Bar1("brightness", "Screen brightness", v, out _); var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) }; wait.Tick += (o, e) => { wait.Stop(); int x = (int)s.Value; Task.Run(() => Backlight.Set(x)); }; s.ValueChanged += (o, e) => { if (Sample) return; wait.Stop(); wait.Start(); }; }
        public override void Tick()
        {
            if (_net == null) return; _net.Text = Sample ? "Meadow" : _network(); if (Sample) { _plan.Text = "Balanced"; _shown.Text = "This screen only"; return; }
            var on = Power.Active(); _plan.Text = Power.Plans().FirstOrDefault(p => p.Key == on).Value ?? ""; _shown.Text = ProjectPanel.Say(Projection.Now); int v = Sound.Volume; if (_sound == null || v < 0 || _sound.IsMouseCaptureWithin) return; _own = true; _sound.Value = v; _own = false;
        }
        void Start(string file, string args) { Host.Leave(); Native.PassFocusOn(); if (!AeroApp.Quiet) ShellImage.Open(file.StartsWith("Aero", StringComparison.Ordinal) ? Path.Combine(Host.Context.Paths.Install, file) : file, args); }
        public override FrameworkElement Foot() => Page("All settings", "Control");
    }

    /// <summary>What a second display or projector shows.</summary>
    sealed class ProjectPanel : Panel1
    {
        public static bool Sample; UIElement _first; readonly TextBlock _say = Access.Live(Bits.Soft("")); public override string Name => "Displays"; public override double Width => 290; public override UIElement First => _first;
        public static string Say(Projection.Mode m) => m == Projection.Mode.This ? "This screen only" : m == Projection.Mode.Same ? "The same on both" : m == Projection.Mode.Extended ? "Extended" : m == Projection.Mode.Second ? "Second screen only" : "";
        public override FrameworkElement Build()
        {
            var now = Sample ? Projection.Mode.Extended : Projection.Now; var s = new StackPanel(); foreach (var m in new[] { Projection.Mode.This, Projection.Mode.Same, Projection.Mode.Extended, Projection.Mode.Second })
            {
                var mode = m; bool on = m == now; var b = Bits.Line(Bits.Row(new Border { Child = new Sketch { Mode = m, Width = 62, Height = 30 }, Margin = new Thickness(0, 0, 12, 0) }, on ? Parts.Text("In use", "TextSoft").Middle().With(8, 0, 0, 0) : null, Parts.Text(Say(m), null, 12, on ? FontWeights.SemiBold : FontWeights.Normal).Middle()), Say(m) + (on ? ", in use" : ""), async () =>
                { if (Sample || AeroApp.Quiet) return; _say.Text = ""; bool ok = await Task.Run(() => Projection.Set(mode)); if (ok) Host.Renew(); else _say.Text = "Windows found no second display for this."; }); if (on || _first == null) _first = b; s.Children.Add(b);
            }
            return Bits.Stack(Bits.Head("Displays").With(8, 0, 0, 6), s, _say.With(8, 4, 8, 0)).With(6, 12, 6, 10);
        }
        public override FrameworkElement Foot() => Page("Display settings", "Display");
        /// <summary>Two small screens: lit where there is a picture.</summary>
        sealed class Sketch : FrameworkElement
        {
            public Projection.Mode Mode; static Brush V(string a, string b) { var x = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a), (Color)ColorConverter.ConvertFromString(b), 90); x.Freeze(); return x; } static readonly Brush Lit = V("#8FDCFF", "#1779BE"), Dark = V("#8E9CA6", "#59666F"), Rim = V("#FFFFFF", "#9FB2BE"), Shine = V("#B0FFFFFF", "#20FFFFFF"); static readonly Pen Edge = new Pen(new SolidColorBrush(Color.FromArgb(150, 30, 60, 80)), 1);
            protected override void OnRender(DrawingContext d)
            {
                void Screen(double x, bool on, bool half) { d.DrawRoundedRectangle(Rim, Edge, new Rect(x + .5, 2.5, 27, 19), 2, 2); d.DrawRectangle(on ? Lit : Dark, null, new Rect(x + 2.5, 4.5, 23, 15)); if (on && half) d.DrawRectangle(new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), null, new Rect(x > 1 ? x + 2.5 : x + 15, 9, 10.5, 7)); if (on && !half) d.DrawRectangle(new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), null, new Rect(x + 7, 9, 14, 7)); d.DrawRectangle(Shine, null, new Rect(x + 2.5, 4.5, 23, 6)); d.DrawRectangle(Rim, Edge, new Rect(x + 9.5, 22.5, 9, 4)); }
                Screen(0, Mode != Projection.Mode.Second, Mode == Projection.Mode.Extended); Screen(33, Mode != Projection.Mode.This, Mode == Projection.Mode.Extended);
            }
        }
    }

    /// <summary>
    /// The menu of a taskbar button, as in Windows 7: files and tasks on white paper, and what one can do with the program itself in the pale band below.
    /// </summary>
    sealed class JumpPanel : Panel1
    {
        public static List<JumpGroup> Sample; readonly Group _g; readonly string _name; readonly ImageSource _picture; readonly List<Tuple<string, string, Action>> _do; readonly StackPanel _list = new StackPanel(); UIElement _first; readonly string _exe;
        /// <param name="actions">Text, icon and action of the lines in the band.</param>
        public JumpPanel(Group g, ImageSource picture, string exe, List<Tuple<string, string, Action>> actions) { _g = g; _name = g.Name ?? "Program"; _picture = picture; _do = actions; _exe = exe; }
        public override string Name => _name; public override double Width => 262; public override UIElement First => _first;
        public override FrameworkElement Build()
        {
            _list.Children.Clear(); if (Sample != null) Fill(Sample); else Load(); return new ScrollViewer { Content = _list, MaxHeight = 420, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        }
        void Load()
        {
            var id = _g.App?.Id ?? _g.Key; var ui = _list.Dispatcher; var t = new Thread(() =>
            {
                var l = new List<JumpGroup>(); bool places = id == "Microsoft.Windows.Explorer"; var r = JumpLists.Recent(id, 10, places); if (r.Count > 0) l.Add(new JumpGroup { Name = places ? "Frequent" : "Recent", Items = r }); l.AddRange(JumpLists.Tasks(id)); foreach (var g in l.Where(g => g.Name.Length == 0)) g.Name = "Tasks"; ui.BeginInvoke(new Action(() => Fill(l)));
            }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        void Fill(List<JumpGroup> l)
        {
            _list.Children.Clear(); if (l.Count == 0) { _list.Visibility = Visibility.Collapsed; return; } _list.Visibility = Visibility.Visible; _list.Margin = new Thickness(6, 6, 6, 8); foreach (var g in l)
            {
                var h = Parts.Text(g.Name, "Heading", 12, FontWeights.SemiBold); Access.SetHeading(h, 2); _list.Children.Add(h.With(8, 6, 8, 2)); foreach (var i in g.Items.Take(12))
                {
                    var it = i; var pic = new Image { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center }; if (i.IsFile) { bool folder = Path.GetExtension(i.Target).Length == 0; pic.Source = ShellImage.ForType(Path.GetExtension(i.Target), folder); } else pic.Source = _picture;
                    var b = Bits.Line(Bits.Row(pic.With(0, 0, 9, 0), null, Parts.Text(i.Title)), i.Title, () => { Host.Leave(); if (!AeroApp.Quiet) Start(it); }); b.Padding = new Thickness(8, 4, 8, 4); b.ToolTip = i.IsFile ? i.Target : null; _list.Children.Add(b);
                }
            }
        }
        void Start(JumpItem i)
        {
            Native.PassFocusOn(); if (!i.IsFile) { try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(i.Target, i.Args) { UseShellExecute = true, WorkingDirectory = Directory.Exists(i.Folder) ? i.Folder : "" })?.Dispose(); } catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is FileNotFoundException) { MessageBox.Show("This could not be opened: " + e.Message, _name, MessageBoxButton.OK, MessageBoxImage.Information); } return; }
            if (Directory.Exists(i.Target)) ShellImage.Folder(i.Target); else if (_exe != null && File.Exists(_exe)) ShellImage.Open(_exe, "\"" + i.Target + "\""); else ShellImage.Open(i.Target); // with the program whose button this is
        }
        public override FrameworkElement Foot()
        {
            var s = new StackPanel { Margin = new Thickness(-4, -4, -4, -4) }; foreach (var d in _do) { var x = d; var pic = new Image { Width = 16, Height = 16, VerticalAlignment = VerticalAlignment.Center, Source = x.Item2 == null ? _picture : Art.Icon(Host.Context.Paths.Icons, x.Item2, 32) }; var b = Bits.Line(Bits.Row(pic.With(0, 0, 9, 0), null, Parts.Text(x.Item1)), x.Item1, () => { Host.Leave(); x.Item3(); }); b.Padding = new Thickness(8, 4, 8, 4); if (_first == null) _first = b; s.Children.Add(b); } return s;
        }
    }

    /// <summary>The short display while the volume keys are pressed: a glass pane above the taskbar that never takes the focus and lets clicks through.</summary>
    sealed class Osd : Window
    {
        readonly AeroContext _c; readonly Image _pic = new Image { Width = 30, Height = 30 }; readonly TextBlock _text = new TextBlock { FontSize = 20, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, Width = 44, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Effect = Bar.TextShadow }; readonly Border[] _cells = new Border[20]; readonly DispatcherTimer _gone = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.7) }; readonly Border _pane = new Border();
        [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h, int i, int v);
        static Brush V(string a, string b, string c, string d) { var x = new LinearGradientBrush(new GradientStopCollection { G(a, 0), G(b, .5), G(c, .5), G(d, 1) }, 90); x.Freeze(); return x; } static GradientStop G(string c, double at) => new GradientStop((Color)ColorConverter.ConvertFromString(c), at); static readonly Brush Full = V("#D9FFFFFF", "#9FDDFF", "#3FB4F2", "#8FE0FF"), Empty = V("#30FFFFFF", "#18FFFFFF", "#0CFFFFFF", "#26FFFFFF");
        public Osd(AeroContext c)
        {
            _c = c; Title = "Volume"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Focusable = false; IsHitTestVisible = false; AllowsTransparency = true; Background = Brushes.Transparent; Width = 380; Height = 74; WindowStartupLocation = WindowStartupLocation.Manual; FontFamily = new FontFamily("Segoe UI"); UseLayoutRounding = true; AutomationProperties.SetLiveSetting(_text, AutomationLiveSetting.Polite);
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 6, 0) }; for (int i = 0; i < _cells.Length; i++) row.Children.Add(_cells[i] = new Border { Width = 9, Height = 20, CornerRadius = new CornerRadius(2), Margin = new Thickness(1.5, 0, 1.5, 0), BorderThickness = new Thickness(1) }); var d = new DockPanel { Margin = new Thickness(16, 0, 16, 0) }; DockPanel.SetDock(_text, Dock.Right); d.Children.Add(_pic); d.Children.Add(_text); d.Children.Add(row); _pane.Child = d; Content = _pane; _gone.Tick += (s, e) => { _gone.Stop(); Motion.Leave(_pane, 6, Hide); }; SourceInitialized += (s, e) => { var h = new WindowInteropHelper(this).Handle; SetWindowLongW(h, -20, GetWindowLongW(h, -20) | 0x80 | 0x08000000 | 0x20); };
        }
        void Set(int v, bool mute)
        {
            var a = Tint.Parse(_c.Settings.AccentHex); var deep = a.Mix(new Tint(0, 26, 46), .62); byte al = (byte)(Access.Contrast || !_c.Settings.Transparency ? 255 : 214); Color C(Tint t) => Color.FromArgb(al, t.R, t.G, t.B); _pane.CornerRadius = new CornerRadius(8); _pane.BorderThickness = new Thickness(1); _pane.BorderBrush = new SolidColorBrush(Color.FromArgb(190, 255, 255, 255)); _pane.Background = Access.Contrast ? Brushes.Black : new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(deep.Mix(Tint.White, .42)), 0), new GradientStop(C(deep.Mix(Tint.White, .12)), .48), new GradientStop(C(deep), .5), new GradientStop(C(deep.Mix(a, .5)), 1) }, 90);
            int waves = v < 0 || mute ? -1 : v == 0 ? 0 : v < 34 ? 1 : v < 67 ? 2 : 3; _pic.Source = TrayArt.Speaker(waves); _text.Text = v < 0 ? "\u2013" : v.ToString(); AutomationProperties.SetName(_text, v < 0 ? "No sound device" : mute ? "Muted" : "Volume " + v); int on = v <= 0 ? 0 : Math.Max(1, (int)Math.Round(v / 100.0 * _cells.Length)); for (int i = 0; i < _cells.Length; i++) { bool lit = i < on; _cells[i].Background = lit ? Full : Empty; _cells[i].BorderBrush = new SolidColorBrush(Color.FromArgb((byte)(lit ? 200 : 90), 255, 255, 255)); _cells[i].Opacity = mute && lit ? .4 : 1; }
        }
        public void Show(int v, bool mute, double top) { bool was = IsVisible; Set(v, mute); Left = (Screens.All.Width - Width) / 2; Top = top - Height - 26; _gone.Stop(); _gone.Start(); if (was) { _pane.BeginAnimation(OpacityProperty, null); _pane.RenderTransform = null; return; } Show(); Motion.Enter(_pane, 0, 6, 120); }
        /// <summary>For the documentation picture.</summary>
        public static FrameworkElement Picture(AeroContext c) { var o = new Osd(c); o.Set(64, false); o.Content = null; o._pane.Width = 380; o._pane.Height = 74; return o._pane; }
    }
}
