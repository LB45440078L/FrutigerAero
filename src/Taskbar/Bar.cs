using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroTaskbar
{
    /// <summary>A glass taskbar, lying exactly over the Windows one.</summary>
    sealed class Bar : Window
    {
        public const string WindowTitle = "Aero taskbar";
        public static readonly Effect TextShadow = Shadow(); static Effect Shadow() { var e = new DropShadowEffect { Color = Color.FromRgb(0, 14, 26), BlurRadius = 5, ShadowDepth = 0, Opacity = .95 }; e.Freeze(); return e; }
        readonly AeroContext _c; readonly Grid _root = new Grid(); readonly StackPanel _tasks = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center }; readonly Border _glass = new Border(), _gloss = new Border(); readonly Button _orb = Bare(); readonly Border _orbLight = new Border { Opacity = 0 }; readonly Tray _tray; readonly Border _middle = new Border();
        readonly Dictionary<string, TaskButton> _buttons = new Dictionary<string, TaskButton>(); List<App> _apps = new List<App>(); List<string> _order = new List<string>(); readonly TaskbarPins _pins; readonly Shortcuts _keys; readonly Osd _osd; List<string> Order => _pins.Order(_order); readonly HashSet<IntPtr> _attention = new HashSet<IntPtr>(); readonly Preview _preview;
        readonly DispatcherTimer _soon = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(70) }, _titles = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }, _slow = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) }, _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) }; readonly List<IntPtr> _hooks = new List<IntPtr>(); readonly WinEvent _event; IntPtr _h, _active; uint _shellMsg, _createdMsg; Process _guard; bool _leaving, _yield; int _guardStarts;
        delegate void WinEvent(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, WinEvent p, uint pid, uint tid, uint f); [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr h); [DllImport("user32.dll")] static extern bool RegisterShellHookWindow(IntPtr h); [DllImport("user32.dll")] static extern bool DeregisterShellHookWindow(IntPtr h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string s);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f); [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h, int i, int v); [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, uint f); [DllImport("user32.dll")] static extern bool GetMonitorInfoW(IntPtr m, ref MONITOR i); [StructLayout(LayoutKind.Sequential)] struct MONITOR { public int Size; public RECT All, Work; public uint Flags; }
        internal static Button Bare() { var t = new ControlTemplate(typeof(Button)) { VisualTree = new FrameworkElementFactory(typeof(ContentPresenter)) }; t.Seal(); return new Button { Focusable = false, Template = t, HorizontalContentAlignment = HorizontalAlignment.Stretch, VerticalContentAlignment = VerticalAlignment.Stretch }; }

        public Bar(AeroContext c)
        {
            _c = c; _pins = TaskbarPins.Load(c.Paths); _keys = new Shortcuts(c); _osd = new Osd(c); Title = WindowTitle; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Focusable = false; WindowStartupLocation = WindowStartupLocation.Manual; Background = Brushes.Transparent; AllowsTransparency = true; FontFamily = new FontFamily("Segoe UI"); FontSize = 12; Foreground = Brushes.White; UseLayoutRounding = true; Height = 48; Width = 1200;
            _event = OnWinEvent; _preview = new Preview(c, this); _tray = new Tray(c, this); _root.Children.Add(_glass); _root.Children.Add(_gloss); var d = new DockPanel { LastChildFill = true }; BuildOrb(); DockPanel.SetDock(_tray, Dock.Right); d.Children.Add(_tray); DockPanel.SetDock(_orb, Dock.Left); d.Children.Add(_orb); _middle.Child = _tasks; _middle.Background = Brushes.Transparent; _middle.ClipToBounds = true; d.Children.Add(_middle); _root.Children.Add(d); Content = _root;
            MouseRightButtonUp += (s, e) => { if (!e.Handled) BarMenu(); }; _soon.Tick += (s, e) => { _soon.Stop(); Refresh(); }; _titles.Tick += (s, e) => { _titles.Stop(); Refresh(); }; _slow.Tick += (s, e) => { _slow.Stop(); ReadOrder(); }; _tick.Tick += (s, e) => { _tray.Beat(); if (_yield && DateTime.UtcNow - _yieldAt > TimeSpan.FromSeconds(12)) _yield = false; KeepAbove(); WatchGuard(); }; _middle.SizeChanged += (s, e) => Refresh(); c.SettingsChanged += () => { Paint(); _drawn = null; Refresh(); _tray.Panel.Leave(); if (_h != IntPtr.Zero) { _tray.Icons.Configure(_c.Settings.AeroPanels, _h); _keys.Configure(_h); _tray.Update(); } }; Paint();
        }

        // --- look ------------------------------------------------------------------------------------------------------
        void Paint()
        {
            var s = _c.Settings; var a = Tint.Parse(s.AccentHex); double k = s.GlassIntensity / 100.0; bool light = s.TaskbarTone == Choice.BarLight, dark = s.TaskbarTone == Choice.BarDark; var body = dark ? new Tint(10, 16, 22) : light ? a.Mix(Tint.White, .5) : a.Mix(new Tint(0, 30, 56), .42); Color C(Tint t, double al) => Color.FromArgb((byte)(255 * Math.Min(1, al)), t.R, t.G, t.B);
            // Mostly clear: the desktop shows through. Without transparency it becomes an ordinary solid bar.
            double o = s.Transparency ? .20 + .26 * k : 1; _glass.Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(C(body.Mix(Tint.White, .18), o), 0), new GradientStop(C(body, o * .92), .5), new GradientStop(C(body.Mix(Tint.Black, .28), o * 1.12), .5), new GradientStop(C(body.Mix(a, .35), o), 1) }, 90);
            var shine = new DrawingBrush { Stretch = Stretch.Fill }; var g = new DrawingGroup(); using (var dc = g.Open())
            {
                dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb((byte)(70 + 60 * k), 255, 255, 255), Color.FromArgb((byte)(12 + 18 * k), 255, 255, 255), 90), null, new Rect(0, 2, 1600, 21)); dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(120, 0, 16, 30)), null, new Rect(0, 0, 1600, 1)); dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(165, 255, 255, 255)), null, new Rect(0, 1, 1600, 1));
                foreach (var x in new[] { 90.0, 250, 640, 1010, 1330 }) { var b = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 255, 255, 255), 0), new GradientStop(Color.FromArgb((byte)(16 + 26 * k), 255, 255, 255), .4), new GradientStop(Color.FromArgb(0, 255, 255, 255), 1) }, 0); dc.DrawGeometry(b, null, new PathGeometry(new[] { new PathFigure(new Point(x + 40, 2), new PathSegment[] { new LineSegment(new Point(x + 150, 2), false), new LineSegment(new Point(x + 100, 48), false), new LineSegment(new Point(x - 10, 48), false) }, true) })); }
                dc.DrawRectangle(new LinearGradientBrush(Color.FromArgb(0, 255, 255, 255), C(a.Mix(Tint.White, .55), .16 + .2 * k), 90), null, new Rect(0, 32, 1600, 16));
            }
            shine.Drawing = g; shine.Freeze(); _gloss.Background = shine; _gloss.IsHitTestVisible = false;
        }
        void BuildOrb()
        {
            _orb.Width = 60; _orb.ToolTip = "Start"; AutomationProperties.SetName(_orb, "Start"); var pic = new Image { Source = Art.Icon(_c.Paths.Icons, @"Apps\start", 128), Width = 45, Height = 45, VerticalAlignment = VerticalAlignment.Center }; RenderOptions.SetBitmapScalingMode(pic, BitmapScalingMode.HighQuality);
            _orbLight.Background = new RadialGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(200, 190, 240, 255), 0), new GradientStop(Color.FromArgb(120, 90, 200, 255), .55), new GradientStop(Color.FromArgb(0, 60, 170, 255), 1) }); _orbLight.IsHitTestVisible = false; _orb.Content = new Grid { Background = Brushes.Transparent, Children = { pic, _orbLight } };
            void Light(bool on) => _orbLight.BeginAnimation(OpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(on ? .75 : 0, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? 180 : 0))); _orb.MouseEnter += (s, e) => Light(true); _orb.MouseLeave += (s, e) => Light(false);
            _orb.Click += (s, e) => { _preview.Close(true); if (_c.Settings.AeroStart && (System.Windows.Input.Keyboard.Modifiers & ModifierKeys.Shift) == 0) Companion.Open(_c.Paths, Companion.Start); else System.Threading.Tasks.Task.Run(() => Keys.Send(0x11, 0x1B)); }; _orb.MouseRightButtonUp += (s, e) => { e.Handled = true; QuickMenu(); };
        }

        // --- life ------------------------------------------------------------------------------------------------------
        int _waits;
        /// <summary>While signing in the taskbar of Windows may not be there yet. This one then waits for up to a minute instead of giving up.</summary>
        public void Begin()
        {
            if (_leaving) return; if (SignIn.DesktopReady || _waits++ >= 240) { Start(); return; } if (_waits == 1) _c.Engine.Log.Info("Aero taskbar: waiting for the Windows taskbar.");
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) }; t.Tick += (s, e) => { t.Stop(); Begin(); }; t.Start();
        }
        void Start()
        {
            if (WindowsBar.AutoHide) { _c.Engine.Log.Info("Aero taskbar: Windows hides its taskbar automatically, so it is left alone."); Application.Current.Shutdown(); return; }
            Place(); Show(); _h = new WindowInteropHelper(this).Handle; SetWindowLongW(_h, -20, GetWindowLongW(_h, -20) | 0x80 | 0x08000000); // tool window that never takes the focus
            HwndSource.FromHwnd(_h).AddHook(Message); _shellMsg = RegisterWindowMessageW("SHELLHOOK"); _createdMsg = RegisterWindowMessageW("TaskbarCreated"); RegisterShellHookWindow(_h); foreach (var ev in new uint[] { 3, 0x8017, 0x8018, 0x8003 }) _hooks.Add(SetWinEventHook(ev, ev, IntPtr.Zero, _event, 0, 0, 2));
            WatchFocus(); Microsoft.Win32.SystemEvents.DisplaySettingsChanged += Moved; DpiChanged += (s, e) => Moved(s, e); _active = Desk.Active(); Refresh(); _tray.Update(); _tray.Icons.Configure(_c.Settings.AeroPanels, _h); _keys.Configure(_h); _tick.Start(); WatchGuard(); ReadOrder(); LoadApps();
            // The Windows taskbar disappears only now that this one is drawn and guarded.
            Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() => { if (!_leaving && WindowsBar.Hide()) { KeepAbove(); _c.Engine.Log.Info("Aero taskbar shown"); } else if (!_leaving) { _c.Engine.Log.Warn("Aero taskbar: the Windows taskbar was not found."); Application.Current.Shutdown(); } }));
        }
        void Moved(object s, EventArgs e) => Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { Place(); _slow.Start(); }));
        public void Leave()
        {
            if (_leaving) return; _leaving = true; _keys.Dispose(); _osd.Close(); _tray.Leave(); _tick.Stop(); _soon.Stop(); _slow.Stop(); _titles.Stop(); Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= Moved; foreach (var h in _hooks) UnhookWinEvent(h); _hooks.Clear(); if (_focusHook != IntPtr.Zero) UnhookWinEvent(_focusHook); if (_h != IntPtr.Zero) DeregisterShellHookWindow(_h); WindowsBar.Show(); _c.Engine.Log.Info("Aero taskbar closed; the Windows taskbar is back");
        }
        IntPtr _focusHook; void WatchFocus() { if (_focusHook != IntPtr.Zero) UnhookWinEvent(_focusHook); Native.GetWindowThreadProcessId(WindowsBar.Handle, out var pid); _focusHook = SetWinEventHook(0x8005, 0x8005, IntPtr.Zero, _event, pid, 0, 0); }
        void WatchGuard()
        {
            if (_leaving || _guard != null && !_guard.HasExited) return; if (_guardStarts++ > 5) { Application.Current.Shutdown(); return; } // without a guard the Windows taskbar would not be safe
            _guard?.Dispose(); _guard = WindowsBar.StartGuard();
        }
        void Place()
        {
            if (!Native.GetWindowRect(WindowsBar.Handle, out var r) || r.Width < 200) return; double k = Screens.Scale; Screens.Place(this, new Rect(r.Left / k, r.Top / k, r.Width / k, r.Height / k));
        }
        /// <summary>Windows raises its own taskbar now and then. It stays invisible, but this one must be the one in front.</summary>
        void KeepAbove()
        {
            if (_h == IntPtr.Zero || _leaving) return; var real = WindowsBar.Handle; if (real == IntPtr.Zero) return; bool full = FullScreen(real); if ((full || _yield) == IsVisible) { if (IsVisible) { _preview.Close(true); _tray.Panel.Leave(); Hide(); } else { Place(); Show(); } }
            if (!_yield) WindowsBar.Hide(); if (!IsVisible) return; for (var h = Desk.GetWindow(_h, 3); h != IntPtr.Zero; h = Desk.GetWindow(h, 3)) if (h == real) { SetWindowPos(_h, new IntPtr(-1), 0, 0, 0, 0, 0x13); break; }
        }
        bool FullScreen(IntPtr real)
        {
            var f = Desk.GetForegroundWindow(); if (f == IntPtr.Zero || f == _h) return false; var c = Native.ClassOf(f); if (c == "Progman" || c == "WorkerW" || c == "Shell_TrayWnd" || c == "XamlExplorerHostIslandWindow" || c == "Windows.UI.Core.CoreWindow") return false; Native.GetWindowThreadProcessId(f, out var pid); if (pid == Process.GetCurrentProcess().Id) return false;
            var m = MonitorFromWindow(f, 2); if (m != MonitorFromWindow(real, 2)) return false; var i = new MONITOR { Size = Marshal.SizeOf(typeof(MONITOR)) }; return GetMonitorInfoW(m, ref i) && Native.GetWindowRect(f, out var r) && r.Left <= i.All.Left && r.Top <= i.All.Top && r.Right >= i.All.Right && r.Bottom >= i.All.Bottom;
        }

        // --- news from Windows -----------------------------------------------------------------------------------------
        IntPtr Message(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool done)
        {
            if (msg == 0x21) { done = true; return new IntPtr(3); } // clicks never take the focus away from the window in use
            if (msg == TrayLink.CopyData) { if (_tray.Icons.Take(l)) { done = true; return new IntPtr(1); } }
            else if (msg == Shortcuts.Pressed) { done = true; Shortcut((char)w.ToInt32()); }
            else if (msg == Shortcuts.HotKey && Shortcuts.Step(w) is int step) { done = true; Louder(step); }
            else if (msg == _createdMsg) { if (w == Native.OwnRequest) return IntPtr.Zero; _tray.Icons.Again(); _keys.Again(); Place(); WatchFocus(); _yield = false; _slow.Start(); Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(KeepAbove)); }
            else if (msg == _shellMsg) { int code = w.ToInt32(); if (code == 0x8006) _attention.Add(l); if (code == 1 || code == 2 || code == 0x8006) Soon(); else if (code == 6 && (_preview.IsVisible || _c.Settings.TaskbarCombine == Choice.Never || _c.Settings.TaskbarCombine == Choice.WhenFull)) { if (!_titles.IsEnabled) _titles.Start(); } if (code == 1 || code == 2) { _slow.Stop(); _slow.Start(); } }
            return IntPtr.Zero;
        }
        void OnWinEvent(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time)
        {
            if (ev == 0x8005) { _yieldAt = DateTime.UtcNow; if (Native.ClassOf(Desk.GetForegroundWindow()) == "Shell_TrayWnd") Reveal(); return; } // the focus moves within the Windows taskbar
            if (obj != 0 || child != 0) return;
            if (ev == 3)
            {
                if (_menu != null) _menu.IsOpen = false;
                // Windows+T and Windows+B put the keyboard on the Windows taskbar. Then it is shown, with everything a keyboard or screen reader needs, until the focus moves on.
                bool tray = Native.ClassOf(h) == "Shell_TrayWnd"; if (tray) Reveal(); else { _yield = false; Keys.Recent(0x5B); Keys.Recent(0x5C); Keys.Recent(0x54); Keys.Recent(0x42); } // forget earlier key presses
                var a = Desk.Active(); if (!tray) _active = a; _attention.Remove(a); KeepAbove(); Soon();
            }
            else if (Desk.IsWindow(h) || ev == 0x8003) Soon();
        }
        void Reveal() { bool win = Keys.Recent(0x5B) | Keys.Recent(0x5C), key = Keys.Recent(0x54) | Keys.Recent(0x42); if (!win || !key || _yield) return; _yield = true; _yieldAt = DateTime.UtcNow; WindowsBar.Show(); KeepAbove(); }
        DateTime _yieldAt;
        void Soon() { if (!_soon.IsEnabled) _soon.Start(); }
        void ReadOrder() => System.Threading.Tasks.Task.Run(() => WindowsBar.Apps()).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() => { if (t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && t.Result.Count > 0 && !t.Result.SequenceEqual(_order)) { _order = t.Result; Refresh(); } })));
        DateTime _appsAt; void LoadApps()
        {
            _appsAt = DateTime.UtcNow; var t = new Thread(() => { List<App> l; try { l = Desk.Installed(); } catch (Exception e) when (e is COMException || e is InvalidCastException || e is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { return; } Dispatcher.BeginInvoke(new Action(() => { _apps = l; foreach (var b in _buttons.Values) b.Picture = null; Refresh(); })); }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start();
        }

        // --- buttons ---------------------------------------------------------------------------------------------------
        List<Group> Groups()
        {
            var l = new List<Group>(); var by = new Dictionary<string, Group>(StringComparer.OrdinalIgnoreCase); App Of(string id) => _apps.FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase)); foreach (var id in Order) if (!by.ContainsKey(id) && !Twin(Of(id))) { var g = new Group { Key = id, Pinned = true, App = Of(id) }; g.Name = g.App?.Name; by[id] = g; l.Add(g); }
            foreach (var w in Desk.Windows()) { var k = Stand(w) ?? Desk.KeyOf(w, _apps, Order); if (!by.TryGetValue(k, out var g)) { by[k] = g = new Group { Key = k, App = Of(k) }; g.Name = g.App?.Name; l.Add(g); } g.Windows.Add(w); if (g.Name == null) g.Name = Describe(w); }
            if (_apps.Count > 0 && l.Any(g => g.App == null && g.Windows.Count > 0) && DateTime.UtcNow - _appsAt > TimeSpan.FromMinutes(10)) LoadApps(); // something installed since
            return l.Where(g => g.Windows.Count > 0 || g.App != null).ToList();
        }
        /// <summary>A window of our Notepad belongs to the button of the Notepad it stands in for, or to its own button when that one is not on the taskbar.</summary>
        string Stand(OpenWindow w) { var r = StandIns.Ours(w.Exe); return r == null ? null : Pinned(r) ?? _apps.FirstOrDefault(a => Ours(a) == r)?.Id; }
        static StandIns.Rule Ours(App a) => a == null ? null : StandIns.Ours(a.Target) ?? StandIns.Ours(a.Id);
        string Pinned(StandIns.Rule r) => _apps.Where(a => Order.Contains(a.Id, StringComparer.OrdinalIgnoreCase) && StandIns.For(a.Id, a.Target) == r && StandIns.Path(_c.Settings, _c.Paths, a.Id, a.Target) != null).OrderBy(a => a.Id.StartsWith("{", StringComparison.Ordinal)).FirstOrDefault()?.Id;
        /// <summary>The taskbar of Windows lists our running program beside the one it stands in for. Here they are one button.</summary>
        bool Twin(App a) { var r = Ours(a); return r != null && Pinned(r) != null; }
        static string Describe(OpenWindow w) { try { if (w.Exe != null) { var d = FileVersionInfo.GetVersionInfo(w.Exe).FileDescription; if (!string.IsNullOrWhiteSpace(d)) return d; } } catch (IOException) { } return w.Title; }
        string _drawn; double _drawnAt;
        /// <summary>Windows reports far more than concerns the taskbar, every tooltip that goes for instance. Only when a button would look different are they touched.</summary>
        void Refresh()
        {
            if (_leaving) return; bool titles = _c.Settings.TaskbarCombine == Choice.Never || _c.Settings.TaskbarCombine == Choice.WhenFull; var l = Groups(); var sign = string.Join("\n", l.Select(g => g.Key + "|" + g.Name + "|" + g.Pinned + "|" + (g.App != null) + "|" + string.Join("|", g.Windows.Select(w => w.Handle + (w.Handle == _active ? "*" : "") + (_attention.Contains(w.Handle) ? "!" : "") + (titles ? w.Title : "")))));
            if (sign == _drawn && _drawnAt == _middle.ActualWidth && _buttons.Values.All(b => b.Picture != null)) { foreach (var g in l) if (_buttons.TryGetValue(g.Key, out var b)) b.Group = g; /* titles may have changed, which only the preview shows */ _preview.Update(); return; } _drawn = sign; _drawnAt = _middle.ActualWidth; Show(l);
        }
        void Show(List<Group> groups)
        {
            bool centre = _c.Settings.TaskbarAlign == Choice.Center, labels = _c.Settings.TaskbarCombine == Choice.Never || _c.Settings.TaskbarCombine == Choice.WhenFull; double room = Math.Max(100, (_middle.ActualWidth > 0 ? _middle.ActualWidth : 800) - 8);
            _tasks.HorizontalAlignment = centre ? HorizontalAlignment.Center : HorizontalAlignment.Left; _tasks.Margin = new Thickness(centre ? 0 : 4, 0, 0, 0); var items = new List<Tuple<string, Group, OpenWindow>>();
            foreach (var g in groups) if (labels && g.Windows.Count > 0) foreach (var w in g.Windows) items.Add(Tuple.Create(g.Key + "|" + w.Handle, g, w)); else items.Add(Tuple.Create(g.Key, g, (OpenWindow)null));
            int wide = items.Count(i => i.Item3 != null), narrow = items.Count - wide; double wideAt = wide == 0 ? 0 : Math.Min(172, (room - narrow * 59) / wide - 3);
            if (labels && wide > 0 && wideAt < 90 && _c.Settings.TaskbarCombine == Choice.WhenFull) { labels = false; items = groups.Select(g => Tuple.Create(g.Key, g, (OpenWindow)null)).ToList(); narrow = items.Count; wide = 0; }
            double small = Math.Min(56, Math.Max(36, wide > 0 ? 56 : room / Math.Max(1, narrow) - 3)); wideAt = Math.Max(44, wideAt); var keep = new HashSet<string>(items.Select(i => i.Item1)); foreach (var old in _buttons.Keys.Where(k => !keep.Contains(k)).ToList()) { _tasks.Children.Remove(_buttons[old]); _buttons.Remove(old); }
            for (int n = 0; n < items.Count; n++)
            {
                var key = items[n].Item1; var g = items[n].Item2; var only = items[n].Item3; if (!_buttons.TryGetValue(key, out var b)) { _buttons[key] = b = new TaskButton(); Wire(b); } b.Group = g; b.Only = only; if (_tasks.Children.IndexOf(b) != n) { _tasks.Children.Remove(b); _tasks.Children.Insert(n, b); }
                if (b.Picture == null) Picture(b); var ws = only != null ? new List<OpenWindow> { only } : g.Windows; bool active = ws.Any(w => w.Handle == _active); b.Set(only?.Title ?? g.Name ?? g.Key, ws.Count > 0, active, ws.Count, ws.Any(w => _attention.Contains(w.Handle)), only?.Title, only != null ? wideAt : small);
            }
            _preview.Update();
        }
        static void Picture(TaskButton b)
        {
            var g = b.Group; if (g.App != null) { ShellImage.LoadApp(g.App.Id, g.App.Target, 64, i => b.Picture = i); if (b.Picture != null) return; }
            var w = g.Windows.FirstOrDefault(); if (w == null) return; b.Picture = ShellImage.Themed(AppIcons.Find(w.AppId, w.Exe), 64) ?? (g.App != null ? null : Desk.Icon(w.Handle)); if (b.Picture == null && w.Exe != null) ShellImage.Load(w.Exe, 64, false, i => { if (b.Picture == null) b.Picture = i; });
        }
        void Wire(TaskButton b)
        {
            b.Click += (s, e) => { if ((System.Windows.Input.Keyboard.Modifiers & ModifierKeys.Shift) != 0) Launch(b.Group); else Clicked(b); }; b.MouseDown += (s, e) => { if (e.ChangedButton == MouseButton.Middle) { Launch(b.Group); e.Handled = true; } };
            b.MouseRightButtonUp += (s, e) => { e.Handled = true; TaskMenu(b); }; b.MouseEnter += (s, e) => _preview.Over(b); b.MouseLeave += (s, e) => _preview.Out();
            double from = double.NaN; bool moved = false; b.PreviewMouseLeftButtonDown += (s, e) => { from = e.GetPosition(_tasks).X; moved = false; }; b.PreviewMouseMove += (s, e) =>
            {
                if (e.LeftButton != MouseButtonState.Pressed || double.IsNaN(from)) return; double x = e.GetPosition(_tasks).X; if (!moved && Math.Abs(x - from) < 16) return; moved = true; _preview.Close(true);
                var over = _tasks.Children.OfType<TaskButton>().FirstOrDefault(o => { double at = o.TranslatePoint(new Point(), _tasks).X; return x >= at && x < at + o.ActualWidth; }); if (over == null || over == b || over.Group == b.Group || !b.Group.Pinned || !over.Group.Pinned || Kept(b.Group) is false || Kept(over.Group) is false) return; Own(); _pins.Move(b.Group.Key, over.Group.Key, _order); Refresh();
            };
            b.PreviewMouseLeftButtonUp += (s, e) => { from = double.NaN; if (!moved) return; moved = false; e.Handled = true; b.ReleaseMouseCapture(); }; // a button that was moved is not pressed
            b.AllowDrop = true; DispatcherTimer drag = null; b.DragEnter += (s, e) => { drag?.Stop(); drag = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) }; drag.Tick += (o, a) => { drag.Stop(); var w = Windows(b).FirstOrDefault(); if (w != null) Desk.Activate(w.Handle); }; drag.Start(); }; b.DragLeave += (s, e) => drag?.Stop(); b.DragOver += (s, e) => { e.Effects = DragDropEffects.Link; e.Handled = true; };
        }
        internal static List<OpenWindow> Windows(TaskButton b) => b.Only != null ? new List<OpenWindow> { b.Only } : b.Group.Windows;
        void Clicked(TaskButton b)
        {
            var w = Windows(b); if (w.Count == 0) { _preview.Close(true); Launch(b.Group); return; } if (w.Count > 1) { _preview.Toggle(b); return; } _preview.Close(true); if (w[0].Handle == _active && !Desk.IsIconic(w[0].Handle)) Desk.Minimize(w[0].Handle); else Desk.Activate(w[0].Handle);
        }
        void Launch(Group g, bool windows = false) { var own = g.App == null || windows ? null : StandIns.Path(_c.Settings, _c.Paths, g.App.Id, g.App.Target); if (own != null) { Native.PassFocusOn(); ShellImage.Open(own, StandIns.Args(g.App.Id, g.App.Target)); } else if (g.App != null && g.App.Id == "Microsoft.Windows.Explorer") ShellImage.Folder(); else if (g.App != null) ShellImage.Open("explorer.exe", "\"shell:AppsFolder\\" + g.App.Id + "\""); else { var x = g.Windows.FirstOrDefault()?.Exe; if (x != null) ShellImage.Open(x); } }

        // --- menus -----------------------------------------------------------------------------------------------------
        ContextMenu _menu; ContextMenu Menu(FrameworkElement at) { _preview.Close(true); _menu = new ContextMenu { PlacementTarget = at, Placement = PlacementMode.Top, StaysOpen = false }; _menu.Opened += (s, e) => { if (PresentationSource.FromVisual((ContextMenu)s) is HwndSource h) { SetForegroundWindow(h.Handle); ((ContextMenu)s).Focus(); } }; return _menu; }
        void TaskMenu(TaskButton b)
        {
            if ((System.Windows.Input.Keyboard.Modifiers & ModifierKeys.Shift) != 0) { JumpList(b.Group); return; } // the menu of Windows
            var g = b.Group; var w = Windows(b).ToList(); var own = g.App == null ? null : StandIns.Path(_c.Settings, _c.Paths, g.App.Id, g.App.Target); var l = new List<Tuple<string, string, Action>> { Tuple.Create(g.Name ?? "Open", (string)null, (Action)(() => Launch(g))) }; if (own != null) l.Add(Tuple.Create("Open the Windows version", "application", (Action)(() => Launch(g, true))));
            if (g.App != null) { bool on = Kept(g); l.Add(Tuple.Create(on ? "Unpin from the taskbar" : "Pin to the taskbar", "pin", (Action)(() => { Own(); _pins.Set(g.Key, !on, _order); Refresh(); }))); } if (w.Count > 0) l.Add(Tuple.Create(w.Count > 1 ? "Close all " + w.Count + " windows" : "Close window", "delete", (Action)(() => { foreach (var x in w) Desk.Close(x.Handle); })));
            _preview.Close(true); if (_c.Settings.AeroPanels) { _tray.Panel.Toggle(new JumpPanel(g, b.Picture, own ?? g.App?.Target ?? w.FirstOrDefault()?.Exe, l), b); return; }
            var m = Menu(b); foreach (var x in l) { var i = Parts.Item(m, x.Item1, x.Item3); if (x.Item2 == null) i.FontWeight = FontWeights.SemiBold; } m.IsOpen = true;
        }
        // Windows lists running programs beside the pinned ones. Whether a running program is pinned as well is told by its own notes about the taskbar.
        bool Kept(Group g) => _pins.Own != null ? _pins.Has(g.Key, _order) : g.Pinned && (g.Windows.Count == 0 || WindowsBar.Pinned(g.Key, g.Name));
        void Own() { if (_pins.Own != null) return; var names = Groups().ToDictionary(g => g.Key, g => g, StringComparer.OrdinalIgnoreCase); _pins.Own = _order.Where(id => names.TryGetValue(id, out var g) && Kept(g)).ToList(); }

        // --- shortcuts and the volume keys -----------------------------------------------------------------------------
        void Shortcut(char k)
        {
            _preview.Close(true); if (k >= '0' && k <= '9') { int n = k == '0' ? 9 : k - '1'; var all = _tasks.Children.OfType<TaskButton>().GroupBy(b => b.Group).Select(g => g.First()).ToList(); if (n < all.Count) Clicked(all[n]); return; }
            if (k == 'X') { QuickMenu(); return; } if (_tray.Shortcut(k)) return; Native.PassFocusOn(); if (k == 'I') ShellImage.Open(_c.Paths.AppExe, "/page Control"); else if (k == 'S' || k == 'Q') Companion.Open(_c.Paths, Companion.Search); else if (k == 'W') Companion.Open(_c.Paths, Companion.Gadgets, "/gallery"); else if (k == 'E') ShellImage.Folder();
        }
        void Louder(int step)
        {
            int v = Sound.Volume; bool mute = v >= 0 && Sound.Mute; if (v >= 0) { if (step == 0) Sound.Mute = mute = !mute; else { v = Math.Max(0, Math.Min(100, v + step * 2)); Sound.Volume = v; if (mute && step > 0) Sound.Mute = mute = false; } } var r = Screens.All; _osd.Show(v, mute, IsVisible ? Top : r.Bottom - 48); _tray.Update();
        }

        /// <summary>The Windows jump list, through its documented shortcut Windows+Alt+number. Programs further along are reached on the Windows taskbar itself, shown for a few seconds.</summary>
        void JumpList(Group g)
        {
            int n = _order.IndexOf(g.Key); if (n >= 0 && n < 10) { System.Threading.Tasks.Task.Run(() => Keys.Send(0x5B, 0x12, (byte)(0x30 + (n + 1) % 10))); return; }
            _yield = true; WindowsBar.Show(); KeepAbove(); var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) }; t.Tick += (s, e) => { t.Stop(); _yield = false; KeepAbove(); }; t.Start();
        }
        void BarMenu()
        {
            var m = Menu(this); m.Placement = PlacementMode.MousePoint; void Shell1(string text, Action<dynamic> a) => Parts.Item(m, text, () => Desktop(a)); Shell1("Cascade windows", s => s.CascadeWindows()); Shell1("Show windows stacked", s => s.TileHorizontally()); Shell1("Show windows side by side", s => s.TileVertically()); Parts.Item(m, "Show the desktop", ShowDesktop); m.Items.Add(new Separator());
            Pic(Parts.Item(m, "Task Manager", Tasks), @"Apps\taskmanager"); m.Items.Add(new Separator()); if (_pins.Own != null) Parts.Item(m, "Pin the same programs as Windows", () => { _pins.Follow(); Refresh(); }); Pic(Parts.Item(m, "Taskbar and Start settings", () => Go("Taskbar")), "settings"); m.IsOpen = true;
        }
        void Pic(MenuItem i, string icon) => i.Icon = new Image { Source = Art.Icon(_c.Paths.Icons, icon, 16), Width = 16, Height = 16 };
        void Tasks() { var tm = Path.Combine(Environment.SystemDirectory, "taskmgr.exe"); Native.PassFocusOn(); ShellImage.Open(StandIns.Path(_c.Settings, _c.Paths, null, tm) ?? tm); }
        void Go(string page) => ShellImage.Open(_c.Paths.AppExe, "/page " + page);
        /// <summary>The menu of Windows+X and of a right click on the Start button: the way to the tools of the system.</summary>
        void QuickMenu()
        {
            if (!IsVisible) return; _tray.Panel.Leave(); var m = Menu(_orb); void I(string text, string icon, Action a) => Pic(Parts.Item(m, text, a), icon); void Open(string text, string icon, string file, string args = "", string verb = null) => I(text, icon, () => ShellImage.Open(file, args, verb));
            I("Uninstall a program", "programs", () => Go("Programs")); I("Power and battery", "battery", () => Go("Power")); I("System", "computer", () => Go("SystemInfo")); I("Network status", "network", () => Go("Network")); I("Display", "brightness", () => Go("Display")); m.Items.Add(new Separator());
            Open("Device Manager", "hardware", "devmgmt.msc"); Open("Disk Management", "drive", "diskmgmt.msc"); Open("Event Viewer", "history", "eventvwr.msc"); Open("Computer Management", "repair", "compmgmt.msc"); m.Items.Add(new Separator());
            I("Terminal", @"Apps\terminal", () => Program(@"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe", "powershell.exe")); Open("PowerShell (administrator)", "shield", "powershell.exe", "", "runas"); I("Task Manager", @"Apps\taskmanager", Tasks); I("Control Panel", "control_panel", () => Go("Control")); I("File Explorer", "folder", () => ShellImage.Folder()); I("Search", "search", () => Companion.Open(_c.Paths, Companion.Search)); I("Run...", "application", () => Desktop(s => s.FileRun())); m.Items.Add(new Separator());
            var off = Parts.Item(m, "Shut down or sign out", null); Pic(off, "sleep"); void Off(string text, Action a) => Parts.Item(off, text, a); Off("Lock", () => LockWorkStation()); Off("Sign out", () => ShellImage.Open("shutdown.exe", "/l")); Off("Sleep", () => SetSuspendState(false, false, false)); Off("Restart", () => ShellImage.Open("shutdown.exe", "/r /t 0")); Off("Shut down", () => ShellImage.Open("shutdown.exe", "/s /hybrid /t 0")); I("Show the desktop", "wallpaper", ShowDesktop); m.IsOpen = true;
        }
        void Program(string id, string otherwise) => ShellImage.Open(StandIns.Path(_c.Settings, _c.Paths, id) ?? otherwise, StandIns.Path(_c.Settings, _c.Paths, id) == null ? "" : StandIns.Args(id));
        [DllImport("user32.dll")] static extern bool LockWorkStation(); [DllImport("powrprof.dll")] static extern bool SetSuspendState(bool hibernate, bool force, bool noWake);
        static void Desktop(Action<dynamic> a) { Native.PassFocusOn(); try { a(Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"))); } catch (COMException) { } }
        public static void ShowDesktop() { Desktop(s => s.ToggleDesktop()); }

        /// <summary>A picture for the documentation, with sample programs instead of the user's.</summary>
        public static void RenderTo(AeroContext c, string file)
        {
            var b = new Bar(c) { _leaving = true }; OpenWindow W(int h, string t) => new OpenWindow { Handle = new IntPtr(h), Title = t }; Group G(string icon, params OpenWindow[] w) => new Group { Key = icon, Name = icon, Windows = w.ToList(), App = new App { Id = icon, Name = icon } };
            var l = new List<Group> { G("folder", W(1, "Documents"), W(2, "Pictures"), W(3, "Music")), G("store"), G("mail"), G("edge"), G("notepad", W(4, "Notes")), G("terminal", W(5, "Terminal")), G("calculator"), G("paint", W(6, "Picture")), G("mediaplayer") }; b._active = new IntPtr(4); b._attention.Add(new IntPtr(6)); b._middle.Width = 1000; b._middle.HorizontalAlignment = HorizontalAlignment.Left; b.Content = null;
            foreach (var g in l) { var k = c.Settings.TaskbarCombine == Choice.Never && g.Windows.Count > 0 ? g.Windows.Select(w => g.Key + "|" + w.Handle) : new[] { g.Key }; foreach (var key in k) b._buttons[key] = new TaskButton { Group = g, Picture = ShellImage.Themed(g.Key, 64) }; } b._root.Measure(new Size(1280, 48)); b._root.Arrange(new Rect(0, 0, 1280, 48)); b._root.UpdateLayout(); b.Show(l); b._tray.Update(); b._tray.Sample();
            var wall = new ImageBrush(Art.Thumb(Path.Combine(c.Paths.Wallpapers, c.Settings.Wallpaper), 1920)) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Bottom }; var host = new Grid(); b._root.VerticalAlignment = VerticalAlignment.Bottom; b._root.Height = 48; host.Children.Add(b._root); System.Windows.Documents.TextElement.SetForeground(b._root, Brushes.White); AeroApp.Render(host, 1280, 160, file, wall); Application.Current.Shutdown();
        }

        /// <summary>All panels side by side, with made-up contents.</summary>
        public static void RenderPanels(AeroContext c, string folder)
        {
            NetworkPanel.SampleNetworks = new List<Wireless.Network> { new Wireless.Network { Name = "Meadow", Profile = "Meadow", Quality = 90, Connected = true, Lock = Wireless.Lock.Personal }, new Wireless.Network { Name = "Harbour Cafe", Quality = 70, Lock = Wireless.Lock.Open }, new Wireless.Network { Name = "Skyline", Quality = 48, Lock = Wireless.Lock.Personal3 }, new Wireless.Network { Name = "Lagoon", Quality = 22, Lock = Wireless.Lock.Personal } };
            SoundPanel.Sample = BatteryPanel.Sample = LanguagePanel.Sample = true; var t = new DateTime(2026, 6, 21, 10, 9, 36); ClockPanel.Sample = t; NoticePanel.Sample = new List<Modern.Notice> { new Modern.Notice { Id = 1, Program = "Aero Mail", Title = "Garden party on Saturday", Text = "Bring a blanket, the meadow is still a little damp in the evening.", When = t }, new Modern.Notice { Id = 2, Program = "Aero Mail", Title = "Your order has been sent", Text = "It arrives on Tuesday.", When = t.AddMinutes(-26) }, new Modern.Notice { Id = 3, Program = "Calendar", Title = "Swimming", Text = "Today, 18:00", When = t.AddHours(-2) } };
            var icons = new TrayIcons(h => h, h => { }, h => true, h => "Sample.exe"); int n = 0; foreach (var name in new[] { "app", "search", "sound", "network", "calendar", "mail" }) { var f = Path.Combine(c.Paths.Icons, name + ".ico"); if (!File.Exists(f)) f = Path.Combine(c.Paths.Icons, @"Apps\" + name + ".ico"); if (File.Exists(f)) using (var i = new System.Drawing.Icon(f, 32, 32)) icons.All.Add(new TrayIcon { Window = new IntPtr(1), Id = (uint)++n, Tip = name, Picture = CopyIcon(i.Handle), Program = "Sample.exe" }); }
            QuickPanel.Sample = ProjectPanel.Sample = true; JumpPanel.Sample = new List<JumpGroup> { new JumpGroup { Name = "Recent", Items = new[] { "Garden plan.txt", "Letter to Anna.txt", "Recipes.txt" }.Select(x => new JumpItem { Title = x, Target = x, IsFile = true }).ToList() }, new JumpGroup { Name = "Tasks", Items = { new JumpItem { Title = "New window" } } } }; void No() { } var jump = new JumpPanel(new Group { Name = "Notepad" }, ShellImage.Themed("notepad", 48), null, new List<Tuple<string, string, Action>> { Tuple.Create("Notepad", (string)null, (Action)No), Tuple.Create("Unpin from the taskbar", "pin", (Action)No), Tuple.Create("Close window", "delete", (Action)No) });
            var fly = new Flyout(c, null); var l = new Panel1[] { jump, new QuickPanel(() => "", p => { }, IntPtr.Zero, 0), new ProjectPanel(), new HiddenPanel(icons), new NoticePanel(), new NetworkPanel(), new SoundPanel(), new BatteryPanel(), new ClockPanel(), new LanguagePanel(IntPtr.Zero, 0) }; var wall = new ImageBrush(Art.Thumb(Path.Combine(c.Paths.Wallpapers, c.Settings.Wallpaper), 1920)) { Stretch = Stretch.UniformToFill };
            var row = new WrapPanel { Width = 1500, Margin = new Thickness(10) }; foreach (var p in l) { p.Host = fly; var f = Flyout.Frame(p, c.Settings); f.Margin = new Thickness(12); f.VerticalAlignment = VerticalAlignment.Bottom; row.Children.Add(f); } row.Children.Add(new Border { Child = Osd.Picture(c), Margin = new Thickness(12), VerticalAlignment = VerticalAlignment.Bottom }); AeroApp.Render(row, 1540, 1240, Path.Combine(folder, "taskbar-panels.png"), wall); Application.Current.Shutdown();
        }
        [DllImport("user32.dll")] static extern IntPtr CopyIcon(IntPtr h);
    }
}
