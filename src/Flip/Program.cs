using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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
using System.Windows.Media.Imaging;
using System.Windows.Media.Media3D;
using System.Windows.Threading;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroFlip
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args) => AeroApp.Run(Companion.Flip, "Aero Flip", args, c =>
        {
            int shot = Array.IndexOf(args, "/render"); if (shot >= 0) { FlipWindow.RenderTo(c, args[shot + 1]); return a => { }; }
            var w = new FlipWindow(c); c.ExitWhenIdle(w, TimeSpan.FromSeconds(20)); return a => w.Toggle();
        });
    }

    sealed class Card { public IntPtr Handle; public string Title; public ImageSource Picture; public double W, H; public AxisAngleRotation3D Turn; public TranslateTransform3D Place; public ModelVisual3D Visual; public DiffuseMaterial Paint; }

    static class Desk
    {
        delegate bool EnumProc(IntPtr h, IntPtr p); [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] struct PLACEMENT { public int Size, Flags, Show, MinX, MinY, MaxX, MaxY; public RECT Normal; }
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, int c); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
        [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out int v, int n); [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r); [DllImport("user32.dll")] static extern bool GetWindowPlacement(IntPtr h, ref PLACEMENT p); [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, int f); [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr h); [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out int pid);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr dc); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr dc, int w, int h); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr o);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c); [DllImport("user32.dll")] public static extern IntPtr SendMessageTimeoutW(IntPtr h, int m, IntPtr w, IntPtr l, int f, int ms, out IntPtr r); [DllImport("user32.dll")] static extern IntPtr GetClassLongPtrW(IntPtr h, int i);

        /// <summary>The windows Alt+Tab would show, front to back.</summary>
        public static List<Card> Windows(int max)
        {
            var l = new List<Card>(); int me = Process.GetCurrentProcess().Id; EnumWindows((h, p) =>
            {
                if (l.Count >= max || !IsWindowVisible(h)) return l.Count < max; int ex = GetWindowLongW(h, -20); if ((ex & 0x80) != 0 || (ex & 0x08000000) != 0) return true; if (GetWindow(h, 4) != IntPtr.Zero && (ex & 0x40000) == 0) return true; if (DwmGetWindowAttribute(h, 14, out var cloak, 4) == 0 && cloak != 0) return true; GetWindowThreadProcessId(h, out var pid); if (pid == me) return true;
                var t = new StringBuilder(260); GetWindowTextW(h, t, 260); var c = new StringBuilder(80); GetClassNameW(h, c, 80); if (t.Length == 0 || c.ToString() == "Progman") return true; var r = Bounds(h); l.Add(new Card { Handle = h, Title = t.ToString(), W = Math.Max(160, r.R - r.L), H = Math.Max(100, r.B - r.T) }); return true;
            }, IntPtr.Zero); return l;
        }
        static RECT Bounds(IntPtr h) { if (IsIconic(h)) { var p = new PLACEMENT { Size = Marshal.SizeOf(typeof(PLACEMENT)) }; GetWindowPlacement(h, ref p); return p.Normal; } GetWindowRect(h, out var r); return r; }
        /// <summary>A picture of the window as it is now. It stays in memory and is dropped when Flip closes. Null when the window cannot be drawn.</summary>
        public static BitmapSource Shot(IntPtr h, int width)
        {
            if (IsIconic(h) || IsHungAppWindow(h)) return null; GetWindowRect(h, out var r); int w = r.R - r.L, t = r.B - r.T; if (w < 8 || t < 8 || w > 16000 || t > 16000) return null; var screen = GetDC(IntPtr.Zero); var dc = CreateCompatibleDC(screen); var bmp = CreateCompatibleBitmap(screen, w, t); var old = SelectObject(dc, bmp);
            try { if (!PrintWindow(h, dc, 2)) return null; SelectObject(dc, old); BitmapSource s = Imaging.CreateBitmapSourceFromHBitmap(bmp, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); if (w > width) s = new TransformedBitmap(s, new ScaleTransform((double)width / w, (double)width / w)); s = new FormatConvertedBitmap(s, PixelFormats.Bgr32, null, 0); var copy = new WriteableBitmap(s); copy.Freeze(); return copy; }
            catch (Exception e) when (e is COMException || e is ArgumentException || e is OutOfMemoryException) { return null; } finally { DeleteDC(dc); DeleteObject(bmp); ReleaseDC(IntPtr.Zero, screen); }
        }
        public static ImageSource Icon(IntPtr h)
        {
            SendMessageTimeoutW(h, 0x7F, new IntPtr(1), IntPtr.Zero, 2, 60, out var i); if (i == IntPtr.Zero) i = GetClassLongPtrW(h, -14); if (i != IntPtr.Zero) try { var s = Imaging.CreateBitmapSourceFromHIcon(i, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); return s; } catch (COMException) { } return null;
        }
    }

    /// <summary>The cascade of windows from Windows Vista and 7: open windows stand one behind the other, and turn as the wheel or Tab moves.</summary>
    public sealed class FlipWindow : Window
    {
        readonly AeroContext _c; readonly Viewport3D _v = new Viewport3D { ClipToBounds = false }; readonly TextBlock _title; List<Card> _cards = new List<Card>(); int _at; bool _closing; readonly Grid _root = new Grid(); const int Shown = 9; const double Eye = 3.1;
        public FlipWindow(AeroContext c)
        {
            _c = c; Title = "Aero Flip"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = true; WindowStartupLocation = WindowStartupLocation.Manual; FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI"); FocusVisualStyle = null;
            _root.Background = new RadialGradientBrush(Color.FromArgb(150, 10, 40, 60), Color.FromArgb(226, 0, 8, 16)); _title = new TextBlock { Foreground = Brushes.White, FontSize = 22, FontWeight = FontWeights.Light, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(80, 0, 80, 54) }; AutomationProperties.SetLiveSetting(_title, AutomationLiveSetting.Assertive);
            _v.Camera = new PerspectiveCamera(new Point3D(0, 0, Eye), new Vector3D(0, 0, -1), new Vector3D(0, 1, 0), 42); _root.Children.Add(_v); _root.Children.Add(_title); Content = _root;
            PreviewKeyDown += Keys; MouseWheel += (s, e) => Step(e.Delta > 0 ? -1 : 1); MouseLeftButtonUp += (s, e) => Click(e.GetPosition(_v)); Deactivated += (s, e) => Shut();
        }
        void Keys(object s, KeyEventArgs e)
        {
            e.Handled = true; bool back = (Keyboard.Modifiers & ModifierKeys.Shift) != 0; switch (e.Key) { case Key.Tab: Step(back ? -1 : 1); break; case Key.Right: case Key.Down: Step(1); break; case Key.Left: case Key.Up: Step(-1); break; case Key.Home: Go(0); break; case Key.End: Go(_cards.Count - 1); break; case Key.Enter: case Key.Space: Choose(_at); break; case Key.Escape: Shut(); break; default: e.Handled = false; break; }
        }
        /// <summary>Opens, or moves on to the next window when it is already open.</summary>
        public void Toggle()
        {
            if (IsVisible) { Step(1); return; } _closing = false; Load(Desk.Windows(24)); if (_cards.Count == 0) return; Left = 0; Top = 0; Width = SystemParameters.PrimaryScreenWidth; Height = SystemParameters.PrimaryScreenHeight; _root.Opacity = 0; Show(); Activate(); Focus(); Keyboard.Focus(this); bool move = SystemParameters.ClientAreaAnimation; _root.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(move ? 180 : 0))); Arrange(false); if (_cards.Count > 1) _at = 1; Arrange(move);
        }
        void Load(List<Card> cards)
        {
            _cards = cards; _at = 0; _v.Children.Clear(); _v.Children.Add(new ModelVisual3D { Content = new AmbientLight(Colors.White) }); foreach (var c in _cards) { c.Paint = new DiffuseMaterial(Face(c)); Build(c); } var todo = new Queue<Card>(_cards.Where(c => c.Handle != IntPtr.Zero)); // pictures arrive one by one so that opening is immediate
            void Next() { if (_closing || todo.Count == 0) return; var c = todo.Dequeue(); var p = Desk.Shot(c.Handle, 1100); if (p != null) { c.Picture = p; c.Paint.Brush = Face(c); } Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(Next)); } if (todo.Count > 0) { Next(); }
        }
        /// <summary>A window face: its picture, or a glass card with icon and name while it is minimised or cannot be drawn.</summary>
        Brush Face(Card c)
        {
            if (c.Picture != null) { var b = new ImageBrush(c.Picture) { Stretch = Stretch.Fill }; RenderOptions.SetCachingHint(b, CachingHint.Cache); return b; } var a = Tint.Parse(_c.Settings.AccentHex); Color K(double m) { var t = a.Mix(new Tint(8, 26, 40), m); return Color.FromRgb(t.R, t.G, t.B); }
            var g = new Grid { Width = 640, Height = 640 * c.H / c.W, Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(K(.2), 0), new GradientStop(K(.45), .5), new GradientStop(K(.62), .5), new GradientStop(K(.35), 1) }, 90) }; g.Children.Add(new Border { BorderBrush = new SolidColorBrush(Color.FromArgb(200, 255, 255, 255)), BorderThickness = new Thickness(3) }); var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(30) }; var i = c.Handle == IntPtr.Zero ? null : Desk.Icon(c.Handle); if (i != null) s.Children.Add(new Image { Source = i, Width = 72, Height = 72, Margin = new Thickness(0, 0, 0, 14) }); s.Children.Add(new TextBlock { Text = c.Title, Foreground = Brushes.White, FontSize = 30, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis }); g.Children.Add(s); g.Measure(new Size(640, 2000)); g.Arrange(new Rect(0, 0, 640, 640 * c.H / c.W)); g.UpdateLayout(); var r = new RenderTargetBitmap(640, Math.Max(1, (int)(640 * c.H / c.W)), 96, 96, PixelFormats.Pbgra32); r.Render(g); r.Freeze(); return new ImageBrush(r) { Stretch = Stretch.Fill };
        }
        void Build(Card c)
        {
            double k = Math.Min(1.24 / c.W, .80 / c.H), w = c.W * k / 2, h = c.H * k / 2; MeshGeometry3D Quad(double x, double y, double z) { var m = new MeshGeometry3D { Positions = new Point3DCollection { new Point3D(-x, y, z), new Point3D(-x, -y, z), new Point3D(x, -y, z), new Point3D(x, y, z) }, TextureCoordinates = new PointCollection { new Point(0, 0), new Point(0, 1), new Point(1, 1), new Point(1, 0) }, TriangleIndices = new Int32Collection { 0, 1, 2, 0, 2, 3 } }; m.Freeze(); return m; }
            c.Turn = new AxisAngleRotation3D(new Vector3D(0, 1, 0), 0); c.Place = new TranslateTransform3D(); var edge = new DiffuseMaterial(new SolidColorBrush(Color.FromArgb(190, 214, 242, 255))); var g = new Model3DGroup { Children = { new GeometryModel3D(Quad(w + .012, h + .012, -.004), edge) { BackMaterial = edge }, new GeometryModel3D(Quad(w, h, 0), c.Paint) { BackMaterial = c.Paint } } }; g.Transform = new Transform3DGroup { Children = { new RotateTransform3D(c.Turn), c.Place } }; c.Visual = new ModelVisual3D { Content = g };
        }
        void Step(int n) { if (_cards.Count > 0) Go((_at + n + _cards.Count) % _cards.Count); }
        void Go(int i) { if (_cards.Count == 0 || _closing) return; _at = i; Arrange(SystemParameters.ClientAreaAnimation); }
        void Arrange(bool move)
        {
            int n = _cards.Count; _title.Text = n == 0 ? "" : _cards[_at].Title; AutomationProperties.SetName(this, _title.Text + ", " + (_at + 1) + " of " + n); while (_v.Children.Count > 1) _v.Children.RemoveAt(1); for (int d = Math.Min(n, Shown) - 1; d >= 0; d--) _v.Children.Add(_cards[(_at + d) % n].Visual); // far ones first, so that glass edges blend properly
            // Places are chosen on the screen, so the cascade looks the same however many windows there are.
            for (int d = 0; d < n; d++) { var c = _cards[(_at + d) % n]; double z = .35 - d * .42, half = (Eye - z) * Math.Tan(21 * Math.PI / 180), far = 1 - Math.Exp(-d / 3.2), aspect = Width > 0 && Height > 0 ? Width / Height : 1.6, x = (-.30 + .80 * far) * half, y = (-.10 + .56 * far) * half / aspect; void A(Animatable t, DependencyProperty p, double to) { if (move) t.BeginAnimation(p, new DoubleAnimation(to, TimeSpan.FromMilliseconds(260)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } }); else { t.BeginAnimation(p, null); t.SetValue(p, to); } } A(c.Place, TranslateTransform3D.OffsetXProperty, x); A(c.Place, TranslateTransform3D.OffsetYProperty, y); A(c.Place, TranslateTransform3D.OffsetZProperty, z); A(c.Turn, AxisAngleRotation3D.AngleProperty, 30); }
        }
        void Click(Point p) { Card hit = null; VisualTreeHelper.HitTest(_v, null, r => { hit = _cards.FirstOrDefault(c => c.Visual == r.VisualHit); return HitTestResultBehavior.Stop; }, new PointHitTestParameters(p)); if (hit != null) Choose(_cards.IndexOf(hit)); else Shut(); }
        void Choose(int i) { if (_closing) return; var h = _cards[i].Handle; if (Desk.IsIconic(h)) Desk.ShowWindow(h, 9); Desk.SetForegroundWindow(h); Shut(); }
        void Shut() { if (_closing || !IsVisible) return; _closing = true; _root.BeginAnimation(OpacityProperty, null); Hide(); _v.Children.Clear(); _cards.Clear(); GC.Collect(); }

        /// <summary>A picture for the documentation, made with the wallpapers as stand-ins for windows.</summary>
        public static void RenderTo(AeroContext c, string file)
        {
            var w = new FlipWindow(c); var l = Directory.GetFiles(c.Paths.Wallpapers, "*.jpg").Take(5).Select(f => new Card { Title = Path.GetFileNameWithoutExtension(f), Picture = Art.Thumb(f, 1100), W = 1280, H = 800 }).ToList(); l.Insert(1, new Card { Title = "A minimised window", W = 900, H = 640 }); w.Load(l); w.Arrange(false); w.Content = null; AeroApp.Render(w._root, 1280, 800, file, new ImageBrush(Art.Thumb(Path.Combine(c.Paths.Wallpapers, "Clear Skies.jpg"), 1280)), 1); Application.Current.Shutdown();
        }
    }
}
