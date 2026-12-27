using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroStart
{
    [DataContract] public sealed class StartData { [DataMember] public List<string> Pinned = new List<string>(); [DataMember] public Dictionary<string, int> Launches = new Dictionary<string, int>(); [DataMember] public bool Initialised; }

    /// <summary>A program, a file, a heading or the "more results" line.</summary>
    public sealed class AppItem : System.ComponentModel.INotifyPropertyChanged
    {
        public string Name { get; set; } public string Id { get; set; } public string Path { get; set; } public string Folder { get; set; } public bool IsFolder { get; set; } public bool More { get; set; } public bool IsHeading { get; set; }
        public double IconSize => IsHeading ? 0 : 28; public string Tip => Path;
        ImageSource _i; bool _asked; public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged; public override string ToString() => Name;
        /// <summary>Icons load the first time a row becomes visible, on a background thread.</summary>
        public ImageSource Icon
        {
            get { if (_i == null && !_asked && !IsHeading) { _asked = true; if (Path != null) _i = ShellImage.ForType(System.IO.Path.GetExtension(Name), IsFolder); else if (Id != null) ShellImage.LoadApp(Id, null, 48, i => Icon = i); } return _i; }
            set { _i = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs("Icon")); }
        }
    }

    static class Shell
    {
        public static List<AppItem> Apps()
        {
            var r = new List<AppItem>(); dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic items = sh.NameSpace("shell:AppsFolder").Items();
            foreach (dynamic i in items) { string n = i.Name, p = i.Path; if (!string.IsNullOrWhiteSpace(n) && !string.IsNullOrEmpty(p) && !p.StartsWith("http", StringComparison.OrdinalIgnoreCase)) r.Add(new AppItem { Name = n, Id = p }); }
            return r.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        public static void Run(string target, string args = "") => ShellImage.Open(target, args);
        [DllImport("user32.dll")] public static extern bool LockWorkStation(); [DllImport("powrprof.dll")] public static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
    }

    public sealed class StartWindow : GlassWindow
    {
        readonly ProductPaths _p; readonly string _file; StartData _d; List<AppItem> _apps = new List<AppItem>(); readonly ListBox _list = new ListBox(); readonly TextBox _q = new TextBox(); readonly Button _all = new Button(); bool _showAll; public bool Pinned; readonly AeroContext _c; FrutigerAero.Search.FileIndex _files; int _run;
        public StartWindow(AeroContext c, bool sample = false)
        {
            _c = c; var p = _p = c.Paths; var s = c.Settings; _file = Path.Combine(p.Data, "start.json"); _d = Json.Load<StartData>(_file) ?? new StartData(); Title = "Aero Start"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Width = 480; Height = 590; WindowStartupLocation = WindowStartupLocation.Manual; SetLook(s); Icon = Art.Icon(p.Icons, "app", 32);
            var g = new Grid(); g.SetResourceReference(Panel.BackgroundProperty, "Wash"); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(292) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _list.ItemTemplate = RowTemplate(); _list.ItemContainerStyle = ItemStyle(); AutomationProperties.SetName(_list, "Programs and files");
            _all.SetResourceReference(StyleProperty, typeof(Button)); _all.HorizontalContentAlignment = HorizontalAlignment.Left; _all.Click += (o, e) => { _showAll = !_showAll; Fill(); }; var left = new DockPanel { Margin = new Thickness(5) }; DockPanel.SetDock(_all, Dock.Bottom); left.Children.Add(_all); left.Children.Add(_list);
            var lp = new Border { CornerRadius = new CornerRadius(6), Margin = new Thickness(9, 9, 6, 4), BorderThickness = new Thickness(1), Child = left }; lp.SetResourceReference(Border.BackgroundProperty, "Panel"); lp.SetResourceReference(Border.BorderBrushProperty, "NavLine"); g.Children.Add(lp);
            var sg = Parts.SearchBox(_q, "Search programs and files", p); sg.Margin = new Thickness(9, 4, 6, 11); Grid.SetRow(sg, 1); g.Children.Add(sg);
            var right = new StackPanel { Margin = new Thickness(4, 12, 12, 0) }; right.Children.Add(new Border { Width = 62, Height = 62, CornerRadius = new CornerRadius(7), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8), BorderThickness = new Thickness(1), BorderBrush = Brushes.White, Background = new LinearGradientBrush(Color.FromArgb(150, 255, 255, 255), Color.FromArgb(50, 255, 255, 255), 90), Padding = new Thickness(4), Child = UserPicture() });
            string prof = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); Place(right, sample ? "Alex" : Environment.UserName, () => ShellImage.Folder(prof)); Place(right, "Documents", () => ShellImage.Folder("shell:Personal")); Place(right, "Pictures", () => ShellImage.Folder("shell:My Pictures")); Place(right, "Music", () => ShellImage.Folder("shell:My Music")); Place(right, "Downloads", () => ShellImage.Folder("shell:Downloads")); Sep(right); Place(right, "This PC", () => ShellImage.Folder("shell:MyComputerFolder")); Place(right, "Network", () => ShellImage.Folder("shell:NetworkPlacesFolder")); Sep(right); Place(right, "Control Panel", () => { Native.PassFocusOn(); Shell.Run(p.AppExe, "/page Control"); }); Place(right, "Personalise", () => { Native.PassFocusOn(); Shell.Run(p.AppExe, "/page Home"); }); Place(right, "Windows Settings", () => Shell.Run("ms-settings:")); Place(right, "Run...", () => Shell.Run("shell:::{2559a1f3-21d7-11d4-bdaf-00c04f60b9f0}")); Grid.SetColumn(right, 1); g.Children.Add(right);
            var power = new Button { Content = "Power  \u25B8", Margin = new Thickness(4, 4, 12, 11), MinHeight = 32 }; var m = new ContextMenu { Placement = PlacementMode.Top, PlacementTarget = power }; void Cmd(string t, Action a) { var i = new MenuItem { Header = t }; i.Click += (o, e) => { Hide(); a(); }; m.Items.Add(i); } Cmd("Lock", () => Shell.LockWorkStation()); Cmd("Sign out", () => Shell.Run("shutdown.exe", "/l")); Cmd("Sleep", () => Shell.SetSuspendState(false, false, false)); Cmd("Restart", () => Shell.Run("shutdown.exe", "/r /t 0")); Cmd("Shut down", () => Shell.Run("shutdown.exe", "/s /hybrid /t 0")); power.Click += (o, e) => m.IsOpen = true; Grid.SetColumn(power, 1); Grid.SetRow(power, 1); g.Children.Add(power);
            Content = g; _q.TextChanged += (o, e) => { if (_q.Text.Length > 0) LoadFiles(); Fill(); }; PreviewKeyDown += Keys; _list.PreviewMouseLeftButtonUp += (o, e) => { if (ItemsControl.ContainerFromElement(_list, (DependencyObject)e.OriginalSource) is ListBoxItem i) Launch((AppItem)i.DataContext); }; _list.PreviewMouseRightButtonUp += (o, e) => { if (ItemsControl.ContainerFromElement(_list, (DependencyObject)e.OriginalSource) is ListBoxItem i) RowMenu((AppItem)i.DataContext); };
            Deactivated += (o, e) => { if (!Pinned && !m.IsOpen && !_menu) Hide(); };
            IsVisibleChanged += (o, e) => { _rest.Stop(); if (!IsVisible) _rest.Start(); }; _rest.Tick += (o, e) => { if (_service != null && _service.Building) return; _rest.Stop(); if (_service == null) return; _files = null; _service.Dispose(); _service = null; System.Runtime.GCSettings.LargeObjectHeapCompactionMode = System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce; GC.Collect(); }; // the menu stays ready, the file index does not stay in memory
            c.SettingsChanged += () => { if (!_c.Settings.AeroStart && !IsVisible) Application.Current.Shutdown(); else Fill(); }; Fill(); if (!sample) LoadApps();
        }
        readonly DispatcherTimer _rest = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) }; DateTime _appsAt;
        /// <summary>Reads the installed programs again when the list is older than a minute. The menu opens with the list it has.</summary>
        void LoadApps()
        {
            if (DateTime.UtcNow - _appsAt < TimeSpan.FromMinutes(1)) return; _appsAt = DateTime.UtcNow; var t = new Thread(() => { List<AppItem> a; try { a = Shell.Apps(); } catch (Exception e) when (e is COMException || e is InvalidCastException) { return; } Dispatcher.BeginInvoke(new Action(() => { if (a.Select(x => x.Id + x.Name).SequenceEqual(_apps.Select(x => x.Id + x.Name))) return; _apps = a; Seed(); Fill(); })); }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        /// <summary>Our own Notepad is not listed next to the Notepad of Windows when it opens in its place anyway.</summary>
        IEnumerable<AppItem> Listed { get { var active = new HashSet<string>(_apps.Select(a => StandIns.Path(_c.Settings, _p, a.Id)).Where(x => x != null).Select(Path.GetFileName), StringComparer.OrdinalIgnoreCase); return _apps.Where(a => !(StandIns.Ours(a.Id) is StandIns.Rule r && r.Args == null && active.Contains(r.Exe))); } }
        static UIElement UserPicture() { return new Image { Source = Art.Icon(new ProductPaths().Icons, "user_folder", 64) }; }
        void Seed()
        {
            if (_d.Initialised || _apps.Count == 0) return; foreach (var k in new[] { "Microsoft.Windows.Explorer", "MSEdge", "Microsoft.WindowsNotepad_", "Microsoft.WindowsCalculator_", "Microsoft.Paint_", "Microsoft.Windows.Photos_", "Microsoft.WindowsTerminal_", "windows.immersivecontrolpanel_" }) { var a = _apps.FirstOrDefault(x => x.Id.StartsWith(k, StringComparison.OrdinalIgnoreCase)); if (a != null) _d.Pinned.Add(a.Id); }
            _d.Initialised = true; Json.Save(_file, _d);
        }
        void Fill()
        {
            var q = _q.Text.Trim(); int run = ++_run; IEnumerable<AppItem> r;
            if (q.Length > 0) r = Listed.Where(a => a.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderByDescending(a => a.Name.StartsWith(q, StringComparison.CurrentCultureIgnoreCase)).ThenByDescending(a => Count(a.Id)).ThenBy(a => a.Name); else if (_showAll) r = Listed; else { var pin = _d.Pinned.Select(id => _apps.FirstOrDefault(a => a.Id == id)).Where(a => a != null).ToList(); r = pin.Concat(_apps.Where(a => Count(a.Id) > 0 && !pin.Contains(a)).OrderByDescending(a => Count(a.Id)).Take(Math.Max(0, 11 - pin.Count))); }
            var l = r.ToList(); _all.Content = _showAll ? "\u25C2  Back" : "All programs  \u25B8"; _all.Visibility = q.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
            if (q.Length < 2 || _files == null) { Show(l, q.Length > 0); return; }
            var files = _files; System.Threading.Tasks.Task.Run(() => files.Search(FrutigerAero.Search.Query.Parse(q), 8)).ContinueWith(t => // the list is replaced once, so nothing jumps
            {
                if (run != _run) return; if (t.Status != System.Threading.Tasks.TaskStatus.RanToCompletion) { Show(l, true); return; } var f = t.Result; var o = new List<AppItem>(); int keep = f.Total == 0 ? l.Count : Math.Min(l.Count, 5);
                if (l.Count > 0) { o.Add(new AppItem { Name = "Programs (" + l.Count + ")", IsHeading = true }); o.AddRange(l.Take(keep)); }
                if (f.Total > 0) { o.Add(new AppItem { Name = "Files and folders (" + f.Total.ToString("N0") + ")", IsHeading = true }); o.AddRange(f.Hits.Take(8 + 5 - keep).Select(h => new AppItem { Name = h.Name, Path = h.FullPath, Folder = h.Folder, IsFolder = h.IsFolder })); o.Add(new AppItem { Name = "See all results in Aero Search", More = true, Icon = Art.Icon(_p.Icons, "search", 48) }); }
                Show(o, true);
            }, System.Threading.Tasks.TaskScheduler.FromCurrentSynchronizationContext());
        }
        void Show(List<AppItem> l, bool select) { _list.ItemsSource = l; int first = l.FindIndex(a => !a.IsHeading); if (l.Count > 0) { _list.SelectedIndex = select ? first : -1; _list.ScrollIntoView(l[0]); } }
        /// <summary>Uses the index Aero Search keeps. Aero Start only reads it, and makes a new one when it is old.</summary>
        void LoadFiles()
        {
            if (!_c.Settings.SearchFilesInStart) { _files = null; return; }
            if (_service != null) return; var v = _service = new FrutigerAero.Search.SearchService(_p, _c.Settings, _c.Engine.Log); v.Changed += () => { if (v.Index == _files) return; Dispatcher.BeginInvoke(new Action(() => { if (v != _service) return; bool first = _files == null; _files = v.Index ?? _files; if (first && _q.Text.Length > 1) Fill(); })); }; v.Start(TimeSpan.FromHours(4), false);
        }
        FrutigerAero.Search.SearchService _service; int Count(string id) => _d.Launches.TryGetValue(id, out var n) ? n : 0;
        void Launch(AppItem a, bool windows = false)
        {
            if (a == null || a.IsHeading) return; Hide(); if (a.Path != null) { Shell.Run(a.Path); return; } if (a.More) { Companion.Open(_p, Companion.Search, "/find \"" + _q.Text.Trim().Replace("\"", "") + "\""); return; }
            _d.Launches[a.Id] = Count(a.Id) + 1; Json.Save(_file, _d); var own = windows ? null : StandIns.Path(_c.Settings, _p, a.Id); if (own != null) { Native.PassFocusOn(); Shell.Run(own, StandIns.Args(a.Id)); } else Shell.Run("explorer.exe", "\"shell:AppsFolder\\" + a.Id + "\""); }
        void RowMenu(AppItem a)
        {
            if (a.IsHeading || a.More) return; var m = new ContextMenu(); Parts.Item(m, "Open", () => Launch(a)).FontWeight = FontWeights.SemiBold;
            if (a.Path != null) { Parts.Item(m, "Open folder", () => { Hide(); ShellImage.Reveal(a.Path); }); }
            else { if (StandIns.Path(_c.Settings, _p, a.Id) != null) Parts.Item(m, "Open the Windows version", () => Launch(a, true)); bool on = _d.Pinned.Contains(a.Id); Parts.Item(m, on ? "Unpin from Aero Start" : "Pin to Aero Start", () => { if (on) _d.Pinned.Remove(a.Id); else _d.Pinned.Add(a.Id); Json.Save(_file, _d); Fill(); }); }
            m.Closed += (o, e) => _menu = false; _menu = true; m.IsOpen = true;
        }
        bool _menu;
        void Keys(object o, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { if (_q.Text.Length > 0) _q.Clear(); else Hide(); e.Handled = true; }
            else if (e.Key == Key.Enter && (_q.IsKeyboardFocused || _list.IsKeyboardFocusWithin)) { Launch(_list.SelectedItem as AppItem); e.Handled = true; }
            else if ((e.Key == Key.Down || e.Key == Key.Up) && _q.IsKeyboardFocused && _list.Items.Count > 0) { int n = _list.Items.Count, d = e.Key == Key.Down ? 1 : -1, i = _list.SelectedIndex; do i = (i + d + n) % n; while (((AppItem)_list.Items[i]).IsHeading); _list.SelectedIndex = i; _list.ScrollIntoView(_list.SelectedItem); e.Handled = true; }
        }
        static DataTemplate RowTemplate() { var sp = new FrameworkElementFactory(typeof(StackPanel)); sp.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal); var im = new FrameworkElementFactory(typeof(Image)); im.SetBinding(WidthProperty, new Binding("IconSize")); im.SetBinding(HeightProperty, new Binding("IconSize")); im.SetBinding(Image.SourceProperty, new Binding("Icon")); sp.AppendChild(im); var t = new FrameworkElementFactory(typeof(TextBlock)); t.SetValue(MarginProperty, new Thickness(10, 0, 0, 0)); t.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center); t.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap); t.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis); t.SetValue(MaxWidthProperty, 205.0); t.SetBinding(TextBlock.TextProperty, new Binding("Name")); sp.AppendChild(t); return new DataTemplate { VisualTree = sp }; }
        static Style ItemStyle()
        {
            var s = new Style(typeof(ListBoxItem), (Style)Application.Current.FindResource(typeof(ListBoxItem))); s.Setters.Add(new Setter(AutomationProperties.NameProperty, new Binding("Name"))); s.Setters.Add(new Setter(ToolTipProperty, new Binding("Tip")));
            var h = new DataTrigger { Binding = new Binding("IsHeading"), Value = true }; h.Setters.Add(new Setter(IsHitTestVisibleProperty, false)); h.Setters.Add(new Setter(FocusableProperty, false)); h.Setters.Add(new Setter(ForegroundProperty, new DynamicResourceExtension("Heading"))); h.Setters.Add(new Setter(MarginProperty, new Thickness(-10, 2, 0, 0))); s.Triggers.Add(h); return s;
        }
        void Place(Panel p, string t, Action a) { var b = new RadioButton { Content = new TextBlock { Text = t, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis }, Style = (Style)Application.Current.FindResource("Nav") }; AutomationProperties.SetName(b, t); b.Click += (o, e) => { b.IsChecked = false; Hide(); a(); }; b.MinHeight = 30; p.Children.Add(b); }
        static void Sep(Panel p) { var b = new Border { Height = 1, Margin = new Thickness(6, 4, 6, 4), Opacity = .6 }; b.SetResourceReference(Border.BackgroundProperty, "NavLine"); p.Children.Add(b); }

        public void Toggle()
        {
            if (IsVisible) { Hide(); return; } LoadApps(); _q.Clear(); _showAll = false; Fill(); var wa = Screens.Work; bool bar = _c.Settings.AeroTaskbar && Companion.IsRunning(Companion.Taskbar), left = bar ? _c.Settings.TaskbarAlign != Choice.Center : Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\" + Planner.Advanced, "TaskbarAl", 1) is int i && i == 0;
            double high = Math.Min(622, wa.Height - 20); int gap = bar ? 2 : 10; Screens.Place(this, new Rect(left ? wa.Left + gap : wa.Left + (wa.Width - 480) / 2, wa.Bottom - high - gap, 480, high)); // the orb sits right below
            Motion.Enter((FrameworkElement)Content, 0, 14); Show(); if (!AeroApp.Quiet) Activate(); _q.Focus(); Keyboard.Focus(_q);
        }

        /// <summary>Documentation picture with made-up content: no programs, files or names of this computer.</summary>
        public static void RenderTo(AeroContext c, string file)
        {
            var w = new StartWindow(c, true); AppItem I(string name, string icon) => new AppItem { Name = name, Id = icon, Icon = ShellImage.Themed(icon, 64) }; w._list.ItemsSource = new[] { I("File Explorer", "folder"), I("Browser", "edge"), I("Mail", "mail"), I("Notepad", "notepad"), I("Calculator", "calculator"), I("Paint", "paint"), I("Terminal", "terminal"), I("Store", "store"), I("Media Player", "mediaplayer") };
            var r = (FrameworkElement)w.Content; w.Content = null; r.Width = 480; r.Height = 590; r.Margin = new Thickness(40); var pane = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = Brushes.White, Margin = new Thickness(40), Child = r }; r.Margin = new Thickness(0); pane.SetResourceReference(Border.BackgroundProperty, "Solid");
            var wall = new ImageBrush(Art.Thumb(Path.Combine(c.Paths.Wallpapers, c.Settings.Wallpaper), 1920)) { Stretch = Stretch.UniformToFill }; AeroApp.Render(pane, 562, 672, file, wall); Application.Current.Shutdown();
        }
    }

    static class Program
    {
        [STAThread]
        static int Main(string[] args) => AeroApp.Run(Companion.Start, "Aero Start", args, c =>
        {
            int shot = Array.IndexOf(args, "/render"); if (shot >= 0) { StartWindow.RenderTo(c, args[shot + 1]); return a => { }; }
            var w = new StartWindow(c) { Pinned = args.Contains("--stay") }; if (!c.Settings.AeroStart) c.ExitWhenIdle(w, TimeSpan.FromMinutes(3)); return a => { if (!a.Contains("--ready")) w.Toggle(); };
        });
    }
}
