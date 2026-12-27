using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Xunit;

namespace FrutigerAero.Tests
{
    public sealed class LockScreenTests : IDisposable
    {
        sealed class Fake : ILockScreen { public byte[] Now = { 1, 2, 3 }; public int Sets; public bool Gives = true, Takes = true; public bool Set(string f) { if (!Takes) return false; Sets++; Now = File.ReadAllBytes(f); return true; } public bool Save(string f) { if (!Gives) return false; File.WriteAllBytes(f, Now); return true; } }
        sealed class Reg : IRegistryStore { public readonly Dictionary<string, RegValue> V = new Dictionary<string, RegValue>(); public bool KeyExists(string p) => V.Keys.Any(k => k.StartsWith(p)); public RegValue Read(string p, string n) => V.TryGetValue(n, out var v) ? v : null; public void Write(string p, string n, RegValue v) => V[n] = v; public void DeleteValue(string p, string n) => V.Remove(n); public bool DeleteKeyIfEmpty(string p) => false; }
        readonly string _d = Path.Combine(Path.GetTempPath(), "fa-lock-" + Guid.NewGuid().ToString("N")); readonly Fake _w = new Fake(); readonly Reg _r = new Reg(); readonly string _pic; readonly LockScreenFacet _f; readonly Settings _s;
        public LockScreenTests() { Directory.CreateDirectory(_d); _pic = Path.Combine(_d, "own.png"); using (var b = new Bitmap(320, 180)) { using (var g = Graphics.FromImage(b)) g.Clear(Color.SeaGreen); b.Save(_pic); } _r.V["RotatingLockScreenEnabled"] = RegValue.Dword(1); _f = new LockScreenFacet(new ProductPaths(_d, _d), _r, null, _w); _s = new Settings { Wallpaper = _pic }; }
        public void Dispose() => Directory.Delete(_d, true);

        [Fact] public void The_picture_and_spotlight_come_back()
        {
            var o = _f.Capture(); _f.Apply(_s, o); Assert.True(_w.Now.Length > 1000); Assert.Equal("0", _r.V["RotatingLockScreenEnabled"].Data); _f.Restore(o); Assert.Equal(new byte[] { 1, 2, 3 }, _w.Now); Assert.Equal("1", _r.V["RotatingLockScreenEnabled"].Data); Assert.False(_r.V.ContainsKey("RotatingLockScreenOverlayEnabled")); int n = _w.Sets; _f.Restore(o); Assert.Equal(n, _w.Sets);
        }
        [Fact] public void Applying_twice_sets_it_once() { var o = _f.Capture(); _f.Apply(_s, o); _f.Apply(_s, o); Assert.Equal(1, _w.Sets); _s.AccentHex = "#C03060"; _f.Apply(_s, o); Assert.Equal(2, _w.Sets); }
        [Fact] public void A_picture_that_the_user_chose_later_stays() { var o = _f.Capture(); _f.Apply(_s, o); _w.Now = new byte[] { 9 }; _f.Restore(o); Assert.Equal(new byte[] { 9 }, _w.Now); }
        [Fact] public void Windows_may_keep_the_picture_in_another_size_and_quality()
        {
            var o = _f.Capture(); _f.Apply(_s, o); using (var m = new MemoryStream(_w.Now)) using (var i = Image.FromStream(m)) using (var b = new Bitmap(i, i.Width * 2, i.Height * 2)) using (var to = new MemoryStream()) { b.Save(to, System.Drawing.Imaging.ImageFormat.Jpeg); Assert.NotEqual(_w.Now, to.ToArray()); _w.Now = to.ToArray(); }
            _f.Restore(o); Assert.Equal(new byte[] { 1, 2, 3 }, _w.Now);
        }
        [Fact] public void Another_photo_is_another_picture() { var o = _f.Capture(); _f.Apply(_s, o); var wall = Path.Combine(ModelAndAssetTests.Repo, "assets", "Wallpapers"); _w.Now = File.ReadAllBytes(Path.Combine(wall, "Aero Flow.jpg")); _f.Restore(o); Assert.Equal(new FileInfo(Path.Combine(wall, "Aero Flow.jpg")).Length, _w.Now.Length); var all = Directory.GetFiles(wall, "*.jpg"); Assert.True(LockArt.Same(all[0], all[0])); for (int i = 1; i < all.Length; i++) Assert.False(LockArt.Same(all[i - 1], all[i]), all[i]); }
        [Fact] public void What_cannot_be_saved_is_not_changed() { _w.Gives = false; var o = _f.Capture(); _f.Apply(_s, o); Assert.Equal(0, _w.Sets); Assert.Equal("1", _r.V["RotatingLockScreenEnabled"].Data); }
        [Fact] public void A_picture_fixed_by_an_organisation_is_accepted() { _w.Takes = false; var o = _f.Capture(); _f.Apply(_s, o); Assert.Equal("1", _r.V["RotatingLockScreenEnabled"].Data); _f.Restore(o); Assert.Equal(new byte[] { 1, 2, 3 }, _w.Now); }
        [Theory] [InlineData(1920, 1080)] [InlineData(1080, 1920)] [InlineData(3440, 1440)]
        public void It_has_the_shape_of_the_screen_and_white_text_stays_readable(int w, int h)
        {
            var white = Path.Combine(_d, "white.png"); using (var b = new Bitmap(320, 180)) { using (var g = Graphics.FromImage(b)) g.Clear(Color.White); b.Save(white); } var to = Path.Combine(_d, "lock.jpg"); LockArt.Draw(white, to, Tint.Parse("#2A9FD6"), w, h);
            using (var b = new Bitmap(to)) { Assert.InRange((double)b.Width / b.Height, (double)w / h - .01, (double)w / h + .01); var c = b.GetPixel(b.Width / 2, (int)(b.Height * .19)); Assert.True(Tint.Contrast(new Tint(c.R, c.G, c.B), Tint.White) >= 2.6, "contrast " + Tint.Contrast(new Tint(c.R, c.G, c.B), Tint.White)); }
        }
    }
}
