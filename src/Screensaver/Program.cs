using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AeroBubbles
{
    /// <summary>Bubbles rising through sunlit water. Each bubble is one cached bitmap moved by the compositor, so CPU use stays low.</summary>
    sealed class Scene : Canvas
    {
        sealed class Bubble { public Image View; public TranslateTransform Pos = new TranslateTransform(); public double X, Y, R, Speed, Phase, Sway; }
        readonly List<Bubble> _b = new List<Bubble>(); readonly Random _rnd = new Random(); readonly bool _still; TimeSpan _last; double _t; readonly RotateTransform[] _rays = new RotateTransform[5];
        public Scene(bool still)
        {
            _still = still; ClipToBounds = true; Background = new LinearGradientBrush(new GradientStopCollection { S("#7FF0F2", 0), S("#22B4DC", .28), S("#0A6FB4", .66), S("#053A6E", 1) }, 90);
            Loaded += (s, e) => { Build(); if (!_still) CompositionTarget.Rendering += Tick; }; Unloaded += (s, e) => CompositionTarget.Rendering -= Tick;
        }
        static GradientStop S(string c, double o) => new GradientStop((Color)ColorConverter.ConvertFromString(c), o);
        static BitmapSource Sprite()
        {
            const int n = 192; var v = new DrawingVisual(); using (var d = v.RenderOpen())
            {
                var c = new Point(n / 2.0, n / 2.0); double r = n / 2.0 - 2;
                d.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { S("#08FFFFFF", 0), S("#10D8FFFF", .7), S("#66C8FBFF", .93), S("#D0FFFFFF", .985), S("#20FFFFFF", 1) }), null, c, r, r);
                d.PushTransform(new RotateTransform(-38, c.X, c.Y)); d.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { S("#F0FFFFFF", 0), S("#A0FFFFFF", .45), S("#00FFFFFF", 1) }), null, new Point(c.X, c.Y - r * .62), r * .42, r * .2); d.Pop();
                d.PushTransform(new RotateTransform(142, c.X, c.Y)); d.DrawEllipse(new RadialGradientBrush(new GradientStopCollection { S("#70FFFFFF", 0), S("#00FFFFFF", 1) }), null, new Point(c.X, c.Y - r * .7), r * .34, r * .12); d.Pop();
            }
            var b = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b;
        }
        void Build()
        {
            double w = ActualWidth, h = ActualHeight; if (w < 1) return;
            for (int i = 0; i < _rays.Length; i++)
            {
                var ray = new System.Windows.Shapes.Polygon { Points = new PointCollection { new Point(-w * .012, 0), new Point(w * .012, 0), new Point(w * (.05 + .02 * i), h * 1.5), new Point(-w * (.05 + .02 * i), h * 1.5) }, Fill = new LinearGradientBrush(new GradientStopCollection { S("#48FFFFFF", 0), S("#00FFFFFF", .75) }, 90), RenderTransform = _rays[i] = new RotateTransform(28 - i * 15) }; SetLeft(ray, w * .62); SetTop(ray, -h * .12); Children.Add(ray);
            }
            var sprite = Sprite(); int n = (int)Math.Max(10, Math.Min(48, w * h / 38000)); for (int i = 0; i < n; i++) { double k = _rnd.NextDouble(); var b = new Bubble { R = Math.Min(w, h) * (.008 + .075 * k * k * k), Phase = _rnd.NextDouble() * 6.28 }; b.View = new Image { Source = sprite, Width = b.R * 2, Height = b.R * 2, RenderTransform = b.Pos, Opacity = .55 + .45 * k, IsHitTestVisible = false }; Children.Add(b.View); _b.Add(b); Reset(b); b.Y = _rnd.NextDouble() * h; Move(b); }
        }
        void Reset(Bubble b) { b.X = _rnd.NextDouble() * ActualWidth; b.Y = ActualHeight + b.R * 2; b.Speed = 18 + b.R * 1.1 + _rnd.NextDouble() * 22; b.Sway = 5 + b.R * .55; }
        void Move(Bubble b) { b.Pos.X = b.X + Math.Sin(_t * .8 + b.Phase) * b.Sway - b.R; b.Pos.Y = b.Y - b.R; }
        void Tick(object s, EventArgs e)
        {
            var now = ((RenderingEventArgs)e).RenderingTime; double dt = _last == TimeSpan.Zero ? 0 : Math.Min(.1, (now - _last).TotalSeconds); if (dt == 0 && _last != TimeSpan.Zero) return; _last = now; _t += dt;
            foreach (var b in _b) { b.Y -= b.Speed * dt; if (b.Y < -b.R * 2) Reset(b); Move(b); } for (int i = 0; i < _rays.Length; i++) _rays[i].Angle = 28 - i * 15 + Math.Sin(_t * .16 + i * 1.7) * 3.5;
        }
    }

    static class Program
    {
        [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out R r); struct R { public int L, T, Rt, B; }
        delegate bool MonProc(IntPtr m, IntPtr dc, ref R r, IntPtr l); [DllImport("user32.dll")] static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonProc p, IntPtr l);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int hh, uint f); [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [STAThread] static int Main(string[] a)
        {
            var arg = a.Length > 0 ? a[0].ToLowerInvariant() : "/c"; var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            if (arg.StartsWith("/p") || arg.StartsWith("-p"))
            {
                var t = a.Length > 1 ? a[1] : arg.Substring(Math.Min(3, arg.Length)); if (!long.TryParse(t, out var hv)) return 1; var parent = new IntPtr(hv); if (!GetClientRect(parent, out var r)) return 1;
                var src = new HwndSource(new HwndSourceParameters("AeroBubblesPreview") { ParentWindow = parent, WindowStyle = 0x50000000, Width = r.Rt, Height = r.B }) { RootVisual = new Scene(false) }; src.Disposed += (s, e) => app.Shutdown();
                var tm = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; tm.Tick += (s, e) => { if (!IsWindow(parent)) app.Shutdown(); }; tm.Start(); return app.Run();
            }
            if (!arg.StartsWith("/s") && !arg.StartsWith("-s")) { MessageBox.Show("Aero Bubbles has no options of its own. Set how soon it starts in the Frutiger Aero app, under Desktop.", "Aero Bubbles", MessageBoxButton.OK, MessageBoxImage.Information); return 0; }
            var rects = new List<R>(); EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr m, IntPtr dc, ref R r, IntPtr l) => { rects.Add(r); return true; }, IntPtr.Zero); Point? start = null;
            foreach (var r in rects)
            {
                var w = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, Cursor = Cursors.None, WindowStartupLocation = WindowStartupLocation.Manual, Left = 0, Top = 0, Width = 100, Height = 100, Content = new Scene(false), Title = "Aero Bubbles" };
                w.SourceInitialized += (s, e) => SetWindowPos(new WindowInteropHelper(w).Handle, new IntPtr(-1), r.L, r.T, r.Rt - r.L, r.B - r.T, 0x10); w.KeyDown += (s, e) => app.Shutdown(); w.MouseDown += (s, e) => app.Shutdown(); w.MouseMove += (s, e) => { var p = w.PointToScreen(e.GetPosition(w)); if (start == null) start = p; else if ((p - start.Value).Length > 12) app.Shutdown(); }; w.Show(); w.Activate();
            }
            return app.Run();
        }
    }
}
