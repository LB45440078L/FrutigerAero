using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace FrutigerAero.Ui
{
    /// <summary>Icons and thumbnails exactly as Windows shows them, loaded off the UI thread through the documented shell interface.</summary>
    public static class ShellImage
    {
        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE s, int flags, out IntPtr hbm); }
        [StructLayout(LayoutKind.Sequential)] struct SIZE { public int W, H; }
        [StructLayout(LayoutKind.Sequential)] struct BITMAP { public int Type, W, H, WB; public short Planes, Bpp; public IntPtr Bits; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SHFILEINFO { public IntPtr hIcon; public int iIcon; public uint attr; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string name; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string type; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHCreateItemFromParsingName(string p, IntPtr bc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory f);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SHGetFileInfoW(string p, uint a, ref SHFILEINFO f, uint n, uint flags);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h); [DllImport("gdi32.dll")] static extern int GetObjectW(IntPtr h, int n, out BITMAP b); [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);

        static readonly BlockingCollection<Action> Queue = new BlockingCollection<Action>(new ConcurrentStack<Action>()); // newest first: what is on screen now matters most
        static ShellImage() { var t = new Thread(() => { foreach (var a in Queue.GetConsumingEnumerable()) try { a(); } catch (Exception e) when (e is COMException || e is IOException || e is ArgumentException || e is InvalidOperationException) { } }) { IsBackground = true, Name = "Shell images" }; t.SetApartmentState(ApartmentState.STA); t.Start(); }

        /// <summary>Loads in the background and calls back on the UI thread. The callback is skipped when there is no picture.</summary>
        public static void Load(string parsingName, int size, bool thumbnail, Action<ImageSource> done)
        {
            var d = Dispatcher.CurrentDispatcher; Queue.Add(() => { var i = Get(parsingName, size, thumbnail); if (i != null) d.BeginInvoke(DispatcherPriority.Background, new Action(() => done(i))); });
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHDefExtractIconW(string f, int i, uint fl, out IntPtr large, IntPtr small, uint size);
        static readonly Dictionary<string, ImageSource> Stock = new Dictionary<string, ImageSource>();
        /// <summary>One of the older icons that Windows still ships, read from where it is.</summary>
        public static ImageSource FromWindows(string library, int id, int size)
        {
            var key = library + id + "/" + size; if (Stock.TryGetValue(key, out var s)) return s; var win = Environment.GetFolderPath(Environment.SpecialFolder.Windows); var f = Path.Combine(win, "SystemResources", library + ".mun"); if (!File.Exists(f)) f = Path.Combine(win, "System32", library);
            if (SHDefExtractIconW(f, -id, 0, out var h, IntPtr.Zero, (uint)size) == 0 && h != IntPtr.Zero) try { s = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(h, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); } finally { DestroyIcon(h); } return Stock[key] = s;
        }
        /// <summary>Where the glossy program icons are, or null while they are switched off.</summary>
        public static ProductPaths Glossy;
        static readonly Dictionary<string, ImageSource> GlossyCache = new Dictionary<string, ImageSource>();
        /// <summary>The glossy icon of this theme, or null.</summary>
        public static ImageSource Themed(string icon, int size)
        {
            if (icon == null || Glossy == null) return null; var key = icon + size; lock (GlossyCache) { if (!GlossyCache.TryGetValue(key, out var i)) GlossyCache[key] = i = Art.Icon(Glossy.Icons, "Apps\\" + icon, size); return i; }
        }
        /// <summary>The icon of an installed program: ours when there is one, otherwise its own.</summary>
        public static void LoadApp(string appId, string target, int size, Action<ImageSource> done)
        {
            var own = Themed(AppIcons.Find(appId, target), size); if (own != null) { done(own); return; } var d = Dispatcher.CurrentDispatcher;
            Queue.Add(() => { var i = (target == null ? Themed(AppIcons.Find(appId, TargetOf(appId)), size) : null) ?? Get(@"shell:AppsFolder\" + appId, size, false); if (i != null) d.BeginInvoke(DispatcherPriority.Background, new Action(() => done(i))); });
        }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct KEY { public Guid F; public int P; }
        [ComImport, Guid("7e9fb0d3-919f-4307-ab2e-9b1860310c93"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem2
        {
            void A1(); void A2(); void A3(); void A4(); void A5(); void B1(); void B2(); void B3(); void B4(); void B5(); void B6(); void B7(); void B8(); void B9();
            [PreserveSig] int GetString(ref KEY k, [MarshalAs(UnmanagedType.LPWStr)] out string s);
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHCreateItemFromParsingName")] static extern int SHCreateItem2(string p, IntPtr bc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItem2 f);
        /// <summary>The program file behind an entry of the All apps list, or null.</summary>
        static string TargetOf(string appId)
        {
            var g = typeof(IShellItem2).GUID; if (SHCreateItem2(@"shell:AppsFolder\" + appId, IntPtr.Zero, ref g, out var i) != 0) return null;
            try { var k = new KEY { F = new Guid("B9B4B3FC-2B51-4A42-B5D8-324146AFCF25"), P = 2 }; return i.GetString(ref k, out var s) == 0 ? s : null; } finally { Marshal.ReleaseComObject(i); }
        }
        static ImageSource Get(string id, int size, bool thumbnail)
        {
            var g = typeof(IShellItemImageFactory).GUID; if (SHCreateItemFromParsingName(id, IntPtr.Zero, ref g, out var f) != 0) return null;
            try
            {
                if (f.GetImage(new SIZE { W = size, H = size }, thumbnail ? 0 : 4, out var h) != 0) return null; // 4 = icon only
                try
                {
                    if (GetObjectW(h, Marshal.SizeOf(typeof(BITMAP)), out var b) == 0 || b.Bpp != 32 || b.Bits == IntPtr.Zero) return null; int st = b.W * 4; var px = new byte[st * b.H];
                    for (int y = 0; y < b.H; y++) Marshal.Copy(b.Bits + (b.H - 1 - y) * st, px, y * st, st);
                    bool alpha = false; for (int i = 3; i < px.Length && !alpha; i += 4) alpha = px[i] != 0; // photographs come without an alpha channel
                    var s = BitmapSource.Create(b.W, b.H, 96, 96, alpha ? PixelFormats.Pbgra32 : PixelFormats.Bgr32, null, px, st); s.Freeze(); return s;
                }
                finally { DeleteObject(h); }
            }
            finally { Marshal.ReleaseComObject(f); }
        }

        static readonly Dictionary<string, ImageSource> ByType = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase); static readonly Dictionary<string, string> TypeNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>The icon for a kind of file. Only the extension is looked at, so this is quick and never touches the disk item.</summary>
        public static ImageSource ForType(string ext, bool folder)
        {
            if (folder && Glossy != null) return Themed("folder", 48); var key = folder ? "<folder>" : ext ?? ""; if (ByType.TryGetValue(key, out var i)) return i; Describe(key, ext, folder); return ByType[key];
        }
        public static string TypeName(string ext, bool folder) { var key = folder ? "<folder>" : ext ?? ""; if (!TypeNames.ContainsKey(key)) Describe(key, ext, folder); return TypeNames[key]; }
        static void Describe(string key, string ext, bool folder)
        {
            var f = new SHFILEINFO(); ImageSource r = null; SHGetFileInfoW(folder ? "folder" : "x" + ext, folder ? 0x10u : 0x80u, ref f, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), 0x100 | 0x400 | 0x10); // icon, type name, by attributes only
            if (f.hIcon != IntPtr.Zero) { r = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(f.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); r.Freeze(); DestroyIcon(f.hIcon); }
            ByType[key] = r; TypeNames[key] = string.IsNullOrEmpty(f.type) ? (folder ? "Folder" : "File") : f.type;
        }

        public static bool Open(string target, string args = "", string verb = null)
        {
            Native.PassFocusOn(); UserEnvironment.Refresh();
            try { Process.Start(new ProcessStartInfo(target, args) { UseShellExecute = true, Verb = verb ?? "" })?.Dispose(); return true; }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is FileNotFoundException) { MessageBox.Show("This could not be opened: " + e.Message, "Frutiger Aero", MessageBoxButton.OK, MessageBoxImage.Information); return false; }
        }
        /// <summary>Aero Explorer, while the user has it switched on; otherwise null and the File Explorer of Windows is used.</summary>
        public static string Explorer;
        public static void Use(ProductPaths p, Settings s) { Glossy = s.AppIcons ? p : null; var x = Path.Combine(p.Install, "AeroExplorer.exe"); Explorer = s.AeroExplorer && File.Exists(x) ? x : null; }
        /// <summary>Opens a folder, a place such as "shell:Personal", or a new window when there is no place.</summary>
        public static void Folder(string place = "") { Native.PassFocusOn(); Open(Explorer ?? "explorer.exe", place.Length == 0 ? "" : "\"" + place + "\""); }
        public static void Reveal(string path) { Native.PassFocusOn(); Open(Explorer ?? "explorer.exe", "/select,\"" + path + "\""); }
    }
}
