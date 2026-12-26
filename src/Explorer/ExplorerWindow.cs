using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using FrutigerAero.Ui;

namespace FrutigerAero.Explorer
{
    public sealed class ExplorerWindow : GlassWindow
    {
        sealed class Tab { public FolderPane Pane; public RadioButton Button; public TextBlock Title; public Image Icon; }
        readonly AeroContext _c; readonly List<Tab> _tabs = new List<Tab>(); Tab _now; static ResourceDictionary _art => Chrome.Art;
        readonly Button _back, _forward, _recent, _refresh; readonly StackPanel _crumbs = new StackPanel { Orientation = Orientation.Horizontal }; readonly TextBox _edit = new TextBox { Visibility = Visibility.Collapsed, BorderThickness = new Thickness(0), Background = Brushes.Transparent, VerticalContentAlignment = VerticalAlignment.Center, FontSize = 13 };
        readonly TextBox _find = new TextBox(); readonly Image _place = new Image { Width = 18, Height = 18, Margin = new Thickness(7, 0, 3, 0) }; readonly StackPanel _strip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 0), Visibility = Visibility.Collapsed };
        readonly Grid _panes = new Grid(), _nav; readonly Border _details = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Height = 66 }; readonly Image _picture = new Image { Width = 52, Height = 52, Margin = new Thickness(12, 0, 12, 0) }; readonly TextBlock _title = new TextBlock { FontSize = 14.5, TextTrimming = TextTrimming.CharacterEllipsis }, _kind = new TextBlock { Margin = new Thickness(0, 2, 0, 0) }; readonly WrapPanel _facts = new WrapPanel { VerticalAlignment = VerticalAlignment.Center };
        readonly DispatcherTimer _calm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(90) }, _typing = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
        static readonly Brush Ink = Chrome.Ink, Soft = Chrome.Soft; static Brush Fixed(string c) => Chrome.Solid(c);

        public ExplorerWindow(AeroContext c, string start, string select)
        {
            _c = c; Title = "File Explorer"; HideTitle = true; Width = 1080; Height = 700; MinWidth = 520; MinHeight = 320; WindowStartupLocation = WindowStartupLocation.CenterScreen; GlassTop = 82; Restore(); SetLook(c.Settings);
            _back = Chrome.Orb(Chrome.Back, "Back (Alt+Left)", () => _now?.Pane.GoBack()); _forward = Chrome.Orb(Chrome.Forward, "Forward (Alt+Right)", () => _now?.Pane.GoForward()); _forward.Margin = new Thickness(3, 0, 0, 0);
            _recent = Chrome.Small(Chrome.Down, "Recent places", History); _refresh = Chrome.Small(Chrome.Refresh, "Refresh (F5)", () => _now?.Pane.Reload());

            // ---- the glass strip: back, forward, address, search ----
            _nav = new Grid { Height = 42, Margin = new Thickness(8, 0, 8, 0) }; foreach (var w in new[] { GridLength.Auto, GridLength.Auto, new GridLength(3.2, GridUnitType.Star), new GridLength(1, GridUnitType.Star) }) _nav.ColumnDefinitions.Add(new ColumnDefinition { Width = w }); _nav.ColumnDefinitions[3].MinWidth = 150; _nav.ColumnDefinitions[3].MaxWidth = 280;
            Put(new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { _back, _forward } }, 0); Put(_recent, 1);
            var address = new Grid(); address.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); address.ColumnDefinitions.Add(new ColumnDefinition()); address.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); address.Children.Add(_place);
            var empty = new Border { Background = Brushes.Transparent, Cursor = Cursors.IBeam, ToolTip = "Click to type an address (Ctrl+L)" }; empty.MouseLeftButtonDown += (s, e) => { EditAddress(); e.Handled = true; }; Grid.SetColumn(empty, 1); address.Children.Add(empty);
            var scroll = new Border { ClipToBounds = true, HorizontalAlignment = HorizontalAlignment.Left, Child = _crumbs }; Grid.SetColumn(scroll, 1); address.Children.Add(scroll); Grid.SetColumn(_edit, 1); address.Children.Add(_edit); _refresh.Width = 28; Grid.SetColumn(_refresh, 2); address.Children.Add(_refresh);
            Put(Chrome.Field(address, new Thickness(2, 0, 8, 0)), 2); AutomationProperties.SetName(_edit, "Address"); _edit.LostKeyboardFocus += (s, e) => EndEdit(); _edit.KeyDown += (s, e) => { if (e.Key == Key.Enter) { var t = _edit.Text; EndEdit(); GoTo(t); e.Handled = true; } else if (e.Key == Key.Escape) { EndEdit(); _now?.Pane.FocusView(); e.Handled = true; } };
            Put(Chrome.Field(Chrome.Search(_find, "Search this folder", c.Paths), new Thickness(0)), 3);
            _find.ToolTip = "Names in this folder and below. Ctrl+Enter opens Aero Search, which finds names on the whole PC at once."; _find.TextChanged += (s, e) => { _typing.Stop(); if (_find.Text.Trim().Length > 0 || _where != null) _typing.Start(); }; _typing.Tick += (s, e) => { _typing.Stop(); Find(); };
            _find.KeyDown += (s, e) => { if (e.Key == Key.Enter) { _typing.Stop(); if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) Companion.Open(_c.Paths, Companion.Search, "/in \"" + (_where?.File ?? _now?.Pane.Current?.File ?? "") + ".\""); else Find(); e.Handled = true; } else if (e.Key == Key.Escape) { _find.Text = ""; Find(); _now?.Pane.FocusView(); e.Handled = true; } };

            // ---- details of what is selected ----
            var d = new Grid(); d.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); d.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 160 }); d.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2.2, GridUnitType.Star) }); _title.Foreground = Ink; _kind.Foreground = Soft; d.Children.Add(_picture); var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { _title, _kind } }; Grid.SetColumn(names, 1); d.Children.Add(names); Grid.SetColumn(_facts, 2); d.Children.Add(_facts); _details.Child = d; _details.Background = (Brush)_art["DetailsGlass"]; _details.BorderBrush = Fixed("#A9BFD6");
            var root = new DockPanel(); var top = new StackPanel { Children = { _nav, _strip } }; top.Background = (Brush)_art["StripGlass"]; DockPanel.SetDock(top, Dock.Top); root.Children.Add(top); DockPanel.SetDock(_details, Dock.Bottom); root.Children.Add(_details); _panes.Background = Brushes.White; root.Children.Add(_panes); Content = root;
            top.SizeChanged += (s, e) => { GlassTop = top.ActualHeight; RefreshGlass(); };

            _calm.Tick += (s, e) => { _calm.Stop(); Describe(); }; PreviewKeyDown += Keys; ComponentDispatcher.ThreadFilterMessage += Filter; Closed += (s, e) => { ComponentDispatcher.ThreadFilterMessage -= Filter; _calm.Stop(); _typing.Stop(); }; Closing += (s, e) => Remember();
            AddTab(Place.From(start) ?? Place.From(Home), select);
        }
        public const string Home = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}"; // This PC
        void Put(UIElement e, int col) { Grid.SetColumn(e, col); _nav.Children.Add(e); }

        // ---- tabs ----
        public void AddTab(Place p, string select = null)
        {
            var t = new Tab { Pane = new FolderPane(p, select), Title = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 150, VerticalAlignment = VerticalAlignment.Center }, Icon = new Image { Width = 16, Height = 16, Margin = new Thickness(0, 0, 6, 0) } }; t.Title.Text = p?.Name;
            var x = new Button { Style = (Style)_art["Crumb"], Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L7,7 M7,0 L0,7"), Stroke = Soft, StrokeThickness = 1.6 }, Margin = new Thickness(6, 0, 0, 0), Height = 18, ToolTip = "Close tab (Ctrl+W)", Focusable = false }; AutomationProperties.SetName(x, "Close tab"); x.Click += (s, e) => CloseTab(t);
            t.Button = new RadioButton { Style = (Style)_art["FolderTab"], GroupName = "tabs" + GetHashCode(), Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { t.Icon, t.Title, x } } }; t.Button.Checked += (s, e) => Show(t); t.Button.MouseDown += (s, e) => { if (e.ChangedButton == MouseButton.Middle) CloseTab(t); };
            t.Pane.Navigated += () => { t.Title.Text = t.Pane.Current.Name; AutomationProperties.SetName(t.Button, t.Pane.Current.Name); ShellImage.Load(t.Pane.Current.Id, 32, false, i => { t.Icon.Source = Folderish(t.Pane.Current, 16) ?? i; if (t == _now) _place.Source = t.Icon.Source; }); if (t == _now) Follow(); };
            t.Pane.SelectionChanged += () => { if (t == _now) { _calm.Stop(); _calm.Start(); } }; t.Pane.NewTab += q => AddTab(q); t.Pane.Failed += q => MessageBox.Show(this, (q == null ? "This place" : "\"" + q.Address + "\"") + " cannot be opened. It may have been moved, or you may not have permission.", "File Explorer", MessageBoxButton.OK, MessageBoxImage.Information);
            _tabs.Add(t); _strip.Children.Add(t.Button); _panes.Children.Add(t.Pane); _strip.Visibility = _tabs.Count > 1 ? Visibility.Visible : Visibility.Collapsed; t.Button.IsChecked = true;
        }
        void Show(Tab t) { _now = t; foreach (var o in _tabs) o.Pane.Visibility = o == t ? Visibility.Visible : Visibility.Hidden; if (t.Pane.Current != null) { _place.Source = t.Icon.Source; Follow(); } t.Pane.FocusView(); }
        void CloseTab(Tab t)
        {
            if (_tabs.Count == 1) { Close(); return; } int i = _tabs.IndexOf(t); _tabs.Remove(t); _strip.Children.Remove(t.Button); if (t == _now) _tabs[Math.Min(i, _tabs.Count - 1)].Button.IsChecked = true; _panes.Children.Remove(t.Pane); t.Pane.Dispose(); _strip.Visibility = _tabs.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        }

        // ---- address ----
        Place _where; string _searchId; // the folder a search started in, and the search itself
        void Follow()
        {
            var p = _now.Pane.Current; if (p.Id != _searchId) { _where = null; if (_find.Text.Length > 0 && !_find.IsKeyboardFocused) _find.Text = ""; } Title = p.Name; _back.IsEnabled = _now.Pane.Back.Count > 0; _forward.IsEnabled = _now.Pane.Forward.Count > 0; _crumbs.Children.Clear(); var chain = new List<Place>();
            if (_where != null) { chain.Add(p); } else for (var q = p; q != null && chain.Count < 24; q = q.Parent) chain.Insert(0, q); if (chain.Count > 1) chain.RemoveAt(0); // the desktop, root of everything, is not worth a button
            foreach (var q in chain)
            {
                var place = q; var b = Chrome.Crumb(q.Name, q.File, () => _now.Pane.Go(place)); _crumbs.Children.Add(b);
                var more = Chrome.Small(Chrome.Right, "Folders in " + q.Name, null); more.Click += (s, e) => Inside(place, more); _crumbs.Children.Add(more);
            }
            Dispatcher.BeginInvoke(new Action(Fit), DispatcherPriority.Loaded); _calm.Stop(); _calm.Start();
        }
        void Fit() { double room = _panes.ActualWidth * .6; foreach (UIElement e in _crumbs.Children) e.Visibility = Visibility.Visible; _crumbs.Measure(new Size(9999, 28)); if (VisualTreeHelper.GetParent(_crumbs) is Border b && VisualTreeHelper.GetParent(b) is Grid g) room = Math.Max(80, g.ColumnDefinitions[1].ActualWidth - 24); double w = _crumbs.DesiredSize.Width; for (int i = 0; i < _crumbs.Children.Count - 2 && w > room; i++) { w -= _crumbs.Children[i].DesiredSize.Width; _crumbs.Children[i].Visibility = Visibility.Collapsed; } }
        protected override void OnRenderSizeChanged(SizeChangedInfo i) { base.OnRenderSizeChanged(i); if (i.WidthChanged) Dispatcher.BeginInvoke(new Action(Fit), DispatcherPriority.Loaded); }
        ContextMenu Menu(UIElement at) => new ContextMenu { PlacementTarget = at, Placement = PlacementMode.Bottom, MaxHeight = 520 };
        void Inside(Place p, UIElement at) { var m = Menu(at); List<Place> l; try { l = p.Folders(80); } catch (Exception e) when (e is System.Runtime.InteropServices.COMException || e is UnauthorizedAccessException) { l = new List<Place>(); } foreach (var q in l.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)) { var place = q; Parts.Item(m, q.Name.Replace("_", "__"), () => _now.Pane.Go(place)); } if (l.Count == 0) Parts.Item(m, "No folders here", null).IsEnabled = false; m.IsOpen = true; }
        void History() { if (_now == null) return; var m = Menu(_recent); foreach (var q in _now.Pane.Forward) { var place = q; Parts.Item(m, q.Name.Replace("_", "__"), () => _now.Pane.Go(place)); } if (_now.Pane.Current != null) Parts.Item(m, _now.Pane.Current.Name.Replace("_", "__"), null, true); foreach (var q in _now.Pane.Back.Reverse().Take(15)) { var place = q; Parts.Item(m, q.Name.Replace("_", "__"), () => _now.Pane.Go(place)); } m.IsOpen = true; }
        void EditAddress() { _edit.Text = _now?.Pane.Current?.File ?? _now?.Pane.Current?.Name; _crumbs.Visibility = Visibility.Collapsed; _edit.Visibility = Visibility.Visible; _edit.Focus(); _edit.SelectAll(); }
        void EndEdit() { _edit.Visibility = Visibility.Collapsed; _crumbs.Visibility = Visibility.Visible; }
        /// <summary>A command prompt in the folder on show, as when "cmd" is typed into the address bar of Windows.</summary>
        void Prompt()
        {
            var f = _now.Pane.Current?.File; if (f == null || !Directory.Exists(f)) f = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); var own = StandIns.Path(_c.Settings, _c.Paths, "Microsoft.WindowsTerminal_");
            Native.PassFocusOn(); if (own != null) ShellImage.Open(own, "\"" + (f.EndsWith("\\") ? f + "." : f) + "\""); else try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("powershell.exe") { WorkingDirectory = f, UseShellExecute = true })?.Dispose(); } catch (System.ComponentModel.Win32Exception) { }
        }
        void GoTo(string t)
        {
            t = Environment.ExpandEnvironmentVariables((t ?? "").Trim().Trim('"')); if (t.Length == 0) return; if (t.Length == 2 && t[1] == ':') t += "\\"; if (new[] { "cmd", "powershell", "wt", "terminal" }.Contains(t.ToLowerInvariant())) { Prompt(); return; } if (File.Exists(t)) { ShellImage.Open(t); return; }
            var p = Place.From(t) ?? Place.From("shell:" + t); if (p != null && p.Folder) _now.Pane.Go(p); else MessageBox.Show(this, "\"" + t + "\" was not found. Check the spelling and try again.", "File Explorer", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        /// <summary>The Windows search, shown in the same view, so that results can be sorted, copied and opened like any folder.</summary>
        void Find()
        {
            var here = _where ?? _now?.Pane.Current; if (here == null) return; var t = _find.Text.Trim(); if (t.Length == 0) { if (_where != null) { var back = _where; _where = null; _now.Pane.Go(back); } return; }
            var p = SearchPlace.Create(t, here); if (p == null) return; _where = here; _searchId = p.Id; _now.Pane.Go(p);
        }

        // ---- details ----
        static ImageSource Folderish(Place p, int size) => p.File != null && p.Folder && p.File.Length > 3 && !System.IO.File.Exists(p.File) && !Special(p.File) ? ShellImage.Themed("folder", size) : null;
        static bool Special(string f) => new[] { Environment.SpecialFolder.DesktopDirectory, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.MyMusic, Environment.SpecialFolder.MyPictures, Environment.SpecialFolder.MyVideos, Environment.SpecialFolder.UserProfile }.Any(x => Environment.GetFolderPath(x).Equals(f, StringComparison.OrdinalIgnoreCase));
        void Fact(string label, string value) { if (string.IsNullOrEmpty(value)) return; _facts.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 1, 26, 1), Children = { new TextBlock { Text = label + ": ", Foreground = Soft }, new TextBlock { Text = value, Foreground = Ink } } }); }
        void Describe()
        {
            if (_now?.Pane.Current == null) return; var names = new HashSet<string>(); for (var q = _now.Pane.Current; q != null && names.Count < 24; q = q.Parent) names.Add(q.Name); _now.Pane.KeepMark(names); _facts.Children.Clear(); int n = _now.Pane.SelectedCount; var one = n == 1 ? _now.Pane.Selection(1).FirstOrDefault() : null; var p = one ?? _now.Pane.Current; int all = _now.Pane.Count;
            if (n > 1) { _title.Text = n.ToString("N0") + " items selected"; _kind.Text = "of " + all.ToString("N0"); if (n <= 500) { var s = _now.Pane.Selection(500); long sum = 0; bool only = true; foreach (var x in s) if (x.File != null && System.IO.File.Exists(x.File)) sum += Length(x.File); else only = false; Fact(only ? "Size" : "Size of the files", Parts.Bytes(sum)); } }
            else if (one == null) { _title.Text = p.Name; _kind.Text = all.ToString("N0") + (all == 1 ? " item" : " items"); if (!Drive(p) && p.File != null) try { Fact("Date modified", Directory.GetLastWriteTime(p.File).ToString("g")); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            else if (p.File != null && System.IO.File.Exists(p.File)) { _title.Text = p.Name; _kind.Text = ShellImage.TypeName(Path.GetExtension(p.File), false); try { var f = new FileInfo(p.File); Fact("Size", Parts.Bytes(f.Length)); Fact("Date modified", f.LastWriteTime.ToString("g")); Fact("Date created", f.CreationTime.ToString("g")); if (f.IsReadOnly) Fact("Attributes", "Read-only"); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            else { _title.Text = p.Name; _kind.Text = p.File == null ? "" : p.File.Length <= 3 ? "Drive" : "File folder"; if (!Drive(p) && p.File != null) try { Fact("Date modified", Directory.GetLastWriteTime(p.File).ToString("g")); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
            var wanted = p.Id; _shown = wanted; var own = n > 1 ? null : Folderish(p, 128); if (own != null) _picture.Source = own; else ShellImage.Load(p.Id, 104, true, i => { if (_shown == wanted) _picture.Source = i; });
        }
        string _shown; static long Length(string f) { try { return new FileInfo(f).Length; } catch (IOException) { return 0; } catch (UnauthorizedAccessException) { return 0; } }
        bool Drive(Place p)
        {
            if (p.File == null || p.File.Length > 3) return false; try { var d = new DriveInfo(p.File); if (!d.IsReady) return true; Fact("Free", Parts.Bytes(d.AvailableFreeSpace)); Fact("Total", Parts.Bytes(d.TotalSize)); Fact("File system", d.DriveFormat); var bar = new ProgressBar { Width = 170, Height = 15, Maximum = 1, Value = 1 - (double)d.AvailableFreeSpace / d.TotalSize, Margin = new Thickness(0, 2, 26, 2) }; AutomationProperties.SetName(bar, "Space used"); _facts.Children.Insert(0, bar); } catch (IOException) { } catch (UnauthorizedAccessException) { } return true;
        }

        // ---- keyboard and mouse ----
        void Filter(ref System.Windows.Interop.MSG m, ref bool handled)
        {
            if (handled || _now == null || !IsActive) return;
            if (m.message == 0x20B && _now.Pane.HasInput) { int b = (int)((long)m.wParam >> 16) & 0xFFFF; if (b == 1) _now.Pane.GoBack(); else if (b == 2) _now.Pane.GoForward(); handled = true; return; }
            if (m.message < 0x100 || m.message > 0x108 || !_now.Pane.HasInput) return; if ((m.message == 0x100 || m.message == 0x104) && Command(KeyInterop.KeyFromVirtualKey((int)m.wParam))) { handled = true; return; } if (_now.Pane.Key(ref m)) handled = true;
        }
        void Keys(object s, KeyEventArgs e) { if (!e.Handled && Command(e.Key == Key.System ? e.SystemKey : e.Key)) e.Handled = true; }
        bool Command(Key k)
        {
            var mod = Keyboard.Modifiers; bool ctrl = mod == ModifierKeys.Control, alt = mod == ModifierKeys.Alt;
            if (alt && k == Key.Left) _now.Pane.GoBack(); else if (alt && k == Key.Right) _now.Pane.GoForward(); else if (alt && k == Key.Up) _now.Pane.GoUp(); else if (k == Key.F5 && mod == 0) _now.Pane.Reload();
            else if (ctrl && k == Key.L || alt && k == Key.D || k == Key.F4 && mod == 0) EditAddress(); else if (ctrl && (k == Key.E || k == Key.F) || k == Key.F3 && mod == 0) { _find.Focus(); _find.SelectAll(); }
            else if (mod == (ModifierKeys.Control | ModifierKeys.Shift) && k == Key.T) Prompt(); else if (ctrl && k == Key.T) AddTab(Place.From(Home)); else if (ctrl && k == Key.W) CloseTab(_now); else if (ctrl && k == Key.N) Program.Open(_c, _now.Pane.Current?.Id, null);
            else if (k == Key.Tab && (mod & ModifierKeys.Control) != 0 && _tabs.Count > 1) _tabs[(_tabs.IndexOf(_now) + ((mod & ModifierKeys.Shift) != 0 ? _tabs.Count - 1 : 1)) % _tabs.Count].Button.IsChecked = true; else return false; return true;
        }

        // ---- size and place, kept between windows ----
        string PlaceFile => Path.Combine(_c.Paths.Data, "explorer.window");
        void Restore() { try { var v = File.ReadAllText(PlaceFile).Split(' ').Select(x => double.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); if (v.Length == 3 && v[0] >= MinWidth && v[1] >= MinHeight) { Width = Math.Min(v[0], Screens.Work.Width); Height = Math.Min(v[1], Screens.Work.Height); if (v[2] == 1) WindowState = WindowState.Maximized; } } catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException) { } }
        void Remember() { try { var r = RestoreBounds; if (!r.IsEmpty) File.WriteAllText(PlaceFile, FormattableString.Invariant($"{r.Width:0} {r.Height:0} {(WindowState == WindowState.Maximized ? 1 : 0)}")); } catch (IOException) { } }
    }
}
