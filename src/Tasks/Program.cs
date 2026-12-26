using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero.Ui;

namespace FrutigerAero.TasksApp
{
    static class Program { [STAThread] static int Main(string[] a) => AeroProgram.Run("Tasks", "Aero Task Manager", @"Apps\taskmanager", a, (c, x) => { var w = Application.Current.Windows.OfType<TasksWindow>().FirstOrDefault(); if (w != null) { AeroApp.Front(w); return null; } return new TasksWindow(c); }, TasksWindow.Pictures); }

    /// <summary>What a table row shows. Only values that changed are announced, which keeps the list quiet and quick.</summary>
    class Row : INotifyPropertyChanged { public event PropertyChangedEventHandler PropertyChanged; protected void Set<T>(ref T f, T v, string n) { if (EqualityComparer<T>.Default.Equals(f, v)) return; f = v; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(n)); } }
    sealed class ProcessRow : Row
    {
        public TaskRow R; ImageSource _icon; double _cpu; long _memory; int _handles, _threads; public ImageSource Icon { get => _icon; set => Set(ref _icon, value, nameof(Icon)); } public string Name => R.Name; public int Id => R.Id; public string User => R.User; public string Description => R.Description;
        public double Cpu { get => _cpu; set { Set(ref _cpu, Math.Round(value), nameof(Cpu)); } } public long Memory { get => _memory; set { Set(ref _memory, value / 1024, nameof(Memory)); } } public int Handles { get => _handles; set => Set(ref _handles, value, nameof(Handles)); } public int Threads { get => _threads; set => Set(ref _threads, value, nameof(Threads)); } public override string ToString() => R.Name;
    }
    sealed class WindowRow : Row { public TaskWindows.Item W; ImageSource _icon; string _title, _state; public ImageSource Icon { get => _icon; set => Set(ref _icon, value, nameof(Icon)); } public string Title { get => _title; set => Set(ref _title, value, nameof(Title)); } public string State { get => _state; set => Set(ref _state, value, nameof(State)); } public override string ToString() => Title; }
    sealed class ServiceRow : Row { string _state; public string Name { get; set; } public string Description { get; set; } public string Id { get; set; } public string Start { get; set; } public string State { get => _state; set => Set(ref _state, value, nameof(State)); } public override string ToString() => Description; }

    /// <summary>The Task Manager of Windows 7, reading the same figures as the one of Windows 11.</summary>
    sealed class TasksWindow : GlassWindow
    {
        [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, int m, IntPtr w, IntPtr l); [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int c); [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h); [DllImport("shell32.dll", EntryPoint = "#61", CharSet = CharSet.Unicode)] static extern int RunFileDlg(IntPtr h, IntPtr icon, string dir, string title, string text, uint f);
        readonly AeroContext _c; readonly TaskData _data = new TaskData(); readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; bool _reading; readonly bool _sample; List<TaskRow> _all = new List<TaskRow>();
        readonly TabControl _tabs = new TabControl { Margin = new Thickness(8, 8, 8, 8) }; readonly TextBlock _sProcesses = new TextBlock(), _sCpu = new TextBlock(), _sMemory = new TextBlock();
        readonly ObservableCollection<ProcessRow> _rows = new ObservableCollection<ProcessRow>(); readonly Dictionary<int, ProcessRow> _byId = new Dictionary<int, ProcessRow>(); readonly ListView _pl = new ListView(), _wl = new ListView(), _sl = new ListView(); readonly ObservableCollection<WindowRow> _windows = new ObservableCollection<WindowRow>(); readonly ObservableCollection<ServiceRow> _services = new ObservableCollection<ServiceRow>(); readonly CheckBox _others = new CheckBox { Content = "Show processes from all users", VerticalAlignment = VerticalAlignment.Center };
        readonly Lamps _lCpu = new Lamps(), _lMemory = new Lamps(); readonly Graph _gCpu = new Graph(Color.FromRgb(110, 255, 120)), _gMemory = new Graph(Color.FromRgb(90, 215, 255)); readonly UniformGrid _cores = new UniformGrid(); readonly List<Graph> _core = new List<Graph>(); readonly Dictionary<string, TextBlock> _facts = new Dictionary<string, TextBlock>();
        readonly StackPanel _nets = new StackPanel(); readonly Dictionary<string, Net> _net = new Dictionary<string, Net>(); sealed class Net { public Graph Graph; public TextBlock Speed, Total; public long In, Out, Tick; }

        public TasksWindow(AeroContext c, bool sample = false)
        {
            _c = c; _sample = sample; Title = "Task Manager"; Width = 560; Height = 600; MinWidth = 420; MinHeight = 380; WindowStartupLocation = WindowStartupLocation.CenterScreen; var root = new DockPanel(); var m = new Menu(); DockPanel.SetDock(m, Dock.Top); root.Children.Add(m);
            var file = AeroProgram.Top(m, "_File"); Parts.Item(file, "New Task (Run...)", Run); file.Items.Add(new Separator()); Parts.Item(file, "Open the Task Manager of Windows", () => ShellImage.Open(Path.Combine(Environment.SystemDirectory, "taskmgr.exe"), "")); Parts.Item(file, "Exit", Close); var opt = AeroProgram.Top(m, "_Options"); MenuItem top = null; top = Parts.Item(opt, "Always on top", () => { Topmost = !Topmost; top.IsChecked = Topmost; });
            var view = AeroProgram.Top(m, "_View"); Parts.Item(view, "Refresh now", Tick, null, "F5"); AeroProgram.Key(this, Key.F5, ModifierKeys.None, Tick); view.Items.Add(new Separator()); var speeds = new List<MenuItem>(); foreach (var s in new[] { Tuple.Create("High", .5), Tuple.Create("Normal", 1.0), Tuple.Create("Low", 4.0), Tuple.Create("Paused", 0.0) }) { var x = s; MenuItem i = null; i = Parts.Item(view, "Update speed: " + s.Item1, () => { foreach (var o in speeds) o.IsChecked = o == i; if (x.Item2 == 0) _timer.Stop(); else { _timer.Interval = TimeSpan.FromSeconds(x.Item2); _timer.Start(); } }, s.Item1 == "Normal"); speeds.Add(i); }
            var status = new Grid(); foreach (var w in new[] { 1, 1, 1.4 }) status.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) }); int n = 0; foreach (var t in new[] { _sProcesses, _sCpu, _sMemory }) { t.FontSize = 12; t.TextWrapping = TextWrapping.NoWrap; Grid.SetColumn(t, n++); status.Children.Add(t); } var bar = AeroProgram.StatusBar(status); DockPanel.SetDock(bar, Dock.Bottom); root.Children.Add(bar);
            Page("Applications", Applications()); Page("Processes", Processes()); Page("Services", Services()); Page("Performance", Performance()); Page("Networking", new ScrollViewer { Content = _nets, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(10) }); var body = new Border { Child = _tabs }; body.SetResourceReference(Border.BackgroundProperty, "TaskPane"); root.Children.Add(body); Content = root;
            _tabs.SelectionChanged += (s, e) => { if (e.OriginalSource != _tabs) return; if (_tabs.SelectedIndex == 2 && _services.Count == 0) LoadServices(); if (IsLoaded) Tick(); }; _others.Checked += (s, e) => Show1(); _others.Unchecked += (s, e) => Show1(); _timer.Tick += (s, e) => Tick(); if (!sample) { Loaded += (s, e) => { Tick(); _timer.Start(); }; Closed += (s, e) => _timer.Stop(); StateChanged += (s, e) => { if (WindowState != WindowState.Minimized) Tick(); }; }
        }
        void Page(string name, UIElement e) { var t = new TabItem { Header = name, Content = e }; AutomationProperties.SetName(t, name); _tabs.Items.Add(t); }
        void Run() { if (RunFileDlg(new System.Windows.Interop.WindowInteropHelper(this).Handle, IntPtr.Zero, null, "Create New Task", null, 0) < 0) ShellImage.Open("explorer.exe", "shell:::{2559a1f3-21d7-11d4-bdaf-00c04f60b9f0}"); }

        // --- tables -----------------------------------------------------------------------------------------------------
        static DataTemplate Cell(string path, string format = null, bool right = false, bool icon = false)
        {
            var t = new FrameworkElementFactory(typeof(TextBlock)); t.SetBinding(TextBlock.TextProperty, new Binding(path) { StringFormat = format, Mode = BindingMode.OneWay, ConverterCulture = System.Globalization.CultureInfo.CurrentCulture }); t.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis); t.SetValue(TextBlock.TextWrappingProperty, TextWrapping.NoWrap); if (right) t.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right); if (!icon) return new DataTemplate { VisualTree = t };
            var d = new FrameworkElementFactory(typeof(DockPanel)); var i = new FrameworkElementFactory(typeof(Image)); i.SetBinding(Image.SourceProperty, new Binding("Icon")); i.SetValue(FrameworkElement.WidthProperty, 16.0); i.SetValue(FrameworkElement.HeightProperty, 16.0); i.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 6, 0)); d.AppendChild(i); d.AppendChild(t); return new DataTemplate { VisualTree = d };
        }
        void Table(ListView l, string name, System.Collections.IEnumerable rows, params Tuple<string, string, double, DataTemplate>[] columns)
        {
            var g = new GridView(); foreach (var c in columns) { var h = new GridViewColumnHeader { Content = c.Item1, Tag = c.Item2 }; h.Click += (s, e) => Sort(l, (string)h.Tag); g.Columns.Add(new GridViewColumn { Header = h, Width = c.Item3, CellTemplate = c.Item4 }); } l.View = g; l.ItemsSource = rows; l.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Auto); AutomationProperties.SetName(l, name); l.SelectionMode = SelectionMode.Single;
            l.ContextMenuOpening += (s, e) => { if (l.SelectedItem == null) e.Handled = true; };
        }
        static Tuple<string, string, double, DataTemplate> C(string head, string path, double w, DataTemplate t) => Tuple.Create(head, path, w, t);
        static void Sort(ListView l, string by) { var v = CollectionViewSource.GetDefaultView(l.ItemsSource); bool number = by == "Cpu" || by == "Memory"; var now = v.SortDescriptions.Count > 0 ? v.SortDescriptions[0] : default(SortDescription); var dir = now.PropertyName == by ? now.Direction == ListSortDirection.Ascending ? ListSortDirection.Descending : ListSortDirection.Ascending : number ? ListSortDirection.Descending : ListSortDirection.Ascending; v.SortDescriptions.Clear(); v.SortDescriptions.Add(new SortDescription(by, dir)); }
        static DockPanel WithFoot(UIElement list, params UIElement[] foot) { var d = new DockPanel { Margin = new Thickness(8), LastChildFill = true }; var f = new DockPanel { Margin = new Thickness(0, 8, 0, 0), LastChildFill = false }; foreach (var x in foot) { DockPanel.SetDock(x, x is CheckBox || x is TextBlock ? Dock.Left : Dock.Right); f.Children.Add(x); } DockPanel.SetDock(f, Dock.Bottom); d.Children.Add(f); d.Children.Add(list); return d; }
        static Button Act(string text, Action a) { var b = Parts.Button(text, a); b.Margin = new Thickness(8, 0, 0, 0); b.MinWidth = 88; return b; }

        UIElement Applications()
        {
            Table(_wl, "Applications", _windows, C("Task", "Title", 380, Cell("Title", null, false, true)), C("Status", "State", 110, Cell("State"))); var m = new ContextMenu(); Parts.Item(m, "Switch To", Switch).FontWeight = FontWeights.SemiBold; Parts.Item(m, "End Task", EndTask); m.Items.Add(new Separator()); Parts.Item(m, "Go To Process", () => { if (_wl.SelectedItem is WindowRow w && _byId.TryGetValue(w.W.Process, out var p)) { _tabs.SelectedIndex = 1; _pl.SelectedItem = p; _pl.ScrollIntoView(p); } }); _wl.ContextMenu = m;
            _wl.MouseDoubleClick += (s, e) => { if (ItemsControl.ContainerFromElement(_wl, (DependencyObject)e.OriginalSource) is ListViewItem) Switch(); }; _wl.KeyDown += (s, e) => { if (e.Key == Key.Delete) EndTask(); else if (e.Key == Key.Enter) Switch(); }; return WithFoot(_wl, Act("New Task...", Run), Act("Switch To", Switch), Act("End Task", EndTask));
        }
        void Switch() { if (!(_wl.SelectedItem is WindowRow w)) return; if (IsIconic(w.W.Handle)) ShowWindow(w.W.Handle, 9); SetForegroundWindow(w.W.Handle); if (!Topmost) WindowState = WindowState.Minimized; }
        async void EndTask()
        {
            if (!(_wl.SelectedItem is WindowRow w)) return; PostMessageW(w.W.Handle, 0x112, new IntPtr(0xF060), IntPtr.Zero); await Task.Delay(w.State == "Running" ? 6000 : 1500); // first the polite way, so that the program can ask about unsaved work
            if (TaskWindows.All().Any(x => x.Handle == w.W.Handle && x.Hung) && IsVisible && AeroProgram.Ask(this, "End Program", "“" + w.Title + "” is not responding.", "If you end the program now, you will lose any unsaved data in it.", @"Apps\taskmanager", _c, "End Now", "Cancel") == 0) Kill(new[] { w.W.Process });
        }
        UIElement Processes()
        {
            Table(_pl, "Processes", _rows, C("Image Name", "Name", 158, Cell("Name", null, false, true)), C("PID", "Id", 50, Cell("Id", null, true)), C("User Name", "User", 82, Cell("User")), C("CPU", "Cpu", 40, Cell("Cpu", "00", true)), C("Memory", "Memory", 82, Cell("Memory", "#,0 K", true)), C("Description", "Description", 190, Cell("Description"))); var v = CollectionViewSource.GetDefaultView(_rows); v.SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending)); if (v is ICollectionViewLiveShaping live) { live.LiveSortingProperties.Add("Cpu"); live.LiveSortingProperties.Add("Memory"); live.IsLiveSorting = true; }
            var m = new ContextMenu(); var end = Parts.Item(m, "End Process", () => End(false)); end.FontWeight = FontWeights.SemiBold; Parts.Item(m, "End Process Tree", () => End(true)); m.Items.Add(new Separator()); var pri = Parts.Item(m, "Set Priority", null); foreach (var p in new[] { ProcessPriorityClass.High, ProcessPriorityClass.AboveNormal, ProcessPriorityClass.Normal, ProcessPriorityClass.BelowNormal, ProcessPriorityClass.Idle }) { var x = p; Parts.Item(pri, p == ProcessPriorityClass.AboveNormal ? "Above Normal" : p == ProcessPriorityClass.BelowNormal ? "Below Normal" : p == ProcessPriorityClass.Idle ? "Low" : p.ToString(), () => Priority(x)); }
            m.Items.Add(new Separator()); var open = Parts.Item(m, "Open File Location", () => { if (Now?.R.Path != null) ShellImage.Open("explorer.exe", "/select,\"" + Now.R.Path + "\""); }); var copy = Parts.Item(m, "Copy Details", () => { if (Now == null) return; try { Clipboard.SetText(Now.R.Name + "\t" + Now.R.Id + "\t" + Now.R.User + "\t" + Now.R.Path + "\t" + Now.R.Description); } catch (COMException) { } }); m.Opened += (s, e) => { open.IsEnabled = Now?.R.Path != null; }; _pl.ContextMenu = m; _pl.KeyDown += (s, e) => { if (e.Key == Key.Delete) End(Keyboard.Modifiers == ModifierKeys.Shift); };
            return WithFoot(_pl, _others, Act("End Process", () => End(false)));
        }
        ProcessRow Now => _pl.SelectedItem as ProcessRow;
        void Priority(ProcessPriorityClass p) { try { using (var x = Process.GetProcessById(Now.Id)) x.PriorityClass = p; } catch (Exception e) when (e is Win32Exception || e is ArgumentException || e is InvalidOperationException || e is NullReferenceException) { Refused("The priority could not be changed.", e.Message); } }
        void End(bool tree)
        {
            var n = Now; if (n == null) return; var all = tree ? TaskData.Tree(_all, n.Id) : new List<TaskRow> { n.R }; var bad = all.FirstOrDefault(r => TaskData.Critical(r.Id)); if (bad != null) { AeroProgram.Ask(this, "Task Manager", bad.Name + " belongs to Windows itself.", "Ending it would stop the computer at once, so it is left alone here.", @"Apps\taskmanager", _c, "OK"); return; }
            if (AeroProgram.Ask(this, "Task Manager", tree && all.Count > 1 ? "Do you want to end " + n.Name + " and the " + (all.Count - 1) + " programs it has started?" : "Do you want to end “" + n.Name + "”?", "If an open program is associated with this process, it will close and you will lose any unsaved data. If you end a system process, it might result in system instability.", @"Apps\taskmanager", _c, tree ? "End process tree" : "End process", "Cancel") != 0) return; Kill(all.Where(r => _all.Any(x => x.Id == r.Id && x.Created == r.Created)).Select(r => r.Id));
        }
        void Kill(IEnumerable<int> ids) { string bad = null; foreach (var id in ids) try { using (var p = Process.GetProcessById(id)) p.Kill(); } catch (ArgumentException) { } catch (InvalidOperationException) { } catch (Win32Exception e) { bad = e.Message; } if (bad != null) Refused("The process could not be ended.", bad); Tick(); }
        void Refused(string what, string why) { if (AeroProgram.Ask(this, "Task Manager", what, why + "\n\nThe Task Manager of Windows can do this with administrator rights.", @"Apps\taskmanager", _c, "Open it", "Cancel") == 0) ShellImage.Open(Path.Combine(Environment.SystemDirectory, "taskmgr.exe"), ""); }

        UIElement Services()
        {
            Table(_sl, "Services", _services, C("Name", "Name", 140, Cell("Name")), C("Description", "Description", 240, Cell("Description")), C("Status", "State", 80, Cell("State")), C("Start", "Start", 80, Cell("Start"))); CollectionViewSource.GetDefaultView(_services).SortDescriptions.Add(new SortDescription("Name", ListSortDirection.Ascending));
            var m = new ContextMenu(); Parts.Item(m, "Start Service", () => Service(true)); Parts.Item(m, "Stop Service", () => Service(false)); _sl.ContextMenu = m; return WithFoot(_sl, Act("Services...", () => ShellImage.Open(Path.Combine(Environment.SystemDirectory, "services.msc"), "")));
        }
        void LoadServices() { Task.Run(() => { var l = new List<ServiceRow>(); foreach (var s in ServiceController.GetServices()) using (s) try { l.Add(new ServiceRow { Name = s.ServiceName, Description = s.DisplayName, State = s.Status.ToString(), Start = s.StartType.ToString() }); } catch (Exception e) when (e is InvalidOperationException || e is Win32Exception) { } return l; }).ContinueWith(t => { if (t.IsFaulted) return; _services.Clear(); foreach (var s in t.Result) _services.Add(s); }, TaskScheduler.FromCurrentSynchronizationContext()); }
        async void Service(bool start)
        {
            if (!(_sl.SelectedItem is ServiceRow r)) return; if (!start && AeroProgram.Ask(this, "Task Manager", "Do you want to stop “" + r.Description + "”?", "Programs that need this service may stop working.", @"Apps\taskmanager", _c, "Stop service", "Cancel") != 0) return;
            try { r.State = await Task.Run(() => { using (var s = new ServiceController(r.Name)) { if (start) s.Start(); else s.Stop(); s.WaitForStatus(start ? ServiceControllerStatus.Running : ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10)); return s.Status.ToString(); } }); } catch (Exception e) when (e is InvalidOperationException || e is System.ServiceProcess.TimeoutException) { Refused(start ? "The service could not be started." : "The service could not be stopped.", (e.InnerException ?? e).Message); }
        }

        static UIElement Box(string title, UIElement child) { var g = new DockPanel { Margin = new Thickness(0, 0, 0, 8) }; var t = new TextBlock { Text = title, Style = Parts.Style("Sub"), FontSize = 12, Margin = new Thickness(1, 0, 0, 3) }; DockPanel.SetDock(t, Dock.Top); g.Children.Add(t); g.Children.Add(child); return g; }
        UIElement Performance()
        {
            var g = new Grid { Margin = new Thickness(10) }; g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); g.ColumnDefinitions.Add(new ColumnDefinition()); foreach (var h in new[] { 1.0, .8, .8 }) g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(h, GridUnitType.Star) }); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            void Put(UIElement e, int r, int c, int span = 1) { Grid.SetRow(e, r); Grid.SetColumn(e, c); Grid.SetColumnSpan(e, span); g.Children.Add(e); if (span == 1 && c == 0) ((FrameworkElement)e).Margin = new Thickness(0, 0, 10, 8); } Put(Box("CPU Usage", _lCpu), 0, 0); Put(Box("CPU Usage History", _gCpu), 0, 1); int n = Environment.ProcessorCount; _cores.Rows = n > 10 ? 2 : 1; for (int i = 0; i < n; i++) { var x = new Graph(Color.FromRgb(110, 255, 120)) { Margin = new Thickness(0, 0, i % ((n + _cores.Rows - 1) / _cores.Rows) == (n + _cores.Rows - 1) / _cores.Rows - 1 ? 0 : 3, _cores.Rows == 2 && i < n / 2 ? 3 : 0), MinHeight = 24 }; AutomationProperties.SetName(x, "Processor " + (i + 1)); _core.Add(x); _cores.Children.Add(x); } Put(Box("Usage of each logical processor", _cores), 1, 0, 2); Put(Box("Memory", _lMemory), 2, 0); Put(Box("Physical Memory Usage History", _gMemory), 2, 1);
            var facts = new Grid(); foreach (var w in new[] { 1, 1 }) facts.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(w, GridUnitType.Star) }); int col = 0; foreach (var b in new[] { Tuple.Create("Physical Memory (MB)", new[] { "Total", "Cached", "Available", "Kernel" }), Tuple.Create("System", new[] { "Handles", "Threads", "Up Time", "Commit (GB)" }) }) { var p = new Grid { Margin = new Thickness(0, 0, col == 0 ? 20 : 0, 0) }; p.ColumnDefinitions.Add(new ColumnDefinition()); p.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto }); int r = 0; p.RowDefinitions.Add(new RowDefinition()); var head = new TextBlock { Text = b.Item1, FontWeight = FontWeights.SemiBold, FontSize = 12, Margin = new Thickness(0, 0, 0, 3) }; Grid.SetColumnSpan(head, 2); p.Children.Add(head); foreach (var f in b.Item2) { r++; p.RowDefinitions.Add(new RowDefinition()); var a = new TextBlock { Text = f, FontSize = 12 }; var v = new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right }; Grid.SetRow(a, r); Grid.SetRow(v, r); Grid.SetColumn(v, 1); p.Children.Add(a); p.Children.Add(v); _facts[f] = v; } Grid.SetColumn(p, col++); facts.Children.Add(p); }
            var foot = new DockPanel(); var more = Act("Resource Monitor...", () => ShellImage.Open(Path.Combine(Environment.SystemDirectory, "perfmon.exe"), "/res")); more.VerticalAlignment = VerticalAlignment.Bottom; DockPanel.SetDock(more, Dock.Right); foot.Children.Add(more); foot.Children.Add(facts); Put(foot, 3, 0, 2); return g;
        }

        // --- readings -----------------------------------------------------------------------------------------------------
        async void Tick()
        {
            if (_reading) return; _reading = true; try { bool wins = _tabs.SelectedIndex == 0 && WindowState != WindowState.Minimized; List<TaskWindows.Item> w = null; var l = await Task.Run(() => { if (wins) w = TaskWindows.All(); return _data.Read(); }); _all = l; Fill(w); } finally { _reading = false; }
        }
        void Fill(List<TaskWindows.Item> w)
        {
            double total = _data.Now.Total.ToInt64(), avail = _data.Now.Available.ToInt64(), page = _data.Now.Page.ToInt64(), mem = total > 0 ? 100 * (1 - avail / total) : 0; _sProcesses.Text = "Processes: " + _all.Count; _sCpu.Text = "CPU Usage: " + Math.Round(_data.Cpu) + "%"; _sMemory.Text = "Physical Memory: " + Math.Round(mem) + "%";
            _gCpu.Add(_data.Cpu); _gMemory.Add(mem); for (int i = 0; i < _core.Count && i < _data.Cores.Length; i++) _core[i].Add(_data.Cores[i]); if (WindowState == WindowState.Minimized) return; _lCpu.Set(_data.Cpu, Math.Round(_data.Cpu) + " %"); AutomationProperties.SetName(_lCpu, "CPU usage " + Math.Round(_data.Cpu) + " percent"); _lMemory.Set(mem, Parts.Bytes((long)((total - avail) * page)));
            if (_tabs.SelectedIndex == 3) { string Mb(double pages) => (pages * page / 1048576).ToString("#,0"); _facts["Total"].Text = Mb(total); _facts["Available"].Text = Mb(avail); _facts["Cached"].Text = Mb(_data.Now.Cache.ToInt64()); _facts["Kernel"].Text = Mb(_data.Now.KernelTotal.ToInt64()); _facts["Handles"].Text = _data.Now.Handles.ToString("#,0"); _facts["Threads"].Text = _data.Now.Threads.ToString("#,0"); _facts["Commit (GB)"].Text = (_data.Now.Commit.ToInt64() * page / 1073741824).ToString("0.0") + " / " + (_data.Now.Limit.ToInt64() * page / 1073741824).ToString("0.0"); var up = TimeSpan.FromMilliseconds(GetTickCount64()); _facts["Up Time"].Text = (up.Days > 0 ? up.Days + ":" : "") + up.ToString(@"hh\:mm\:ss"); }
            if (_tabs.SelectedIndex == 1 || _byId.Count == 0) Show1(); if (w != null) ShowWindows(w); if (_tabs.SelectedIndex == 4) ShowNets();
        }
        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
        void Show1()
        {
            bool all = _others.IsChecked == true; var keep = new HashSet<int>(); foreach (var r in _all) { if (!all && r.Session != TaskData.OwnSession) continue; keep.Add(r.Id); if (!_byId.TryGetValue(r.Id, out var x) || x.R.Created != r.Created) { if (x != null) _rows.Remove(x); x = new ProcessRow { R = r }; _byId[r.Id] = x; _rows.Add(x); if (r.Path != null) { var y = x; ShellImage.Load(r.Path, 16, false, i => y.Icon = i); } } x.Cpu = r.Cpu; x.Memory = r.Memory; }
            foreach (var id in _byId.Keys.Where(k => !keep.Contains(k)).ToArray()) { _rows.Remove(_byId[id]); _byId.Remove(id); }
        }
        void ShowWindows(List<TaskWindows.Item> w)
        {
            var own = new System.Windows.Interop.WindowInteropHelper(this).Handle; w.RemoveAll(x => x.Handle == own); foreach (var x in _windows.Where(r => w.All(i => i.Handle != r.W.Handle)).ToArray()) _windows.Remove(x);
            foreach (var i in w) { var r = _windows.FirstOrDefault(x => x.W.Handle == i.Handle); if (r == null) { r = new WindowRow { W = i }; _windows.Add(r); var path = _all.FirstOrDefault(p => p.Id == i.Process)?.Path; var y = r; if (path != null) { var glossy = ShellImage.Themed(AppIcons.Find(null, path), 16); if (glossy != null) r.Icon = glossy; else ShellImage.Load(path, 16, false, p => y.Icon = p); } } r.Title = i.Title; r.State = i.Hung ? "Not Responding" : "Running"; }
        }
        void ShowNets()
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces()) { if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue; IPInterfaceStatistics s; try { s = n.GetIPStatistics(); } catch (NetworkInformationException) { continue; } long i = s.BytesReceived, o = s.BytesSent, t = Stopwatch.GetTimestamp(); if (!_net.TryGetValue(n.Id, out var x)) { if (i + o == 0) continue; x = AddNet(n.Name, n.Description); _net[n.Id] = x; x.In = i; x.Out = o; x.Tick = t; } double sec = (t - x.Tick) / (double)Stopwatch.Frequency; if (sec < .2) continue; Speed(x, (i - x.In) / sec, (o - x.Out) / sec, i, o); x.In = i; x.Out = o; x.Tick = t; }
        }
        Net AddNet(string name, string about) { var x = new Net { Graph = new Graph(Color.FromRgb(255, 214, 90), true, 10) { Height = 96 }, Speed = new TextBlock { FontSize = 12 }, Total = new TextBlock { FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right } }; var p = new StackPanel { Margin = new Thickness(0, 0, 8, 14) }; p.Children.Add(new TextBlock { Text = name, Style = Parts.Style("H2"), Margin = new Thickness(0) }); p.Children.Add(new TextBlock { Text = about, Style = Parts.Style("Sub"), Margin = new Thickness(0, 0, 0, 4) }); p.Children.Add(x.Graph); p.Children.Add(new Grid { Margin = new Thickness(0, 3, 0, 0), Children = { x.Speed, x.Total } }); _nets.Children.Add(p); return x; }
        static void Speed(Net x, double i, double o, long ti, long to) { x.Graph.Add((i + o) / 1024); x.Speed.Text = "Receiving " + Parts.Bytes((long)i) + "/s, sending " + Parts.Bytes((long)o) + "/s"; x.Total.Text = "Total " + Parts.Bytes(ti) + " / " + Parts.Bytes(to); }

        /// <summary>Invented figures: pictures for the documentation must not show what runs on the computer they are made on.</summary>
        public static void Pictures(AeroContext c, string folder)
        {
            var names = new[] { Tuple.Create("explorer.exe", "Windows Explorer", 4120), Tuple.Create("AeroExplorer.exe", "Aero Explorer", 5344), Tuple.Create("AeroStart.exe", "Aero Start", 5120), Tuple.Create("dwm.exe", "Desktop Window Manager", 1388), Tuple.Create("winword.exe", "Microsoft Word", 9012), Tuple.Create("wmplayer.exe", "Windows Media Player", 7740), Tuple.Create("AeroGadgets.exe", "Aero Gadgets", 6012), Tuple.Create("sihost.exe", "Shell Infrastructure Host", 3980), Tuple.Create("AeroTasks.exe", "Aero Task Manager", 8800), Tuple.Create("vlc.exe", "VLC media player", 7204) }; var r = new Random(5);
            foreach (var page in new[] { 1, 3 })
            {
                var w = new TasksWindow(c, true); w._all = names.Select((n, i) => new TaskRow { Name = n.Item1, Description = n.Item2, Id = n.Item3, User = "Sample", Session = TaskData.OwnSession, Memory = (long)(r.NextDouble() * 180e6 + 9e6), Cpu = i == 5 ? 4 : r.Next(0, 3), Created = i }).ToList(); w._data.Read(); w._data.Read(); double v = 30; w._tabs.SelectedIndex = page; for (int i = 0; i < 170; i++) { v = Math.Max(4, Math.Min(94, v + r.Next(-15, 16) + (32 - v) * .12)); w._data.Cpu = v; for (int k = 0; k < w._data.Cores.Length; k++) w._data.Cores[k] = Math.Max(0, Math.Min(100, v + r.Next(-26, 27))); w._gCpu.Add(v); w._gMemory.Add(46 + Math.Sin(i / 22.0) * 4); foreach (var g in w._core) g.Add(Math.Max(1, Math.Min(99, v + r.Next(-26, 27)))); }
                w._data.Now = new TaskData.Memory { Page = new IntPtr(4096), Total = new IntPtr(4194304), Available = new IntPtr(2202009), Cache = new IntPtr(1290240), KernelTotal = new IntPtr(262144), Commit = new IntPtr(2621440), Limit = new IntPtr(5242880), Handles = 61240, Threads = 1482 }; w.Fill(null); foreach (var x in w._rows) x.Icon = Art.Icon(c.Paths.Icons, x.Name.StartsWith("Aero") ? "app" : AppIcons.Find(null, @"C:\x\" + x.Name) is string a ? "Apps\\" + a : "application", 16); w._facts["Up Time"].Text = "02:14:36"; w._sProcesses.Text = "Processes: 142"; AeroProgram.Shot(w, c, @"Apps\taskmanager", Path.Combine(folder, "Tasks-" + (page == 1 ? "Processes" : "Performance") + ".png"));
            }
        }
    }
}
