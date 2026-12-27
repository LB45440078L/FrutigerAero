using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace AeroTaskbar
{
    /// <summary>
    /// The symbols at the right end of the taskbar, drawn on a field of 20 by 20. White glass with a dark rim, so that they stay readable on any wallpaper. The
    /// parts that are "off" stay visible as faint glass: how full something is can be seen without reading.
    /// </summary>
    static class TrayArt
    {
        static readonly Brush On = Glass(255, 214), Off = Glass(96, 64), Red = V("#FFB09A", "#E2401C"), Amber = V("#FFE9A6", "#F2A516"), Green = V("#DDFBB4", "#6CC22E"); static readonly Pen Rim = P(Color.FromArgb(150, 0, 24, 44), 1.6);
        static Brush Glass(byte top, byte bottom) { var b = new LinearGradientBrush(Color.FromArgb(top, 255, 255, 255), Color.FromArgb(top, bottom, (byte)Math.Min(255, bottom + 22), 250), 90); b.Freeze(); return b; }
        static Brush V(string a, string b) { var x = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a), (Color)ColorConverter.ConvertFromString(b), 90); x.Freeze(); return x; }
        static Pen P(Color c, double w) { var p = new Pen(new SolidColorBrush(c), w) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }; p.Freeze(); return p; }
        static ImageSource Make(Action<DrawingContext> paint) { var g = new DrawingGroup(); using (var d = g.Open()) { d.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, 20, 20)); paint(d); } var i = new DrawingImage(g); i.Freeze(); return i; }
        static void Shape(DrawingContext d, Brush b, Geometry g) { d.DrawGeometry(null, Rim, g); d.DrawGeometry(b, null, g); }
        static Geometry R(double x, double y, double w, double h, double r = .8) => new RectangleGeometry(new Rect(x, y, w, h), r, r); static Geometry G(string s) => Geometry.Parse(s);
        static void Stroke(DrawingContext d, Brush b, double w, string path) { var g = G(path); d.DrawGeometry(null, P(Color.FromArgb(150, 0, 24, 44), w + 1.6), g); var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; d.DrawGeometry(null, p, g); }
        static void Cross(DrawingContext d) { d.DrawEllipse(Red, P(Color.FromArgb(200, 90, 10, 0), 1), new Point(15, 14.5), 4.2, 4.2); d.DrawGeometry(null, P(Colors.White, 1.5), G("M13.3,12.8 L16.7,16.2 M16.7,12.8 L13.3,16.2")); }

        public static ImageSource Chevron() => Make(d => Stroke(d, On, 2, "M5.5,12.5 L10,8 L14.5,12.5"));
        /// <summary>Five rising bars.</summary>
        public static ImageSource Wireless(int bars) => Make(d => { for (int i = 0; i < 5; i++) Shape(d, i < bars ? On : Off, R(1.6 + i * 3.5, 13.4 - i * 2.7, 2.5, 3.6 + i * 2.7)); if (bars == 0) Cross(d); });
        public static ImageSource Wired(bool on) => Make(d => { Shape(d, on ? On : Off, G("M2,4 H18 V14 H2 Z")); d.DrawRectangle(V("#4FB6EC", "#0E5C96"), null, new Rect(3.6, 5.6, 12.8, 6.8)); d.DrawRectangle(new SolidColorBrush(Color.FromArgb(90, 255, 255, 255)), null, new Rect(3.6, 5.6, 12.8, 3)); Shape(d, on ? On : Off, G("M8.4,14 H11.6 V15.6 H14 V17.4 H6 V15.6 H8.4 Z")); if (!on) Cross(d); });
        /// <param name="level">0 to 3 waves, or -1 for muted.</param>
        public static ImageSource Speaker(int level) => Make(d => { Shape(d, On, G("M2,7.4 H5.2 L9.8,3.2 V16.8 L5.2,12.6 H2 Z")); if (level < 0) { Cross(d); return; } var w = new[] { "M12,7.6 A3.4,3.4 0 0 1 12,12.4", "M13.9,5.6 A6.2,6.2 0 0 1 13.9,14.4", "M15.8,3.6 A9,9 0 0 1 15.8,16.4" }; for (int i = 0; i < 3; i++) Stroke(d, i < level ? On : Off, 1.4, w[i]); });
        public static ImageSource Battery(int percent, bool plugged) => Make(d =>
        {
            Shape(d, Off, R(1.4, 5.6, 15.2, 9, 1.6)); Shape(d, On, R(16.8, 8, 1.7, 4.2)); d.DrawGeometry(null, new Pen(On, 1.2), R(2, 6.2, 14, 7.8, 1.2)); double w = 11.6 * Math.Max(0, Math.Min(100, percent)) / 100; if (w > .4) d.DrawGeometry(percent <= 10 && !plugged ? Red : percent <= 25 && !plugged ? Amber : Green, null, R(3.2, 7.4, w, 5.4, .5)); d.DrawRectangle(new SolidColorBrush(Color.FromArgb(100, 255, 255, 255)), null, new Rect(3.2, 7.4, Math.Max(.1, w), 2.3));
            if (plugged) Shape(d, On, G("M10.6,2.4 L6.6,10.4 H9.4 L8,17.6 L13,8.8 H10 L12,2.4 Z"));
        });
        /// <summary>The flag of the action centre. A number appears when something waits.</summary>
        public static ImageSource Flag(int waiting) => Make(d =>
        {
            Shape(d, On, R(3.2, 2.2, 1.7, 15.6, .8)); Shape(d, On, G("M5.4,3 C8.4,1.6 10.6,4.6 15.8,3 V10.6 C10.8,12.2 8.4,9.2 5.4,10.6 Z")); if (waiting < 1) return; d.DrawEllipse(V("#8FD8FF", "#0F78C4"), P(Color.FromArgb(220, 255, 255, 255), 1.1), new Point(14.2, 13.8), 4.7, 4.7);
#pragma warning disable CS0618
            var t = new FormattedText(waiting > 9 ? "9+" : waiting.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal), waiting > 9 ? 5.6 : 7.4, Brushes.White); d.DrawText(t, new Point(14.2 - t.Width / 2, 13.8 - t.Height / 2));
#pragma warning restore CS0618
        });
    }
}
