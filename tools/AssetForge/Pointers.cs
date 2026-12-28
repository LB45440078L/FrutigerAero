using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Windows; using System.Windows.Media; using static AssetForge.Draw; using D = System.Windows.Media.DrawingContext;
namespace AssetForge
{
    /// <summary>
    /// Pointers on a 64-unit canvas. The bodies are lit by the lamp of the icons (<see cref="Scene"/>). Unlike icons they have a dark line around them,
    /// because a pointer has to be seen on every ground, and it must not be missed for a moment.
    /// </summary>
    static class Pointers
    {
        const double Cv = 64; const string Line = "#0B3E5E"; static readonly int[] Sizes = { 32, 48, 64, 96, 128 }, Moving = { 32, 48, 64, 96 }; const int Frames = 30, Jiffies = 2; // one turn a second, 30 pictures a second
        static readonly Geometry ArrowShape = G("M4,3 C3.6,2 4.8,1.7 5.6,2.4 L31.6,26.4 C32.6,27.4 32.2,28.6 30.8,28.7 L20.2,29.4 L26,41.6 C26.4,42.6 26,43.4 25.2,43.8 L20.8,45.8 C19.8,46.2 19,45.8 18.6,44.9 L13,32.4 L6,38.9 C5,39.8 4,39.4 4,38 Z");
        static Geometry Big(Geometry g) { var c = g.GetFlattenedPathGeometry(.01, ToleranceType.Absolute).Clone(); c.Transform = new ScaleTransform(4, 4); return c.GetFlattenedPathGeometry(.05, ToleranceType.Absolute); }
        static readonly Dictionary<string, Action<D>> Lit = new Dictionary<string, Action<D>>();
        /// <summary>A lit body with its shadow on the desktop and the line around it. Every body is worked out once and used for all sizes.</summary>
        static void Body(D d, string name, Geometry g, string lit = "#FFFFFF", string deep = "#86CDF0", double round = 34, double line = 2.6, Mat mat = null, string edge = Line)
        {
            d.PushTransform(new TranslateTransform(1.4, 2)); d.DrawGeometry(S("#05202E", .20), new Pen(S("#05202E", .10), line + 1.6) { LineJoin = PenLineJoin.Round }, g); d.Pop(); d.Line(new Pen(S(edge), line) { LineJoin = PenLineJoin.Round }, g);
            if (!Lit.TryGetValue(name, out var a)) Lit[name] = a = Scene.Of(s => s.Add(Big(g), mat ?? Mat.Glass, lit, deep, round, 0)); d.PushTransform(new ScaleTransform(.25, .25)); a(d); d.Pop();
        }
        static void Arrow(D d) => Body(d, "arrow", ArrowShape);
        static Geometry Ring(double x, double y, double r, double w) => Minus(El(x, y, r + w / 2, r + w / 2), El(x, y, r - w / 2, r - w / 2));
        static Geometry Double(double angle) => Kit.Turn(Kit.Soft(G("M32,5.5 L42,17 L35.4,17 L35.4,47 L42,47 L32,58.5 L22,47 L28.6,47 L28.6,17 L22,17 Z"), 1.6), angle, 32, 32);

