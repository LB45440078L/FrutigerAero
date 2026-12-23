using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace FrutigerAero
{
    /// <summary>A piece of system state that needs an API rather than a plain registry write.</summary>
    public interface IFacet
    {
        string Id { get; }
        bool Wanted(Settings s);
        Dictionary<string, string> Capture();
        void Apply(Settings s, IReadOnlyDictionary<string, string> original);
        void Restore(IReadOnlyDictionary<string, string> original);
    }

    public sealed class WallpaperFacet : IFacet
    {
        const string TypeKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers";
        readonly ProductPaths _p; readonly IRegistryStore _reg;
        public WallpaperFacet(ProductPaths p, IRegistryStore reg) { _p = p; _reg = reg; }
        public string Id => "Wallpaper";
        public bool Wanted(Settings s) => s.Slideshow || !string.IsNullOrEmpty(s.Wallpaper);

        public Dictionary<string, string> Capture()
        {
            var d = new Dictionary<string, string>();
            var w = DesktopWallpaper.Create();
            w.GetPosition(out var pos); d["position"] = pos.ToString();
            w.GetBackgroundColor(out var col); d["color"] = col.ToString();
            var type = _reg.Read(TypeKey, "BackgroundType"); if (type != null) d["type"] = type.Data;
            for (int i = 0; i < 5; i++) { var h = _reg.Read(TypeKey, "BackgroundHistoryPath" + i); if (h != null) d["history" + i] = h.Data; } // "Recent images" in Settings
            if (w.GetStatus(out var st) == 0 && (st & 2) != 0 && w.GetSlideshow(out var arr) == 0 && arr != null)
            {
                d["slideshow"] = string.Join("|", DesktopWallpaper.Paths(arr));
                if (w.GetSlideshowOptions(out var o, out var t) == 0) { d["slideOptions"] = o.ToString(); d["slideTick"] = t.ToString(); }
            }
            w.GetMonitorDevicePathCount(out var n);
            Directory.CreateDirectory(_p.BackupDir);
            for (uint i = 0; i < n; i++)
            {
                w.GetMonitorDevicePathAt(i, out var id);
                if (w.GetWallpaper(id, out var file) != 0) continue;
                d["mon" + i + ".id"] = id; d["mon" + i + ".file"] = file ?? "";
                // Windows overwrites TranscodedWallpaper, and the user may delete the source, so keep a copy of the pixels.
                if (!string.IsNullOrEmpty(file) && File.Exists(file))
                {
                    var ext = Path.GetExtension(file); if (ext.Length == 0) ext = ".jpg";
                    var copy = Path.Combine(_p.BackupDir, "wallpaper" + i + ext);
                    File.Copy(file, copy, true); File.SetAttributes(copy, FileAttributes.Normal);
                    d["mon" + i + ".copy"] = copy;
                }
            }
            return d;
        }

        public void Apply(Settings s, IReadOnlyDictionary<string, string> original)
        {
            var w = DesktopWallpaper.Create();
            bool sliding = w.GetStatus(out var st) == 0 && (st & 2) != 0;
            if (s.Slideshow)
            {
                int opt = s.SlideshowShuffle ? 1 : 0; uint tick = (uint)s.SlideshowMinutes * 60000;
                if (sliding && w.GetSlideshowOptions(out var o0, out var t0) == 0 && o0 == opt && t0 == tick && w.GetSlideshow(out var cur) == 0 && cur != null
                    && DesktopWallpaper.Paths(cur).Any(x => x.StartsWith(_p.Wallpapers, StringComparison.OrdinalIgnoreCase))) return;
                w.SetSlideshow(DesktopWallpaper.FolderItems(_p.Wallpapers));
                w.SetSlideshowOptions(opt, tick);
                w.SetPosition(4);
                return;
            }
            var file = Path.IsPathRooted(s.Wallpaper) ? s.Wallpaper : Path.Combine(_p.Wallpapers, s.Wallpaper);
            if (!File.Exists(file)) throw new FileNotFoundException("Wallpaper not found: " + file);
            if (!sliding && w.GetWallpaper(null, out var now) == 0 && string.Equals(now, file, StringComparison.OrdinalIgnoreCase)) return; // already showing: no flash
            w.SetPosition(4); // fill
            w.SetWallpaper(null, file);
        }

        public void Restore(IReadOnlyDictionary<string, string> o)
        {
            var w = DesktopWallpaper.Create();
            if (o.TryGetValue("color", out var c)) w.SetBackgroundColor(uint.Parse(c));
            if (o.TryGetValue("position", out var pos)) w.SetPosition(int.Parse(pos));
            var show = o.TryGetValue("slideshow", out var ss) ? ss.Split('|').Where(x => File.Exists(x) || Directory.Exists(x)).ToArray() : new string[0];
            if (show.Length > 0)
            {
                w.SetSlideshow(DesktopWallpaper.Items(show)); // exactly the pictures that were chosen, not their whole folder
                if (o.ContainsKey("slideOptions")) w.SetSlideshowOptions(int.Parse(o["slideOptions"]), uint.Parse(o["slideTick"]));
            }
            else
            {
                var themes = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Windows\Themes");
                for (int i = 0; o.ContainsKey("mon" + i + ".id"); i++)
                {
                    var file = o["mon" + i + ".file"]; o.TryGetValue("mon" + i + ".copy", out var copy);
                    var volatileSource = file.IndexOf("Transcoded", StringComparison.OrdinalIgnoreCase) >= 0 || file.IndexOf("CachedFiles", StringComparison.OrdinalIgnoreCase) >= 0;
                    if (file.Length > 0 && (volatileSource || !File.Exists(file)))
                    {
                        if (copy == null || !File.Exists(copy)) continue;
                        // Must outlive the backup folder, which uninstall deletes.
                        Directory.CreateDirectory(themes);
                        file = Path.Combine(themes, "RestoredWallpaper" + i + Path.GetExtension(copy)); File.Copy(copy, file, true);
                    }
                    try { w.SetWallpaper(o["mon" + i + ".id"], file); }
                    catch (System.Runtime.InteropServices.COMException) { w.SetWallpaper(null, file); } // that monitor is gone
                }
            }
            System.Threading.Thread.Sleep(700); // Explorer updates these values shortly after the change
            for (int i = 0; i < 5; i++) if (o.TryGetValue("history" + i, out var h)) _reg.Write(TypeKey, "BackgroundHistoryPath" + i, RegValue.Sz(h)); else _reg.DeleteValue(TypeKey, "BackgroundHistoryPath" + i);
            if (o.TryGetValue("type", out var type)) _reg.Write(TypeKey, "BackgroundType", RegValue.Dword(uint.Parse(type)));
        }
    }

    /// <summary>Window, menu and pointer animation and shadow switches, through SystemParametersInfo.</summary>
    public sealed class EffectsFacet : IFacet
    {
        // name -> get action (set = get + 1)
        static readonly Dictionary<string, uint> Spi = new Dictionary<string, uint>
        {
            ["menuAnimation"] = 0x1002, ["comboAnimation"] = 0x1004, ["listSmoothScroll"] = 0x1006, ["menuFade"] = 0x1012,
            ["selectionFade"] = 0x1014, ["tooltipAnimation"] = 0x1016, ["cursorShadow"] = 0x101A, ["dropShadow"] = 0x1024, ["clientAnimation"] = 0x1042,
        };
        public string Id => "Effects";
        public bool Wanted(Settings s) => true;
        public Dictionary<string, string> Capture()
        {
            var d = Spi.ToDictionary(k => k.Key, k => Native.SpiGetBool(k.Value) ? "1" : "0");
            d["minMax"] = Native.GetMinMaxAnimation() ? "1" : "0";
            return d;
        }
        public static Dictionary<string, bool> Desired(Settings s)
        {
            var d = new Dictionary<string, bool> { ["dropShadow"] = s.Shadows };
            if (s.Animations == Choice.Keep) return d;
            bool full = s.Animations == Choice.AnimFull, any = s.Animations != Choice.AnimOff;
            foreach (var k in new[] { "menuAnimation", "comboAnimation", "listSmoothScroll", "selectionFade", "minMax" }) d[k] = full;
            foreach (var k in new[] { "menuFade", "tooltipAnimation", "clientAnimation" }) d[k] = any;
            return d;
        }
        static void Set(string k, bool on)
        {
            if (k == "minMax") { if (Native.GetMinMaxAnimation() != on) Native.SetMinMaxAnimation(on); }
            else if (Spi.TryGetValue(k, out var a) && Native.SpiGetBool(a) != on) Native.SpiSetBool(a + 1, on);
        }
        public void Apply(Settings s, IReadOnlyDictionary<string, string> original)
        {
            var want = Desired(s);
            foreach (var k in original.Keys) Set(k, want.TryGetValue(k, out var on) ? on : original[k] == "1");
        }
        public void Restore(IReadOnlyDictionary<string, string> o) { foreach (var k in o) Set(k.Key, k.Value == "1"); }
    }

    /// <summary>Live selection colours. The registry copy of the same values is handled by the planner.</summary>
    public sealed class SystemColorsFacet : IFacet
    {
        static readonly int[] Idx = { 13, 14, 26 }; // highlight, highlight text, hot-track
        public string Id => "SystemColors";
        public bool Wanted(Settings s) => s.SelectionColors;
        public Dictionary<string, string> Capture() => Idx.ToDictionary(i => i.ToString(), i => Native.GetSysColor(i).ToString());
        public void Apply(Settings s, IReadOnlyDictionary<string, string> o)
        {
            var h = Tint.Parse(s.AccentHex).DarkenForWhiteText(4.5).ColorRef;
            Native.SetSysColors(3, Idx, new[] { h, 0x00FFFFFFu, h });
        }
        public void Restore(IReadOnlyDictionary<string, string> o) => Native.SetSysColors(3, Idx, Idx.Select(i => uint.Parse(o[i.ToString()])).ToArray());
    }
}
