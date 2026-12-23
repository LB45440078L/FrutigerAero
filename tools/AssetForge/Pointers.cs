using System; using System.Collections.Generic; using System.IO; using System.Linq; using System.Windows; using System.Windows.Media; using static AssetForge.Draw; using D = System.Windows.Media.DrawingContext;
namespace AssetForge
{
    /// <summary>Glass pointers on a 64-unit canvas. White body, aqua light, dark outline: visible on any background.</summary>
    static class Pointers
    {
        const double Cv = 64; static readonly int[] Sizes = { 32, 48, 64, 96, 128 }; const int Frames = 18;
        const string ArrowPath = "M4,3 L4,45 L14,36.5 L21,52.5 L29,49 L22,33.5 L35.5,33 Z";
        static void Body(D d, Geometry g, double w = 2.6)
        {
            d.PushTransform(new TranslateTransform(1.6, 2.2)); d.DrawGeometry(S("#05202E", .22), new Pen(S("#05202E", .12), 3), g); d.Pop();
            d.Fill(L(70, "#FFFFFF", 0, "#EAFBFF", .45, "#9BDDF5", 1), g); d.Line(new Pen(S("#0B3E5E"), w) { LineJoin = PenLineJoin.Round }, g);
        }
        static void Arrow(D d) { d.PushTransform(new ScaleTransform(.84, .84, 4, 3)); Body(d, G(ArrowPath), 3); d.Line(Pn("#FFFFFF", 1.4, .95), G("M7,9 L7,38 L14,32.4")); d.Pop(); }
        static void Ring(D d, double cx, double cy, double r, double ph)
        {
            d.DrawEllipse(null, new Pen(S("#0B3E5E", .5), r * .52), new Point(cx, cy), r, r); d.DrawEllipse(null, new Pen(S("#D9F6FF", .95), r * .4), new Point(cx, cy), r, r); const int n = 40;
            for (int i = 0; i < n; i++) { double k = i / (double)n, a = (ph + k * .8) * 2 * Math.PI, b = a + 2 * Math.PI * .8 / n * 1.5; d.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb((byte)(255 * k), (byte)(90 - 80 * k), (byte)(215 - 60 * k), (byte)(190 + 30 * k))), r * .4), new Point(cx + r * Math.Cos(a), cy + r * Math.Sin(a)), new Point(cx + r * Math.Cos(b), cy + r * Math.Sin(b))); }
            d.DrawEllipse(null, new Pen(S("#FFFFFF", .55), r * .09), new Point(cx, cy - r * .05), r * 1.06, r * 1.06);
        }
        static Geometry Double(double angle) { var g = G("M32,4 L43,17 L36,17 L36,47 L43,47 L32,60 L21,47 L28,47 L28,17 L21,17 Z").Clone(); g.Transform = new RotateTransform(angle, 32, 32); return g; }
        public static void Write(string dir, bool preview)
        {
            void Cur(string n, double hx, double hy, Action<D> p) { if (preview) File.WriteAllBytes(Path.Combine(dir, n + ".png"), Png(Raster(p, 96, Cv), 96)); else File.WriteAllBytes(Path.Combine(dir, n + ".cur"), IconFile(s => Raster(p, s, Cv), Sizes, new Point(hx, hy), Cv)); }
            void An(string n, double hx, double hy, Action<D, double> p) { if (preview) { File.WriteAllBytes(Path.Combine(dir, n + ".png"), Png(Raster(d => p(d, .3), 96, Cv), 96)); return; } var fr = new List<byte[]>(); for (int i = 0; i < Frames; i++) { double ph = i / (double)Frames; fr.Add(IconFile(s => Raster(d => p(d, ph), s, Cv), new[] { 32, 48, 64 }, new Point(hx, hy), Cv)); } File.WriteAllBytes(Path.Combine(dir, n + ".ani"), Ani(fr, 3)); }
            Cur("aero_arrow", 4, 3, Arrow); An("aero_busy", 32, 32, (d, ph) => Ring(d, 32, 32, 19, ph)); An("aero_working", 4, 3, (d, ph) => { Arrow(d); Ring(d, 47, 20, 9.5, ph); });
            Cur("aero_help", 4, 3, d => { Arrow(d); d.DrawEllipse(R(.4, .25, .85, "#C9F7FF", 0, "#2FA3DF", .6, "#0B5A9E", 1), Pn("#0B3E5E", 1.6), new Point(47, 17), 13, 13); d.Txt("?", 47, 16.5, 21, "#FFFFFF", FontWeights.Bold); });
            Cur("aero_ns", 32, 32, d => Body(d, Double(0))); Cur("aero_we", 32, 32, d => Body(d, Double(90))); Cur("aero_nwse", 32, 32, d => Body(d, Double(-45))); Cur("aero_nesw", 32, 32, d => Body(d, Double(45)));
            Cur("aero_move", 32, 32, d => Body(d, G("M32,3 L42,14 L35.5,14 L35.5,28.5 L50,28.5 L50,22 L61,32 L50,42 L50,35.5 L35.5,35.5 L35.5,50 L42,50 L32,61 L22,50 L28.5,50 L28.5,35.5 L14,35.5 L14,42 L3,32 L14,22 L14,28.5 L28.5,28.5 L28.5,14 L22,14 Z")));
            Cur("aero_up", 32, 4, d => Body(d, G("M32,4 L46,21 L37,21 L37,56 L27,56 L27,21 L18,21 Z")));
            Cur("aero_no", 32, 32, d => { var g = Minus(El(32, 32, 24, 24), El(32, 32, 15.5, 15.5)); var bar = G("M26,8 h9 v48 h-9 Z").Clone(); bar.Transform = new RotateTransform(-45, 32, 32); g = Or(g, And(bar, El(32, 32, 20, 20))); d.PushTransform(new TranslateTransform(1.2, 2)); d.Fill(S("#200", .25), g); d.Pop(); d.Fill(L(90, "#FF9A86", 0, "#E23A24", .5, "#A8160C", 1), g); d.Fill(L(90, "#FFFFFF@.6", 0, "#FFFFFF@0", 1), And(g, El(32, 18, 24, 12))); d.Line(new Pen(S("#FFFFFF"), 1.6), g); });
            Cur("aero_text", 32, 32, d => { var g = G("M22,8 C27,8 30,9 32,12 C34,9 37,8 42,8 L42,12 C37,12 34,14 34,18 L34,46 C34,50 37,52 42,52 L42,56 C37,56 34,55 32,52 C30,55 27,56 22,56 L22,52 C27,52 30,50 30,46 L30,18 C30,14 27,12 22,12 Z"); d.Line(new Pen(S("#FFFFFF", .95), 4) { LineJoin = PenLineJoin.Round }, g); d.Fill(S("#0B3E5E"), g); });
            Cur("aero_cross", 32, 32, d => { var g = G("M30.5,6 h3 v24.5 h24.5 v3 h-24.5 v24.5 h-3 v-24.5 h-24.5 v-3 h24.5 Z"); d.Line(new Pen(S("#FFFFFF", .95), 3.4), g); d.Fill(S("#0B3E5E"), g); });
            Cur("aero_link", 23, 5, d => { Body(d, G("M19,9 C19,3.5 27,3.5 27,9 L27,25 C28,22.5 34,22.5 34.5,27 C36,24.5 41.5,25 42,29.5 C44,27.5 49,28.5 49,33 L49,43 C49,53 43,59 34,59 C26,59 22,56 18,50 L8.5,36.5 C5.5,32 11.5,27.5 15.5,31.5 L19,35.5 Z"), 2.4); d.Line(Pn("#0B3E5E", 1.8, .6), G("M27,25 L27,36 M34.5,27 L34.5,37 M42,29.5 L42,38")); d.Line(Pn("#FFFFFF", 1.4, .95), G("M21.7,9.5 L21.7,38")); });
            Cur("aero_pen", 5, 59, d => { Body(d, G("M5,59 L10,43 L44,9 C47,6 50,6 53,9 L55,11 C58,14 58,17 55,20 L21,54 Z"), 2.2); d.Fill(S("#0B3E5E"), G("M5,59 L8,49.5 L14.5,56 Z")); d.Fill(L(45, "#8BE36B", 0, "#2E9E3E", 1), G("M40,13 L51,24 L47,28 L36,17 Z")); });
            Console.WriteLine("15 pointers");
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
