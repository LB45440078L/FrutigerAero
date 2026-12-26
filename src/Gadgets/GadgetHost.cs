using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using FrutigerAero;
using FrutigerAero.Gadgets;
using FrutigerAero.Ui;

namespace AeroGadgets
{
    static class Win
    {
        [StructLayout(LayoutKind.Sequential)] struct PT { public int X, Y; } [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(PT p); [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, uint f);
        /// <summary>Whether other windows lie over a window at its middle and towards its four corners.</summary>
        public static bool Covered(IntPtr h) { if (!Native.GetWindowRect(h, out var r)) return false; foreach (var q in new[] { new[] { .45, .5 }, new[] { .25, .3 }, new[] { .65, .3 }, new[] { .25, .7 }, new[] { .65, .7 } }) if (GetAncestor(WindowFromPoint(new PT { X = r.Left + (int)(r.Width * q[0]), Y = r.Top + (int)(r.Height * q[1]) }), 2) == h) return false; return true; }
        [StructLayout(LayoutKind.Sequential)] public struct WINDOWPOS { public IntPtr hwnd, after; public int x, y, cx, cy, flags; }
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, int flags); [DllImport("user32.dll")] public static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32.dll")] public static extern int SetWindowLongW(IntPtr h, int i, int v);
        public delegate void WinEvent(IntPtr hook, uint ev, IntPtr h, int obj, int child, uint thread, uint time); [DllImport("user32.dll")] public static extern IntPtr SetWinEventHook(uint a, uint b, IntPtr m, WinEvent p, uint pid, uint tid, uint flags); [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
        public static string ClassOf(IntPtr h) { var b = new StringBuilder(64); GetClassNameW(h, b, 64); return b.ToString(); }
        public static readonly IntPtr Top = new IntPtr(-1), NotTop = new IntPtr(-2), Bottom = new IntPtr(1); public const int Quiet = 0x13; // no size, no move, no activate
        public static void Tool(Window w) { var h = new WindowInteropHelper(w).Handle; SetWindowLongW(h, -20, GetWindowLongW(h, -20) | 0x80); } // not in Alt+Tab
    }

