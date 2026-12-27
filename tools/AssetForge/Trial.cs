using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static AssetForge.Draw;

namespace AssetForge
{
    /// <summary>Sheets for looking at icons: on white, on glass and on dark, large and at the sizes in which they are really used.</summary>
    static class Trial
    {
        /// <summary>Icons in rows of twelve, for the documentation.</summary>
        public static void Rows(string outDir, string[] names)
        {
            const int C = 12, W = 112, P = 72; int h = (names.Length + C - 1) / C * W + 24; var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(L(90, "#FFFFFF", 0, "#CFE6F3", 1), null, new Rect(0, 0, C * W + 24, h)); for (int i = 0; i < names.Length; i++) { var a = Icons.All.TryGetValue(names[i], out var y) ? y : AppArt.All[names[i]]; d.DrawImage(BitmapSource.Create(P, P, 96, 96, PixelFormats.Bgra32, null, Raster(a, P), P * 4), new Rect(12 + i % C * W + (W - P) / 2, 12 + i / C * W + (W - P) / 2, P, P)); } }
            var r = new RenderTargetBitmap(C * W + 24, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); var e = new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(r)); using (var f = File.Create(Path.Combine(outDir, "icons.png"))) e.Save(f);
        }
        /// <summary>A few icons at full size, side by side.</summary>
        public static void Large(string outDir, string[] names) { var l = names; int w = l.Length * 264; var v = new DrawingVisual(); using (var d = v.RenderOpen()) { d.DrawRectangle(L(90, "#FFFFFF", 0, "#D3E8F4", 1), null, new Rect(0, 0, w, 264)); for (int i = 0; i < l.Length; i++) { var a = Icons.All.TryGetValue(l[i], out var y) ? y : AppArt.All[l[i]]; d.DrawImage(System.Windows.Media.Imaging.BitmapSource.Create(256, 256, 96, 96, PixelFormats.Bgra32, null, Raster(a, 256), 1024), new Rect(i * 264 + 4, 4, 256, 256)); } } var r = new System.Windows.Media.Imaging.RenderTargetBitmap(w, 264, 96, 96, PixelFormats.Pbgra32); r.Render(v); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(r)); using (var f = File.Create(Path.Combine(outDir, "large.png"))) e.Save(f); }
        public static void Sheet(string outDir, string[] names)
        {
            var all = Icons.All.Concat(AppArt.All.Where(x => !Icons.All.ContainsKey(x.Key))).ToDictionary(x => x.Key, x => x.Value); var l = (names.Length == 0 ? all.Keys.ToArray() : names.Where(all.ContainsKey).ToArray()); const int C = 6, W = 236, H = 176; int rows = (l.Length + C - 1) / C, w = C * W, h = rows * H, n = 0; var v = new DrawingVisual();
            using (var d = v.RenderOpen()) { d.DrawRectangle(L(90, "#FFFFFF", 0, "#D3E8F4", 1), null, new Rect(0, 0, w, h)); foreach (var k in l) { double x = n % C * W, y = n / C * H; n++; d.DrawRectangle(L(90, "#2B4A60", 0, "#12222E", 1), null, new Rect(x + 188, y + 6, 42, H - 12)); void Put(int s, double px, double py) { var b = System.Windows.Media.Imaging.BitmapSource.Create(s, s, 96, 96, PixelFormats.Bgra32, null, Raster(all[k], s), s * 4); d.DrawImage(b, new Rect(px, py, s, s)); } Put(128, x + 4, y + 4); Put(48, x + 136, y + 6); Put(32, x + 144, y + 62); Put(24, x + 148, y + 102); Put(16, x + 152, y + 134); Put(32, x + 193, y + 12); Put(24, x + 197, y + 60); Put(16, x + 201, y + 100); d.Txt(k, x + 68, y + 150, 12, "#14304A", FontWeights.Normal); } }
            var r = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32); r.Render(v); var e = new System.Windows.Media.Imaging.PngBitmapEncoder(); e.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(r)); using (var f = File.Create(Path.Combine(outDir, "sheet.png"))) e.Save(f);
        }
    }
}