        /// <summary>The ring at rest and the ring full of light. A moving picture shows the second one through a window that runs round.</summary>
        static Action<D, bool> Wheel(string name, double x, double y, double r, double w, Action<D> under = null) => (d, on) =>
        {
            under?.Invoke(d); if (on) Body(d, name + "1", Ring(x, y, r, w), "#3FC0FF", "#063F9E", w * .8, w * .28, Mat.Lacquer); else Body(d, name + "0", Ring(x, y, r, w), "#FFFFFF", "#E4F1F7", w * 2, w * .28);
        };
        static byte[] Turned(byte[] rest, byte[] light, int n, double x, double y, double reach, double ph)
        {
            var o = (byte[])rest.Clone(); double u = n / Cv; for (int j = 0; j < n; j++) for (int i = 0; i < n; i++)
            {
                double dx = (i + .5) / u - x, dy = (j + .5) / u - y; if (dx * dx + dy * dy > reach * reach) continue; double behind = ph - Math.Atan2(dy, dx) / (2 * Math.PI) - .25; behind -= Math.Floor(behind);
                double k = behind > .97 ? (behind - .97) / .03 : behind < .78 ? Math.Pow(1 - behind / .78, 1.25) : 0, glow = behind < .10 ? (1 - behind / .10) * .5 : behind > .97 ? (behind - .97) / .03 * .5 : 0; int q = (j * n + i) * 4; double a0 = rest[q + 3] / 255.0, a1 = light[q + 3] / 255.0, a = a0 + (a1 - a0) * k; if (a <= 0) continue;
                for (int c = 0; c < 3; c++) { double v = (rest[q + c] * a0 * (1 - k) + light[q + c] * a1 * k) / a; v += (255 - v) * glow * Math.Min(1, v / 150); o[q + c] = (byte)Math.Max(0, Math.Min(255, v + .5)); } o[q + 3] = (byte)(a * 255 + .5);
            }
            return o;
        }
        public static void Write(string dir, bool preview)
        {
            int count = 0; void Cur(string n, double hx, double hy, Action<D> p) { count++; if (preview) foreach (var s in new[] { 32, 48, 128 }) File.WriteAllBytes(Path.Combine(dir, n + "-" + s + ".png"), Png(Raster(p, s, Cv), s)); else File.WriteAllBytes(Path.Combine(dir, n + ".cur"), IconFile(s => Raster(p, s, Cv), Sizes, new Point(hx, hy), Cv)); }
            void An(string n, double hx, double hy, double x, double y, double reach, Action<D, bool> p)
            {
                count++; var rest = new Dictionary<int, byte[]>(); var light = new Dictionary<int, byte[]>(); foreach (var s in preview ? new[] { 32, 48, 128 } : Moving) { rest[s] = Raster(d => p(d, false), s, Cv); light[s] = Raster(d => p(d, true), s, Cv); }
                if (preview) { foreach (var s in rest.Keys) File.WriteAllBytes(Path.Combine(dir, n + "-" + s + ".png"), Png(Turned(rest[s], light[s], s, x, y, reach, .62), s)); return; }
                File.WriteAllBytes(Path.Combine(dir, n + ".ani"), Ani(Enumerable.Range(0, Frames).Select(i => IconFile(s => Turned(rest[s], light[s], s, x, y, reach, i / (double)Frames), Moving, new Point(hx, hy), Cv)).ToList(), Jiffies));
            }
            Cur("aero_arrow", 4, 2.4, Arrow); An("aero_busy", 32, 32, 32, 32, 32, Wheel("busy", 32, 32, 18.5, 9.5)); An("aero_working", 4, 2.4, 46, 17, 15.5, Wheel("work", 46, 17, 9.4, 6, Arrow));
            Cur("aero_help", 4, 2.4, d => { Arrow(d); Body(d, "help", El(46, 17, 12.5, 12.5), "#7BE0FF", "#0B57B0", 48, 2.2); d.Txt("?", 46, 16.6, 19, "#FFFFFF", FontWeights.Bold); });
            Cur("aero_ns", 32, 32, d => Body(d, "ns", Double(0))); Cur("aero_we", 32, 32, d => Body(d, "we", Double(90))); Cur("aero_nwse", 32, 32, d => Body(d, "nwse", Double(-45))); Cur("aero_nesw", 32, 32, d => Body(d, "nesw", Double(45)));
            Cur("aero_move", 32, 32, d => Body(d, "move", Kit.Soft(G("M32,4.5 L41,14.5 L35.4,14.5 L35.4,28.6 L49.5,28.6 L49.5,23 L59.5,32 L49.5,41 L49.5,35.4 L35.4,35.4 L35.4,49.5 L41,49.5 L32,59.5 L23,49.5 L28.6,49.5 L28.6,35.4 L14.5,35.4 L14.5,41 L4.5,32 L14.5,23 L14.5,28.6 L28.6,28.6 L28.6,14.5 L23,14.5 Z"), 1.6)));
            Cur("aero_up", 32, 4, d => Body(d, "up", Kit.Soft(G("M32,5 L45,20.5 L37,20.5 L37,55 L27,55 L27,20.5 L19,20.5 Z"), 1.8)));
            Cur("aero_no", 32, 32, d => { var g = Kit.One(Or(Minus(El(32, 32, 23, 23), El(32, 32, 14.6, 14.6)), And(Kit.Turn(RR(27.8, 6, 8.4, 52, 0), -45, 32, 32), El(32, 32, 19, 19)))); Body(d, "no", g, "#FF9A80", "#B0100A", 17, 2.4, null, "#6A0A08"); d.Line(new Pen(S("#FFFFFF", .9), 1), El(32, 32, 24.8, 24.8)); });
            Cur("aero_text", 32, 32, d => { var g = G("M22,8 C27,8 30,9 32,12 C34,9 37,8 42,8 L42,12 C37,12 34,14 34,18 L34,46 C34,50 37,52 42,52 L42,56 C37,56 34,55 32,52 C30,55 27,56 22,56 L22,52 C27,52 30,50 30,46 L30,18 C30,14 27,12 22,12 Z"); d.Line(new Pen(S("#FFFFFF", .95), 4) { LineJoin = PenLineJoin.Round }, g); d.Fill(L(90, "#0F6CAE", 0, Line, .5, "#0F6CAE", 1), g); });
            Cur("aero_cross", 32, 32, d => { var g = Minus(G("M30.4,6 h3.2 v24.4 h24.4 v3.2 h-24.4 v24.4 h-3.2 v-24.4 h-24.4 v-3.2 h24.4 Z"), El(32, 32, 4, 4)); d.Line(new Pen(S("#FFFFFF", .95), 3.4) { LineJoin = PenLineJoin.Round }, g); d.Fill(S(Line), g); d.DrawEllipse(S("#0F8AD0"), new Pen(S("#FFFFFF", .95), 1.2), new Point(32, 32), 1.7, 1.7); });
            Cur("aero_link", 23, 4, d =>
            {
                Body(d, "hand", G("M18.6,9 C18.6,2.6 27.4,2.6 27.4,9 L27.4,24.6 C28.6,22 34.4,22.2 35,26.4 C36.6,24 42,24.6 42.6,28.8 C44.6,26.8 49.8,28 49.8,32.6 L49.8,43 C49.8,53.4 43.4,59.4 34.2,59.4 C26,59.4 21.8,56.4 17.8,50.2 L8.2,36.8 C5,32 11.4,27 15.6,31 L18.6,34.4 Z"), "#FFFFFF", "#86CDF0", 24, 2.4);
                d.Line(Pn(Line, 1.7, .55), G("M27.4,26 L27.4,35 M35,28 L35,36 M42.6,30.4 L42.6,37"));
            });
            Cur("aero_pen", 5, 59, d => { Body(d, "pen", G("M5,59 L10,43 L44,9 C47,6 50,6 53,9 L55,11 C58,14 58,17 55,20 L21,54 Z"), "#FFFFFF", "#86CDF0", 26, 2.2); Body(d, "band", G("M40,13 L51,24 L46,29 L35,18 Z"), "#CFF77A", "#2C9A28", 22, .1, Mat.Lacquer); d.Fill(S(Line), G("M5,59 L8,49.5 L14.5,56 Z")); });
            Cur("aero_pin", 4, 2.4, d => { Arrow(d); Body(d, "pin", Minus(G("M46,41 C40,31 34.5,25.5 34.5,17.5 C34.5,11 39.6,6 46,6 C52.4,6 57.5,11 57.5,17.5 C57.5,25.5 52,31 46,41 Z"), El(46, 17.6, 4.6, 4.6)), "#FF9A80", "#C01E14", 26, 2.2, null, "#6A0A08"); });
            Cur("aero_person", 4, 2.4, d => { Arrow(d); Body(d, "body", G("M33.5,38 C33.5,27 39,22.6 46,22.6 C53,22.6 58.5,27 58.5,38 Q46,42 33.5,38 Z"), "#A8F07A", "#17803A", 26, 2.2); Body(d, "head", El(46, 14.4, 8.2, 8.6), "#FFE9CC", "#D8935A", 30, 2.2, Mat.Lacquer); });
            Console.WriteLine(count + " pointers");
        }
    }