    /// <summary>Keeps the gadgets, their places and the sidebar.</summary>
    public sealed class GadgetHost
    {
        public readonly AeroContext C; public readonly GadgetLayout Layout; public readonly List<GadgetWindow> Open = new List<GadgetWindow>(); SidebarWindow _bar; GalleryWindow _gallery; IntPtr _hook; readonly Win.WinEvent _onFront; readonly DispatcherTimer _save = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) }; public bool DesktopShown { get; private set; }
        /// <summary>For pictures: a gallery without a desktop.</summary>
        public GadgetHost(AeroContext c, bool picture) { C = c; Layout = new GadgetLayout(); }
        public GadgetHost(AeroContext c)
        {
            C = c; Layout = GadgetLayout.Load(c.Paths); _save.Tick += (s, e) => Flush(); Application.Current.Exit += (s, e) => { Flush(); if (_hook != IntPtr.Zero) Win.UnhookWinEvent(_hook); foreach (var g in Open) g.Gadget.Close(); };
            if (!Layout.Initialised) { Layout.Initialised = true; var a = Screens.Work; double y = a.Top + 14; foreach (var k in new[] { "clock", "meter", "slides" }) { Layout.Items.Add(new GadgetData { Kind = k, X = a.Right - GadgetWindow.Wide(100) - 10, Y = y, Docked = c.Settings.Sidebar }); y += GadgetType.Of(k).Make().H + 26; } Save(); }
            foreach (var d in Layout.Items.ToList()) Show(d); Bar(); c.SettingsChanged += Restyle;
            void Moved() => Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { _bar?.Place(); Arrange(); foreach (var w in Open) if (!w.Data.Docked) w.Inside(); }));
            SystemParameters.StaticPropertyChanged += (s, e) => { if (e.PropertyName == "WorkArea") Moved(); }; Microsoft.Win32.SystemEvents.DisplaySettingsChanged += (s, e) => Moved();
            _onFront = (h, ev, w, o, ch, t, m) => { var cls = Win.ClassOf(w); bool d = cls == "WorkerW" || cls == "Progman"; if (d != DesktopShown) { DesktopShown = d; foreach (var g in Open) g.Layer(); _bar?.Layer(DesktopShown); } }; _hook = Win.SetWinEventHook(3, 3, IntPtr.Zero, _onFront, 0, 0, 2); // Show desktop raises the desktop over ordinary windows; gadgets belong on it
        }
        void Show(GadgetData d) { var t = GadgetType.Of(d.Kind); if (t == null) return; var w = new GadgetWindow(this, t, d); Open.Add(w); w.Show(); }
        public void Add(GadgetType t) { var a = Screens.Work; int n = Layout.Items.Count % 6; var d = new GadgetData { Kind = t.Id, X = a.Left + a.Width / 2 - 90 + n * 26, Y = a.Top + 70 + n * 26, Docked = _bar != null }; Layout.Items.Add(d); Show(d); Arrange(); Save(); _gallery?.Refresh(); }
        public void Remove(GadgetWindow w) { Layout.Items.Remove(w.Data); Open.Remove(w); w.Gadget.Close(); w.Close(); Arrange(); Save(); _gallery?.Refresh(); }
        public void Save() { _save.Stop(); _save.Start(); }
        void Flush() { _save.Stop(); try { Json.Save(GadgetLayout.FileOf(C.Paths), Layout); } catch (System.IO.IOException e) { C.Engine.Log.Error("Gadgets", e); } }
        void Restyle() { foreach (var w in Open) w.Rebuild(); Bar(); }

        // --- sidebar --------------------------------------------------------------------------------------------
        void Bar()
        {
            if (C.Settings.Sidebar == (_bar != null)) { Arrange(); return; }
            if (_bar == null) { _bar = new SidebarWindow(this); _bar.Show(); _bar.Layer(DesktopShown); foreach (var g in Open) g.Layer(); } else { _bar.Close(); _bar = null; foreach (var g in Open) g.Data.Docked = false; Save(); }
            Arrange();
        }
        public bool OverBar(Point p) => _bar != null && p.X >= _bar.Left - 20;
        public void Arrange()
        {
            if (_bar == null) return; double y = _bar.Top + 46; foreach (var d in Layout.Items.Where(i => i.Docked)) { var w = Open.FirstOrDefault(o => o.Data == d); if (w == null || w.Dragging) continue; w.Glide(_bar.Left + 9, y); y += w.Gadget.H * d.Scale / 100 + 14; }
        }
        /// <summary>After a drag: into the sidebar at the height where it was dropped, or free on the desktop.</summary>
        public void Dropped(GadgetWindow w)
        {
            w.Data.Docked = OverBar(new Point(w.Left + w.Width / 2, w.Top)); Layout.Items.Remove(w.Data); int at = Layout.Items.Count; if (w.Data.Docked) { var after = Open.Where(o => o != w && o.Data.Docked && o.Top + o.Height / 2 > w.Top + 20).OrderBy(o => o.Top).FirstOrDefault(); if (after != null) at = Layout.Items.IndexOf(after.Data); }
            Layout.Items.Insert(at, w.Data); Arrange(); Save();
        }
        public IEnumerable<Rect> Others(GadgetWindow me) => Open.Where(o => o != me).Select(o => new Rect(o.Left, o.Top, o.Width, o.Height));

        /// <summary>Someone who opens the gallery wants gadgets, so they also come back after signing in.</summary>
        public void TurnOn() { if (C.Settings.Gadgets) return; var s = C.Engine.LoadSettings(); s.Gadgets = true; C.Engine.SaveSettings(s); }
        public void Gallery() { if (_gallery == null) { _gallery = new GalleryWindow(this); _gallery.Closed += (s, e) => _gallery = null; _gallery.Show(); } if (_gallery.WindowState == WindowState.Minimized) _gallery.WindowState = WindowState.Normal; AeroApp.Front(_gallery); }
        public void Options(GadgetWindow w) { var o = new OptionsWindow(this, w); AeroApp.Front(o); }
    }

    public sealed class GadgetWindow : Window
    {
        const double Pad = 6, Tools = 24; readonly GadgetHost _h; public readonly GadgetType Type; public readonly GadgetData Data; public Gadget Gadget { get; private set; } readonly Border _body = new Border(); readonly StackPanel _tools = new StackPanel { Width = 20, Margin = new Thickness(4, 6, 0, 0), Opacity = 0, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top }; readonly DispatcherTimer _tick = new DispatcherTimer(); public bool Dragging { get; private set; } Point _grab; bool _down;
        DateTime _drawn; // nobody sees a gadget that lies under other windows, so it moves only every ten seconds there: some of those windows are glass
        public static double Wide(int scale) => Gadget.W * scale / 100 + Pad * 2 + Tools;

        public GadgetWindow(GadgetHost h, GadgetType t, GadgetData d)
        {
            _h = h; Type = t; Data = d; Title = t.Name; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 12.5; UseLayoutRounding = true; WindowStartupLocation = WindowStartupLocation.Manual; Left = d.X; Top = d.Y; TextOptions.SetTextFormattingMode(this, TextFormattingMode.Ideal);
            var g = new Grid(); _body.HorizontalAlignment = HorizontalAlignment.Left; _body.VerticalAlignment = VerticalAlignment.Top; _body.Margin = new Thickness(Pad); g.Children.Add(_body); g.Children.Add(_tools); Content = g;
            Button T(string glyph, string name, Action a) { var b = new Button { Style = Parts.Style("Glass"), Width = 19, Height = 19, Margin = new Thickness(0, 0, 0, 3), ToolTip = name, Content = new TextBlock { Text = glyph, FontSize = 10, FontFamily = new FontFamily("Segoe UI Symbol") } }; AutomationProperties.SetName(b, name); b.Click += (s, e) => a(); return b; } _tools.Children.Add(T("\u2715", "Close " + t.Name, () => _h.Remove(this))); _tools.Children.Add(T("\u2699", t.Name + " options", () => _h.Options(this)));
            MouseEnter += (s, e) => Fade(_tools, 1); MouseLeave += (s, e) => { if (!IsKeyboardFocusWithin) Fade(_tools, 0); }; IsKeyboardFocusWithinChanged += (s, e) => Fade(_tools, IsKeyboardFocusWithin || IsMouseOver ? 1 : 0); ContextMenu = new ContextMenu(); ContextMenuOpening += (s, e) => { if (e.OriginalSource is DependencyObject o && Inside<TextBox>(o)) return; ContextMenu = Menu(); };
            MouseLeftButtonDown += (s, e) => { _down = true; _grab = e.GetPosition(this); CaptureMouse(); }; MouseMove += Move; MouseLeftButtonUp += (s, e) => Release(); LostMouseCapture += (s, e) => Release();
            // One faulty gadget must not take the others with it.
            _tick.Tick += (s, e) => { if (!_body.IsVisible || DateTime.UtcNow - _drawn < TimeSpan.FromSeconds(10) && Gadget.Every < TimeSpan.FromSeconds(10) && Win.Covered(new WindowInteropHelper(this).Handle)) return; _drawn = DateTime.UtcNow; try { Gadget.Tick(); } catch (Exception x) when (!(x is OutOfMemoryException)) { _tick.Stop(); _h.C.Engine.Log.Error(Type.Name + " gadget stopped", x); } }; SourceInitialized += (s, e) => { Win.Tool(this); HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(Hook); Layer(); }; Rebuild(); Inside();
        }
        static bool Inside<T>(DependencyObject o) where T : DependencyObject { for (; o != null; o = o is Visual ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o)) if (o is T) return true; return false; }
        static void Fade(UIElement e, double to) => e.BeginAnimation(OpacityProperty, SystemParameters.ClientAreaAnimation ? new DoubleAnimation(to, TimeSpan.FromMilliseconds(160)) : new DoubleAnimation(to, TimeSpan.Zero));

        /// <summary>The shadow is drawn once from the outline and kept, so a moving needle does not cause it to be blurred again.</summary>
        static UIElement Shadow(Geometry shape)
        {
            var p = new System.Windows.Shapes.Path { Data = shape, Fill = Brushes.Black, Effect = new DropShadowEffect { BlurRadius = 9, ShadowDepth = 2, Direction = 270, Opacity = .45 } }; var b = shape.Bounds; b.Inflate(20, 20);
            return new Grid { Children = { p }, Clip = Geometry.Combine(new RectangleGeometry(b), shape, GeometryCombineMode.Exclude, null), CacheMode = new BitmapCache(2), IsHitTestVisible = false };
        }
        /// <summary>Makes the gadget again, after its options or the colours changed.</summary>
        public void Rebuild()
        {
            _tick.Stop(); Gadget?.Close(); Gadget = Type.Make(); Gadget.Data = Data; Gadget.Paths = _h.C.Paths; Gadget.Look = _h.C.Settings; Gadget.Log = _h.C.Engine.Log; Gadget.Save = _h.Save; double k = Data.Scale / 100.0; var e = new Grid(); e.Children.Add(Shadow(Gadget.Outline)); e.Children.Add(Gadget.Build()); e.LayoutTransform = k == 1 ? null : new ScaleTransform(k, k); _body.Child = e; _body.Opacity = Data.Opacity / 100.0; AutomationProperties.SetName(this, Type.Name + " gadget"); Width = Wide(Data.Scale); Height = Gadget.H * k + Pad * 2 + 2; Gadget.Tick(); if (Gadget.Every != null) { _tick.Interval = Gadget.Every.Value; _tick.Start(); }
        }
        public void Inside() { var v = Screens.Virtual; double x = Left, y = Top; GadgetLayout.KeepInside(ref x, ref y, Width, Height, v.X, v.Y, v.Width, v.Height); Left = Data.X = x; Top = Data.Y = y; }

        // --- layer: behind every program, unless the user wants it in front -----------------------------------------
        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x46 && !Data.OnTop && !_h.DesktopShown) { var p = Marshal.PtrToStructure<Win.WINDOWPOS>(l); if ((p.flags & 4) == 0) { p.after = Win.Bottom; Marshal.StructureToPtr(p, l, false); } } return IntPtr.Zero;
        }
        public void Layer() { var h = new WindowInteropHelper(this).Handle; if (h == IntPtr.Zero) return; bool top = Data.OnTop || _h.DesktopShown; Win.SetWindowPos(h, top ? Win.Top : Win.NotTop, 0, 0, 0, 0, Win.Quiet); if (!top) Win.SetWindowPos(h, Win.Bottom, 0, 0, 0, 0, Win.Quiet); }

        // --- moving ---------------------------------------------------------------------------------------------
        void Move(object s, MouseEventArgs e)
        {
            if (!_down || e.LeftButton != MouseButtonState.Pressed) return; var p = e.GetPosition(this); if (!Dragging) { if ((p - _grab).Length < 4) return; Dragging = true; BeginAnimation(LeftProperty, null); BeginAnimation(TopProperty, null); Cursor = Cursors.SizeAll; }
            double x = Left + p.X - _grab.X, y = Top + p.Y - _grab.Y; if ((Keyboard.Modifiers & ModifierKeys.Shift) == 0) Snap(ref x, ref y); Left = x; Top = y;
        }
        void Snap(ref double x, ref double y)
        {
            var a = Screens.Work; double nx = x, ny = y, bx = 9, by = 9, W0 = Width, H0 = Height, x0 = x, y0 = y; void X(double t) { if (Math.Abs(t - x0) < bx) { bx = Math.Abs(t - x0); nx = t; } } void Y(double t) { if (Math.Abs(t - y0) < by) { by = Math.Abs(t - y0); ny = t; } } X(a.Left); X(a.Right - W0); Y(a.Top); Y(a.Bottom - H0);
            foreach (var r in _h.Others(this)) { if (y0 < r.Bottom + 30 && y0 + H0 > r.Top - 30) { X(r.Left); X(r.Right); X(r.Left - W0); } if (x0 < r.Right + 30 && x0 + W0 > r.Left - 30) { Y(r.Top); Y(r.Bottom); Y(r.Top - H0); } } x = nx; y = ny;
        }
        void Release() { if (!_down) return; _down = false; ReleaseMouseCapture(); if (!Dragging) return; Dragging = false; Cursor = null; Inside(); _h.Dropped(this); }
        public void Glide(double x, double y)
        {
            Data.X = x; Data.Y = y; if (!IsLoaded || !SystemParameters.ClientAreaAnimation) { Left = x; Top = y; return; } void A(DependencyProperty p, double to) { var a = new DoubleAnimation(to, TimeSpan.FromMilliseconds(220)) { EasingFunction = new QuadraticEase(), FillBehavior = FillBehavior.Stop }; a.Completed += (s, e) => { if (!Dragging) SetValue(p, to); }; BeginAnimation(p, a); } A(LeftProperty, x); A(TopProperty, y);
        }
        protected override void OnPreviewKeyDown(KeyEventArgs e) { if (e.Key == Key.Apps || e.Key == Key.F10 && (Keyboard.Modifiers & ModifierKeys.Shift) != 0) if (!(e.OriginalSource is TextBox)) { var m = Menu(); m.PlacementTarget = this; m.IsOpen = true; e.Handled = true; } base.OnPreviewKeyDown(e); }

        ContextMenu Menu()
        {
            var m = new ContextMenu(); Parts.Item(m, "Options...", () => _h.Options(this)); var s = Parts.Item(m, "Size", null); foreach (var v in new[] { 75, 100, 125, 150, 200 }) Parts.Item(s, v + "%", () => { Data.Scale = v; Changed(); }, Data.Scale == v); var o = Parts.Item(m, "Opacity", null); foreach (var v in new[] { 20, 40, 60, 80, 100 }) Parts.Item(o, v + "%", () => { Data.Opacity = v; Changed(); }, Data.Opacity == v);
            Parts.Item(m, "Always on top", () => { Data.OnTop = !Data.OnTop; Layer(); _h.Save(); }, Data.OnTop); m.Items.Add(new Separator()); Parts.Item(m, "Add gadgets...", _h.Gallery); Parts.Item(m, "Close gadget", () => _h.Remove(this)); return m;
        }
        public void Changed() { Rebuild(); Inside(); _h.Arrange(); _h.Save(); }
        protected override void OnClosed(EventArgs e) { _tick.Stop(); base.OnClosed(e); }
    }

    /// <summary>The Vista sidebar: a strip of smoked glass on the right, behind the gadgets that are docked to it.</summary>
    public sealed class SidebarWindow : Window
    {
        readonly GadgetHost _h; bool _top;
        public SidebarWindow(GadgetHost h)
        {
            _h = h; Title = "Aero Sidebar"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Width = GadgetWindow.Wide(100) + 14; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 12.5; Place();
            var g = new Grid(); g.Children.Add(new Border { Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(40, 0, 20, 34), 0), new GradientStop(Color.FromArgb(118, 0, 18, 30), .35), new GradientStop(Color.FromArgb(140, 0, 14, 24), 1) }, 0) }); g.Children.Add(new Border { Width = 1, HorizontalAlignment = HorizontalAlignment.Left, Background = new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)) });
            var b = new Button { Style = Parts.Style("Glass"), Content = new TextBlock { Text = "\uFF0B  Gadgets" }, Height = 26, Margin = new Thickness(15, 11, 38, 0), VerticalAlignment = VerticalAlignment.Top, ToolTip = "Add gadgets" }; AutomationProperties.SetName(b, "Add gadgets"); b.Click += (s, e) => h.Gallery(); g.Children.Add(b); Content = g;
            var m = new ContextMenu(); Parts.Item(m, "Add gadgets...", h.Gallery); Parts.Item(m, "Close sidebar", () => { var s = h.C.Engine.LoadSettings(); s.Sidebar = false; h.C.Engine.SaveSettings(s); }); ContextMenu = m;
            SourceInitialized += (s, e) => { Win.Tool(this); HwndSource.FromHwnd(new WindowInteropHelper(this).Handle).AddHook(Hook); };
        }
        public void Place() { var a = Screens.Work; Left = a.Right - Width; Top = a.Top; Height = a.Height; }
        IntPtr Hook(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) { if (msg == 0x46 && !_top) { var p = Marshal.PtrToStructure<Win.WINDOWPOS>(l); if ((p.flags & 4) == 0) { p.after = Win.Bottom; Marshal.StructureToPtr(p, l, false); } } return IntPtr.Zero; }
        public void Layer(bool top) { _top = top; var h = new WindowInteropHelper(this).Handle; Win.SetWindowPos(h, top ? Win.Top : Win.NotTop, 0, 0, 0, 0, Win.Quiet); if (!top) Win.SetWindowPos(h, Win.Bottom, 0, 0, 0, 0, Win.Quiet); else foreach (var g in _h.Open) g.Layer(); }
    }

    /// <summary>Lists every gadget. Also the way to reach open gadgets with the keyboard.</summary>
    public sealed class GalleryWindow : GlassWindow
    {
        readonly GadgetHost _h; readonly StackPanel _now = new StackPanel();
        public GalleryWindow(GadgetHost h)
        {
            _h = h; Title = "Aero Gadgets"; Width = 800; Height = 640; MinWidth = 560; MinHeight = 420; WindowStartupLocation = WindowStartupLocation.CenterScreen; Icon = Art.Icon(h.C.Paths.Icons, "gadgets", 32); SetLook(h.C.Settings); Content = Body(); Refresh();
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); };
        }
        public FrameworkElement Body()
        {
            var root = new Grid(); root.SetResourceReference(Panel.BackgroundProperty, "Wash"); var c = new StackPanel { Margin = new Thickness(20, 16, 12, 16) }; c.Children.Add(new TextBlock { Text = "Gadgets", Style = Parts.Style("H1") }); c.Children.Add(new TextBlock { Text = "Choose one to put it on the desktop. Drag gadgets anywhere; right-click them for size and opacity.", Style = Parts.Style("Sub"), Margin = new Thickness(0, 0, 0, 10) });
            var w = new WrapPanel(); foreach (var t in GadgetType.All) w.Children.Add(Card(t)); c.Children.Add(w); c.Children.Add(new TextBlock { Text = "On your desktop", Style = Parts.Style("H2") }); c.Children.Add(_now); root.Children.Add(Parts.Panel(new ScrollViewer { Content = c, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }, new Thickness(12, 6, 12, 12))); return root;
        }
        Button Card(GadgetType t)
        {
            var g = t.Make(); g.Data = new GadgetData { Kind = t.Id }; g.Paths = _h.C.Paths; g.Look = _h.C.Settings; g.Data["sample"] = "1"; var e = g.Build(); g.Tick(); g.Close(); e.IsHitTestVisible = false; e.Focusable = false; e.IsEnabled = false; KeyboardNavigation.SetTabNavigation(e, KeyboardNavigationMode.None);
            var p = new StackPanel { Width = 122, Height = 172 }; p.Children.Add(new Viewbox { Child = e, Height = 92, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(0, 4, 0, 6) }); p.Children.Add(new TextBlock { Text = t.Name, FontWeight = FontWeights.SemiBold, TextAlignment = TextAlignment.Center }); p.Children.Add(new TextBlock { Text = t.Text + (t.Online ? " Online, if you allow it." : ""), Style = Parts.Style("Sub"), FontSize = 11, TextAlignment = TextAlignment.Center });
            var b = new Button { Content = p, Padding = new Thickness(6), Margin = new Thickness(0, 0, 9, 9), Height = 188 }; b.SetResourceReference(BackgroundProperty, "Panel"); AutomationProperties.SetName(b, "Add " + t.Name); AutomationProperties.SetHelpText(b, t.Text); b.Click += (s, a) => _h.Add(t); return b;
        }
        public void Refresh()
        {
            _now.Children.Clear(); if (_h.Open.Count == 0) _now.Children.Add(new TextBlock { Text = "Nothing yet.", Style = Parts.Style("Sub") });
            foreach (var g in _h.Open.ToList()) { var d = new DockPanel { Margin = new Thickness(0, 3, 0, 3) }; var x = Parts.Button("Remove", () => _h.Remove(g)); var o = Parts.Button("Options", () => _h.Options(g)); o.Margin = new Thickness(0, 0, 8, 0); AutomationProperties.SetName(x, "Remove " + g.Type.Name); AutomationProperties.SetName(o, g.Type.Name + " options"); DockPanel.SetDock(x, Dock.Right); DockPanel.SetDock(o, Dock.Right); d.Children.Add(x); d.Children.Add(o); d.Children.Add(new TextBlock { Text = g.Type.Name, VerticalAlignment = VerticalAlignment.Center }); _now.Children.Add(d); }
        }
    }

    public sealed class OptionsWindow : GlassWindow
    {
        public OptionsWindow(GadgetHost h, GadgetWindow w)
        {
            Title = w.Type.Name + " options"; Width = 470; SizeToContent = SizeToContent.Height; MaxHeight = Screens.Work.Height; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.CenterScreen; Icon = Art.Icon(h.C.Paths.Icons, "gadgets", 32); SetLook(h.C.Settings); var d = w.Data;
            var root = new Grid(); root.SetResourceReference(Panel.BackgroundProperty, "Wash"); var p = new OptionsPanel(w.Changed) { Margin = new Thickness(18, 12, 18, 14) }; if (w.Gadget.Options(p)) p.Children.Add(new TextBlock { Text = "All gadgets have these", Style = Parts.Style("H2") });
            var sizes = new[] { 75, 100, 125, 150, 200 }; p.Pick("Size", sizes.Select(x => x + "%"), Math.Max(0, Array.IndexOf(sizes, d.Scale)), i => d.Scale = sizes[i]); var op = new Slider { Minimum = 20, Maximum = 100, Value = d.Opacity, TickFrequency = 5, IsSnapToTickEnabled = true, SmallChange = 5, LargeChange = 20 }; op.ValueChanged += (s, e) => { d.Opacity = (int)op.Value; w.Changed(); }; p.Row("Opacity", op); p.Switch("Always on top", d.OnTop, v => { d.OnTop = v; w.Layer(); });
            var ok = Parts.Button("Done", Close, true); ok.HorizontalAlignment = HorizontalAlignment.Right; ok.Margin = new Thickness(0, 12, 0, 0); ok.MinWidth = 90; ok.IsDefault = true; p.Children.Add(ok); root.Children.Add(Parts.Panel(p, new Thickness(12, 6, 12, 12))); Content = root; PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); }; w.Closed += (s, e) => Close();
        }
    }
}
