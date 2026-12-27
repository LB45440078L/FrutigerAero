using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using D = System.Windows.Media.DrawingContext;

namespace AssetForge
{
    /// <summary>What a part is made of. The numbers say how it treats light, see docs/DESIGN-SYSTEM.md.</summary>
    sealed class Mat
    {
        /// <summary>Mirror: strength of the window reflected in it. Through: how much light passes and gathers at the far side. Soft: how wide the shading is. Metal: reflects the surroundings instead of having a colour.</summary>
        public double Mirror, Through, Shade = .5, Edge = .5, Metal; public bool Clear;
        public static readonly Mat Glass = new Mat { Mirror = .80, Through = 1, Shade = .30, Edge = .55 }, Lacquer = new Mat { Mirror = .50, Through = .30, Shade = .62, Edge = .5 }, Porcelain = new Mat { Mirror = .35, Through = .10, Shade = .34, Edge = .30 }, Satin = new Mat { Mirror = .14, Through = .12, Shade = .55, Edge = .42 }, Paper = new Mat { Mirror = 0, Through = 0, Shade = .16, Edge = .26 }, Chrome = new Mat { Mirror = .55, Shade = .3, Edge = .5, Metal = 1 }, Flat = new Mat { Shade = 0, Edge = 0 }, Cover = new Mat { Mirror = .72, Edge = .5, Clear = true };
    }

    /// <summary>
    /// Draws icons as small objects. Each part is a shape with a rounded edge; from the shape comes a relief, from the relief the direction in which every point
    /// faces, and from that its light. There is one light for all icons: a bright window up and to the left, sky above, pale ground below. No shine is painted by hand.
    /// </summary>
    sealed class Scene
    {
        sealed class Part { public Geometry G; public Mat M; public Color A, B; public Action<D> Paint; public double Round, Lift, Alpha; public Rect Box; }
        readonly List<Part> _parts = new List<Part>(); Matrix _at = Matrix.Identity; double _k = 1; double _gx = 128, _gy, _gw, _ga; Color _gc = Colors.Black;
        /// <summary>True while an icon for 16 to 24 pixels is drawn: leave out what would only be noise there, and make the rest larger.</summary>
        public readonly bool Small; public Scene(bool small) { Small = small; }

        /// <summary>The shadow where the object stands: its middle, the height of the ground, and half its width. A colour means that light falls through the object.</summary>
        public Scene Ground(double cx, double y, double half, double strength = 1, string through = null) { _gx = cx; _gy = y; _gw = half; _ga = strength; _gc = through == null ? Colors.Transparent : Draw.C(through); return this; }
        /// <summary>Adds a part. <paramref name="lit"/> is its colour in the light, <paramref name="deep"/> its colour where it is thick or turned away.</summary>
        public Scene Add(Geometry g, Mat m, string lit, string deep, double round = 10, double lift = 1, double alpha = 1, Action<D> paint = null)
        {
            var c = g.Clone(); c.Transform = new MatrixTransform(Matrix.Multiply(g.Transform == null ? Matrix.Identity : g.Transform.Value, _at)); _parts.Add(new Part { G = c, M = m, A = Draw.C(lit), B = Draw.C(deep), Round = round * _k, Lift = lift * _k, Alpha = alpha, Paint = paint == null ? null : Placed(paint, _at), Box = c.Bounds }); return this;
        }
        static Action<D> Placed(Action<D> p, Matrix m) => d => { d.PushTransform(new MatrixTransform(m)); p(d); d.Pop(); };
        /// <summary>A flat picture on a surface: print on paper, what a screen shows. It gets the light of its shape and nothing else.</summary>
        public Scene Print(Geometry g, Action<D> paint, Mat m = null, double round = 1, double lift = 0) => Add(g, m ?? Mat.Flat, "#FFFFFF", "#FFFFFF", round, lift, 1, paint);
        /// <summary>Clear glass over what is there already: a lens, a dial, a globe. Only its reflections and its edge are seen.</summary>
        public Scene Cover(Geometry g, double round, string edge = "#0A2C48") => Add(g, Mat.Cover, edge, edge, round, 0);
        /// <summary>Places a smaller object: its middle, its size, and a turn in degrees.</summary>
        public Scene At(double cx, double cy, double k, Action<Scene> what, double turn = 0) { var m = _at; var kk = _k; var n = Matrix.Identity; n.Translate(-128, -128); n.Scale(k, k); n.Rotate(turn); n.Translate(cx, cy); _at = Matrix.Multiply(n, m); _k *= k; what(this); _at = m; _k = kk; return this; }

