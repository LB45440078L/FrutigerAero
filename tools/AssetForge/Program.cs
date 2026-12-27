using System; using System.IO; using System.Linq; using System.Diagnostics;
namespace AssetForge { static class Program {
  /// <summary>"2/4" as third word: only the second quarter, so that several processes can share the work.</summary>
  static System.Collections.Generic.IEnumerable<System.Collections.Generic.KeyValuePair<string, T>> Part<T>(System.Collections.Generic.Dictionary<string, T> all, string[] a) { if (a.Length < 3) return all; var p = a[2].Split('/').Select(int.Parse).ToArray(); return all.OrderBy(x => x.Key, StringComparer.Ordinal).Where((x, i) => i % p[1] == p[0] - 1); }
  [STAThread] static int Main(string[] a) {
  var outDir = a[1]; var sw = Stopwatch.StartNew(); Directory.CreateDirectory(outDir);
  switch (a[0]) {
    case "walls": { int w = int.Parse(a[2]), h = int.Parse(a[3]); foreach (var n in Walls.Names.Where(n => a.Length < 5 || a.Skip(4).Contains(n))) { var t = sw.ElapsedMilliseconds; Walls.Render(n, w, h, Path.Combine(outDir, n + ".jpg")); Console.WriteLine($"{n}: {sw.ElapsedMilliseconds - t} ms"); } break; }
    case "icons": foreach (var i in Part(Icons.All, a)) File.WriteAllBytes(Path.Combine(outDir, i.Key + ".ico"), Draw.IconFile(s => Draw.Raster(i.Value, s), Icons.Sizes)); Console.WriteLine(Icons.All.Count + " icons"); break;
    case "iconpng": { int s = int.Parse(a[2]); foreach (var i in Icons.All) File.WriteAllBytes(Path.Combine(outDir, i.Key + ".png"), Draw.Png(Draw.Raster(i.Value, s), s)); break; }
    case "apps": foreach (var i in Part(AppArt.All, a)) File.WriteAllBytes(Path.Combine(outDir, i.Key + ".ico"), Draw.IconFile(s => Draw.Raster(i.Value, s), Icons.Sizes)); Console.WriteLine(AppArt.All.Count + " drawn program icons"); break;
    case "try": Trial.Sheet(outDir, a.Skip(2).ToArray()); break;
    case "rows": Trial.Rows(outDir, a.Skip(2).ToArray()); break;
    case "large": Trial.Large(outDir, a.Skip(2).ToArray()); break;
    case "cursors": Pointers.Write(outDir, a.Length > 2); break;
    case "sounds": Synth.Write(outDir); break;
    case "installer": InstallerArt.Write(outDir); break;
    default: return 2; }
  return 0; } } }
