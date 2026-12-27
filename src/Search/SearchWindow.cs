using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero;
using FrutigerAero.Search;
using FrutigerAero.Ui;

namespace AeroSearch
{
    /// <summary>One line of the result list. Its own icon (programs, shortcuts) loads when the line first becomes visible.</summary>
    public sealed class ResultRow : INotifyPropertyChanged
    {
        public Hit Hit { get; } ImageSource _icon; bool _asked; public event PropertyChangedEventHandler PropertyChanged;
        public ResultRow(Hit h) { Hit = h; }
        public string Name => Hit.Name; public string Folder => Hit.Folder;
        public string When => Hit.Modified.Year < 1971 ? "" : Hit.Modified.Date == DateTime.Today ? Hit.Modified.ToString("t") : Hit.Modified.ToString("d");
        public string Size => Hit.IsFolder ? "" : Parts.Bytes(Hit.Size);
        public ImageSource Icon
        {
            get
            {
                if (_icon != null) return _icon; var x = Hit.Extension.ToUpperInvariant(); bool own = x == ".EXE" || x == ".LNK" || x == ".ICO" || x == ".URL";
                if (own && !_asked) { _asked = true; ShellImage.Load(Hit.FullPath, 32, false, i => { _icon = i; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Icon))); }); }
                var type = ShellImage.ForType(Hit.Extension, Hit.IsFolder); if (!own) _icon = type; return type;
            }
        }
        public override string ToString() => Name + ", " + (Hit.IsFolder ? "folder" : ShellImage.TypeName(Hit.Extension, false)) + ", in " + Folder;
    }

    public sealed class SearchWindow : GlassWindow
    {
        readonly AeroContext _c; SearchService _service; FileIndex _scoped; string _scope; int _run; CancellationTokenSource _cancel = new CancellationTokenSource();
        readonly TextBox _q = new TextBox(); readonly ListBox _list = new ListBox { SelectionMode = SelectionMode.Extended }; readonly ComboBox _kind = new ComboBox(), _date = new ComboBox(), _size = new ComboBox(), _sort = new ComboBox(); readonly ToggleButton _inside = new ToggleButton();
        readonly TextBlock _status = Parts.Text(""); readonly Border _chip = new Border(); readonly TextBlock _chipText = Parts.Text(""); readonly StackPanel _preview = new StackPanel { Margin = new Thickness(14) }, _empty = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, MaxWidth = 420 };
        readonly DispatcherTimer _type = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(35) }, _live = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) }; Point _down; bool _sameRowsWanted;

        public SearchWindow(AeroContext c)
        {
            _c = c; Title = "Aero Search"; Width = 1020; Height = 680; MinWidth = 720; MinHeight = 420; WindowStartupLocation = WindowStartupLocation.CenterScreen; Icon = Art.Icon(c.Paths.Icons, "search", 32); SetLook(c.Settings);
            var root = new Grid(); root.SetResourceReference(Panel.BackgroundProperty, "Wash"); foreach (var h in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto }) root.RowDefinitions.Add(new RowDefinition { Height = h });

            var top = new DockPanel { Margin = new Thickness(12, 8, 12, 8) }; _chip.CornerRadius = new CornerRadius(5); _chip.BorderThickness = new Thickness(1); _chip.Margin = new Thickness(0, 0, 8, 0); _chip.Visibility = Visibility.Collapsed; Parts.Colour(_chip, Border.BackgroundProperty, "Btn"); Parts.Colour(_chip, Border.BorderBrushProperty, "BtnLine");
            var cp = new StackPanel { Orientation = Orientation.Horizontal }; _chipText.MaxWidth = 260; _chipText.VerticalAlignment = VerticalAlignment.Center; _chipText.Margin = new Thickness(11, 0, 4, 0); var x = Parts.Button("\u2715", () => SetScope(null), tip: "Search everywhere again"); x.BorderBrush = x.Background = Brushes.Transparent; x.Padding = new Thickness(7, 2, 7, 2); x.Margin = new Thickness(0, 3, 3, 3); AutomationProperties.SetName(x, "Search everywhere again"); cp.Children.Add(_chipText); cp.Children.Add(x); _chip.Child = cp;
            top.Children.Add(_chip); top.Children.Add(Parts.SearchBox(_q, "Search programs, files and folders", c.Paths, 16)); root.Children.Add(top);

            var filters = new WrapPanel { Margin = new Thickness(12, 0, 12, 8) }; Grid.SetRow(filters, 1); root.Children.Add(filters);
            void Pick(ComboBox b, string name, params string[] items) { foreach (var i in items) b.Items.Add(new ComboBoxItem { Content = i }); b.SelectedIndex = 0; b.MinWidth = 128; b.Margin = new Thickness(0, 0, 8, 0); b.ToolTip = name; AutomationProperties.SetName(b, name); b.SelectionChanged += (s, e) => Later(); filters.Children.Add(b); }
            Pick(_kind, "Kind", "All kinds", "Folders", "Documents", "Pictures", "Music", "Videos", "Programs", "Archives"); Pick(_date, "Date changed", "Any date", "Today", "Last 7 days", "Last month", "Last year"); Pick(_size, "Size", "Any size", "Under 100 KB", "Over 1 MB", "Over 16 MB", "Over 128 MB"); Pick(_sort, "Sort by", "Best match first", "By name", "Newest first", "Largest first");
            _inside.Style = Parts.Style("Switch"); _inside.Click += (s, e) => Later(); AutomationProperties.SetName(_inside, "Also look inside files"); var il = Parts.Text("Also look inside files"); il.Margin = new Thickness(8, 0, 9, 0); il.VerticalAlignment = VerticalAlignment.Center; il.ToolTip = "Uses the index Windows keeps, so it covers the folders Windows Search covers."; filters.Children.Add(il); filters.Children.Add(_inside);

            _programs.Margin = new Thickness(12, 0, 4, 2); AutomationProperties.SetName(_programs, "Programs"); Grid.SetRow(_programs, 2); root.Children.Add(_programs);
            var mid = new Grid { Margin = new Thickness(12, 0, 12, 0) }; mid.ColumnDefinitions.Add(new ColumnDefinition()); mid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(292) }); Grid.SetRow(mid, 3); root.Children.Add(mid);
            _list.ItemTemplate = Row(); _list.Margin = new Thickness(4); _list.SelectionChanged += (s, e) => Preview(); AutomationProperties.SetName(_list, "Results"); var lg = new Grid(); lg.Children.Add(_list); lg.Children.Add(_empty); mid.Children.Add(Parts.Panel(lg, new Thickness(0, 0, 8, 0)));
            var pv = Parts.Panel(new ScrollViewer { Content = _preview, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }, new Thickness()); Grid.SetColumn(pv, 1); mid.Children.Add(pv);
            _status.Margin = new Thickness(16, 7, 16, 9); Access.Live(_status); Grid.SetRow(_status, 4); root.Children.Add(_status); Content = root;

            _q.TextChanged += (s, e) => { Later(); Programs(); }; _type.Tick += (s, e) => { _type.Stop(); Search(false); }; _live.Tick += (s, e) => { _live.Stop(); if (_q.Text.Length > 0 && IsVisible) Search(true); else Status(null); };
            _list.MouseDoubleClick += (s, e) => { if (RowAt(e.OriginalSource) != null) Open(); }; _list.PreviewMouseLeftButtonDown += (s, e) => _down = e.GetPosition(null); _list.PreviewMouseMove += Drag; _list.ContextMenuOpening += (s, e) => { _list.ContextMenu = Menu(); if (_list.ContextMenu == null) e.Handled = true; }; _list.ContextMenu = new ContextMenu();
            PreviewKeyDown += Keys; Closing += (s, e) => { e.Cancel = true; Hide(); }; Application.Current.Exit += (s, e) => _service?.Dispose(); c.SettingsChanged += Reload; StartService(); LoadPrograms(); Search(false); Preview();
        }

        // --- the index ------------------------------------------------------------------------------------------
        string _key; string IndexKey() => string.Join("|", SearchService.Roots(_c.Settings).Concat(_c.Settings.SearchSkip));
        void StartService() { _key = IndexKey(); var s = _service = new SearchService(_c.Paths, _c.Settings, _c.Engine.Log); s.Changed += () => Dispatcher.BeginInvoke(new Action(() => { if (s != _service) return; Status(null); if (!_live.IsEnabled) _live.Start(); })); s.Start(TimeSpan.FromMinutes(20)); }
        void Reload() { if (IndexKey() == _key) return; var old = _service; StartService(); Task.Run(() => old.Dispose()); }

        public void Open(string scope, string text)
        {
            SetScope(scope); LoadPrograms(); if (text != null) _q.Text = text; AeroApp.Front(this); _q.Focus(); Keyboard.Focus(_q); _q.SelectAll();
        }
        void SetScope(string folder)
        {
            _scoped = null; if (folder != null) { try { folder = Path.GetFullPath(folder.Trim('"')); if (folder.Length > 3) folder = folder.TrimEnd('\\'); if (!Directory.Exists(folder)) folder = null; } catch (Exception e) when (e is ArgumentException || e is NotSupportedException || e is IOException) { folder = null; } }
            _scope = folder; Programs(); _chip.Visibility = folder == null ? Visibility.Collapsed : Visibility.Visible; if (folder != null) { _chipText.Text = "In " + (folder.Length <= 3 ? folder : Path.GetFileName(folder)); _chip.ToolTip = folder; }
            if (folder != null && !Covered(folder)) { Status("Reading " + folder + "..."); var skip = _c.Settings.SearchSkip.ToArray(); Task.Run(() => FileIndex.Build(new[] { folder }, skip)).ContinueWith(t => { if (_scope == folder && t.Status == TaskStatus.RanToCompletion) { _scoped = t.Result; Search(false); } }, TaskScheduler.FromCurrentSynchronizationContext()); } // a folder outside the index is read on the spot
            Search(false);
        }
        bool Covered(string folder)
        {
            var root = SearchService.Roots(_c.Settings).FirstOrDefault(r => folder.Equals(r, StringComparison.OrdinalIgnoreCase) || folder.StartsWith(r.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)); if (root == null) return false;
            return !folder.Substring(root.Length).Split('\\').Any(p => _c.Settings.SearchSkip.Contains(p, StringComparer.OrdinalIgnoreCase));
        }

        // --- programs -------------------------------------------------------------------------------------------
        readonly WrapPanel _programs = new WrapPanel(); List<ProgramList.Entry> _all = new List<ProgramList.Entry>(); DateTime _allAt;
        /// <summary>Reads the Start menu when the list is older than a minute.</summary>
        void LoadPrograms()
        {
            if (DateTime.UtcNow - _allAt < TimeSpan.FromMinutes(1)) return; _allAt = DateTime.UtcNow;
            var t = new Thread(() => { List<ProgramList.Entry> l; try { l = ProgramList.Read(); } catch (Exception e) when (e is System.Runtime.InteropServices.COMException || e is InvalidCastException) { return; } Dispatcher.BeginInvoke(new Action(() => { _all = l; Programs(); })); }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }
        /// <summary>Programs that fit what was typed, as buttons above the files.</summary>
        void Programs()
        {
            var q = _q.Text.Trim(); var fit = q.Length < 2 || _scope != null ? new List<ProgramList.Entry>() : ProgramList.Listed(_c.Settings, _c.Paths, _all, a => a.Id).Where(a => OwnPrograms.Fits(_c.Settings, _c.Paths, a.Name, a.Id, q)).OrderByDescending(a => a.Name.StartsWith(q, StringComparison.CurrentCultureIgnoreCase)).Take(6).ToList();
            var key = string.Join("|", fit.Select(a => a.Id)); if (key == (string)_programs.Tag) return; _programs.Tag = key; _programs.Children.Clear();
            foreach (var a in fit)
            {
                var x = a; var pic = new Image { Width = 24, Height = 24, Margin = new Thickness(0, 0, 8, 0) }; ShellImage.LoadApp(x.Id, null, 48, i => pic.Source = i); var b = Parts.Button("", () => { ProgramList.Open(_c.Settings, _c.Paths, x.Id); Hide(); }, tip: "Open " + x.Name);
                b.Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { pic, new TextBlock { Text = x.Name, VerticalAlignment = VerticalAlignment.Center } } }; b.Padding = new Thickness(9, 4, 12, 4); b.Margin = new Thickness(0, 0, 8, 8); AutomationProperties.SetName(b, "Open " + x.Name); _programs.Children.Add(b);
            }
        }

        // --- searching ------------------------------------------------------------------------------------------
        void Later() { _type.Stop(); _type.Start(); }
        Query Build()
        {
            var q = Query.Parse(_q.Text); if (_kind.SelectedIndex > 0) q.Kind = new[] { Kind.Any, Kind.Folder, Kind.Document, Kind.Picture, Kind.Music, Kind.Video, Kind.Program, Kind.Archive }[_kind.SelectedIndex]; var today = DateTime.Today;
            if (_date.SelectedIndex > 0) { q.From = new[] { today, today, today.AddDays(-7), today.AddMonths(-1), today.AddYears(-1) }[_date.SelectedIndex]; q.To = null; }
            switch (_size.SelectedIndex) { case 1: q.MinSize = 0; q.MaxSize = 100 << 10; break; case 2: q.MinSize = 1 << 20; break; case 3: q.MinSize = 16 << 20; break; case 4: q.MinSize = 128 << 20; break; }
            q.Sort = new[] { SortBy.Relevance, SortBy.Name, SortBy.Date, SortBy.Size }[_sort.SelectedIndex]; q.Scope = _scope; return q;
        }
        async void Search(bool sameQuery)
        {
            int run = ++_run; _cancel.Cancel(); _cancel = new CancellationTokenSource(); var stop = _cancel.Token; var q = Build(); var index = _scoped ?? _service.Index; bool inside = _inside.IsChecked == true && q.PlainText.Length > 2; _sameRowsWanted = sameQuery;
            if (index == null) { Status(null); Welcome("Getting to know your files", "Names of files and folders are being read for the first time. This takes a few seconds."); return; }
            if (q.IsEmpty && _scope == null) { Fill(new List<Hit>()); Status(null); Welcome("Find anything by name", "Type part of a name. Several words can be in any order, and accents do not matter.\n\n*.pdf   ext:docx,odt   kind:picture   size:>10mb   date:week   date:2025   in:folder   -without   \"exact words\""); return; }
            SearchResult r; try { r = await Task.Run(() => index.Search(q, 2000, stop), stop); } catch (OperationCanceledException) { return; } if (run != _run) return; Fill(r.Hits); string note = q.Unknown.Count > 0 ? "  Not understood: " + string.Join(", ", q.Unknown) : "";
            Status(Count(r.Total) + " in " + Math.Max(1, Math.Round(r.Milliseconds)) + " ms" + (r.Total > r.Hits.Count ? ", first " + r.Hits.Count.ToString("N0") + " shown" : "") + "." + note); if (r.Total == 0) Welcome(inside ? "Looking inside files..." : "Nothing found", inside ? "" : "Try fewer words, or turn on \u201cAlso look inside files\u201d.");
            if (!inside) return; var scope = _scope; await Task.Delay(250); if (run != _run) return; var more = await Task.Run(() => ContentSearch.Find(q.PlainText, 200, scope)); if (run != _run) return;
            if (more == null) { Status(Count(r.Total) + ". Windows Search is not answering, so only names were searched."); if (r.Total == 0) Welcome("Nothing found", "Windows Search is not answering, so only names were searched."); return; }
            var seen = new HashSet<string>(r.Hits.Select(h => h.FullPath), StringComparer.OrdinalIgnoreCase); var extra = more.Where(h => seen.Add(h.FullPath) && Fits(q, h)).ToList(); Fill(r.Hits.Concat(extra).ToList()); Status(Count(r.Total) + " by name, " + extra.Count + " more by contents." + note); if (r.Total + extra.Count == 0) Welcome("Nothing found", "Neither names nor contents match.");
        }
        static bool Fits(Query q, Hit h) => (q.From == null || h.Modified >= q.From) && (q.To == null || h.Modified < q.To) && (q.MinSize < 0 || h.Size >= q.MinSize) && (q.MaxSize < 0 || h.Size <= q.MaxSize) && (q.Kind == Kind.Any || Query.KindExtensions.TryGetValue(q.Kind, out var k) && k.Contains(h.Extension.TrimStart('.').ToUpperInvariant())) && (q.Extensions.Count == 0 || q.Extensions.Contains(h.Extension.TrimStart('.').ToUpperInvariant()));
        static string Count(int n) => n == 1 ? "1 item" : n.ToString("N0") + " items";
        void Status(string t)
        {
            if (t != null) { _status.Text = t; return; } var i = _service.Index;
            if (_service.Building) _status.Text = i == null ? "Reading names: " + _service.Progress.ToString("N0") + " so far..." : "Checking for changes..."; else if (_q.Text.Length == 0 && i != null) _status.Text = i.Count.ToString("N0") + " files and folders ready. They stay on this PC.";
        }
        void Welcome(string title, string text) { _empty.Children.Clear(); _empty.Children.Add(new Image { Source = Art.Icon(_c.Paths.Icons, "search", 128), Width = 84, Height = 84, Margin = new Thickness(0, 0, 0, 12) }); _empty.Children.Add(new TextBlock { Text = title, Style = Parts.Style("H1"), TextAlignment = TextAlignment.Center }); _empty.Children.Add(new TextBlock { Text = text, Style = Parts.Style("Sub"), TextAlignment = TextAlignment.Center, FontSize = 13, LineHeight = 20 }); _empty.Visibility = Visibility.Visible; }
        void Fill(List<Hit> hits)
        {
            _empty.Visibility = Visibility.Collapsed; var keep = _sameRowsWanted ? (_list.SelectedItem as ResultRow)?.Hit.FullPath : null; if (_sameRowsWanted && _list.ItemsSource is List<ResultRow> now && now.Count == hits.Count && now.Zip(hits, (a, b) => a.Hit.Id == b.Id && a.Hit.Name == b.Name && a.Hit.Modified == b.Modified && a.Hit.Size == b.Size).All(x => x)) return; // nothing moved: leave the list and the selection alone
            var rows = hits.Select(h => new ResultRow(h)).ToList(); _list.ItemsSource = rows; int i = keep == null ? 0 : Math.Max(0, rows.FindIndex(r => r.Hit.FullPath == keep)); if (rows.Count > 0) { _list.SelectedIndex = i; if (keep == null) _list.ScrollIntoView(rows[0]); } else Preview();
        }

        // --- list, preview and commands ---------------------------------------------------------------------------
        static DataTemplate Row()
        {
            FrameworkElementFactory T(string path, string token, double size) { var t = new FrameworkElementFactory(typeof(TextBlock)); t.SetBinding(TextBlock.TextProperty, new Binding(path) { Mode = BindingMode.OneTime }); t.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap); t.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis); t.SetResourceReference(TextBlock.ForegroundProperty, token); t.SetValue(TextBlock.FontSizeProperty, size); return t; }
            var d = new FrameworkElementFactory(typeof(DockPanel)); var im = new FrameworkElementFactory(typeof(Image)); im.SetValue(WidthProperty, 28.0); im.SetValue(HeightProperty, 28.0); im.SetBinding(Image.SourceProperty, new Binding("Icon")); d.AppendChild(im);
            var right = new FrameworkElementFactory(typeof(StackPanel)); right.SetValue(DockPanel.DockProperty, Dock.Right); right.SetValue(WidthProperty, 92.0); foreach (var p in new[] { "When", "Size" }) { var t = T(p, "TextSoft", 11.5); t.SetValue(TextBlock.TextAlignmentProperty, TextAlignment.Right); right.AppendChild(t); } d.AppendChild(right);
            var s = new FrameworkElementFactory(typeof(StackPanel)); s.SetValue(MarginProperty, new Thickness(10, 0, 10, 0)); s.AppendChild(T("Name", "Text", 13)); s.AppendChild(T("Folder", "TextSoft", 11.5)); d.AppendChild(s); return new DataTemplate { VisualTree = d };
        }
        List<Hit> Chosen => _list.SelectedItems.Cast<ResultRow>().Select(r => r.Hit).ToList();
        object RowAt(object source) { var c = ItemsControl.ContainerFromElement(_list, (DependencyObject)source) as ListBoxItem; return c?.DataContext; }
        int _pv;
        void Preview()
        {
            int id = ++_pv; _preview.Children.Clear(); var all = Chosen; if (all.Count == 0) { var none = new TextBlock { Text = "Select an item to see it here.", Style = Parts.Style("Sub"), TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 40, 0, 0) }; _preview.Children.Add(none); return; }
            if (all.Count > 1) { _preview.Children.Add(new TextBlock { Text = all.Count + " items", Style = Parts.Style("H2"), Margin = new Thickness(0) }); _preview.Children.Add(new TextBlock { Text = Parts.Bytes(all.Sum(a => a.Size)) + " in files", Style = Parts.Style("Sub"), Margin = new Thickness(0, 0, 0, 12) }); Buttons(false); return; }
            var h = all[0]; var pic = new Image { Height = 168, MaxWidth = 262, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Source = ShellImage.ForType(h.Extension, h.IsFolder), Margin = new Thickness(0, 0, 0, 12) }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality); _preview.Children.Add(pic); ShellImage.Load(h.FullPath, 384, true, i => { if (id == _pv) pic.Source = i; });
            _preview.Children.Add(new TextBlock { Text = h.Name, FontSize = 15, FontWeight = FontWeights.SemiBold }); _preview.Children.Add(new TextBlock { Text = ShellImage.TypeName(h.Extension, h.IsFolder) + (h.IsFolder ? "" : ", " + Parts.Bytes(h.Size)), Style = Parts.Style("Sub") }); _preview.Children.Add(new TextBlock { Text = "Changed " + h.Modified.ToString("d MMMM yyyy, HH:mm"), Style = Parts.Style("Sub") }); _preview.Children.Add(new TextBlock { Text = h.Folder, Style = Parts.Style("Sub"), Margin = new Thickness(0, 6, 0, 12) }); Buttons(true);
            if (h.IsFolder || !Texts.Contains(h.Extension.ToLowerInvariant()) || Offline(h.FullPath)) return; Task.Run(() => Head(h.FullPath)).ContinueWith(t => { if (id != _pv || string.IsNullOrWhiteSpace(t.Result)) return; var tb = new TextBox { Text = t.Result, IsReadOnly = true, FontFamily = new FontFamily("Consolas"), FontSize = 11.5, MaxHeight = 260, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; AutomationProperties.SetName(tb, "Beginning of the file"); _preview.Children.Add(tb); }, TaskScheduler.FromCurrentSynchronizationContext());
        }
        static readonly HashSet<string> Texts = new HashSet<string>(".txt .md .csv .log .ini .json .xml .yml .yaml .cs .py .js .ts .c .cpp .h .java .html .css .ps1 .bat .cmd .sh .tex .bib .reg .srt .r .sql".Split(' '));
        /// <summary>Cloud files that are not on this PC. Reading one would download it, so they get no text preview.</summary>
        static bool Offline(string p) { try { return ((int)File.GetAttributes(p) & 0x441000) != 0; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return true; } }
        static string Head(string p) { try { using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(f, Encoding.UTF8, true)) { var b = new char[4000]; int n = r.ReadBlock(b, 0, b.Length); var s = new string(b, 0, n); return s.IndexOf('\0') >= 0 ? null : s; } } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; } }
        void Buttons(bool one) { var w = new WrapPanel(); foreach (var b in new[] { Parts.Button("Open", Open, true, "Enter"), one ? Parts.Button("Open folder", Reveal, tip: "Ctrl+Enter") : null, Parts.Button("Copy path", CopyPath, tip: "Ctrl+Shift+C") }) if (b != null) { b.Margin = new Thickness(0, 0, 6, 6); b.Padding = new Thickness(11, 5, 11, 5); w.Children.Add(b); } _preview.Children.Add(w); }

        void Open() { var c = Chosen; if (c.Count > 15) { MessageBox.Show(this, "Select up to 15 items to open them together.", Title, MessageBoxButton.OK, MessageBoxImage.Information); return; } foreach (var h in c) if (!ShellImage.Open(h.FullPath)) break; }
        void Reveal() { var c = Chosen; if (c.Count > 0) ShellImage.Reveal(c[0].FullPath); }
        void ToClipboard(Action a) { try { a(); Status("Copied."); } catch (System.Runtime.InteropServices.ExternalException) { Status("The clipboard is in use by another program. Try again."); } }
        void CopyPath() => ToClipboard(() => Clipboard.SetText(string.Join(Environment.NewLine, Chosen.Select(h => h.FullPath)))); void CopyFiles() => ToClipboard(() => { var s = new StringCollection(); s.AddRange(Chosen.Select(h => h.FullPath).ToArray()); Clipboard.SetFileDropList(s); });
        ContextMenu Menu()
        {
            var c = Chosen; if (c.Count == 0) return null; var m = new ContextMenu(); Parts.Item(m, "Open", Open, keys: "Enter").FontWeight = FontWeights.SemiBold; if (c.Count == 1) { Parts.Item(m, "Open folder", Reveal, keys: "Ctrl+Enter"); if (c[0].IsFolder) Parts.Item(m, "Search in this folder", () => { var f = c[0].FullPath; _q.Clear(); SetScope(f); _q.Focus(); }); }
            m.Items.Add(new Separator()); Parts.Item(m, "Copy", CopyFiles, keys: "Ctrl+C"); Parts.Item(m, "Copy path", CopyPath, keys: "Ctrl+Shift+C"); if (c.Count == 1) { m.Items.Add(new Separator()); Parts.Item(m, "Properties", () => ShellImage.Open(c[0].FullPath, "", "properties"), keys: "Alt+Enter"); } return m;
        }
        void Drag(object s, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || e.OriginalSource is Thumb || RowAt(e.OriginalSource) == null) return; var d = e.GetPosition(null) - _down; if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            var f = Chosen.Select(h => h.FullPath).ToArray(); if (f.Length > 0) DragDrop.DoDragDrop(_list, new DataObject(DataFormats.FileDrop, f), DragDropEffects.Copy | DragDropEffects.Link); // never "move": a slip of the mouse must not relocate files
        }
        void Keys(object s, KeyEventArgs e)
        {
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0, shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0, alt = (Keyboard.Modifiers & ModifierKeys.Alt) != 0, results = _q.IsKeyboardFocused || _list.IsKeyboardFocusWithin; var k = e.Key == Key.System ? e.SystemKey : e.Key; e.Handled = true;
            if (k == Key.Escape && results) { if (_q.Text.Length > 0) { _q.Clear(); _q.Focus(); } else if (_scope != null) SetScope(null); else Hide(); }
            else if (k == Key.F5) { var v = _service; Task.Run(() => { try { v.Rebuild(); } catch (OperationCanceledException) { } }); }
            else if (k == Key.Enter && results && Chosen.Count > 0) { if (alt) ShellImage.Open(Chosen[0].FullPath, "", "properties"); else if (ctrl) Reveal(); else Open(); }
            else if (k == Key.C && ctrl && shift) CopyPath(); else if (k == Key.C && ctrl && _list.IsKeyboardFocusWithin) CopyFiles();
            else if (k == Key.F && ctrl) { _q.Focus(); _q.SelectAll(); }
            else if (_q.IsKeyboardFocused && (k == Key.Down || k == Key.Up || k == Key.PageDown || k == Key.PageUp) && _list.Items.Count > 0) { int step = k == Key.Down ? 1 : k == Key.Up ? -1 : k == Key.PageDown ? 10 : -10; _list.SelectedIndex = Math.Max(0, Math.Min(_list.Items.Count - 1, _list.SelectedIndex + step)); _list.ScrollIntoView(_list.SelectedItem); }
            else e.Handled = false;
        }

        /// <summary>Draws the window with a given search to a picture, for the documentation. Nothing is shown.</summary>
        public void RenderTo(string file, string text)
        {
            _q.Text = text; var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) }; int n = 0;
            t.Tick += (s, e) => { if (++n < 75 && (_service.Index == null || _service.Building || n < 12)) return; if (n < 1000) { n = 1000; Search(false); t.Interval = TimeSpan.FromMilliseconds(1500); return; } t.Stop(); var r = (FrameworkElement)Content; Content = null; AeroApp.Render(r, 1000, 640, file, (Brush)Application.Current.Resources["Solid"]); Application.Current.Shutdown(); }; t.Start();
        }
    }
}
