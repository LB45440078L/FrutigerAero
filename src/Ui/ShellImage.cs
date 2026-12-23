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
            var key = folder ? "<folder>" : ext ?? ""; if (ByType.TryGetValue(key, out var i)) return i; Describe(key, ext, folder); return ByType[key];
        }
        public static string TypeName(string ext, bool folder) { ForType(ext, folder); return TypeNames[folder ? "<folder>" : ext ?? ""]; }
        static void Describe(string key, string ext, bool folder)
        {
            var f = new SHFILEINFO(); ImageSource r = null; SHGetFileInfoW(folder ? "folder" : "x" + ext, folder ? 0x10u : 0x80u, ref f, (uint)Marshal.SizeOf(typeof(SHFILEINFO)), 0x100 | 0x400 | 0x10); // icon, type name, by attributes only
            if (f.hIcon != IntPtr.Zero) { r = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(f.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); r.Freeze(); DestroyIcon(f.hIcon); }
            ByType[key] = r; TypeNames[key] = string.IsNullOrEmpty(f.type) ? (folder ? "Folder" : "File") : f.type;
        }

        public static bool Open(string target, string args = "", string verb = null)
        {
            try { Process.Start(new ProcessStartInfo(target, args) { UseShellExecute = true, Verb = verb ?? "" })?.Dispose(); return true; }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is FileNotFoundException) { MessageBox.Show("This could not be opened: " + e.Message, "Frutiger Aero", MessageBoxButton.OK, MessageBoxImage.Information); return false; }
        }
        public static void Reveal(string path) => Open("explorer.exe", "/select,\"" + path + "\"");
    }
}
