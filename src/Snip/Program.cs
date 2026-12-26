using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FrutigerAero.Ui;
using Microsoft.Win32;

namespace FrutigerAero.SnipApp
{
    static class Program { [STAThread] static int Main(string[] a) => AeroProgram.Run("Snip", "Aero Snipping Tool", @"Apps\snip", a, (c, x) => { var w = Application.Current.Windows.OfType<SnipWindow>().FirstOrDefault(); if (w == null) w = new SnipWindow(c); else { AeroApp.Front(w); w = null; } if (x.Contains("/new")) (w ?? Application.Current.Windows.OfType<SnipWindow>().First()).Later(); return w; }, SnipWindow.Pictures); }

    static class Screen1
    {
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h); [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h, IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr d); [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleBitmap(IntPtr d, int w, int h); [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr d, IntPtr o); [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int a, int b, int r); [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr d); [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] static extern int GetSystemMetrics(int i); public static Int32Rect All => new Int32Rect(GetSystemMetrics(76), GetSystemMetrics(77), GetSystemMetrics(78), GetSystemMetrics(79));
        /// <summary>Everything on all screens, taken only after the user asked for a snip. Interface tests get a drawn stand-in, never the real screen.</summary>
        public static BitmapSource Take()
        {
            var r = All; if (AeroApp.Quiet) return Sample(r.Width, r.Height); var s = GetDC(IntPtr.Zero); var d = CreateCompatibleDC(s); var b = CreateCompatibleBitmap(s, r.Width, r.Height); var o = SelectObject(d, b); try { BitBlt(d, 0, 0, r.Width, r.Height, s, r.X, r.Y, 0x00CC0020); SelectObject(d, o); var p = Imaging.CreateBitmapSourceFromHBitmap(b, IntPtr.Zero, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); var f = new FormatConvertedBitmap(p, PixelFormats.Bgr32, null, 0); f.Freeze(); return f; } finally { DeleteObject(b); DeleteDC(d); ReleaseDC(IntPtr.Zero, s); }
        }
        public static BitmapSource Sample(int w, int h) { var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(new LinearGradientBrush(Color.FromRgb(30, 140, 210), Color.FromRgb(150, 215, 90), 60), null, new Rect(0, 0, w, h)); for (int i = 0; i < 9; i++) d.DrawEllipse(new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)), null, new Point(w * (i * 37 % 100) / 100.0, h * (i * 61 % 100) / 100.0), 30 + i * 14, 30 + i * 14); d.DrawRoundedRectangle(Brushes.White, new Pen(Brushes.SteelBlue, 2), new Rect(w * .3, h * .3, w * .4, h * .3), 8, 8); } var b = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b; }
        // --- the window below a point, for window snips
        [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; } [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int n);
        public static List<Int32Rect> Windows() => AeroApp.Quiet ? new List<Int32Rect> { new Int32Rect(All.X + 100, All.Y + 100, 400, 300) } : TaskWindows.All().Select(w => DwmGetWindowAttribute(w.Handle, 9, out var r, 16) == 0 ? new Int32Rect(r.L, r.T, Math.Max(0, r.R - r.L), Math.Max(0, r.B - r.T)) : Int32Rect.Empty).Where(r => r.Width > 1).ToList(); // front to back
    }

    /// <summary>The pale sheet over all screens on which the user marks what to take.</summary>
    sealed class Sheet : Window
    {
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int z, uint f);
        public BitmapSource Result; readonly BitmapSource _all; readonly string _mode; readonly List<Int32Rect> _wins; readonly Int32Rect _v; Point? _from; Rect _box; readonly List<Point> _free = new List<Point>(); readonly Layer _layer;
        sealed class Layer : FrameworkElement { public Sheet S; protected override void OnRender(DrawingContext d) => S.Paint(d); }
        public Sheet(BitmapSource all, string mode) { _all = all; _mode = mode; _v = Screen1.All; _wins = mode == "Window" ? Screen1.Windows() : null; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Topmost = !AeroApp.Quiet; Cursor = Cursors.Cross; Title = "Mark what to snip"; Background = Brushes.Black; WindowStartupLocation = WindowStartupLocation.Manual; Content = _layer = new Layer { S = this }; SourceInitialized += (s, e) => SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(AeroApp.Quiet ? 1 : 0), _v.X, _v.Y, _v.Width, _v.Height, 0x10); KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); }; Deactivated += (s, e) => { if (IsVisible && !AeroApp.Quiet) Activate(); }; }
        double K => VisualTreeHelper.GetDpi(this).DpiScaleX; Point Px(MouseEventArgs e) { var p = e.GetPosition(_layer); return new Point(Math.Round(p.X * K), Math.Round(p.Y * K)); }
        void Paint(DrawingContext d)
        {
            d.PushTransform(new ScaleTransform(1 / K, 1 / K)); var all = new Rect(0, 0, _v.Width, _v.Height); d.DrawImage(_all, all); Geometry g = _mode == "Free-form" ? Free() : _box.IsEmpty || _box.Width < 1 ? null : new RectangleGeometry(_box); d.DrawGeometry(new SolidColorBrush(Color.FromArgb(120, 255, 255, 255)), null, g == null ? (Geometry)new RectangleGeometry(all) : Geometry.Combine(new RectangleGeometry(all), g, GeometryCombineMode.Exclude, null)); if (g != null) { d.DrawGeometry(null, new Pen(Brushes.White, 4), g); d.DrawGeometry(null, new Pen(Brushes.Firebrick, 2), g); } d.Pop();
        }
        Geometry Free() { if (_free.Count < 2) return null; var s = new StreamGeometry(); using (var c = s.Open()) { c.BeginFigure(_free[0], true, true); c.PolyLineTo(_free.Skip(1).ToList(), true, true); } return s; }
        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) { base.OnMouseLeftButtonDown(e); if (_mode == "Window") { if (_box.Width > 1) Finish(_box, null); return; } _from = Px(e); _free.Clear(); _free.Add(_from.Value); CaptureMouse(); }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); var p = Px(e); if (_mode == "Window") { var w = _wins.FirstOrDefault(r => new Rect(r.X - _v.X, r.Y - _v.Y, r.Width, r.Height).Contains(p)); _box = w.Width > 0 ? Rect.Intersect(new Rect(w.X - _v.X, w.Y - _v.Y, w.Width, w.Height), new Rect(0, 0, _v.Width, _v.Height)) : new Rect(); _layer.InvalidateVisual(); return; } if (_from == null) return; _box = new Rect(_from.Value, p); if (_mode == "Free-form") _free.Add(p); _layer.InvalidateVisual(); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { base.OnMouseLeftButtonUp(e); if (_from == null) return; ReleaseMouseCapture(); _from = null; if (_mode == "Free-form") { var g = Free(); if (g != null) Finish(g.Bounds, g); } else Finish(_box, null); }
        protected override void OnMouseRightButtonUp(MouseButtonEventArgs e) => Close();
        void Finish(Rect r, Geometry shape) { r.Intersect(new Rect(0, 0, _v.Width, _v.Height)); if (r.IsEmpty || r.Width < 3 || r.Height < 3) return; Result = Cut(_all, r, shape); Close(); }
        public static BitmapSource Cut(BitmapSource all, Rect r, Geometry shape) { var i = new Int32Rect((int)r.X, (int)r.Y, (int)r.Width, (int)r.Height); if (shape == null) { var c = new CroppedBitmap(all, i); c.Freeze(); return c; } var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(Brushes.White, null, new Rect(0, 0, i.Width, i.Height)); d.PushTransform(new TranslateTransform(-i.X, -i.Y)); d.PushClip(shape); d.DrawImage(all, new Rect(0, 0, all.PixelWidth, all.PixelHeight)); } var b = new RenderTargetBitmap(i.Width, i.Height, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b; }
    }

    sealed class SnipWindow : GlassWindow
    {
        readonly AeroContext _c; string _mode = "Rectangular"; int _delay; BitmapSource _pic; readonly InkCanvas _ink = new InkCanvas { Background = Brushes.Transparent, UseCustomCursor = false }; readonly Image _img = new Image { Stretch = Stretch.Fill, SnapsToDevicePixels = true }; readonly Grid _sheet = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16) }; readonly Border _page; readonly StackPanel _tools = new StackPanel { Orientation = Orientation.Horizontal }; readonly TextBlock _hint = new TextBlock { Margin = new Thickness(14, 10, 14, 12), TextWrapping = TextWrapping.Wrap }; bool _saved = true, _busy;
        public SnipWindow(AeroContext c)
        {
            _c = c; Title = "Snipping Tool"; Width = 470; SizeToContent = SizeToContent.Height; MinWidth = 420; ResizeMode = ResizeMode.CanMinimize; WindowStartupLocation = WindowStartupLocation.CenterScreen; Button more = null, wait = null; ImageSource I(string n) => Art.Icon(c.Paths.Icons, n, 32);
            var fresh = AeroProgram.Command("New", "New snip (Ctrl+N)", Later, I(@"Apps\snip")); more = AeroProgram.Command("▾", "Kind of snip", () => { var m = new ContextMenu { PlacementTarget = more, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom }; foreach (var n in new[] { "Free-form", "Rectangular", "Window", "Full-screen" }) { var x = n; Parts.Item(m, n + " Snip", () => { _mode = x; Say(); Later(); }, _mode == n); } m.IsOpen = true; }); wait = AeroProgram.Command("Delay", "Wait before the snip, for menus", () => { var m = new ContextMenu { PlacementTarget = wait, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom }; foreach (var n in new[] { 0, 1, 2, 3, 4, 5 }) { int x = n; Parts.Item(m, n == 0 ? "No delay" : n == 1 ? "1 second" : n + " seconds", () => { _delay = x; Say(); }, _delay == n); } m.IsOpen = true; }, I(@"Apps\clock"));
            var pen = AeroProgram.Command<RadioButton>("Pen", "Draw with a pen", () => Tool(Color.FromRgb(20, 90, 210), 3, false)); var red = AeroProgram.Command<RadioButton>("Red pen", "Draw in red", () => Tool(Color.FromRgb(214, 30, 20), 3, false)); var high = AeroProgram.Command<RadioButton>("Highlighter", "Mark in yellow", () => Tool(Color.FromRgb(255, 236, 60), 16, true)); var rub = AeroProgram.Command<RadioButton>("Eraser", "Remove strokes", () => _ink.EditingMode = InkCanvasEditingMode.EraseByStroke); foreach (var r in new[] { pen, red, high, rub }) r.GroupName = "ink" + GetHashCode(); pen.IsChecked = true; Tool(Color.FromRgb(20, 90, 210), 3, false);
            foreach (var e in new UIElement[] { AeroProgram.Gap(), AeroProgram.Command("Save", "Save snip (Ctrl+S)", Save), AeroProgram.Command("Copy", "Copy snip (Ctrl+C)", Copy), AeroProgram.Gap(), pen, red, high, rub, AeroProgram.Command("Edit in Paint", "Go on in Paint", Paint) }) _tools.Children.Add(e); _tools.Visibility = Visibility.Collapsed; var bar = AeroProgram.CommandBar(fresh, more, wait, _tools); DockPanel.SetDock(bar, Dock.Top); var root = new DockPanel(); root.Children.Add(bar);
            _sheet.Children.Add(_img); _sheet.Children.Add(_ink); _sheet.Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 12, ShadowDepth = 2, Direction = 270, Opacity = .35 }; _page = new Border { Child = _hint }; _page.SetResourceReference(Border.BackgroundProperty, "Photo"); root.Children.Add(_page); Content = root; AutomationProperties.SetName(_ink, "Snip"); _ink.StrokeCollected += (s, e) => _saved = false; Say();
            void K(Key k, Action a) => AeroProgram.Key(this, k, ModifierKeys.Control, a); K(Key.N, Later); K(Key.S, Save); K(Key.C, Copy); K(Key.Z, () => { if (_ink.Strokes.Count > 0) _ink.Strokes.RemoveAt(_ink.Strokes.Count - 1); }); Closing += (s, e) => { if (_saved || _pic == null) return; int r = AeroProgram.Ask(this, "Snipping Tool", "Do you want to save this snip?", null, @"Apps\snip", _c, "Save", "Don't Save", "Cancel"); if (r == 0) Save(); if (r != 1 && !_saved) e.Cancel = true; };
        }
        void Say() => _hint.Text = "Click New to take a " + _mode.ToLowerInvariant() + " snip" + (_delay > 0 ? " after " + _delay + (_delay == 1 ? " second" : " seconds") : "") + ". Press Esc to cancel."; void Tool(Color c, double w, bool high) { _ink.EditingMode = InkCanvasEditingMode.Ink; _ink.DefaultDrawingAttributes = new DrawingAttributes { Color = c, Width = w, Height = w, IsHighlighter = high, FitToCurve = !high, StylusTip = high ? StylusTip.Rectangle : StylusTip.Ellipse }; }
        public async void Later()
        {
            if (_busy) return; _busy = true; try
            {
                if (_delay > 0) await Task.Delay(_delay * 1000); Hide(); await Task.Delay(260); var all = Screen1.Take(); BitmapSource r = all; if (_mode != "Full-screen") { var s = new Sheet(all, _mode); s.ShowDialog(); r = s.Result; } if (r != null) Take(r); // the window needs a moment to be gone from the picture
            }
            finally { _busy = false; AeroApp.Front(this); }
        }
        void Take(BitmapSource r)
        {
            _pic = r; _saved = false; _ink.Strokes.Clear(); double k = VisualTreeHelper.GetDpi(this).DpiScaleX; _img.Source = r; _sheet.Width = r.PixelWidth / k; _sheet.Height = r.PixelHeight / k; if (_page.Child == _hint) { _page.Child = new ScrollViewer { HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _sheet }; _tools.Visibility = Visibility.Visible; ResizeMode = ResizeMode.CanResize; } SizeToContent = SizeToContent.Manual; var a = Screens.Work; Width = Math.Min(a.Width * .8, Math.Max(760, _sheet.Width + 60)); Height = Math.Min(a.Height * .8, Math.Max(260, _sheet.Height + 130)); Left = a.Left + (a.Width - Width) / 2; Top = a.Top + (a.Height - Height) / 2; if (!AeroApp.Quiet) Copy();
        }
        BitmapSource Drawn() { if (_ink.Strokes.Count == 0) return _pic; var v = new DrawingVisual(); double k = _pic.PixelWidth / _sheet.Width; using (var d = v.RenderOpen()) { d.DrawImage(_pic, new Rect(0, 0, _pic.PixelWidth, _pic.PixelHeight)); d.PushTransform(new ScaleTransform(k, k)); _ink.Strokes.Draw(d); } var b = new RenderTargetBitmap(_pic.PixelWidth, _pic.PixelHeight, 96, 96, PixelFormats.Pbgra32); b.Render(v); b.Freeze(); return b; }
        void Copy() { if (_pic != null) try { Clipboard.SetImage(Drawn()); } catch (COMException) { } }
        bool Write(string f) { var x = Path.GetExtension(f).ToLowerInvariant(); BitmapEncoder e = x == ".jpg" || x == ".jpeg" ? new JpegBitmapEncoder { QualityLevel = 94 } : (BitmapEncoder)new PngBitmapEncoder(); try { e.Frames.Add(BitmapFrame.Create(Drawn())); using (var s = File.Create(f)) e.Save(s); return true; } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { AeroProgram.Ask(this, "Snipping Tool", "The snip could not be saved.", ex.Message, @"Apps\snip", _c, "OK"); return false; } }
        void Save() { if (_pic == null) return; var d = new SaveFileDialog { Filter = "PNG (*.png)|*.png|JPEG (*.jpg)|*.jpg", FileName = "Capture " + DateTime.Now.ToString("yyyy-MM-dd HHmmss"), InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures) }; if (d.ShowDialog(this) == true && Write(d.FileName)) _saved = true; }
        void Paint() { if (_pic == null) return; var dir = Path.Combine(Path.GetTempPath(), "Aero Snipping Tool"); try { Directory.CreateDirectory(dir); foreach (var old in Directory.GetFiles(dir, "*.png").Where(x => File.GetLastWriteTimeUtc(x) < DateTime.UtcNow.AddDays(-1))) File.Delete(old); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } var f = Path.Combine(dir, "Snip " + DateTime.Now.ToString("HHmmss") + ".png"); if (!Write(f)) return; var own = Path.Combine(_c.Paths.Install, "AeroPaint.exe"); ShellImage.Open(File.Exists(own) ? own : "mspaint.exe", "\"" + f + "\""); }

        public static void Pictures(AeroContext c, string folder) { var w = new SnipWindow(c); w.Take(Sheet.Cut(Screen1.Sample(1200, 800), new Rect(260, 180, 660, 380), null)); w._sheet.Width = 660; w._sheet.Height = 380; w.Width = 800; w.Height = 500; w._ink.Strokes.Add(new Stroke(new StylusPointCollection(Enumerable.Range(0, 60).Select(i => new Point(330 + Math.Cos(i / 9.0) * 170, 190 + Math.Sin(i / 9.0) * 90))), new DrawingAttributes { Color = Color.FromRgb(214, 30, 20), Width = 4, Height = 4, FitToCurve = true })); w._saved = true; AeroProgram.Shot(w, c, @"Apps\snip", Path.Combine(folder, "Snip.png")); }
    }
}
