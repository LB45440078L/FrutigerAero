using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace FrutigerAero.TasksApp
{
    /// <summary>The green graph on a black grid. The grid travels with the values, one step per reading.</summary>
    sealed class Graph : FrameworkElement
    {
        readonly List<double> _v = new List<double>(); int _step; double _max; readonly bool _auto; readonly Color _line; public string Unit = "%"; public double Top => _max;
        public Graph(Color line, bool auto = false, double max = 100) { _line = line; _auto = auto; _max = max; ClipToBounds = true; MinHeight = 40; UseLayoutRounding = true; }
        public void Add(double v) { _v.Insert(0, v); if (_v.Count > 600) _v.RemoveAt(600); _step++; if (_auto) { double m = 0; foreach (var x in _v) m = Math.Max(m, x); double t = 1; while (t < m * 1.1) t = t.ToString("R", CultureInfo.InvariantCulture)[0] == '2' ? t * 2.5 : t * 2; _max = t; } if (IsVisible) InvalidateVisual(); }
        static Pen P(Color c, double w) { var b = new SolidColorBrush(c); b.Freeze(); var p = new Pen(b, w) { LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
        static readonly Pen Grid = P(Color.FromRgb(0, 92, 44), 1); static readonly Brush Back = Shade(Color.FromRgb(4, 34, 18), Color.FromRgb(0, 10, 5)); static Brush Shade(Color a, Color b) { var g = new LinearGradientBrush(a, b, 90); g.Freeze(); return g; }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight; if (w < 4 || h < 4) return; d.DrawRectangle(Back, null, new Rect(0, 0, w, h)); const double Cell = 12, Dx = 3; for (double x = w - _step * Dx % Cell; x > 0; x -= Cell) d.DrawLine(Grid, new Point(Math.Round(x) + .5, 0), new Point(Math.Round(x) + .5, h)); for (double y = h; y > 0; y -= Cell) d.DrawLine(Grid, new Point(0, Math.Round(y) - .5), new Point(w, Math.Round(y) - .5));
            if (_v.Count > 0) { var g = new StreamGeometry(); var f = new StreamGeometry(); double Y(double v) => h - 1.5 - (h - 3) * Math.Min(1, v / _max); using (var c = g.Open()) using (var k = f.Open()) { c.BeginFigure(new Point(w, Y(_v[0])), false, false); k.BeginFigure(new Point(w, h), true, true); k.LineTo(new Point(w, Y(_v[0])), false, false); double x = w; for (int i = 1; i < _v.Count && x > -Dx; i++) { x = w - i * Dx; c.LineTo(new Point(x, Y(_v[i])), true, true); k.LineTo(new Point(x, Y(_v[i])), false, false); } k.LineTo(new Point(x, h), false, false); } g.Freeze(); f.Freeze(); d.DrawGeometry(Shade(Color.FromArgb(120, _line.R, _line.G, _line.B), Color.FromArgb(16, _line.R, _line.G, _line.B)), null, f); d.DrawGeometry(null, P(_line, 1.6), g); }
            d.DrawRectangle(Shade(Color.FromArgb(46, 255, 255, 255), Color.FromArgb(6, 255, 255, 255)), null, new Rect(0, 0, w, h * .42)); d.DrawRectangle(null, P(Color.FromRgb(70, 104, 96), 1), new Rect(.5, .5, w - 1, h - 1));
        }
    }

    /// <summary>The bar of small lamps next to a graph.</summary>
    sealed class Lamps : FrameworkElement
    {
        double _v; string _text = ""; public Lamps() { Width = 74; UseLayoutRounding = true; } public void Set(double v, string text) { _v = v; _text = text; InvalidateVisual(); }
        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight; var back = new LinearGradientBrush(Color.FromRgb(4, 34, 18), Color.FromRgb(0, 10, 5), 90); d.DrawRectangle(back, null, new Rect(0, 0, w, h)); int n = Math.Max(4, (int)((h - 34) / 4)); int lit = (int)Math.Round(n * _v / 100); if (_v > 0.5 && lit == 0) lit = 1; var on = new SolidColorBrush(Color.FromRgb(110, 255, 120)); var off = new SolidColorBrush(Color.FromRgb(0, 84, 36));
            for (int i = 0; i < n; i++) { var b = i < lit ? on : off; double y = h - 28 - i * 4; d.DrawRectangle(b, null, new Rect(w / 2 - 17, y, 16, 3)); d.DrawRectangle(b, null, new Rect(w / 2 + 1, y, 16, 3)); }
#pragma warning disable CS0618
            var t = new FormattedText(_text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface("Segoe UI"), 11.5, on, VisualTreeHelper.GetDpi(this).PixelsPerDip); d.DrawText(t, new Point((w - t.Width) / 2, h - 20));
#pragma warning restore CS0618
            d.DrawRectangle(null, new Pen(new SolidColorBrush(Color.FromRgb(70, 104, 96)), 1), new Rect(.5, .5, w - 1, h - 1));
        }
    }
}