    /// <summary>Additive synthesis: glass bells, water drops and soft marimba with a small stereo reverb.</summary>
    static class Synth
    {
        const int Sr = 44100; sealed class Buf { public float[] L, R; public Buf(double s) { L = new float[(int)(s * Sr)]; R = new float[L.Length]; } }
        static double F(string n) { int s = "C D EF G A B".IndexOf(n[0]); int o = n[n.Length - 1] - '0'; if (n.Length == 3) s++; return 440 * Math.Pow(2, (s - 9 + (o - 4) * 12) / 12.0); }
        static void Bell(Buf b, string n, double t, double v, double dec = 1.1, double pan = 0) => Voice(b, F(n), t, v, dec, pan, new[] { 1, 2.0, 3.01, 4.16, 5.43 }, new[] { 1, .42, .2, .11, .06 }, .004);
        static void Mallet(Buf b, string n, double t, double v, double dec = .38, double pan = 0) => Voice(b, F(n), t, v, dec, pan, new[] { 1, 3.93, 9.2 }, new[] { 1, .22, .05 }, .002);
        static void Pad(Buf b, string n, double t, double v, double dec = 1.2, double pan = 0) => Voice(b, F(n), t, v, dec, pan, new[] { 1, 1.003, 2, 2.996 }, new[] { .7, .6, .22, .08 }, .09);
        static void Voice(Buf b, double f, double t, double v, double dec, double pan, double[] h, double[] a, double att)
        {
            int s = (int)(t * Sr); for (int k = 0; k < h.Length; k++) { double w = 2 * Math.PI * f * h[k] / Sr, tau = dec / (1 + k * .75); if (f * h[k] > 17000) continue; for (int i = s; i < b.L.Length; i++) { double x = (i - s) / (double)Sr, e = Math.Min(1, x / att) * Math.Exp(-x / tau * 2.2); float y = (float)(Math.Sin(w * (i - s)) * e * a[k] * v); b.L[i] += y * (float)(1 - pan * .6); b.R[i] += y * (float)(1 + pan * .6); } }
        }
        static void Drop(Buf b, double t, double f0, double f1, double v, double pan = 0) { int s = (int)(t * Sr); double ph = 0; for (int i = s; i < b.L.Length; i++) { double x = (i - s) / (double)Sr; if (x > .22) break; double f = f0 + (f1 - f0) * Math.Pow(Math.Min(1, x / .075), 1.7); ph += 2 * Math.PI * f / Sr; float y = (float)(Math.Sin(ph) * Math.Min(1, x / .003) * Math.Exp(-x * 26) * v); b.L[i] += y * (float)(1 - pan * .6); b.R[i] += y * (float)(1 + pan * .6); } }
        static void Air(Buf b, double t, double len, double v, bool up) { var r = new Random(5); double lp = 0, lp2 = 0; int s = (int)(t * Sr), n = (int)(len * Sr); for (int i = 0; i < n && s + i < b.L.Length; i++) { double k = i / (double)n, c = .02 + .2 * (up ? k : 1 - k); lp += c * (r.NextDouble() * 2 - 1 - lp); lp2 += c * (lp - lp2); float y = (float)(lp2 * Math.Sin(Math.PI * k) * v); b.L[s + i] += y * (float)(1 - .5 * k); b.R[s + i] += y * (float)(.5 + .5 * k); } }
        static void Save(string file, double len, Action<Buf> make, double peak = .5, double wet = .22)
        {
            var b = new Buf(len); make(b); var o = new Buf(len); int[] d = { 1557, 1617, 1491, 1422, 1277, 1356 }; for (int ch = 0; ch < 2; ch++) { var x = ch == 0 ? b.L : b.R; var y = ch == 0 ? o.L : o.R; foreach (var d0 in d) { int dl = d0 + ch * 23; var line = new float[dl]; float lp = 0; for (int i = 0, p = 0; i < x.Length; i++) { float q = line[p]; lp = q * .7f + lp * .3f; line[p] = x[i] + lp * .8f; if (++p == dl) p = 0; y[i] += q / d.Length; } } for (int i = 0; i < x.Length; i++) y[i] = (float)(x[i] * (1 - wet) + y[i] * wet * 1.6); }
            float m = Math.Max(o.L.Max(v => Math.Abs(v)), o.R.Max(v => Math.Abs(v))); int fade = (int)(.12 * Sr); using (var w = new BinaryWriter(File.Create(file))) { int n = o.L.Length, by = n * 4; void T(string t) => w.Write(System.Text.Encoding.ASCII.GetBytes(t)); T("RIFF"); w.Write(36 + by); T("WAVEfmt "); w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(Sr); w.Write(Sr * 4); w.Write((short)4); w.Write((short)16); T("data"); w.Write(by); for (int i = 0; i < n; i++) { double g = peak / m * 32767 * Math.Min(1, (n - 1 - i) / (double)fade); w.Write((short)(o.L[i] * g)); w.Write((short)(o.R[i] * g)); } }
        }
        public static void Write(string dir)
        {
            string P(string n) => Path.Combine(dir, n + ".wav");
            Save(P("ding"), 1.1, b => { Bell(b, "E5", 0, .8, .8); Bell(b, "B5", .02, .35, .6, .3); }, .42);
            Save(P("info"), 1.5, b => { Bell(b, "G5", 0, .7, .8, -.3); Bell(b, "D6", .11, .75, 1, .3); Drop(b, 0, 700, 1500, .25); }, .42);
            Save(P("exclamation"), 1.5, b => { Mallet(b, "A4", 0, .9, .5, -.2); Mallet(b, "E5", .09, .9, .5); Bell(b, "C6", .18, .6, .9, .3); }, .5);
            Save(P("critical"), 1.6, b => { Mallet(b, "D4", 0, 1, .6); Pad(b, "D4", 0, .5, .8); Mallet(b, "A#3", .17, 1, .7, .1); Pad(b, "F4", .17, .45, .8, .3); }, .55);
            Save(P("balloon"), 1.0, b => { Drop(b, 0, 480, 1150, .9, -.3); Drop(b, .1, 620, 1500, .7, .3); Bell(b, "A5", .1, .3, .6); }, .4);
            Save(P("notify"), 1.9, b => { Bell(b, "D5", 0, .55, .9, -.4); Bell(b, "A5", .1, .6, .9); Bell(b, "F#6", .2, .5, 1.2, .4); Pad(b, "D4", 0, .22, 1.2); Drop(b, .2, 900, 1900, .16); }, .42);
            Save(P("message"), 1.2, b => { Mallet(b, "F#5", 0, .8, .35, -.2); Mallet(b, "B5", .09, .85, .45, .2); Drop(b, .09, 800, 1700, .2); }, .42);
            Save(P("mail"), 1.8, b => { Air(b, 0, .3, 5, true); Bell(b, "G5", .14, .6, .8, -.3); Bell(b, "B5", .24, .6, .8); Bell(b, "E6", .36, .55, 1.1, .3); }, .42);
            Save(P("reminder"), 2.0, b => { for (int i = 0; i < 2; i++) { Bell(b, "E5", i * .5, .7, .7, -.3); Bell(b, "G#5", .12 + i * .5, .65, .7); Bell(b, "B5", .24 + i * .5, .6, .9, .3); } }, .45);
            Save(P("connect"), 1.0, b => { Mallet(b, "C5", 0, .9, .3, -.2); Mallet(b, "G5", .12, .95, .45, .2); Drop(b, .12, 700, 1600, .18); }, .42);
            Save(P("disconnect"), 1.0, b => { Mallet(b, "G5", 0, .9, .3, .2); Mallet(b, "C5", .12, .95, .45, -.2); Drop(b, .12, 1300, 600, .18); }, .42);
            Save(P("device_fail"), 1.2, b => { Mallet(b, "E5", 0, .9, .25); Mallet(b, "E5", .13, .9, .25); Mallet(b, "A#4", .26, 1, .5); }, .48);
            Save(P("battery_low"), 1.6, b => { Bell(b, "B5", 0, .6, .6); Bell(b, "G5", .16, .65, .7); Bell(b, "D5", .32, .7, 1); }, .48);
            Save(P("battery_critical"), 1.9, b => { for (int i = 0; i < 2; i++) { Mallet(b, "B4", i * .42, 1, .3); Mallet(b, "F5", .12 + i * .42, 1, .35); } Pad(b, "B3", 0, .4, 1.4); }, .58);
            Save(P("recycle"), 1.3, b => { Air(b, 0, .55, 8, false); for (int i = 0; i < 6; i++) Drop(b, .06 + i * .075, 1100 - i * 90, 1900 - i * 170, .3 - i * .03, i % 2 - .5); }, .42);
            Save(P("start"), 3.4, b => { string[] n = { "D4", "A4", "D5", "F#5", "A5", "E6" }; for (int i = 0; i < n.Length; i++) { Bell(b, n[i], .1 + i * .15, .5, 1.9, i % 2 - .5); Pad(b, n[i], .1 + i * .15, .2, 2.4); } Air(b, 0, .9, 3, true); }, .45, .34);
            Console.WriteLine(Directory.GetFiles(dir, "*.wav").Length + " sounds");
        }
    }

