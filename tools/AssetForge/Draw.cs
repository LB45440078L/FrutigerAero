using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace AssetForge
{
    /// <summary>Small vector toolkit: every icon is drawn on a 256x256 canvas and rasterised per size.</summary>
    static class Draw
    {
        /// <summary>The size being drawn, so that a picture can leave out what would be noise when small.</summary>
        [ThreadStatic] public static int Size;
        public static Color C(string hex, double a = 1) { var c = (Color)ColorConverter.ConvertFromString(hex); c.A = (byte)(255 * a); return c; }
        public static Brush S(string hex, double a = 1) => new SolidColorBrush(C(hex, a));
        public static Pen Pn(string hex, double w, double a = 1) => new Pen(S(hex, a), w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        /// <summary>Linear gradient from alternating colour / offset arguments. Angle 90 is top to bottom.</summary>
        public static LinearGradientBrush L(double angle, params object[] st) => new LinearGradientBrush(Stops(st), angle);
        public static RadialGradientBrush R(double cx, double cy, double r, params object[] st) =>
            new RadialGradientBrush(Stops(st)) { Center = new Point(cx, cy), GradientOrigin = new Point(cx, cy), RadiusX = r, RadiusY = r };
        static GradientStopCollection Stops(object[] st)
        {
            var g = new GradientStopCollection();
            for (int i = 0; i < st.Length; i += 2) { var s = (string)st[i]; var a = 1.0; var k = s.IndexOf('@'); if (k > 0) { a = double.Parse(s.Substring(k + 1), System.Globalization.CultureInfo.InvariantCulture); s = s.Substring(0, k); } g.Add(new GradientStop(C(s, a), Convert.ToDouble(st[i + 1]))); }
            return g;
        }
        public static Geometry G(string path) => Geometry.Parse(path);
        public static Geometry RR(double x, double y, double w, double h, double r) => new RectangleGeometry(new Rect(x, y, w, h), r, r);
        public static Geometry El(double cx, double cy, double rx, double ry) => new EllipseGeometry(new Point(cx, cy), rx, ry);
        public static Geometry And(Geometry a, Geometry b) => Geometry.Combine(a, b, GeometryCombineMode.Intersect, null);
        public static Geometry Minus(Geometry a, Geometry b) => Geometry.Combine(a, b, GeometryCombineMode.Exclude, null);
        public static Geometry Or(Geometry a, Geometry b) => Geometry.Combine(a, b, GeometryCombineMode.Union, null);
        public static void Fill(this DrawingContext d, Brush b, Geometry g) => d.DrawGeometry(b, null, g);
        public static void Line(this DrawingContext d, Pen p, Geometry g) => d.DrawGeometry(null, p, g);
        public static void Shadow(this DrawingContext d, double cx, double cy, double rx, double ry, double a = .45) =>
            d.DrawEllipse(R(.5, .5, .5, "#06283A@" + a.ToString(System.Globalization.CultureInfo.InvariantCulture), 0, "#06283A@" + (a * .55).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), .5, "#06283A@0", 1), null, new Point(cx, cy), rx, ry);
        public static void Txt(this DrawingContext d, string s, double cx, double cy, double size, string col, FontWeight w)
        {
#pragma warning disable CS0618
            var t = new FormattedText(s, System.Globalization.CultureInfo.InvariantCulture, FlowDirection.LeftToRight, new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, w, FontStretches.Normal), size, S(col));
#pragma warning restore CS0618
            d.DrawGeometry(S(col), null, t.BuildGeometry(new Point(cx - t.Width / 2, cy - t.Height / 2)));
        }

        /// <summary>Rasterises at up to 8x and averages down in premultiplied space, which keeps small sizes crisp.</summary>
        public static byte[] Raster(Action<DrawingContext> paint, int size, double canvas = 256)
        {
            int k = size <= 48 ? 8 : size <= 128 ? 4 : 2, n = size * k; Size = size; var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality);
            using (var d = v.RenderOpen()) { d.PushTransform(new ScaleTransform(n / canvas, n / canvas)); paint(d); d.Pop(); }
            var rt = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); rt.Render(v);
            var src = new byte[n * n * 4]; rt.CopyPixels(src, n * 4, 0); var dst = new byte[size * size * 4];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
            {
                int b = 0, g = 0, r = 0, a = 0;
                for (int j = 0; j < k; j++) for (int i = 0; i < k; i++) { int o = ((y * k + j) * n + x * k + i) * 4; b += src[o]; g += src[o + 1]; r += src[o + 2]; a += src[o + 3]; }
                int q = (y * size + x) * 4; if (a == 0) continue;
                dst[q] = (byte)Math.Min(255, b * 255L / a); dst[q + 1] = (byte)Math.Min(255, g * 255L / a); dst[q + 2] = (byte)Math.Min(255, r * 255L / a); dst[q + 3] = (byte)((a + k * k / 2) / (k * k));
            }
            return dst; // straight-alpha BGRA
        }
        public static byte[] Png(byte[] bgra, int size)
        {
            var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, bgra, size * 4)));
            using (var m = new MemoryStream()) { e.Save(m); return m.ToArray(); }
        }
        static byte[] Dib(byte[] bgra, int s)
        {
            int mask = (s + 31) / 32 * 4; using (var m = new MemoryStream()) using (var w = new BinaryWriter(m))
            {
                w.Write(40); w.Write(s); w.Write(s * 2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(s * s * 4 + mask * s); w.Write(0); w.Write(0); w.Write(0); w.Write(0);
                for (int y = s - 1; y >= 0; y--) w.Write(bgra, y * s * 4, s * 4);
                for (int y = s - 1; y >= 0; y--) { var row = new byte[mask]; for (int x = 0; x < s; x++) if (bgra[(y * s + x) * 4 + 3] < 8) row[x / 8] |= (byte)(0x80 >> (x % 8)); w.Write(row); }
                return m.ToArray();
            }
        }
        /// <summary>Writes an .ico (hot spot null) or a .cur, with every size in one file.</summary>
        public static byte[] IconFile(Func<int, byte[]> raster, int[] sizes, Point? hot = null, double canvas = 256)
        {
            var img = sizes.Select(s => new { s, data = s >= 128 ? Png(raster(s), s) : Dib(raster(s), s) }).ToList();
            using (var m = new MemoryStream()) using (var w = new BinaryWriter(m))
            {
                w.Write((short)0); w.Write((short)(hot == null ? 1 : 2)); w.Write((short)img.Count); int off = 6 + 16 * img.Count;
                foreach (var i in img)
                {
                    w.Write((byte)(i.s >= 256 ? 0 : i.s)); w.Write((byte)(i.s >= 256 ? 0 : i.s)); w.Write((short)0);
                    if (hot == null) { w.Write((short)1); w.Write((short)32); } else { w.Write((short)Math.Round(hot.Value.X * i.s / canvas)); w.Write((short)Math.Round(hot.Value.Y * i.s / canvas)); }
                    w.Write(i.data.Length); w.Write(off); off += i.data.Length;
                }
                foreach (var i in img) w.Write(i.data); return m.ToArray();
            }
        }
        /// <summary>Animated cursor: a RIFF ACON container of complete .cur frames.</summary>
        public static byte[] Ani(List<byte[]> frames, int jiffies)
        {
            using (var m = new MemoryStream()) using (var w = new BinaryWriter(m))
            {
                void Tag(string t) => w.Write(System.Text.Encoding.ASCII.GetBytes(t)); int list = 4 + frames.Sum(f => 8 + f.Length + (f.Length & 1));
                Tag("RIFF"); w.Write(4 + 8 + 36 + 8 + list); Tag("ACON"); Tag("anih"); w.Write(36); w.Write(36); w.Write(frames.Count); w.Write(frames.Count); w.Write(0); w.Write(0); w.Write(0); w.Write(0); w.Write(jiffies); w.Write(1);
                Tag("LIST"); w.Write(list); Tag("fram"); foreach (var f in frames) { Tag("icon"); w.Write(f.Length); w.Write(f); if ((f.Length & 1) == 1) w.Write((byte)0); }
                return m.ToArray();
            }
        }
    }
}
