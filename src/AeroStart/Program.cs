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

    public sealed class AppItem : System.ComponentModel.INotifyPropertyChanged
    {
        public string Name { get; set; } public string Id { get; set; } ImageSource _i; bool _asked; public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged; public override string ToString() => Name;
        /// <summary>Icons load the first time a row becomes visible, on a background thread.</summary>
        public ImageSource Icon { get { if (_i == null && !_asked) { _asked = true; Shell.LoadIcon(this); } return _i; } set { _i = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs("Icon")); } }
    }

    static class Shell
    {
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE s, int flags, out IntPtr hbm); }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string p, IntPtr bc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory f);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h); [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, WB; public short Planes, Bpp; public IntPtr Bits; } [DllImport("gdi32.dll")] static extern int GetObjectW(IntPtr h, int n, out BITMAP b);
        static readonly System.Collections.Concurrent.BlockingCollection<AppItem> Queue = new System.Collections.Concurrent.BlockingCollection<AppItem>();
        static Shell() { var t = new Thread(() => { foreach (var a in Queue.GetConsumingEnumerable()) { var i = Image(a.Id); if (i != null) Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => a.Icon = i)); } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start(); }
        public static void LoadIcon(AppItem a) => Queue.Add(a);
        static ImageSource Image(string id)
        {
            var g = typeof(IShellItemImageFactory).GUID; if (SHCreateItemFromParsingName(@"shell:AppsFolder\" + id, IntPtr.Zero, ref g, out var f) != 0) return null;
            try
            {
                if (f.GetImage(new SIZE { W = 48, H = 48 }, 4, out var h) != 0) return null;
                try { if (GetObjectW(h, Marshal.SizeOf(typeof(BITMAP)), out var b) == 0 || b.Bpp != 32 || b.Bits == IntPtr.Zero) return null; int st = b.W * 4; var px = new byte[st * b.H]; for (int y = 0; y < b.H; y++) Marshal.Copy(b.Bits + (b.H - 1 - y) * st, px, y * st, st); var s = BitmapSource.Create(b.W, b.H, 96, 96, PixelFormats.Pbgra32, null, px, st); s.Freeze(); return s; }
                finally { DeleteObject(h); }
            }
            finally { Marshal.ReleaseComObject(f); }
        }
        public static List<AppItem> Apps()
        {
            var r = new List<AppItem>(); dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic items = sh.NameSpace("shell:AppsFolder").Items();
            foreach (dynamic i in items) { string n = i.Name, p = i.Path; if (!string.IsNullOrWhiteSpace(n) && !string.IsNullOrEmpty(p) && !p.StartsWith("http", StringComparison.OrdinalIgnoreCase)) r.Add(new AppItem { Name = n, Id = p }); }
            return r.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        public static void Run(string target, string args = "") { try { Process.Start(new ProcessStartInfo(target, args) { UseShellExecute = true })?.Dispose(); } catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is FileNotFoundException) { MessageBox.Show("This could not be opened: " + e.Message, "Aero Start"); } }
        [DllImport("user32.dll")] public static extern bool LockWorkStation(); [DllImport("powrprof.dll")] public static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
    }

    public sealed class StartWindow : GlassWindow
    {
        readonly ProductPaths _p; readonly string _file; StartData _d; List<AppItem> _apps = new List<AppItem>(); readonly ListBox _list = new ListBox(); readonly TextBox _q = new TextBox(); readonly TextBlock _hint = new TextBlock { Text = "Search programs", IsHitTestVisible = false, Margin = new Thickness(34, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontStyle = FontStyles.Italic }; readonly Button _all = new Button(); bool _showAll; readonly DispatcherTimer _idle = new DispatcherTimer { Interval = TimeSpan.FromMinutes(3) }; public bool Pinned;
        public StartWindow(ProductPaths p, Settings s)
        {
            _p = p; _file = Path.Combine(p.Data, "start.json"); _d = Json.Load<StartData>(_file) ?? new StartData(); Title = "Aero Start"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; Width = 480; Height = 590; WindowStartupLocation = WindowStartupLocation.Manual; SetLook(s); Icon = Art.Icon(p.Icons, "app", 32);
            var g = new Grid(); g.SetResourceReference(Panel.BackgroundProperty, "Wash"); g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(292) }); g.ColumnDefinitions.Add(new ColumnDefinition()); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _list.BorderThickness = new Thickness(0); _list.Background = Brushes.Transparent; _list.ItemTemplate = RowTemplate(); _list.ItemContainerStyle = ItemStyle(); ScrollViewer.SetHorizontalScrollBarVisibility(_list, ScrollBarVisibility.Disabled); VirtualizingPanel.SetVirtualizationMode(_list, VirtualizationMode.Recycling); AutomationProperties.SetName(_list, "Programs");
            _all.SetResourceReference(StyleProperty, typeof(Button)); _all.HorizontalContentAlignment = HorizontalAlignment.Left; _all.Click += (o, e) => { _showAll = !_showAll; Fill(); }; var left = new DockPanel { Margin = new Thickness(5) }; DockPanel.SetDock(_all, Dock.Bottom); left.Children.Add(_all); left.Children.Add(_list);
            var lp = new Border { CornerRadius = new CornerRadius(6), Margin = new Thickness(9, 9, 6, 4), BorderThickness = new Thickness(1), Child = left }; lp.SetResourceReference(Border.BackgroundProperty, "Panel"); lp.SetResourceReference(Border.BorderBrushProperty, "NavLine"); g.Children.Add(lp);
            _hint.SetResourceReference(TextBlock.ForegroundProperty, "TextSoft"); var sg = new Grid { Margin = new Thickness(9, 4, 6, 11) }; _q.Padding = new Thickness(30, 7, 6, 7); AutomationProperties.SetName(_q, "Search programs"); sg.Children.Add(_q); sg.Children.Add(new Image { Source = Art.Icon(p.Icons, "search", 32), Width = 18, Height = 18, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(9, 0, 0, 0), IsHitTestVisible = false }); sg.Children.Add(_hint); Grid.SetRow(sg, 1); g.Children.Add(sg);
            var right = new StackPanel { Margin = new Thickness(4, 12, 12, 0) }; right.Children.Add(new Border { Width = 62, Height = 62, CornerRadius = new CornerRadius(7), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 8), BorderThickness = new Thickness(1), BorderBrush = Brushes.White, Background = new LinearGradientBrush(Color.FromArgb(150, 255, 255, 255), Color.FromArgb(50, 255, 255, 255), 90), Padding = new Thickness(4), Child = UserPicture() });
            string prof = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); Place(right, Environment.UserName, () => Shell.Run(prof)); Place(right, "Documents", () => Shell.Run("shell:Personal")); Place(right, "Pictures", () => Shell.Run("shell:My Pictures")); Place(right, "Music", () => Shell.Run("shell:My Music")); Place(right, "Downloads", () => Shell.Run("shell:Downloads")); Sep(right); Place(right, "This PC", () => Shell.Run("shell:MyComputerFolder")); Place(right, "Network", () => Shell.Run("shell:NetworkPlacesFolder")); Sep(right); Place(right, "Control Panel", () => Shell.Run("control.exe")); Place(right, "Settings", () => Shell.Run("ms-settings:")); Place(right, "Appearance", () => Shell.Run(p.AppExe)); Place(right, "Run...", () => Shell.Run("shell:::{2559a1f3-21d7-11d4-bdaf-00c04f60b9f0}")); Grid.SetColumn(right, 1); g.Children.Add(right);
            var power = new Button { Content = "Power  \u25B8", Margin = new Thickness(4, 4, 12, 11), MinHeight = 32 }; var m = new ContextMenu { Placement = PlacementMode.Top, PlacementTarget = power }; void Cmd(string t, Action a) { var i = new MenuItem { Header = t }; i.Click += (o, e) => { Hide(); a(); }; m.Items.Add(i); } Cmd("Lock", () => Shell.LockWorkStation()); Cmd("Sign out", () => Shell.Run("shutdown.exe", "/l")); Cmd("Sleep", () => Shell.SetSuspendState(false, false, false)); Cmd("Restart", () => Shell.Run("shutdown.exe", "/r /t 0")); Cmd("Shut down", () => Shell.Run("shutdown.exe", "/s /hybrid /t 0")); power.Click += (o, e) => m.IsOpen = true; Grid.SetColumn(power, 1); Grid.SetRow(power, 1); g.Children.Add(power);
            Content = g; _q.TextChanged += (o, e) => Fill(); PreviewKeyDown += Keys; _list.PreviewMouseLeftButtonUp += (o, e) => { if (ItemsControl.ContainerFromElement(_list, (DependencyObject)e.OriginalSource) is ListBoxItem i) Launch((AppItem)i.DataContext); }; _list.PreviewMouseRightButtonUp += (o, e) => { if (ItemsControl.ContainerFromElement(_list, (DependencyObject)e.OriginalSource) is ListBoxItem i) PinMenu((AppItem)i.DataContext); };
            Deactivated += (o, e) => { if (!Pinned && !m.IsOpen) Hide(); }; IsVisibleChanged += (o, e) => { if (IsVisible) _idle.Stop(); else _idle.Start(); }; _idle.Tick += (o, e) => Application.Current.Shutdown(); // nothing stays resident once the menu has not been used for a while
            Fill(); var t = new Thread(() => { List<AppItem> a; try { a = Shell.Apps(); } catch (Exception e) when (e is COMException || e is InvalidCastException) { return; } Dispatcher.BeginInvoke(new Action(() => { _apps = a; Seed(); Fill(); })); }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        static UIElement UserPicture() { return new Image { Source = Art.Icon(new ProductPaths().Icons, "user_folder", 64) }; }
        void Seed()
        {
            if (_d.Initialised || _apps.Count == 0) return; foreach (var k in new[] { "Microsoft.Windows.Explorer", "MSEdge", "Microsoft.WindowsNotepad_", "Microsoft.WindowsCalculator_", "Microsoft.Paint_", "Microsoft.Windows.Photos_", "Microsoft.WindowsTerminal_", "windows.immersivecontrolpanel_" }) { var a = _apps.FirstOrDefault(x => x.Id.StartsWith(k, StringComparison.OrdinalIgnoreCase)); if (a != null) _d.Pinned.Add(a.Id); }
            _d.Initialised = true; Json.Save(_file, _d);
        }
        void Fill()
        {
            var q = _q.Text.Trim(); _hint.Visibility = q.Length == 0 ? Visibility.Visible : Visibility.Collapsed; IEnumerable<AppItem> r;
            if (q.Length > 0) r = _apps.Where(a => a.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).OrderByDescending(a => a.Name.StartsWith(q, StringComparison.CurrentCultureIgnoreCase)).ThenByDescending(a => Count(a.Id)).ThenBy(a => a.Name); else if (_showAll) r = _apps; else { var pin = _d.Pinned.Select(id => _apps.FirstOrDefault(a => a.Id == id)).Where(a => a != null).ToList(); r = pin.Concat(_apps.Where(a => Count(a.Id) > 0 && !pin.Contains(a)).OrderByDescending(a => Count(a.Id)).Take(Math.Max(0, 11 - pin.Count))); }
            var l = r.ToList(); _list.ItemsSource = l; if (l.Count > 0) { _list.SelectedIndex = q.Length > 0 ? 0 : -1; _list.ScrollIntoView(l[0]); } _all.Content = _showAll ? "\u25C2  Back" : "All programs  \u25B8"; _all.Visibility = q.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        int Count(string id) => _d.Launches.TryGetValue(id, out var n) ? n : 0;
        void Launch(AppItem a) { if (a == null) return; Hide(); _d.Launches[a.Id] = Count(a.Id) + 1; Json.Save(_file, _d); Shell.Run("explorer.exe", "\"shell:AppsFolder\\" + a.Id + "\""); }
        void PinMenu(AppItem a) { var m = new ContextMenu(); bool on = _d.Pinned.Contains(a.Id); var i = new MenuItem { Header = on ? "Unpin from Aero Start" : "Pin to Aero Start" }; i.Click += (o, e) => { if (on) _d.Pinned.Remove(a.Id); else _d.Pinned.Add(a.Id); Json.Save(_file, _d); Fill(); }; m.Items.Add(i); m.IsOpen = true; }
        void Keys(object o, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) { if (_q.Text.Length > 0) _q.Clear(); else Hide(); e.Handled = true; }
            else if (e.Key == Key.Enter && (_q.IsKeyboardFocused || _list.IsKeyboardFocusWithin)) { Launch(_list.SelectedItem as AppItem); e.Handled = true; }
            else if ((e.Key == Key.Down || e.Key == Key.Up) && _q.IsKeyboardFocused && _list.Items.Count > 0) { int n = _list.Items.Count, i = _list.SelectedIndex + (e.Key == Key.Down ? 1 : -1); _list.SelectedIndex = (i + n) % n; _list.ScrollIntoView(_list.SelectedItem); e.Handled = true; }
        }
        static DataTemplate RowTemplate() { var sp = new FrameworkElementFactory(typeof(StackPanel)); sp.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal); var im = new FrameworkElementFactory(typeof(Image)); im.SetValue(WidthProperty, 28.0); im.SetValue(HeightProperty, 28.0); im.SetBinding(Image.SourceProperty, new Binding("Icon")); sp.AppendChild(im); var t = new FrameworkElementFactory(typeof(TextBlock)); t.SetValue(MarginProperty, new Thickness(10, 0, 0, 0)); t.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center); t.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap); t.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis); t.SetValue(MaxWidthProperty, 205.0); t.SetBinding(TextBlock.TextProperty, new Binding("Name")); sp.AppendChild(t); return new DataTemplate { VisualTree = sp }; }
        static Style ItemStyle()
        {
            var s = new Style(typeof(ListBoxItem)); s.Setters.Add(new Setter(FocusVisualStyleProperty, null)); s.Setters.Add(new Setter(AutomationProperties.NameProperty, new Binding("Name"))); var b = new FrameworkElementFactory(typeof(Border), "b"); b.SetValue(Border.CornerRadiusProperty, new CornerRadius(5)); b.SetValue(Border.PaddingProperty, new Thickness(6, 4, 6, 4)); b.SetValue(Border.BorderThicknessProperty, new Thickness(1)); b.SetValue(Border.BorderBrushProperty, Brushes.Transparent); b.SetValue(Border.BackgroundProperty, Brushes.Transparent); b.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            var ct = new ControlTemplate(typeof(ListBoxItem)) { VisualTree = b }; foreach (var pr in new[] { IsMouseOverProperty, ListBoxItem.IsSelectedProperty }) { var tr = new Trigger { Property = pr, Value = true }; tr.Setters.Add(new Setter(Border.BackgroundProperty, new DynamicResourceExtension("NavSel"), "b")); tr.Setters.Add(new Setter(Border.BorderBrushProperty, new DynamicResourceExtension("NavLine"), "b")); ct.Triggers.Add(tr); } s.Setters.Add(new Setter(TemplateProperty, ct)); return s;
        }
        void Place(Panel p, string t, Action a) { var b = new RadioButton { Content = new TextBlock { Text = t, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis }, Style = (Style)Application.Current.FindResource("Nav") }; AutomationProperties.SetName(b, t); b.Click += (o, e) => { b.IsChecked = false; Hide(); a(); }; b.MinHeight = 30; p.Children.Add(b); }
        static void Sep(Panel p) { var b = new Border { Height = 1, Margin = new Thickness(6, 4, 6, 4), Opacity = .6 }; b.SetResourceReference(Border.BackgroundProperty, "NavLine"); p.Children.Add(b); }

        public void Toggle()
        {
            if (IsVisible) { Hide(); return; } _q.Clear(); _showAll = false; Fill(); var wa = SystemParameters.WorkArea; bool left = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\" + Planner.Advanced, "TaskbarAl", 1) is int i && i == 0;
            Height = Math.Min(622, wa.Height - 20); Left = left ? wa.Left + 10 : wa.Left + (wa.Width - Width) / 2; Top = wa.Bottom - Height - 10; Show(); Activate(); _q.Focus(); Keyboard.Focus(_q);
        }
    }

    static class Program
    {
        [STAThread] static int Main(string[] a)
        {
            using (var m = new Mutex(true, @"Local\FrutigerAero.Start", out var first)) using (var ev = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\FrutigerAero.Start.Toggle")) using (var quit = new EventWaitHandle(false, EventResetMode.AutoReset, AgentControl.StartExitEvent))
            {
                if (!first) { ev.Set(); return 0; }
                var e = ThemeEngine.CreateDefault(); var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown }; app.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("/AeroStart;component/Theme.xaml", UriKind.Relative) });
                app.DispatcherUnhandledException += (s, x) => { e.Log.Error("Aero Start", x.Exception); x.Handled = true; app.Shutdown(); }; var w = new StartWindow(e.Paths, e.LoadSettings()) { Pinned = a.Contains("--stay") }; ThreadPool.RegisterWaitForSingleObject(ev, (o, t) => app.Dispatcher.BeginInvoke(new Action(w.Toggle)), null, -1, false); ThreadPool.RegisterWaitForSingleObject(quit, (o, t) => app.Dispatcher.BeginInvoke(new Action(() => app.Shutdown())), null, -1, true); w.Toggle(); return app.Run();
            }
        }
    }
}