    static class InstallerArt
    {
        static void Bmp(string file, int w, int h, Action<D> p) { var v = new DrawingVisual(); using (var d = v.RenderOpen()) p(d); var rt = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); rt.Render(v); var e = new System.Windows.Media.Imaging.BmpBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(new System.Windows.Media.Imaging.FormatConvertedBitmap(rt, PixelFormats.Bgr24, null, 0))); using (var fs = File.Create(file)) e.Save(fs); }
        public static void Write(string dir)
        {
            Bmp(Path.Combine(dir, "banner.bmp"), 493, 58, d => { d.Fill(S("#FFFFFF"), RR(0, 0, 493, 58, 0)); d.Fill(L(0, "#FFFFFF@0", 0, "#CFF2FB", .55, "#7FD3EE", 1), RR(180, 0, 313, 58, 0)); d.Fill(L(0, "#8BE36B@0", 0, "#6FD25A@.55", 1), G("M240,58 C330,30 420,60 493,34 L493,58 Z")); Icons.AppOrb(d, 460, 28, 24); });
            Bmp(Path.Combine(dir, "dialog.bmp"), 493, 312, d => { d.Fill(S("#FFFFFF"), RR(0, 0, 493, 312, 0)); d.Fill(L(90, "#0F6FB5", 0, "#2FB1DD", .5, "#A6EEF2", 1), RR(0, 0, 164, 312, 0)); d.PushClip(RR(0, 0, 164, 312, 0)); d.Fill(L(90, "#A9EC6C", 0, "#2E9E3E", 1), G("M0,262 C50,226 100,288 164,240 L164,312 L0,312 Z")); d.Fill(L(90, "#FFFFFF@.5", 0, "#FFFFFF@.05", 1), G("M0,0 H164 V70 C110,110 60,70 0,120 Z")); var r = new Random(3); for (int i = 0; i < 16; i++) { double x = r.Next(164), y = r.Next(150, 300), q = 3 + r.NextDouble() * 9; d.DrawEllipse(S("#FFFFFF", .16), new Pen(S("#FFFFFF", .7), 1), new Point(x, y), q, q); } d.Pop(); Icons.AppOrb(d, 82, 132, 54); });
            Console.WriteLine("installer art");
        }
    }
}
