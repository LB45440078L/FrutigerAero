using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using FrutigerAero;
using FrutigerAero.Gadgets;
using FrutigerAero.Ui;
using IOPath = System.IO.Path;

namespace AeroGadgets
{
    /// <summary>An element that is drawn by a function. Redraw asks for a new picture.</summary>
    sealed class Canvas2 : FrameworkElement { public Action<DrawingContext> Paint; protected override void OnRender(DrawingContext d) => Paint?.Invoke(d); public void Redraw() => InvalidateVisual(); }

    static class Pen2
    {
        public static LinearGradientBrush V(params object[] s) { var g = new GradientStopCollection(); for (int i = 0; i < s.Length; i += 2) g.Add(new GradientStop(s[i] is Color c ? c : (Color)ColorConverter.ConvertFromString((string)s[i]), Convert.ToDouble(s[i + 1]))); var b = new LinearGradientBrush(g, 90); b.Freeze(); return b; }
        public static RadialGradientBrush R(params object[] s) { var b = new RadialGradientBrush(V(s).GradientStops) { GradientOrigin = new Point(.5, .3), Center = new Point(.5, .45), RadiusX = .62, RadiusY = .62 }; b.Freeze(); return b; }
        public static Pen P(string c, double w) => new Pen(new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        public static void Text(DrawingContext d, string s, double cx, double cy, double size, Brush b, FontWeight w, string font = "Segoe UI") { var t = new FormattedText(s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily(font), FontStyles.Normal, w, FontStretches.Normal), size, b, 1.5); d.DrawText(t, new Point(cx - t.Width / 2, cy - t.Height / 2)); }
        public static Point On(double cx, double cy, double deg, double r) { double a = (deg - 90) * Math.PI / 180; return new Point(cx + Math.Cos(a) * r, cy + Math.Sin(a) * r); }
        static readonly Dictionary<string, Geometry> Uppers = new Dictionary<string, Geometry>();
        /// <summary>The curved highlight. Kept, because it is needed at every redraw and slow to work out.</summary>
        public static Geometry Upper(double cx, double cy, double r, double drop) { var key = FormattableString.Invariant($"{cx} {cy} {r} {drop}"); if (!Uppers.TryGetValue(key, out var g)) { g = MakeUpper(cx, cy, r, drop); g.Freeze(); Uppers[key] = g; } return g; }
        static Geometry MakeUpper(double cx, double cy, double r, double drop) { var a = new EllipseGeometry(new Point(cx, cy), r, r); var b = new EllipseGeometry(new Point(cx, cy - r * .62), r * 1.1, r * drop); return Geometry.Combine(a, b, GeometryCombineMode.Intersect, null); }
    }

