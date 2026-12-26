using System; using System.IO; using System.Linq; using System.Diagnostics;
namespace AssetForge { static class Program { [STAThread] static int Main(string[] a) {
  var outDir = a[1]; var sw = Stopwatch.StartNew(); Directory.CreateDirectory(outDir);
  switch (a[0]) {
    case "walls": { int w = int.Parse(a[2]), h = int.Parse(a[3]); foreach (var n in Walls.Names.Where(n => a.Length < 5 || a.Skip(4).Contains(n))) { var t = sw.ElapsedMilliseconds; Walls.Render(n, w, h, Path.Combine(outDir, n + ".jpg")); Console.WriteLine($"{n}: {sw.ElapsedMilliseconds - t} ms"); } break; }
    case "icons": Icons.LoadFolder(Path.Combine(outDir, "Apps", "folder.ico")); foreach (var i in Icons.All) File.WriteAllBytes(Path.Combine(outDir, i.Key + ".ico"), Draw.IconFile(s => Draw.Raster(i.Value, s), Icons.Sizes)); Console.WriteLine(Icons.All.Count + " icons"); break;
    case "iconpng": { int s = int.Parse(a[2]); foreach (var i in Icons.All) File.WriteAllBytes(Path.Combine(outDir, i.Key + ".png"), Draw.Png(Draw.Raster(i.Value, s), s)); break; }
    case "sheet": Console.WriteLine(Sheet.Cut(a[2], outDir) + " program icons"); break;
    case "apps": foreach (var i in AppArt.All) File.WriteAllBytes(Path.Combine(outDir, i.Key + ".ico"), Draw.IconFile(s => Draw.Raster(i.Value, s), Icons.Sizes)); Console.WriteLine(AppArt.All.Count + " drawn program icons"); break;
    case "appsheet": File.WriteAllBytes(Path.Combine(outDir, "apps.png"), AppArt.Overview(9)); break;
    case "cursors": Pointers.Write(outDir, a.Length > 2); break;
    case "sounds": Synth.Write(outDir); break;
    case "installer": InstallerArt.Write(outDir); break;
    default: return 2; }
  return 0; } } }