        // --- light ------------------------------------------------------------------------------------------------------------
        static double Sm(double a, double b, double x) { x = (x - a) / (b - a); x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }
        static byte[] Pixels(int n, Action<D> paint) { var v = new DrawingVisual(); RenderOptions.SetBitmapScalingMode(v, BitmapScalingMode.HighQuality); using (var d = v.RenderOpen()) { d.PushTransform(new ScaleTransform(n / 256.0, n / 256.0)); paint(d); d.Pop(); } var r = new RenderTargetBitmap(n, n, 96, 96, PixelFormats.Pbgra32); r.Render(v); var b = new byte[n * n * 4]; r.CopyPixels(b, n * 4, 0); return b; }
        /// <summary>Three box filters one after another are close to a Gauss filter, and take the same time at any width.</summary>
        internal static float[] Blur(float[] a, int n, double sigma)
        {
            if (sigma < .3) return (float[])a.Clone(); int r = Math.Max(1, (int)Math.Round((Math.Sqrt(4 * sigma * sigma + 1) - 1) / 2)); var s = (float[])a.Clone(); var t = new float[a.Length]; for (int p = 0; p < 3; p++) { Pass(s, t, n, r, 1, n); Pass(t, s, n, r, n, 1); } return s;
        }
        static void Pass(float[] a, float[] b, int n, int r, int step, int row) => Parallel.For(0, n, y => { int o = y * row; double sum = 0, w = 1.0 / (2 * r + 1); for (int i = -r; i <= r; i++) if (i >= 0 && i < n) sum += a[o + i * step]; for (int x = 0; x < n; x++) { b[o + x * step] = (float)(sum * w); int q = x - r, e = x + r + 1; if (q >= 0) sum -= a[o + q * step]; if (e < n) sum += a[o + e * step]; } });
        /// <summary>Distance of every point inside a shape from its edge (Felzenszwalb and Huttenlocher).</summary>
        static float[] Inside(float[] m, int n)
        {
            var f = new float[n * n]; const float Far = 1e10f; for (int i = 0; i < f.Length; i++) f[i] = m[i] > .5f ? Far : 0; void One(int o, int step) { var v = new int[n]; var z = new float[n + 1]; var g = new float[n]; for (int i = 0; i < n; i++) g[i] = f[o + i * step]; int k = 0; v[0] = 0; z[0] = float.NegativeInfinity; z[1] = float.PositiveInfinity; for (int q = 1; q < n; q++) { float s; do { s = ((g[q] + (float)q * q) - (g[v[k]] + (float)v[k] * v[k])) / (2f * q - 2f * v[k]); } while (s <= z[k] && --k >= 0); k++; v[k] = q; z[k] = s; z[k + 1] = float.PositiveInfinity; } k = 0; for (int q = 0; q < n; q++) { while (z[k + 1] < q) k++; f[o + q * step] = (q - v[k]) * (float)(q - v[k]) + g[v[k]]; } }
            Parallel.For(0, n, x => One(x, n)); Parallel.For(0, n, y => One(y * n, 1)); for (int i = 0; i < f.Length; i++) f[i] = (float)Math.Sqrt(f[i]); return f;
        }

