using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroFrames
{
    /// <summary>
    /// The frame around one window: a glass title strip with icon, name and the three buttons, and thin glass edges. It lies directly behind the app and reaches
    /// under it, so no gap can open between the two. While it is framed, the app has square corners and no shadow of its own; the shadow belongs to the frame.
    /// </summary>
    sealed class Frame : Window
    {
        public const double Side = 7; readonly AeroContext _c; public readonly IntPtr Target; public readonly string App; public readonly uint Pid; IntPtr _me; bool _shown, _active, _joined, _moving; int _tries; RECT _last; readonly System.Windows.Threading.DispatcherTimer _rest = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        readonly CaptionBar _bar = new CaptionBar { VerticalAlignment = VerticalAlignment.Top }; readonly Border _tint = new Border(), _edge = new Border { BorderThickness = new Thickness(1) }, _hole = new Border { BorderThickness = new Thickness(1), Margin = new Thickness(Side - 1, CaptionBar.Strip - 1, Side - 1, Side - 1) };

        public Frame(AeroContext c, IntPtr target, string app, uint pid)
        {
            _c = c; Target = target; App = app; Pid = pid; Title = "Aero frame"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; ShowActivated = false; Focusable = false; Background = Brushes.Transparent; FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"); FontSize = 13; WindowStartupLocation = WindowStartupLocation.Manual; Left = -9000; Top = -9000; Width = 200; Height = 100; Content = Build();
            SourceInitialized += (s, e) =>
            {
                _me = new WindowInteropHelper(this).Handle; Win.SetWindowLongW(_me, -20, Win.GetWindowLongW(_me, -20) | 0x80 | 0x08000000); var src = HwndSource.FromHwnd(_me); src.CompositionTarget.BackgroundColor = Colors.Transparent; src.AddHook(Messages);
                var m = new Native.MARGINS { L = -1, R = -1, T = -1, B = -1 }; Native.DwmExtendFrameIntoClientArea(_me, ref m); Native.SetDwm(_me, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 2); Restyle();
            };
            DpiChanged += (s, e) => Dispatcher.BeginInvoke(new Action(() => { _last = default(RECT); Follow(); })); // WPF has just resized this window for the new display; the app decides how big it is
            _step.Tick += (s, e) => { if (_due) Drag(_click); else if (Escaped()) End(false); }; _rest.Tick += (s, e) => { _rest.Stop(); if (!_moving) MakeRoom(); }; Name();
        }
        bool _over, _busy; public Action Lost;
        /// <summary>True while the window is there and still belongs to the same program: Windows gives the numbers of windows out again.</summary>
        public bool Alive { get { if (!Win.IsWindow(Target)) return false; Native.GetWindowThreadProcessId(Target, out var p); return p == Pid; } }
        /// <summary>Everything that asks the app something. Messages come in meanwhile, so the frame may already be over when an answer arrives.</summary>
        public void Begin() { LoadIcon(); MakeRoom(); Follow(); }
        IntPtr Messages(IntPtr h, int m, IntPtr w, IntPtr l, ref bool done)
        {
            if (m == 0x21) { done = true; return new IntPtr(3); } // a click never takes the focus from the app
            if (m == 0x84) { var p = PointFromScreen(new Point((short)(l.ToInt64() & 0xFFFF), (short)(l.ToInt64() >> 16 & 0xFFFF))); int at = Edge(p); if (at != 0) { done = true; return new IntPtr(at); } }
            if (m == 0xA1 && w.ToInt32() >= 10 && w.ToInt32() <= 17) { done = true; Front(); Begin(w.ToInt32(), OnScreen(l)); } // the glass edges resize the app, as its own edges do
            if (m == 0x201 || m == 0x203) { if (OnButtons(l) || Target == IntPtr.Zero) return IntPtr.Zero; done = true; Press(l); }
            if (_drag != null) { if (m == 0x200) { done = true; if ((w.ToInt64() & 1) == 0) End(true); else Drag(ToScreen(l)); } else if (m == 0x202) { done = true; Drag(ToScreen(l), true); End(true); } else if (m == 0x215 && l != _me) End(false); else if (m == 0x1F) End(false); }
            return IntPtr.Zero;
        }
        /// <summary>Which edge or corner a point of the frame belongs to, in the numbers of Windows, or 0.</summary>
        int Edge(Point p)
        {
            if ((Win.GetWindowLongW(Target, -16) & 0x40000) == 0) return 0; bool l = p.X < Side, r = p.X > ActualWidth - Side, t = p.Y < 4, b = p.Y > ActualHeight - Side; if (p.Y < 20 && p.X > ActualWidth - 116) return 0; return t && l ? 13 : t && r ? 14 : b && l ? 16 : b && r ? 17 : l ? 10 : r ? 11 : t ? 12 : b ? 15 : 0;
        }

        // --- moving and sizing ------------------------------------------------------------------------------------------
        // The frame does this itself. Asking the app to do it ("you were clicked on your title bar") failed whenever the app was busy, was not in front yet, or
        // heard of the click only after the button was up again: then it stayed where it was, or stuck to the pointer.
        MoveSize _drag; SnapGlass _snap; RECT _normal, _snapped; bool _isSnapped, _due; int _clickAt, _sentAt; System.Drawing.Point _click; readonly System.Windows.Threading.DispatcherTimer _step = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(15) };
        static System.Drawing.Point OnScreen(IntPtr l) => new System.Drawing.Point((short)(l.ToInt64() & 0xFFFF), (short)(l.ToInt64() >> 16 & 0xFFFF)); System.Drawing.Point ToScreen(IntPtr l) { var p = OnScreen(l); Win.ClientToScreen(_me, ref p); return p; }
        bool OnButtons(IntPtr l) { var b = _bar.Buttons; if (b == null || !b.IsVisible) return false; var p = OnScreen(l); var k = VisualTreeHelper.GetDpi(this).DpiScaleX; return new Rect(b.TranslatePoint(new Point(0, 0), this), b.RenderSize).Contains(new Point(p.X / k, p.Y / k)); }
        Win.MONITORINFO Display(System.Drawing.Point at, out IntPtr m) { var mi = new Win.MONITORINFO { Size = Marshal.SizeOf(typeof(Win.MONITORINFO)) }; m = Win.MonitorFromPoint(at, 2); Win.GetMonitorInfoW(m, ref mi); return mi; }
        void Press(IntPtr l)
        {
            var at = ToScreen(l); Front(); int now = Environment.TickCount; bool twice = unchecked(now - _clickAt) < Win.GetDoubleClickTime() && Math.Abs(at.X - _click.X) < 5 && Math.Abs(at.Y - _click.Y) < 5; _clickAt = twice ? now - 100000 : now; _click = at; if (twice) { Do(0xF030); return; } Begin(2, at);
        }
        void Begin(int part, System.Drawing.Point at)
        {
            if (Target == IntPtr.Zero || !Win.IsWindow(Target)) return; Native.GetWindowRect(Target, out var r); var seen = Win.Bounds(Target); var min = Win.Smallest(Target); var normal = _isSnapped && r.Equals(_snapped) ? _normal : Win.IsWindowArranged(Target) ? Win.NormalOf(Target, r) : r;
            _drag = new MoveSize(part, at, r, normal, min.Width, min.Height, Win.Setting(0x82) && Win.Setting(0x90), new RECT { Left = seen.Left - r.Left, Top = seen.Top - r.Top, Right = r.Right - seen.Right, Bottom = r.Bottom - seen.Bottom }); Win.SetCapture(_me);
        }
        void Drag(System.Drawing.Point at, bool last = false)
        {
            var d = _drag; if (d == null) return; if (Escaped()) { End(false); return; } if (!d.Started) { if (!d.Begin(at, Native.GetSystemMetrics(68))) return; Moving(true); _step.Start(); }
            Native.GetWindowRect(Target, out var now); int tick = Environment.TickCount; bool arrived = now.Left == d.Now.Left && now.Top == d.Now.Top; if (!last && !arrived && unchecked(tick - _sentAt) < 60) { _due = true; _click = at; return; } // the app has not caught up yet: one wish at a time, so that none pile up while it is busy
            _due = false; _sentAt = tick; d.Follow(at, now); Put(d.Now, d.Resizes); var mi = Display(at, out _); var s = d.Aim(at, mi.Monitor); if (s != Snap.None) (_snap ?? (_snap = new SnapGlass(_c))).Show(MoveSize.Area(s, mi.Work), _me); else _snap?.Away();
        }
        void Front() { if (!AeroApp.Quiet) Win.SetForegroundWindow(Target); }
        static bool Escaped() => (Win.GetAsyncKeyState(0x1B) & 0x8000) != 0;
        void Put(RECT r, bool size) => Win.SetWindowPos(Target, IntPtr.Zero, r.Left, r.Top, r.Width, r.Height, 0x14 | 0x4000 | (size ? 0u : 1u));
        /// <param name="drop">False when the move was broken off: the window goes back to where it was.</param>
        void End(bool drop)
        {
            var d = _drag; if (d == null) return; _drag = null; _due = false; _step.Stop(); Win.ReleaseCapture(); _snap?.Away(); if (!d.Started) return;
            if (!drop) { if (Escaped()) { d.Cancel(); Put(d.Now, true); } }
            else if (d.Place == Snap.Maximise) { _isSnapped = false; Put(d.Origin, true); Do(0xF030); }
            else if (d.Place != Snap.None) { var mi = Display(d.Last, out var m); double k = Win.GetDpiForMonitor(m, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1; _snapped = d.Inside(MoveSize.Area(d.Place, mi.Work), (int)Math.Round(CaptionBar.Strip * k), (int)Math.Round(Side * k)); _normal = d.Origin; _isSnapped = true; Put(_snapped, true); }
            else _isSnapped = false; Moving(false);
        }

        UIElement Build()
        {
            _bar.Put(new CaptionButtons(() => Do(0xF020), () => Do(Win.IsZoomed(Target) ? 0xF120 : 0xF030), () => Do(0xF060))); _bar.Margin = new Thickness(1, 0, 1, 0);
            _bar.MouseRightButtonUp += (s, e) => { if (Target == IntPtr.Zero) return; Front(); Win.GetCursorPos(out var p); Win.PostMessageW(Target, 0x313, IntPtr.Zero, Point(p)); };
            return new Grid { Children = { _tint, new Border { Height = 15, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(1), Background = new LinearGradientBrush(Color.FromArgb(150, 255, 255, 255), Color.FromArgb(40, 255, 255, 255), 90) }, _edge, _hole, _bar } };
        }
        static IntPtr Point(System.Drawing.Point p) => new IntPtr(p.Y << 16 | p.X & 0xFFFF);
        static Color P(string s) => (Color)ColorConverter.ConvertFromString(s);
        void Do(int command) { if (Target != IntPtr.Zero && !Alive) { Lost?.Invoke(); return; } if (Target != IntPtr.Zero) Win.PostMessageW(Target, 0x112, new IntPtr(command), IntPtr.Zero); }

        public void Restyle()
        {
            if (_me != IntPtr.Zero) { bool glass = _c.Settings.Transparency && Compatibility.GlassSupported; Native.SetDwm(_me, Native.DWMWA_USE_IMMERSIVE_DARK_MODE, 0); Native.SetDwm(_me, Native.DWMWA_SYSTEMBACKDROP_TYPE, glass ? Native.BackdropAcrylic : Native.BackdropNone); Win.DefWindowProcW(_me, 0x86, new IntPtr(1), IntPtr.Zero); } Shade();
        }
        void Shade()
        {
            var a = Tint.Parse(_c.Settings.AccentHex); double k = _c.Settings.GlassIntensity / 100.0; bool glass = _c.Settings.Transparency && Compatibility.GlassSupported; byte al = glass ? (byte)((_active ? 90 : 40) + 90 * k) : (byte)255; var t = a.Mix(Tint.White, _active ? .35 : .7);
            _tint.Background = new LinearGradientBrush(Color.FromArgb(al, t.R, t.G, t.B), Color.FromArgb((byte)(al * .75), t.R, t.G, t.B), 90); _edge.BorderBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)); var dark = a.Mix(Tint.Black, .55); _hole.BorderBrush = new SolidColorBrush(Color.FromArgb(150, dark.R, dark.G, dark.B)); _edge.CornerRadius = new CornerRadius(8); _bar.Shade(_active, false);
        }
        public new void Name() { if (Target != IntPtr.Zero) _bar.Name1.Text = Win.TitleOf(Target); }
        void LoadIcon()
        {
            if (Target == IntPtr.Zero) return; var glossy = ShellImage.Themed(AppIcons.Find(null, App + ".exe"), 32); if (glossy != null) { _bar.Picture.Source = glossy; return; }
            IntPtr i = IntPtr.Zero; foreach (var k in new[] { 2, 0, 1 }) if (i == IntPtr.Zero) Win.SendMessageTimeoutW(Target, 0x7F, new IntPtr(k), IntPtr.Zero, 2, 100, out i); if (i == IntPtr.Zero) i = Win.GetClassLong(Target, -34); if (i == IntPtr.Zero) i = Win.GetClassLong(Target, -14); if (i == IntPtr.Zero) return;
            try { var s = Imaging.CreateBitmapSourceFromHIcon(i, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); _bar.Picture.Source = s; } catch (Exception e) when (e is ArgumentException || e is COMException) { }
        }

        /// <summary>Square corners and no shadow for the app while it is framed, and the usual ones afterwards. Both are documented window attributes.</summary>
        void Join(bool on)
        {
            if (_joined == on) return; _joined = on; if (!Win.IsWindow(Target)) return; Native.SetDwm(Target, Native.DWMWA_WINDOW_CORNER_PREFERENCE, on ? 1 : 0); Native.SetDwm(Target, Native.DWMWA_BORDER_COLOR, on ? unchecked((int)0xFFFFFFFE) : unchecked((int)0xFFFFFFFF)); Native.SetDwm(Target, 2, on ? 1 : 0); // 2 = non-client drawing, which includes the shadow
        }
        void Metrics(out RECT r, out Win.MONITORINFO mi, out int top, out int side)
        {
            r = Win.Bounds(Target); mi = new Win.MONITORINFO { Size = Marshal.SizeOf(typeof(Win.MONITORINFO)) }; var screen = Win.MonitorFromWindow(Target, 2); Win.GetMonitorInfoW(screen, ref mi); double k = Win.GetDpiForMonitor(screen, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1; top = (int)Math.Round(CaptionBar.Strip * k); side = (int)Math.Round(Side * k); // the scale of the screen: old apps report 96 whatever they lie on
        }
        /// <summary>An app that lies at the top edge of the screen leaves no place for a title strip, so it is moved down by the missing pixels. Done once it lies still, never while the user is moving it.</summary>
        public void MakeRoom()
        {
            if (_over || !Win.IsWindow(Target) || !Win.IsWindowVisible(Target) || Win.IsIconic(Target) || Win.IsZoomed(Target)) return; Metrics(out var r, out var mi, out var top, out _); int need = mi.Work.Top + top - r.Top; if (need <= 0 || r.Width < 200 || r.Top <= mi.Monitor.Top && r.Bottom >= mi.Monitor.Bottom) return; // full screen: nothing to frame
            if (++_tries > 3) return; Native.GetWindowRect(Target, out var w); int bottom = r.Bottom + need > mi.Work.Bottom ? Math.Max(0, Math.Min(need, r.Bottom + need - mi.Work.Bottom)) : 0; Win.SetWindowPos(Target, IntPtr.Zero, w.Left, w.Top + need, w.Width, w.Height - bottom, 0x14 | 0x4000);
        }

        /// <summary>Puts the frame directly behind its window, or hides it when there is no room or nothing to frame.</summary>
        public void Follow()
        {
            if (_over || _busy) return; if (!Alive) { Off(); return; } bool active = Win.GetForegroundWindow() == Target; if (active != _active) { _active = active; Shade(); }
            if (!Win.IsWindowVisible(Target) || Win.IsIconic(Target) || Win.IsZoomed(Target) || Native.DwmGetWindowAttribute(Target, Native.DWMWA_CLOAKED, out var cloaked, 4) == 0 && cloaked != 0) { Off(); return; }
            Metrics(out var r, out var mi, out var top, out var side); if (r.Width < 200 || r.Top <= mi.Monitor.Top && r.Bottom >= mi.Monitor.Bottom) { Off(); return; }
            var f = new RECT { Left = r.Left - side, Top = r.Top - top, Right = r.Right + side, Bottom = r.Bottom + side }; if (!_shown) { if (_me == IntPtr.Zero) { _busy = true; try { Show(); } finally { _busy = false; } if (_over) { Close(); return; } } _shown = true; Join(true); Win.SetWindowPos(_me, Target, f.Left, f.Top, f.Width, f.Height, 0x10 | 0x40); }
            else if (!f.Equals(_last)) Win.SetWindowPos(_me, Target, f.Left, f.Top, f.Width, f.Height, 0x10 | (f.Width == _last.Width && f.Height == _last.Height ? 0x1u : 0u)); else if (Win.GetWindow(Target, 2) != _me) Win.SetWindowPos(_me, Target, 0, 0, 0, 0, 0x13); if (r.Top - top < mi.Work.Top) { _rest.Stop(); _rest.Start(); } else _tries = 0; _last = f;
        }
        public void Moving(bool on) { _moving = on; if (!on) { _tries = 0; MakeRoom(); } }
        void Off() { Join(false); if (!_shown) return; _shown = false; Win.SetWindowPos(_me, IntPtr.Zero, 0, 0, 0, 0, 0x10 | 0x80 | 0x1 | 0x2 | 0x4); }
        public void Release() { if (_over) return; _over = true; End(false); _snap?.Close(); _rest.Stop(); _step.Stop(); Join(false); if (!_busy) Close(); }

        public static void RenderTo(AeroContext c, string folder)
        {
            var f = new Frame(c, IntPtr.Zero, "Example", 0) { _active = true }; f._bar.Name1.Text = "Example app"; f._bar.Picture.Source = ShellImage.Themed("folder", 32); f.Shade(); var g = (UIElement)f.Content; f.Content = null; var app = new Border { Margin = new Thickness(Side, CaptionBar.Strip, Side, Side), Background = new SolidColorBrush(P("#2B2D31")) };
            AeroApp.Render(new Grid { Children = { g, app } }, 640, 380, Path.Combine(folder, "Frame.png"), new LinearGradientBrush(P("#8FD0EC"), P("#2F8FBE"), 60)); Application.Current.Dispatcher.BeginInvoke(new Action(() => Application.Current.Shutdown()));
        }
    }
}
