using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace FrutigerAero
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; public int Width => Right - Left; public int Height => Bottom - Top; }

    public static class Native
    {
        // --- DWM: documented window attributes ------------------------------------------------------------------
        public const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20, DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWA_BORDER_COLOR = 34,
            DWMWA_CAPTION_COLOR = 35, DWMWA_TEXT_COLOR = 36, DWMWA_SYSTEMBACKDROP_TYPE = 38, DWMWA_CLOAKED = 14;
        public const uint DWMWA_COLOR_DEFAULT = 0xFFFFFFFF;
        public const int BackdropAuto = 0, BackdropNone = 1, BackdropMica = 2, BackdropAcrylic = 3, BackdropTabbed = 4;
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
        [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int v, int size);
        [StructLayout(LayoutKind.Sequential)] public struct MARGINS { public int L, R, T, B; }
        [DllImport("dwmapi.dll")] public static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);
        public static int SetDwm(IntPtr h, int attr, int v) => DwmSetWindowAttribute(h, attr, ref v, 4);
        public static int SetDwm(IntPtr h, int attr, uint v) => SetDwm(h, attr, unchecked((int)v));

        // --- System parameters and colours ----------------------------------------------------------------------
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool SpiPtr(uint a, uint p, IntPtr v, uint f);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool SpiGetInt(uint a, uint p, ref int v, uint f);
        [StructLayout(LayoutKind.Sequential)] struct ANIMATIONINFO { public int cbSize, iMinAnimate; }
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool SpiAnim(uint a, uint p, ref ANIMATIONINFO v, uint f);
        [StructLayout(LayoutKind.Sequential)] struct HIGHCONTRAST { public int cbSize, dwFlags; public IntPtr scheme; }
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)] static extern bool SpiHc(uint a, uint p, ref HIGHCONTRAST v, uint f);
        const uint PersistAndNotify = 3;
        public static bool SpiGetBool(uint get) { int v = 0; return SpiGetInt(get, 0, ref v, 0) && v != 0; }
        public static bool SpiSetBool(uint set, bool on) => SpiPtr(set, 0, new IntPtr(on ? 1 : 0), PersistAndNotify);
        public static bool GetMinMaxAnimation() { var a = new ANIMATIONINFO { cbSize = 8 }; return SpiAnim(0x48, 8, ref a, 0) && a.iMinAnimate != 0; }
        public static bool SetMinMaxAnimation(bool on) { var a = new ANIMATIONINFO { cbSize = 8, iMinAnimate = on ? 1 : 0 }; return SpiAnim(0x49, 8, ref a, PersistAndNotify); }
        public static bool IsHighContrast()
        {
            var h = new HIGHCONTRAST { cbSize = Marshal.SizeOf(typeof(HIGHCONTRAST)) };
            return SpiHc(0x42, (uint)h.cbSize, ref h, 0) && (h.dwFlags & 1) != 0;
        }
        public static void ReloadCursors() => SpiPtr(0x57, 0, IntPtr.Zero, 0);
        public static void SetScreenSaver(bool active, int seconds) { SpiPtr(0x0F, (uint)seconds, IntPtr.Zero, 0); SpiPtr(0x11, active ? 1u : 0u, IntPtr.Zero, 2); }
        [DllImport("user32.dll")] public static extern uint GetSysColor(int i);
        [DllImport("user32.dll")] public static extern bool SetSysColors(int n, int[] idx, uint[] rgb);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int pid);
        /// <summary>Passes on the right to come to the front, which Windows gives only to the program the user has just clicked.</summary>
        /// <summary>Sent along with our own request that programs announce their notification icons again, so that our programs do not take it for a restart of Explorer.</summary>
        public static readonly IntPtr OwnRequest = new IntPtr(0x4641);
        public static void PassFocusOn() => AllowSetForegroundWindow(-1);

        // --- Notifications --------------------------------------------------------------------------------------
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, string l, uint f, uint ms, out IntPtr r);
        [DllImport("user32.dll")] static extern bool SendNotifyMessageW(IntPtr h, uint m, IntPtr w, IntPtr l);
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int ev, uint flags, IntPtr a, IntPtr b);
        static readonly IntPtr Broadcast = new IntPtr(0xFFFF);
        public static void SettingChange(string area) => SendMessageTimeoutW(Broadcast, 0x1A, IntPtr.Zero, area, 0x0002 | 0x0008, 200, out _);
        public static void ThemeColorsChanged(uint argb) => SendNotifyMessageW(Broadcast, 0x320, new IntPtr(unchecked((int)argb)), new IntPtr(1));
        public static void IconsChanged() => SHChangeNotify(0x08000000, 0x1000, IntPtr.Zero, IntPtr.Zero);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHChangeNotify")] static extern void SHChangeNotifyPath(int ev, uint flags, string a, IntPtr b);
        public static void ItemChanged(string path) => SHChangeNotifyPath(0x2000, 0x0005, path, IntPtr.Zero);
        public static void ItemGone(string path) => SHChangeNotifyPath(0x4, 0x0005, path, IntPtr.Zero);
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s);
        /// <summary>False while something fills the screen, a presentation runs, or Windows is told to be quiet.</summary>
        public static bool MayDisturb => SHQueryUserNotificationState(out var s) != 0 || s == 5;

        // --- Windows --------------------------------------------------------------------------------------------
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr h, StringBuilder s, int n);
        public static string ClassOf(IntPtr h) { var s = new StringBuilder(128); GetClassNameW(h, s, 128); return s.ToString(); }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowExW(IntPtr parent, IntPtr after, string cls, string title);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    }

    // --- Desktop wallpaper (documented COM API) -----------------------------------------------------------------
    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItem
    {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        void GetParent(out IShellItem ppsi);
        void GetDisplayName(uint sigdn, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        void GetAttributes(uint mask, out uint attribs);
        void Compare(IShellItem psi, uint hint, out int order);
    }
    [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItemArray
    {
        void BindToHandler(IntPtr pbc, ref Guid bhid, ref Guid riid, out IntPtr ppv);
        void GetPropertyStore(int flags, ref Guid riid, out IntPtr ppv);
        void GetPropertyDescriptionList(IntPtr key, ref Guid riid, out IntPtr ppv);
        void GetAttributes(int flags, uint mask, out uint attribs);
        void GetCount(out uint n);
        void GetItemAt(uint i, out IShellItem item);
        void EnumItems(out IntPtr e);
    }
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] string file);
        [PreserveSig] int GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitor, [MarshalAs(UnmanagedType.LPWStr)] out string file);
        void GetMonitorDevicePathAt(uint i, [MarshalAs(UnmanagedType.LPWStr)] out string id);
        void GetMonitorDevicePathCount(out uint n);
        [PreserveSig] int GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitor, out RECT r);
        void SetBackgroundColor(uint c);
        void GetBackgroundColor(out uint c);
        void SetPosition(int p);
        void GetPosition(out int p);
        void SetSlideshow(IShellItemArray items);
        [PreserveSig] int GetSlideshow(out IShellItemArray items);
        void SetSlideshowOptions(int options, uint tickMs);
        [PreserveSig] int GetSlideshowOptions(out int options, out uint tickMs);
        void AdvanceSlideshow([MarshalAs(UnmanagedType.LPWStr)] string monitor, int direction);
        [PreserveSig] int GetStatus(out int state);
        void Enable(bool on);
    }
    public static class DesktopWallpaper
    {
        public static IDesktopWallpaper Create() =>
            (IDesktopWallpaper)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD")));
        [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, out IShellItem item);
        [DllImport("shell32.dll", PreserveSig = false)]
        static extern void SHCreateShellItemArrayFromShellItem(IShellItem item, ref Guid riid, out IShellItemArray arr);
        public static IShellItemArray FolderItems(string folder)
        {
            Guid ii = typeof(IShellItem).GUID, ia = typeof(IShellItemArray).GUID;
            SHCreateItemFromParsingName(folder, IntPtr.Zero, ref ii, out var item);
            SHCreateShellItemArrayFromShellItem(item, ref ia, out var arr);
            return arr;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern IntPtr ILCreateFromPathW(string path);
        [DllImport("shell32.dll")] static extern void ILFree(IntPtr pidl);
        [DllImport("shell32.dll", PreserveSig = false)] static extern void SHCreateShellItemArrayFromIDLists(uint n, IntPtr[] pidls, out IShellItemArray arr);
        public static IShellItemArray Items(string[] paths)
        {
            var p = new List<IntPtr>(); foreach (var x in paths) { var id = ILCreateFromPathW(x); if (id != IntPtr.Zero) p.Add(id); }
            try { SHCreateShellItemArrayFromIDLists((uint)p.Count, p.ToArray(), out var arr); return arr; } finally { foreach (var x in p) ILFree(x); }
        }
        public static List<string> Paths(IShellItemArray a)
        {
            var r = new List<string>(); a.GetCount(out var n);
            for (uint i = 0; i < n; i++) { a.GetItemAt(i, out var it); it.GetDisplayName(0x80058000, out var s); r.Add(s); }
            return r;
        }
    }
}
