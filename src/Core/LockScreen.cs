using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace FrutigerAero
{
    /// <summary>What Windows offers for the lock screen. Replaced in tests.</summary>
    public interface ILockScreen { bool Set(string file); bool Save(string file); }
    public sealed class WindowsLockScreen : ILockScreen { public bool Set(string file) => Modern.SetLockPicture(file).GetAwaiter().GetResult(); public bool Save(string file) => Modern.SaveLockPicture(file); }

    /// <summary>
    /// The picture of the lock screen, for this user, through the documented interface of Windows. Clock, PIN and password fields are drawn by Windows on a
    /// protected desktop. They are not touched, because nobody should have to wonder whether the place where they type their PIN is genuine.
    /// </summary>
    public sealed class LockScreenFacet : IFacet
    {
        const string Spot = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager"; static readonly string[] Switches = { "RotatingLockScreenEnabled", "RotatingLockScreenOverlayEnabled" };
        readonly ProductPaths _p; readonly IRegistryStore _reg; readonly Log _log; readonly ILockScreen _win; public LockScreenFacet(ProductPaths p, IRegistryStore reg, Log log, ILockScreen win = null) { _p = p; _reg = reg; _log = log; _win = win ?? new WindowsLockScreen(); }
        public string Id => "LockScreen"; public bool Wanted(Settings s) => s.LockScreen; string Ours => Path.Combine(_p.Data, "lockscreen.jpg"); string Mark => Path.Combine(_p.Data, "lockscreen.active");

        public Dictionary<string, string> Capture()
        {
            var d = new Dictionary<string, string>(); foreach (var n in Switches) { var v = _reg.Read(Spot, n); if (v != null) d[n] = v.Data; } Directory.CreateDirectory(_p.BackupDir); var copy = Path.Combine(_p.BackupDir, "lockscreen.jpg"); if (_win.Save(copy)) d["copy"] = copy; return d;
        }
        public void Apply(Settings s, IReadOnlyDictionary<string, string> original)
        {
            if (!original.ContainsKey("copy")) { _log?.Info("Lock screen: Windows did not hand out the present picture, so it is left alone."); return; } // what cannot be restored is not changed
            var from = string.IsNullOrEmpty(s.Wallpaper) ? "Aero Flow.jpg" : s.Wallpaper; from = Path.IsPathRooted(from) ? from : Path.Combine(_p.Wallpapers, from); if (!File.Exists(from)) from = Path.Combine(_p.Wallpapers, "Aero Flow.jpg"); if (!File.Exists(from)) return;
            var key = from + "|" + File.GetLastWriteTimeUtc(from).Ticks + "|" + s.AccentHex + "|" + LockArt.Version; if (File.Exists(Ours) && File.Exists(Mark) && File.ReadAllLines(Mark).FirstOrDefault() == key) return; // already set: nothing flashes
            Directory.CreateDirectory(_p.Data); LockArt.Draw(from, Ours, Tint.Parse(s.AccentHex), Native.GetSystemMetrics(0), Native.GetSystemMetrics(1));
            if (!_win.Set(Ours)) { _log?.Warn("Lock screen: Windows did not accept the picture. An organisation may have fixed it."); return; } foreach (var n in Switches) if (original.ContainsKey(n)) _reg.Write(Spot, n, RegValue.Dword(0)); // otherwise Spotlight would replace it the next day
            File.WriteAllText(Mark, key);
        }
        /// <summary>True when Windows shows a picture that is neither ours nor the original one: the user has chosen it since then, and that choice stands.</summary>
        bool Theirs(string original) { var t = Path.Combine(_p.Data, "lockscreen.tmp"); try { return File.Exists(Ours) && _win.Save(t) && !LockArt.Same(t, Ours) && !(original != null && LockArt.Same(t, original)); } catch (IOException) { return false; } finally { try { File.Delete(t); } catch (IOException) { } } }
        public void Restore(IReadOnlyDictionary<string, string> o)
        {
            if (!File.Exists(Mark)) return; // never set by us
            o.TryGetValue("copy", out var first); bool theirs = Theirs(first != null && File.Exists(first) ? first : null);
            if (!theirs)
            {
                if (o.TryGetValue("copy", out var c) && File.Exists(c)) { var keep = Path.Combine(_p.Data, "lockscreen.jpg"); File.Copy(c, keep, true); if (!_win.Set(keep)) throw new IOException("Windows did not accept the original lock screen picture."); }
                foreach (var n in Switches) if (o.TryGetValue(n, out var v)) _reg.Write(Spot, n, RegValue.Dword(uint.Parse(v)));
            }
            File.Delete(Mark); try { File.Delete(Ours); } catch (IOException) { }
        }
    }

    /// <summary>Draws the lock screen picture from a wallpaper: a pane of glass where Windows puts the clock, and arcs of light.</summary>
    public static class LockArt
    {
        public const int Version = 1;
        public static void Draw(string from, string to, Tint accent, int screenW, int screenH)
        {
            int h = Math.Max(720, Math.Min(2160, screenH)), w = (int)Math.Round(h * Math.Max(.5, Math.Min(4, (double)screenW / Math.Max(1, screenH)))); using (var src = Image.FromFile(from)) using (var b = new Bitmap(w, h, PixelFormat.Format24bppRgb)) using (var g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; double k = Math.Max((double)w / src.Width, (double)h / src.Height); int sw = (int)Math.Ceiling(src.Width * k), sh = (int)Math.Ceiling(src.Height * k); g.DrawImage(src, (w - sw) / 2, (h - sh) / 2, sw, sh);
                Color C(int a, Tint t) => Color.FromArgb(Math.Max(0, Math.Min(255, a)), t.R, t.G, t.B); var deep = accent.Mix(new Tint(0, 26, 52), .62); var pale = accent.Mix(Tint.White, .7);
                using (var v = new LinearGradientBrush(new Rectangle(0, 0, w, h + 1), Color.Black, Color.Black, 90f) { InterpolationColors = new ColorBlend { Colors = new[] { C(64, deep), C(14, deep), C(0, deep), C(96, deep) }, Positions = new[] { 0f, .4f, .62f, 1f } } }) g.FillRectangle(v, 0, 0, w, h);
                // light: broad arcs that swing across the picture, brightest in the middle of their way
                float X(double x) => (float)(x * w); float Y(double y) => (float)(y * h); foreach (var a in new[] { new[] { .84, .70, .74, .030, 40 }, new[] { .88, .74, .78, .060, 24 }, new[] { .80, .68, .71, .0035, 120 }, new[] { .94, .80, .62, .006, 60 } })
                    using (var p = new GraphicsPath()) { float t = Y(a[3]); p.AddBezier(X(-.05), Y(a[0]), X(.3), Y(a[1]), X(.62), Y(a[2] + .1), X(1.05), Y(a[1] - .02)); p.AddBezier(X(1.05), Y(a[1] - .02) + t * .3f, X(.62), Y(a[2] + .1) + t * 2, X(.3), Y(a[1]) + t * 2, X(-.05), Y(a[0]) + t * .3f); p.CloseFigure(); using (var br = new LinearGradientBrush(new Rectangle(-w / 10, 0, w * 12 / 10, h), Color.White, Color.White, 0f) { InterpolationColors = new ColorBlend { Colors = new[] { C(0, pale), C((int)a[4], pale), C((int)(a[4] * 1.3), Tint.White), C(0, pale) }, Positions = new[] { 0f, .35f, .62f, 1f } } }) g.FillPath(br, p); }
                Band(b, g, w, h, C, deep, pale); var jpg = ImageCodecInfo.GetImageEncoders().First(e => e.MimeType == "image/jpeg"); using (var q = new EncoderParameters(1)) { q.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 93L); var tmp = to + ".new"; b.Save(tmp, jpg, q); File.Delete(to); File.Move(tmp, to); }
            }
        }
        /// <summary>Do two files show the same picture? Windows keeps a picture for the lock screen in another size and quality, so the bytes say nothing.</summary>
        public static bool Same(string a, string b)
        {
            byte[] x = Small(a), y = Small(b); if (x == null || y == null) return x == y && File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b)); double d = 0; for (int i = 0; i < x.Length; i++) d += Math.Abs(x[i] - y[i]); return d / x.Length < 5;
        }
        /// <summary>The picture in 32 by 18 coloured fields, or null when it is no picture.</summary>
        static byte[] Small(string file)
        {
            try { using (var m = new MemoryStream(File.ReadAllBytes(file))) using (var i = Image.FromStream(m)) using (var s = new Bitmap(32, 18, PixelFormat.Format24bppRgb)) { using (var g = Graphics.FromImage(s)) using (var t = new ImageAttributes()) { t.SetWrapMode(WrapMode.TileFlipXY); g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(i, new Rectangle(0, 0, 32, 18), 0, 0, i.Width, i.Height, GraphicsUnit.Pixel, t); } var r = new byte[32 * 18 * 3]; for (int k = 0; k < 32 * 18; k++) { var c = s.GetPixel(k % 32, k / 32); r[k * 3] = c.R; r[k * 3 + 1] = c.G; r[k * 3 + 2] = c.B; } return r; } }
            catch (ArgumentException) { return null; }
        }
        static void Band(Bitmap b, Graphics g, int w, int h, Func<int, Tint, Color> C, Tint deep, Tint pale)
        {
            int top = (int)(h * .07), tall = (int)(h * .27); var shade = new Tint(0, 22, 44); using (var pane = new Bitmap(w, tall + h / 24, PixelFormat.Format32bppArgb))
            {
                using (var p = Graphics.FromImage(pane)) using (var soft = new Bitmap(Math.Max(8, w / 36), Math.Max(4, tall / 36), PixelFormat.Format24bppRgb)) using (var a = new ImageAttributes()) // frosted: the picture behind the glass, much smaller and enlarged again
                {
                    a.SetWrapMode(WrapMode.TileFlipXY); using (var s = Graphics.FromImage(soft)) { s.InterpolationMode = InterpolationMode.HighQualityBilinear; s.PixelOffsetMode = PixelOffsetMode.HighQuality; s.DrawImage(b, new Rectangle(0, 0, soft.Width, soft.Height), 0, top, w, tall, GraphicsUnit.Pixel, a); } p.InterpolationMode = InterpolationMode.HighQualityBicubic; p.PixelOffsetMode = PixelOffsetMode.HighQuality; p.DrawImage(soft, new Rectangle(0, 0, w, tall), 0, 0, soft.Width, soft.Height, GraphicsUnit.Pixel, a);
                    void Fill(int y, int t, Color[] c, params float[] at) { using (var l = new LinearGradientBrush(new Rectangle(0, y - 1, w, t + 2), Color.White, Color.White, 90f) { InterpolationColors = new ColorBlend { Colors = c, Positions = at } }) p.FillRectangle(l, 0, y, w, t); }
                    Fill(0, tall, new[] { C(122, deep), C(146, deep), C(70, deep) }, 0, .55f, 1); Fill(0, tall, new[] { C(84, Tint.White), C(18, Tint.White), C(0, Tint.White), C(0, pale), C(92, pale) }, 0, .22f, .5f, .62f, 1); // light falls in at the top and gathers at the lower edge, as in a thick pane
                    int line = Math.Max(1, h / 720); using (var x = new SolidBrush(C(225, Tint.White))) { p.FillRectangle(x, 0, 0, w, line); } using (var x = new SolidBrush(C(150, Tint.White))) p.FillRectangle(x, 0, tall - line, w, line); Fill(tall, pane.Height - tall, new[] { C(70, shade), C(20, shade), C(0, shade) }, 0, .4f, 1);
                }
                Fade(pane); g.DrawImageUnscaled(pane, 0, top);
            }
        }
        /// <summary>The pane is fully there in the middle, where the clock is, and dissolves towards both sides.</summary>
        static unsafe void Fade(Bitmap b)
        {
            var m = new double[b.Width]; for (int x = 0; x < m.Length; x++) { double d = Math.Abs(x / (double)(m.Length - 1) * 2 - 1), t = Math.Max(0, Math.Min(1, (1 - d) / .62)); m[x] = t * t * (3 - 2 * t); }
            var l = b.LockBits(new Rectangle(0, 0, b.Width, b.Height), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb); try { for (int y = 0; y < b.Height; y++) { var p = (byte*)l.Scan0 + y * l.Stride + 3; for (int x = 0; x < m.Length; x++, p += 4) *p = (byte)(*p * m[x]); } } finally { b.UnlockBits(l); }
        }
    }
}