    sealed class ClockGadget : Gadget
    {
        public override double H => 148; public override Geometry Outline => new EllipseGeometry(new Point(74, 74), 68, 68); Canvas2 _c; public override TimeSpan? Every => TimeSpan.FromSeconds(1); public override TimeSpan Wait => Until(DateTime.Now, Seconds); /// <summary>To just after the next second, or the next minute when there is no second hand.</summary>
        internal static TimeSpan Until(DateTime n, bool seconds) => TimeSpan.FromMilliseconds(seconds ? 1010 - n.Millisecond : 60010 - n.Second * 1000 - n.Millisecond); bool Seconds => Data["seconds"] != "0"; int _last = -1;
        static readonly string[] Faces = { "Water glass", "Porcelain", "Leaf", "Night" };
        TimeZoneInfo Zone { get { try { return Data["zone"] == null ? TimeZoneInfo.Local : TimeZoneInfo.FindSystemTimeZoneById(Data["zone"]); } catch (Exception e) when (e is TimeZoneNotFoundException || e is InvalidTimeZoneException) { return TimeZoneInfo.Local; } } }
        public override FrameworkElement Build() { _c = new Canvas2 { Width = W, Height = H, Paint = Draw }; return _c; }
        DateTime Now => Data["sample"] == "1" ? new DateTime(2026, 6, 21, 10, 9, 36) : TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.Utc, Zone);
        public override void Tick() { var n = Now; int k = Seconds ? n.Second : n.Minute; if (k == _last) return; _last = k; _c.Redraw(); AutomationProperties.SetName(_c, "Clock, " + n.ToString("t")); }
        DrawingGroup _face; string _faceOf;
        /// <summary>The face changes once a day, the hands every second. Only the hands are made again.</summary>
        void Draw(DrawingContext d)
        {
            var n = Now; var k = n.Date.Ticks + "|" + Data["face"] + "|" + Data["label"]; if (_face == null || k != _faceOf) { _faceOf = k; _face = new DrawingGroup(); using (var x = _face.Open()) Face(x, n); _face.Freeze(); } d.DrawDrawing(_face); Hands(d, n);
        }
        void Face(DrawingContext d, DateTime n)
        {
            int f = Data.Int("face", 0) & 3; double c = 74, r = 68; bool dark = f == 3; Brush ink = dark ? Brushes.White : new SolidColorBrush(Color.FromRgb(22, 44, 58)); var rim = Rim(f);
            d.DrawEllipse(rim, Pen2.P("#90203848", 1), new Point(c, c), r, r); var face = f == 0 ? Pen2.V("#D9F4FC", 0, "#A6E0F3", .5, "#7CCDE9", .51, "#CDF1FB", 1) : f == 1 ? Pen2.V("#FFFFFF", 0, "#EDF2F5", 1) : f == 2 ? Pen2.V("#F7FEEA", 0, "#D9F3B4", .5, "#C3E890", .51, "#ECFBD3", 1) : Pen2.V("#1D3344", 0, "#0A1822", 1); d.DrawEllipse(face, Pen2.P("#70304858", 1), new Point(c, c), 58, 58);
            if (f == 2) for (int i = 0; i < 2; i++) { d.PushTransform(new RotateTransform(i * 180 - 35, c, c)); var leaf = Geometry.Parse("M74,74 C54,60 44,42 50,26 C70,30 82,50 74,74 Z"); d.DrawGeometry(new SolidColorBrush(Color.FromArgb(70, 70, 150, 40)), null, leaf); d.DrawGeometry(null, Pen2.P("#50FFFFFF", 1.2), Geometry.Parse("M74,74 C66,58 58,42 51,28")); d.Pop(); }
            if (f == 0) foreach (var b in new[] { new[] { 104, 104, 7.0 }, new[] { 94, 116, 4.0 }, new[] { 46, 108, 5.0 } }) { d.DrawEllipse(Pen2.R("#90FFFFFF", 0, "#20FFFFFF", .7, "#80FFFFFF", 1), null, new Point(b[0], b[1]), b[2], b[2]); }
            d.DrawGeometry(dark ? Pen2.V("#70FFFFFF", 0, "#10FFFFFF", 1) : Pen2.V("#D8FFFFFF", 0, "#30FFFFFF", 1), null, Pen2.Upper(c, c, 57, .72)); // below the numbers and hands, which stay sharp
            for (int i = 0; i < 60; i++) { bool h = i % 5 == 0; if (!h && f == 0) continue; d.DrawLine(new Pen(ink, h ? 2 : .8), Pen2.On(c, c, i * 6, h ? 50 : 53), Pen2.On(c, c, i * 6, 55)); } if (f == 1 || f == 3) for (int i = 1; i <= 12; i++) { var p = Pen2.On(c, c, i * 30, 41); Pen2.Text(d, i.ToString(), p.X, p.Y, 13, ink, FontWeights.SemiBold); } else foreach (var i in new[] { 12, 3, 6, 9 }) { var p = Pen2.On(c, c, i * 30, 40); Pen2.Text(d, i.ToString(), p.X, p.Y, 15, ink, FontWeights.Light); }
            if (Data["label"] is string l && l.Length > 0) Pen2.Text(d, l, c, c + 20, 10, ink, FontWeights.SemiBold); else Pen2.Text(d, n.ToString("ddd d", CultureInfo.CurrentCulture), c, c + 20, 10, ink, FontWeights.Normal);
        }
        static Brush Rim(int f) => f == 0 ? Pen2.V("#F4FCFF", 0, "#8FD0EA", .45, "#2E86AE", .5, "#A9E2F4", 1) : f == 1 ? Pen2.V("#FFFFFF", 0, "#C9D6DE", .5, "#8FA3AF", .5, "#EEF4F7", 1) : f == 2 ? Pen2.V("#E6F9C8", 0, "#8CCB4E", .45, "#4C8F22", .5, "#B9E98A", 1) : Pen2.V("#7E97A6", 0, "#2B3F4C", .5, "#0E1A22", .5, "#5C7585", 1);
        void Hands(DrawingContext d, DateTime n)
        {
            int f = Data.Int("face", 0) & 3; double c = 74; bool dark = f == 3; Brush ink = dark ? Brushes.White : new SolidColorBrush(Color.FromRgb(22, 44, 58)), rim = Rim(f);
            void Hand(double deg, double len, double back, double w, Brush b) { d.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(50, 0, 0, 0)), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Offset(Pen2.On(c, c, deg + 180, back)), Offset(Pen2.On(c, c, deg, len))); d.DrawLine(new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, Pen2.On(c, c, deg + 180, back), Pen2.On(c, c, deg, len)); }
            Hand(n.Hour % 12 * 30 + n.Minute * .5, 29, 5, 4.4, ink); Hand(n.Minute * 6 + n.Second * .1, 45, 7, 3, ink); if (Seconds) Hand(n.Second * 6, 49, 12, 1.2, new SolidColorBrush(dark ? Color.FromRgb(120, 214, 255) : Color.FromRgb(214, 70, 34))); d.DrawEllipse(rim, Pen2.P("#A0203040", 1), new Point(c, c), 4, 4);
        }
        static Point Offset(Point p) => new Point(p.X + 1, p.Y + 2);
        public override bool Options(OptionsPanel p)
        {
            p.Pick("Face", Faces, Data.Int("face", 0) & 3, i => Data["face"] = i.ToString()); p.Switch("Second hand", Seconds, v => Data["seconds"] = v ? null : "0"); var z = TimeZoneInfo.GetSystemTimeZones().ToList(); int now = Data["zone"] == null ? 0 : z.FindIndex(x => x.Id == Data["zone"]) + 1; p.Pick("Time zone", new[] { "This PC's time zone" }.Concat(z.Select(x => x.DisplayName)), now, i => Data["zone"] = i == 0 ? null : z[i - 1].Id);
            var t = new TextBox { Width = 190, MaxLength = 12, Text = Data["label"] ?? "" }; t.LostFocus += (s, e) => { Data["label"] = t.Text.Trim().Length == 0 ? null : t.Text.Trim(); p.Changed(); }; p.Row("Name on the clock", t); return true;
        }
    }

    sealed class CalendarGadget : Gadget
    {
        public override double H => 148; DateTime _month = DateTime.Today, _drawn; Grid _root; public override TimeSpan? Every => TimeSpan.FromSeconds(20);
        DateTime Today => Data["sample"] == "1" ? new DateTime(2026, 6, 21) : DateTime.Today;
        public override FrameworkElement Build() { _root = new Grid { Width = W, Height = H }; _month = Today; Draw(); return _root; }
        public override void Tick() { if (_drawn != Today) { _month = Today; Draw(); } }
        void Draw()
        {
            _drawn = Today; _root.Children.Clear(); bool month = Data["month"] == "1"; var k = CultureInfo.CurrentCulture; var ink = new SolidColorBrush(Color.FromRgb(26, 48, 62)); var page = new Grid { Background = Brushes.Transparent }; page.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) }); page.RowDefinitions.Add(new RowDefinition());
            page.Children.Add(new Border { Background = Pen2.V(Mix(Tint.White, .35), 0, Mix(Tint.White, .06), .5, Mix(Tint.Black, .12), .5, Mix(Tint.White, .1), 1), CornerRadius = new CornerRadius(7, 7, 0, 0) }); var sheet = new Border { Background = Pen2.V("#FFFFFF", 0, "#E6F1F6", 1), CornerRadius = new CornerRadius(0, 0, 7, 7) }; Grid.SetRow(sheet, 1); page.Children.Add(sheet); var ta = Accent; Brush head = Tint.Parse(Look.AccentHex).DarkenForWhiteText(4.6).Hex == Tint.Parse(Look.AccentHex).Hex ? Brushes.White : Brushes.Black;
            TextBlock Head(string t) => new TextBlock { Text = t, Foreground = head, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap };
            if (!month)
            {
                page.Children.Add(Head(Today.ToString("MMMM yyyy", k))); var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(new TextBlock { Text = Today.Day.ToString(), FontSize = 62, FontWeight = FontWeights.Light, Foreground = ink, TextAlignment = TextAlignment.Center, LineHeight = 66, LineStackingStrategy = LineStackingStrategy.BlockLineHeight }); s.Children.Add(new TextBlock { Text = Today.ToString("dddd", k), Foreground = ink, TextAlignment = TextAlignment.Center, FontSize = 14 }); sheet.Child = s;
            }
            else
            {
                var bar = new DockPanel(); Button B(string g, string n, int m) { var b = new Button { Style = Parts.Style("Glass"), Width = 18, Height = 18, Margin = new Thickness(6, 0, 6, 0), Content = new TextBlock { Text = g, FontSize = 9 } }; AutomationProperties.SetName(b, n); b.Click += (s, e) => { _month = _month.AddMonths(m); Draw(); }; return b; } var l = B("\u25C0", "Previous month", -1); var r = B("\u25B6", "Next month", 1); DockPanel.SetDock(l, Dock.Left); DockPanel.SetDock(r, Dock.Right); bar.Children.Add(l); bar.Children.Add(r); var h = Head(_month.ToString("MMM yyyy", k)); h.FontSize = 12; bar.Children.Add(h); page.Children.Add(bar);
                var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 7, Rows = 7, Margin = new Thickness(6, 3, 6, 5) }; int first = (int)k.DateTimeFormat.FirstDayOfWeek; for (int i = 0; i < 7; i++) g.Children.Add(new TextBlock { Text = k.DateTimeFormat.ShortestDayNames[(i + first) % 7], FontSize = 9.5, Foreground = new SolidColorBrush(Color.FromRgb(70, 96, 112)), TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap });
                var d = new DateTime(_month.Year, _month.Month, 1); d = d.AddDays(-(((int)d.DayOfWeek - first + 7) % 7)); for (int i = 0; i < 42; i++, d = d.AddDays(1)) { bool now = d == Today, inn = d.Month == _month.Month; g.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = now ? (Brush)new SolidColorBrush(ToColor(Tint.Parse(Look.AccentHex).DarkenForWhiteText(4.6))) : Brushes.Transparent, Child = new TextBlock { Text = d.Day.ToString(), FontSize = 10.5, FontWeight = now ? FontWeights.Bold : FontWeights.Normal, Foreground = now ? Brushes.White : inn ? ink : new SolidColorBrush(Color.FromRgb(122, 146, 160)), TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center } }); } sheet.Child = g;
            }
            var gloss = new Border { Height = 15, VerticalAlignment = VerticalAlignment.Top, CornerRadius = new CornerRadius(7, 7, 0, 0), IsHitTestVisible = false, Background = Pen2.V("#80FFFFFF", 0, "#20FFFFFF", 1) }; page.Children.Add(gloss); _root.Children.Add(page); _root.Children.Add(new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(170, 24, 60, 80)), IsHitTestVisible = false });
            AutomationProperties.SetName(_root, Today.ToString("D", k)); page.ToolTip = month ? "Double-click for today" : "Double-click for the month"; page.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { Data["month"] = month ? null : "1"; _month = Today; Save(); Draw(); e.Handled = true; } };
        }
        public override bool Options(OptionsPanel p) { p.Pick("Show", new[] { "Today", "The whole month" }, Data["month"] == "1" ? 1 : 0, i => Data["month"] = i == 1 ? "1" : null); return true; }
    }

    sealed class MeterGadget : Gadget
    {
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user); [StructLayout(LayoutKind.Sequential)] struct MEM { public int Size, Load; public ulong a, b, c, d, e, f, g; } [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);
        public override double H => 122; public override Geometry Outline => Geometry.Combine(new EllipseGeometry(new Point(50, 68), 47, 47), new EllipseGeometry(new Point(110, 40), 35, 35), GeometryCombineMode.Union, null); public override TimeSpan? Every => TimeSpan.FromSeconds(2); Canvas2 _c; long _i, _t; double _cpu, _mem; static readonly DependencyProperty NeedleProperty = DependencyProperty.RegisterAttached("Needle", typeof(double), typeof(MeterGadget), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender)); double _from, _fromM;
        public override FrameworkElement Build() { _c = new Canvas2 { Width = W, Height = H, Paint = Draw }; if (Data["sample"] == "1") { _cpu = _from = 34; _mem = _fromM = 58; } return _c; }
        public override void Tick()
        {
            if (Data["sample"] == "1") return; GetSystemTimes(out var i, out var k, out var u); long t = k + u; double cpu = _t == 0 || t == _t ? 0 : 100.0 * (1 - (double)(i - _i) / (t - _t)); bool first = _t == 0; _i = i; _t = t; var m = new MEM { Size = 64 }; GlobalMemoryStatusEx(ref m); double at = (double)_c.GetValue(NeedleProperty); _from += (_cpu - _from) * at; _fromM += (_mem - _fromM) * at; _cpu = Math.Max(0, Math.Min(100, cpu)); _mem = m.Load; _c.ToolTip = "Processor " + _cpu.ToString("0") + "%, memory " + _mem + "%"; AutomationProperties.SetName(_c, (string)_c.ToolTip);
            if (first || !SystemParameters.ClientAreaAnimation || Math.Abs(_cpu - _from) < 4 && Math.Abs(_mem - _fromM) < 4) { _c.BeginAnimation(NeedleProperty, null); _c.SetValue(NeedleProperty, 1.0); _c.Redraw(); return; } var a = Motion.From(0, 1, 300); Timeline.SetDesiredFrameRate(a, 24); _c.BeginAnimation(NeedleProperty, a);
        }
        void Draw(DrawingContext d) { double k = Data["sample"] == "1" ? 1 : (double)_c.GetValue(NeedleProperty); Dial(d, 50, 68, 47, _from + (_cpu - _from) * k, "CPU"); Dial(d, 110, 40, 35, _fromM + (_mem - _fromM) * k, "RAM"); }
        void Dial(DrawingContext d, double x, double y, double r, double v, string name)
        {
            var c = new Point(x, y); double q = r - 8.5; if (!_dials.TryGetValue(name, out var dial)) { dial = new DrawingGroup(); using (var p = dial.Open()) Plate(p, x, y, r, name); dial.Freeze(); _dials[name] = dial; } d.DrawDrawing(dial);
            Pen2.Text(d, Math.Round(v) + "%", x, y + r * .56, r * .29, Brushes.White, FontWeights.SemiBold); double deg = -130 + v * 2.6; d.DrawLine(Pen2.P("#FF7A3C", r * .055), Pen2.On(x, y, deg + 180, r * .14), Pen2.On(x, y, deg, q - r * .1)); d.DrawEllipse(Pen2.V("#FFFFFF", 0, "#8FA3AF", 1), Pen2.P("#80000000", .8), c, r * .1, r * .1); d.DrawGeometry(Pen2.V("#70FFFFFF", 0, "#0CFFFFFF", 1), null, Pen2.Upper(x, y, r - 5, .74));
        }
        /// <summary>Everything that never moves. Drawn once.</summary>
        readonly Dictionary<string, DrawingGroup> _dials = new Dictionary<string, DrawingGroup>();
        void Plate(DrawingContext d, double x, double y, double r, string name)
        {
            var c = new Point(x, y); d.DrawEllipse(Pen2.V("#FFFFFF", 0, "#B9CAD4", .48, "#7F95A2", .5, "#E4EDF2", 1), Pen2.P("#A0102838", 1), c, r, r); var dark = new Tint(4, 20, 32); d.DrawEllipse(Pen2.V(Mix(dark, .55), 0, Mix(dark, .9), 1), Pen2.P("#60000000", 1), c, r - 4, r - 4); double q = r - 8.5;
            void Arc(double a, double b, string col) { var g = new StreamGeometry(); using (var s = g.Open()) { s.BeginFigure(Pen2.On(x, y, a, q), false, false); s.ArcTo(Pen2.On(x, y, b, q), new Size(q, q), 0, b - a > 180, SweepDirection.Clockwise, true, true); } var p = Pen2.P(col, r * .085); p.StartLineCap = p.EndLineCap = PenLineCap.Flat; d.DrawGeometry(null, p, g); } Arc(-130, 26, "#6CD94A"); Arc(28, 78, "#F2C52E"); Arc(80, 130, "#F0563A"); for (int i = 0; i <= 10; i++) d.DrawLine(Pen2.P("#D0FFFFFF", i % 5 == 0 ? 1.4 : .7), Pen2.On(x, y, -130 + i * 26, q - r * .07), Pen2.On(x, y, -130 + i * 26, q - r * (i % 5 == 0 ? .2 : .14)));
            Pen2.Text(d, name, x, y - r * .3, r * .2, new SolidColorBrush(Color.FromArgb(210, 255, 255, 255)), FontWeights.SemiBold);
        }
    }

    sealed class SlidesGadget : Gadget
    {
        public override double H => 116; static readonly string[] Kinds = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff" }; List<string> _files = new List<string>(); int _at = -1; bool _paused, _busy; Image _a, _b; StackPanel _bar; readonly Random _r = new Random(); Button _play; public override TimeSpan? Every => TimeSpan.FromSeconds(Math.Max(5, Data.Int("every", 15)));
        string Folder => Data["folder"] ?? Paths.Wallpapers;
        public override FrameworkElement Build()
        {
            var g = new Grid { Width = W, Height = H }; g.Children.Add(new Border { CornerRadius = new CornerRadius(5), Background = Pen2.V("#FFFFFF", 0, "#DDE8EE", 1), BorderBrush = new SolidColorBrush(Color.FromArgb(160, 60, 90, 108)), BorderThickness = new Thickness(1) }); _a = new Image { Stretch = Stretch.UniformToFill }; _b = new Image { Stretch = Stretch.UniformToFill }; var pic = new Grid { Margin = new Thickness(6), ClipToBounds = true, Background = new SolidColorBrush(Color.FromRgb(20, 44, 60)) }; pic.Children.Add(_a); pic.Children.Add(_b); g.Children.Add(pic);
            _bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 10), Opacity = 0 }; foreach (var b in new[] { Round("\u25C0", "Previous picture", () => Go(-1)), _play = Round("\u23F8", "Pause", Pause), Round("\u25B6", "Next picture", () => Go(1)), Round("\u2197", "Open picture", () => { if (_at >= 0 && _at < _files.Count) ShellImage.Open(_files[_at]); }) }) { b.Margin = new Thickness(2, 0, 2, 0); _bar.Children.Add(b); } g.Children.Add(_bar); g.MouseEnter += (s, e) => _bar.Opacity = 1; g.MouseLeave += (s, e) => { if (!_bar.IsKeyboardFocusWithin) _bar.Opacity = 0; }; _bar.IsKeyboardFocusWithinChanged += (s, e) => _bar.Opacity = _bar.IsKeyboardFocusWithin || g.IsMouseOver ? 1 : 0; AutomationProperties.SetName(g, "Slide show");
            string f = Folder; bool sub = Data["sub"] == "1", mix = Data["shuffle"] != "0" && Data["sample"] != "1"; if (Data["sample"] == "1") { var one = Directory.Exists(f) ? Directory.GetFiles(f, "*.jpg").FirstOrDefault() : null; if (one != null) _b.Source = Art.Thumb(one, 300); return g; } var ui = TaskScheduler.FromCurrentSynchronizationContext(); Task.Run(() => List(f, sub)).ContinueWith(t => { _files = mix ? t.Result.OrderBy(x => _r.Next()).ToList() : t.Result; Go(1); }, ui); return g;
        }
        static List<string> List(string f, bool sub)
        {
            var r = new List<string>(); var todo = new Stack<string>(); todo.Push(f); while (todo.Count > 0 && r.Count < 5000) { var d = new DirectoryInfo(todo.Pop()); try { foreach (var i in d.EnumerateFileSystemInfos()) { if ((i.Attributes & (FileAttributes)0x441000) != 0 || (i.Attributes & FileAttributes.Hidden) != 0) continue; if (i is DirectoryInfo) { if (sub && (i.Attributes & FileAttributes.ReparsePoint) == 0) todo.Push(i.FullName); } else if (Kinds.Contains(i.Extension.ToLowerInvariant())) r.Add(i.FullName); } } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } } return r; // pictures that are only in the cloud are left out: showing them would download them
        }
        void Pause() { _paused = !_paused; ((TextBlock)_play.Content).Text = _paused ? "\u25B8" : "\u23F8"; _play.ToolTip = _paused ? "Play" : "Pause"; AutomationProperties.SetName(_play, (string)_play.ToolTip); }
        public override void Tick() { if (!_paused && _at >= 0 && _files.Count > 1 && Data["sample"] != "1") Go(1); }
        /// <summary>A small collection is read from the disk once and kept, as small as it is shown. Opening a large photo again every few seconds was the most expensive thing that all gadgets did together.</summary>
        const int Keep = 24; int _px; readonly System.Collections.Concurrent.ConcurrentDictionary<string, ImageSource> _kept = new System.Collections.Concurrent.ConcurrentDictionary<string, ImageSource>();
        static DoubleAnimation Slow(DoubleAnimation a) { Timeline.SetDesiredFrameRate(a, 20); return a; }
        void Go(int step)
        {
            if (_files.Count == 0 || _busy) return; _busy = true; _at = (_at + step + _files.Count) % _files.Count; var f = _files[_at]; int px = (int)Math.Ceiling(200 * Data.Scale / 100.0 * VisualTreeHelper.GetDpi(_b).PixelsPerDip); if (px != _px) { _kept.Clear(); _px = px; }
            Task.Run(() => { if (_kept.TryGetValue(f, out var had)) return had; try { var made = Art.Thumb(f, px); if (_files.Count <= Keep) _kept[f] = made; return made; } catch (Exception e) when (e is IOException || e is NotSupportedException || e is UnauthorizedAccessException || e is ArgumentException || e is OverflowException || e is COMException) { return null; } })
                .ContinueWith(t => { _busy = false; if (t.Result == null) { _files.Remove(f); if (_files.Count > 0) { _at = Math.Max(-1, _at - 1); Go(1); } return; } _a.Source = _b.Source; _b.Source = t.Result; _b.ToolTip = IOPath.GetFileName(f); _b.BeginAnimation(UIElement.OpacityProperty, Motion.On && _a.Source != null ? Slow(Motion.From(0, 1, 700)) : null); }, TaskScheduler.FromCurrentSynchronizationContext());
        }
        public override bool Options(OptionsPanel p)
        {
            var t = Parts.Text(Data["folder"] ?? "The wallpapers of this theme", "TextSoft"); t.MaxWidth = 260; var b = Parts.Button("Choose...", () => { using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Show pictures from this folder", SelectedPath = Data["folder"] ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), ShowNewFolderButton = false }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { Data["folder"] = d.SelectedPath; t.Text = d.SelectedPath; p.Changed(); } }); p.Row("Folder", b); p.Children.Add(t);
            p.Switch("Include folders inside it", Data["sub"] == "1", v => Data["sub"] = v ? "1" : null); p.Switch("Shuffle", Data["shuffle"] != "0", v => Data["shuffle"] = v ? null : "0"); var s = new[] { 5, 10, 15, 30, 60, 300 }; p.Pick("Show each picture for", s.Select(x => x < 60 ? x + " seconds" : x == 60 ? "1 minute" : "5 minutes"), Math.Max(0, Array.IndexOf(s, Data.Int("every", 15))), i => Data["every"] = s[i].ToString()); return true;
        }
    }

    sealed class NotesGadget : Gadget
    {
        public override double H => 160; static readonly string[][] Papers = { new[] { "Yellow", "#FFF9C4", "#F6E37A" }, new[] { "Water", "#DFF6FF", "#9ADCF2" }, new[] { "Leaf", "#EAF9D2", "#B5E07C" }, new[] { "Blossom", "#FFE6EF", "#F7B3CB" } }; TextBox _t; TextBlock _n; int _p; int Count => Math.Max(1, Data.Int("pages", 1));
        public override FrameworkElement Build()
        {
            var c = Papers[Data.Int("paper", 0) & 3]; _p = Math.Min(Data.Int("page", 0), Count - 1); var ink = new SolidColorBrush(Color.FromRgb(44, 46, 36)); var g = new Grid { Width = W, Height = H }; g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(18) }); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = new GridLength(26) });
            var sheet = new Border { Background = Pen2.V(c[1], 0, c[1], .55, c[2], 1), CornerRadius = new CornerRadius(2, 2, 12, 2), BorderBrush = new SolidColorBrush(Color.FromArgb(70, 90, 80, 20)), BorderThickness = new Thickness(1) }; Grid.SetRowSpan(sheet, 3); g.Children.Add(sheet); g.Children.Add(new Border { Background = new SolidColorBrush(Color.FromArgb(34, 70, 60, 0)), Margin = new Thickness(1, 1, 1, 0), ToolTip = "Drag here to move the note" });
            _t = new TextBox { AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Background = Brushes.Transparent, Foreground = ink, CaretBrush = ink, BorderThickness = new Thickness(0), BorderBrush = Brushes.Transparent, Style = null, FontFamily = new FontFamily("Segoe Print, Segoe UI"), FontSize = 12.5, Padding = new Thickness(6, 2, 4, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxLength = 4000, SpellCheck = { IsEnabled = false } }; AutomationProperties.SetName(_t, "Note"); Grid.SetRow(_t, 1); g.Children.Add(_t);
            var bar = new DockPanel { Margin = new Thickness(6, 0, 14, 4), LastChildFill = true }; void B(string s, string n, Action a, Dock d) { var b = Round(s, n, a, 19); b.Margin = new Thickness(1); DockPanel.SetDock(b, d); bar.Children.Add(b); } B("\u25C0", "Previous note", () => Page(_p - 1), Dock.Left); B("\u25B6", "Next note", () => Page(_p + 1), Dock.Left); B("\uFF0B", "New note", Add, Dock.Right); B("\u2715", "Delete this note", Delete, Dock.Right); _n = new TextBlock { Foreground = ink, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; bar.Children.Add(_n); Grid.SetRow(bar, 2); g.Children.Add(bar);
            Page(_p); if (Data["sample"] == "1") _t.Text = "Water the ferns\nCall the harbour\nBuy peaches"; _t.TextChanged += (s, e) => { if (Data["sample"] == "1") return; Data["note" + _p] = _t.Text.Length == 0 ? null : _t.Text; Save(); }; return g;
        }
        void Page(int p) { _p = Math.Max(0, Math.Min(Count - 1, p)); if (Data["sample"] != "1") { Data["page"] = _p.ToString(); _t.Text = Data["note" + _p] ?? ""; Save(); } _n.Text = _p + 1 + " / " + Count; }
        void Add() { if (Count >= 50) return; Data["pages"] = (Count + 1).ToString(); Page(Count - 1); _t.Focus(); }
        void Delete()
        {
            if (_t.Text.Trim().Length > 0 && MessageBox.Show("Delete this note?", "Notes", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return; int n = Count; for (int i = _p; i < n; i++) Data["note" + i] = i + 1 < n ? Data["note" + (i + 1)] : null; Data["pages"] = Math.Max(1, n - 1).ToString(); Page(_p);
        }
        public override bool Options(OptionsPanel p) { p.Pick("Paper", Papers.Select(x => x[0]), Data.Int("paper", 0) & 3, i => Data["paper"] = i.ToString()); p.Note("Notes are kept in gadgets.json in the theme's data folder. They are not encrypted, so do not write passwords here."); return true; }
    }

    sealed class PuzzleGadget : Gadget
    {
        public override double H => 172; SlidePuzzle _p; Canvas _board; TextBlock _info; readonly Dictionary<int, Border> _tiles = new Dictionary<int, Border>(); DateTime _start; bool _playing; int _secs; const double S = 32; public override TimeSpan? Every => TimeSpan.FromSeconds(1); List<string> Pics => Directory.Exists(Paths.Wallpapers) ? Directory.GetFiles(Paths.Wallpapers, "*.jpg").ToList() : new List<string>();
        public override FrameworkElement Build()
        {
            _p = new SlidePuzzle(4, Data["sample"] == "1" ? 5 : (int?)null); if (Data["sample"] == "1") _p.Shuffle(); var pics = Pics; ImageSource src = pics.Count == 0 ? null : Art.Thumb(pics[Data.Int("picture", 3) % pics.Count], 400); var g = new Grid(); g.RowDefinitions.Add(new RowDefinition()); g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); _board = new Canvas { Width = S * 4, Height = S * 4, ClipToBounds = true, Background = new SolidColorBrush(Color.FromArgb(120, 0, 12, 20)), Focusable = true, FocusVisualStyle = Parts.Style("Focus"), VerticalAlignment = VerticalAlignment.Top }; AutomationProperties.SetName(_board, "Puzzle board. Arrow keys slide tiles.");
            double ar = src == null ? 1 : src.Width / src.Height; for (int i = 0; i < 15; i++)
            {
                int n = i; var br = src == null ? (Brush)new SolidColorBrush(Accent) : new ImageBrush(src) { Viewbox = new Rect((1 - 1 / ar) / 2 + (i % 4) * .25 / ar, i / 4 * .25, .25 / ar, .25), Stretch = Stretch.Fill }; var t = new Border { Width = S - 1, Height = S - 1, CornerRadius = new CornerRadius(3), Background = br, Cursor = Cursors.Hand, Child = new Border { CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), BorderBrush = Pen2.V("#D0FFFFFF", 0, "#50000000", 1), Background = Pen2.V("#58FFFFFF", 0, "#10FFFFFF", .5, "#00FFFFFF", .5), Child = Data["numbers"] == "1" ? White((i + 1).ToString(), 11, FontWeights.Bold) : null } }; if (Data["numbers"] == "1") ((TextBlock)((Border)t.Child).Child).Effect = new DropShadowEffect { BlurRadius = 3, ShadowDepth = 0, Opacity = 1 };
                t.MouseLeftButtonDown += (s, e) => { _board.Focus(); Did(_p.Slide(Array.IndexOf(_p.Tiles, n))); e.Handled = true; }; _tiles[i] = t; _board.Children.Add(t);
            }
            _board.KeyDown += (s, e) => { bool ok = true; switch (e.Key) { case Key.Left: Did(_p.Push(-1, 0)); break; case Key.Right: Did(_p.Push(1, 0)); break; case Key.Up: Did(_p.Push(0, -1)); break; case Key.Down: Did(_p.Push(0, 1)); break; default: ok = false; break; } e.Handled = ok; }; _board.MouseLeftButtonDown += (s, e) => { _board.Focus(); e.Handled = true; }; g.Children.Add(_board);
            var bar = new DockPanel { Margin = new Thickness(0, 5, 0, 0) }; void B(string x, string name, Action a) { var b = Round(x, name, a, 20); b.Margin = new Thickness(3, 0, 0, 0); DockPanel.SetDock(b, Dock.Right); bar.Children.Add(b); } B("\u25A6", "Next picture", () => { Data["picture"] = ((Data.Int("picture", 3) + 1) % Math.Max(1, pics.Count)).ToString(); Save(); Repaint(); }); B("\u2714", "Solve", () => { _p.Solve(); _playing = false; Place(true); _info.Text = "Solved"; }); B("\u21C4", "Shuffle", () => { _p.Shuffle(); _playing = true; _start = DateTime.UtcNow; _secs = 0; Place(true); Info(); }); _info = White("Ready", 11); _info.VerticalAlignment = VerticalAlignment.Center; _info.ToolTip = "Time and moves"; bar.Children.Add(_info); Grid.SetRow(bar, 1); g.Children.Add(bar); Place(false); return Tile(g, new Thickness(10, 9, 10, 6));
        }
        void Repaint() { var pics = Pics; if (pics.Count == 0) return; var src = Art.Thumb(pics[Data.Int("picture", 3) % pics.Count], 400); double ar = src.Width / src.Height; foreach (var t in _tiles) t.Value.Background = new ImageBrush(src) { Viewbox = new Rect((1 - 1 / ar) / 2 + (t.Key % 4) * .25 / ar, t.Key / 4 * .25, .25 / ar, .25), Stretch = Stretch.Fill }; }
        void Did(bool ok) { if (!ok) return; if (!_playing && !_p.Solved) { _playing = true; _start = DateTime.UtcNow; } Place(true); if (_p.Solved && _playing) { _playing = false; _info.Text = Clock() + " done!"; } else Info(); }
        string Clock() => _secs / 60 + ":" + (_secs % 60).ToString("00"); void Info() => _info.Text = Clock() + "  " + _p.Moves;
        public override void Tick() { if (!_playing) return; _secs = (int)(DateTime.UtcNow - _start).TotalSeconds; Info(); }
        void Place(bool move) { for (int at = 0; at < 16; at++) if (_tiles.TryGetValue(_p.Tiles[at], out var t)) { double x = at % 4 * S, y = at / 4 * S; if (move && SystemParameters.ClientAreaAnimation && t.IsLoaded) { t.BeginAnimation(Canvas.LeftProperty, Motion.To(x, 110)); t.BeginAnimation(Canvas.TopProperty, Motion.To(y, 110)); } else { t.BeginAnimation(Canvas.LeftProperty, null); t.BeginAnimation(Canvas.TopProperty, null); Canvas.SetLeft(t, x); Canvas.SetTop(t, y); } } }
        public override bool Options(OptionsPanel p) { p.Pick("Picture", Pics.Select(IOPath.GetFileNameWithoutExtension), Pics.Count == 0 ? -1 : Data.Int("picture", 3) % Pics.Count, i => Data["picture"] = i.ToString()); p.Switch("Numbers on the tiles", Data["numbers"] == "1", v => Data["numbers"] = v ? "1" : null); return true; }
    }

    sealed class DrivesGadget : Gadget
    {
        sealed class Row { public string Root, Name; public long Free, Total; }
        public override double H => 34 + Math.Max(1, _n) * 36; static int _n = Count(); StackPanel _s; public override TimeSpan? Every => TimeSpan.FromSeconds(20); static int Count() => Math.Min(5, DriveInfo.GetDrives().Count(d => d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable));
        public override FrameworkElement Build() { _n = Data["sample"] == "1" ? 2 : Count(); _s = new StackPanel(); return Tile(_s, new Thickness(10, 7, 10, 6)); }
        public override void Tick()
        {
            if (Data["sample"] == "1") { Show(new List<Row> { new Row { Root = "C:\\", Name = "Windows", Free = 212L << 30, Total = 476L << 30 }, new Row { Root = "D:\\", Name = "Pictures", Free = 58L << 30, Total = 931L << 30 } }); return; }
            Task.Run(() => { var r = new List<Row>(); foreach (var d in DriveInfo.GetDrives()) try { if ((d.DriveType == DriveType.Fixed || d.DriveType == DriveType.Removable) && d.IsReady) r.Add(new Row { Root = d.Name, Name = d.VolumeLabel, Free = d.AvailableFreeSpace, Total = d.TotalSize }); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } return r; }).ContinueWith(t => Show(t.Result), TaskScheduler.FromCurrentSynchronizationContext()); // a sleeping disk must not freeze the desktop
        }
        void Show(List<Row> all)
        {
            _s.Children.Clear(); _s.Children.Add(White("Drives", 12, FontWeights.SemiBold)); foreach (var r in all.Take(Math.Max(1, _n)))
            {
                double used = r.Total == 0 ? 0 : 1 - (double)r.Free / r.Total; var g = new StackPanel { Background = Brushes.Transparent, Margin = new Thickness(0, 5, 0, 0) }; var h = new DockPanel(); var f = White(Parts.Bytes(r.Free) + " free", 10.5, null, .92); DockPanel.SetDock(f, Dock.Right); h.Children.Add(f); h.Children.Add(White(r.Root.TrimEnd('\\') + " " + r.Name, 11)); g.Children.Add(h);
                var bar = new Grid { Height = 11, Margin = new Thickness(0, 3, 0, 0) }; bar.Children.Add(new Border { CornerRadius = new CornerRadius(3), Background = Pen2.V("#A0081820", 0, "#A0304858", 1), BorderBrush = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)), BorderThickness = new Thickness(1) }); bar.Children.Add(new Border { CornerRadius = new CornerRadius(2), Width = Math.Max(3, (W - 22) * used), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(1), Background = used > .9 ? Pen2.V("#FFC2B4", 0, "#EE6A50", .5, "#C93A20", .5, "#F08A70", 1) : Pen2.V(Mix(Tint.White, .7), 0, Mix(Tint.White, .25), .5, Mix(Tint.Black, .1), .5, Mix(Tint.White, .4), 1) }); g.Children.Add(bar); g.ToolTip = "Double-click to open " + r.Root; AutomationProperties.SetName(g, r.Root + " " + Parts.Bytes(r.Free) + " free of " + Parts.Bytes(r.Total)); g.MouseLeftButtonDown += (s, e) => { if (e.ClickCount == 2) { ShellImage.Open(r.Root); e.Handled = true; } }; _s.Children.Add(g);
            }
        }
    }
}