        /// <summary>The finished picture: premultiplied, blue first, n by n points.</summary>
        public byte[] Render(int n)
        {
            double u = n / 256.0; var o = new float[n * n * 4]; if (_ga > 0) Floor(o, n, u);
            foreach (var p in _parts)
            {
                var px = Pixels(n, d => d.DrawGeometry(Brushes.White, null, p.G)); var m = new float[n * n]; for (int i = 0; i < m.Length; i++) m[i] = px[i * 4 + 3] / 255f; byte[] art = p.Paint == null ? null : Pixels(n, p.Paint);
                if (p.Lift > 0) Cast(o, m, n, u, p.Lift, p.M.Through > .5 ? .30 : .42); Light(o, m, art, p, n, u);
            }
            var r = new byte[n * n * 4]; for (int i = 0; i < r.Length; i++) r[i] = (byte)Math.Max(0, Math.Min(255, o[i] * 255 + .5)); return r;
        }
        /// <summary>The shadow a part throws on what lies below it: near and soft, and only where something is.</summary>
        static void Cast(float[] o, float[] m, int n, double u, double lift, double strength)
        {
            var b = Blur(m, n, 3.2 * lift * u); int dx = (int)Math.Round(1.6 * lift * u), dy = (int)Math.Round(4.2 * lift * u); Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { int sx = x - dx, sy = y - dy, i = (y * n + x) * 4; if (sx < 0 || sy < 0 || o[i + 3] <= 0) continue; double s = b[sy * n + sx] * strength; o[i] *= (float)(1 - s * .62); o[i + 1] *= (float)(1 - s * .84); o[i + 2] *= (float)(1 - s); } });
        }
        void Floor(float[] o, int n, double u)
        {
            Parallel.For(0, n, y => { for (int x = 0; x < n; x++) { double dx = (x + .5) / u - _gx, dy = (y + .5) / u - _gy; double a = dx / _gw, wide = Math.Exp(-(a * a * 2.2 + dy * dy / 90)) * .36, near = Math.Exp(-(Math.Pow(Math.Abs(a) * 1.3, 4) + Math.Pow((dy + 2) / 4.6, 2))) * .44, s = Math.Min(.8, (wide + near) * _ga); int i = (y * n + x) * 4; double glow = _gc.A == 0 ? 0 : Math.Exp(-(a * a * 5 + Math.Pow((dy - 1) / 6, 2))) * .75; o[i] = (float)(s * ((.20 * (1 - glow)) + _gc.B / 255.0 * glow)); o[i + 1] = (float)(s * ((.12 * (1 - glow)) + _gc.G / 255.0 * glow)); o[i + 2] = (float)(s * ((.03 * (1 - glow)) + _gc.R / 255.0 * glow)); o[i + 3] = (float)s; } });
        }
        static void Light(float[] o, float[] m, byte[] art, Part p, int n, double u)
        {
            var mat = p.M; double R = Math.Max(.6, p.Round) * u; var h = Inside(m, n); for (int i = 0; i < h.Length; i++) { double t = Math.Min(1, h[i] / R); h[i] = (float)(R * Math.Sqrt(Math.Max(0, 1 - (1 - t) * (1 - t)))); } var e = Inside(m, n); h = Blur(h, n, Math.Max(.8, R * .16)); double top = p.Box.Top, tall = Math.Max(1, p.Box.Height);
            double Ch(byte v) => v / 255.0; double ar = Ch(p.A.R), ag = Ch(p.A.G), ab = Ch(p.A.B), br = Ch(p.B.R), bg = Ch(p.B.G), bb = Ch(p.B.B);
            Parallel.For(0, n, y =>
            {
                for (int x = 0; x < n; x++)
                {
                    int i = y * n + x; double a = m[i] * p.Alpha; if (a <= 0) continue; int l = Math.Max(0, x - 1), r = Math.Min(n - 1, x + 1), t = Math.Max(0, y - 1), b = Math.Min(n - 1, y + 1); double gx = (h[y * n + r] - h[y * n + l]) / 2, gy = (h[b * n + x] - h[t * n + x]) / 2, len = Math.Sqrt(gx * gx + gy * gy + 1), nx = -gx / len, ny = -gy / len, nz = 1 / len, py = ((y + .5) / u - top) / tall, d = e[i] / u;
                    double rx = 2 * nz * nx, ry = 2 * nz * ny, up = -ry * .90 - rx * .42; // where the eye, by way of this point, looks
                    double lamp = -nx * .42 - ny * .72 + nz * .55, facing = nx * .30 + ny * .85; // towards the light, and away from it
                    double window = Sm(.30, .70, up) * (1 - .10 * Sm(.70, 1.02, up)), rim = Math.Pow(1 - nz, 2.2);
                    double R1, G1, B1; if (art != null) { double q = Math.Max(.004, art[i * 4 + 3] / 255.0); R1 = art[i * 4 + 2] / 255.0 / q; G1 = art[i * 4 + 1] / 255.0 / q; B1 = art[i * 4] / 255.0 / q; double s = 1 + mat.Shade * (lamp - .55) * 1.1; R1 *= s; G1 *= s; B1 *= s; }
                    else if (mat.Metal > 0) { double v = up > 0 ? .56 + .44 * Sm(0, .6, up) : .56 - .52 * Sm(.02, .34, -up) + .62 * Sm(.40, .95, -up); v = v * .74 + .34 * (1 - py) - .04; R1 = br + (ar - br) * v; G1 = bg + (ag - bg) * v; B1 = bb + (ab - bb) * v; }
                    else { double lit = .5 + (lamp - .55) * mat.Shade * 1.5 + (.5 - py) * .62 * (1 - mat.Through); double far = mat.Through * (.06 + .52 * py * py * py + .66 * Sm(.05, .9, facing)) - mat.Through * .24 * (1 - py); double v = Math.Max(-.25, Math.Min(1.16, lit * (1 - mat.Through * .45) + far)); R1 = br + (ar - br) * v; G1 = bg + (ag - bg) * v; B1 = bb + (ab - bb) * v; double over = Math.Max(0, v - 1) * .9; R1 += over; G1 += over; B1 += over; }
                    // the edge is a deeper shade of the part itself, never black; inside it runs a thin line of light where the edge faces the window
                    double edge = mat.Edge * (1 - Sm(0, 2.6, d)) * (.75 + .5 * Sm(-.2, .7, facing)); R1 *= 1 - edge * .72; G1 *= 1 - edge * .60; B1 *= 1 - edge * .46; double thread = Sm(1.6, 3, d) * (1 - Sm(3.2, 5.6, d)) * mat.Mirror * (.30 + .70 * Sm(0, .8, -facing)) * .62;
                    double shine = Math.Min(1, mat.Mirror * window * (.62 + .38 * rim) + thread + mat.Mirror * rim * Sm(.35, .9, facing) * .22); R1 += (1 - R1) * shine; G1 += (1 - G1) * shine; B1 += (1 - B1) * shine;
                    if (mat.Clear) { a *= Math.Min(1, shine + edge * .45); double w = shine / Math.Max(.001, shine + edge * .45); R1 = br * (1 - w) + w; G1 = bg * (1 - w) + w; B1 = bb * (1 - w) + w; } int k = i * 4; double keep = 1 - a; double C(double v) => v < 0 ? 0 : v > 1 ? 1 : v; o[k] = (float)(C(B1) * a + o[k] * keep); o[k + 1] = (float)(C(G1) * a + o[k + 1] * keep); o[k + 2] = (float)(C(R1) * a + o[k + 2] * keep); o[k + 3] = (float)(a + o[k + 3] * keep);
                }
            });
        }

        // --- into the older drawings --------------------------------------------------------------------------------------------
        static readonly Dictionary<string, BitmapSource> Done = new Dictionary<string, BitmapSource>();
        /// <summary>Lets a scene stand where a flat drawing is expected. It is rendered once for all large sizes and once for the small ones.</summary>
        public static Action<D> Of(Action<Scene> build)
        {
            BitmapSource big = null, small = null; return d => { bool s = Draw.Size > 0 && Draw.Size <= 24; var b = s ? small : big; if (b == null) { var x = new Scene(s); build(x); const int N = 768; b = BitmapSource.Create(N, N, 96, 96, PixelFormats.Pbgra32, null, x.Render(N), N * 4); b.Freeze(); if (s) small = b; else big = b; } d.DrawImage(b, new Rect(0, 0, 256, 256)); };
        }
    }
}
