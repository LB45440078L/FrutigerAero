using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FrutigerAero;

namespace AeroTaskbar
{
    sealed class OpenWindow { public IntPtr Handle; public string Title, AppId, Exe; }
    sealed class App { public string Id, Name, Target; }

    /// <summary>Open windows and installed programs, through documented calls only.</summary>
    static class Desk
    {
        delegate bool EnumProc(IntPtr h, IntPtr p); [StructLayout(LayoutKind.Sequential, Pack = 4)] struct KEY { public Guid F; public int P; } [StructLayout(LayoutKind.Sequential)] struct VARIANT { public short Type, R1, R2, R3; public IntPtr A, B; }
        [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IPropertyStore { void GetCount(out int n); void GetAt(int i, out KEY k); [PreserveSig] int GetValue(ref KEY k, out VARIANT v); void SetValue(ref KEY k, ref VARIANT v); void Commit(); }
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IPropertyStore s); [DllImport("ole32.dll")] static extern int PropVariantClear(ref VARIANT v);
        [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l); [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h); [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr h); [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowTextW(IntPtr h, StringBuilder s, int n); [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr h, int c); [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow(); [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h, int f);
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h); [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr h, int c); [DllImport("user32.dll")] static extern bool PostMessageW(IntPtr h, int m, IntPtr w, IntPtr l); [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h, int m, IntPtr w, IntPtr l, int f, int ms, out IntPtr r); [DllImport("user32.dll")] static extern IntPtr GetClassLongPtrW(IntPtr h, int i); [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr h);
        [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint a, bool i, uint pid); [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr h, uint f, StringBuilder s, ref uint n); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr p, ref uint n, StringBuilder s);
        static readonly KEY AppIdKey = new KEY { F = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), P = 5 }; static readonly int Me = Process.GetCurrentProcess().Id;

        static readonly Dictionary<IntPtr, OpenWindow> Known = new Dictionary<IntPtr, OpenWindow>();
        /// <summary>The windows a taskbar shows: visible, on this virtual desktop, and not a tool or helper window.</summary>
        public static List<OpenWindow> Windows()
        {
            var l = new List<OpenWindow>(); EnumWindows((h, p) =>
            {
                if (!IsWindowVisible(h)) return true; int ex = GetWindowLongW(h, -20); bool forced = (ex & 0x40000) != 0; if (!forced && ((ex & 0x80) != 0 || (ex & 0x08000000) != 0 || GetWindow(h, 4) != IntPtr.Zero)) return true;
                if (Native.DwmGetWindowAttribute(h, 14, out var cloak, 4) == 0 && cloak != 0) return true; Native.GetWindowThreadProcessId(h, out var pid); if (pid == Me) return true;
                var t = new StringBuilder(300); if (GetWindowTextW(h, t, 300) == 0) return true; var c = Native.ClassOf(h); if (c == "Progman" || c == "Shell_TrayWnd" || c == "Windows.UI.Core.CoreWindow") return true;
                if (!Known.TryGetValue(h, out var k)) { k = new OpenWindow { Handle = h, Exe = Exe(pid) }; k.AppId = AppId(h, pid); Known[h] = k; }
                k.Title = t.ToString(); l.Add(k); return true;
            }, IntPtr.Zero);
            foreach (var dead in Known.Keys.Where(h => !IsWindow(h)).ToList()) Known.Remove(dead); return l;
        }
        static string Exe(uint pid) { var p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return null; try { var s = new StringBuilder(1024); uint n = 1024; return QueryFullProcessImageNameW(p, 0, s, ref n) ? s.ToString() : null; } finally { CloseHandle(p); } }
        static string AppId(IntPtr h, uint pid)
        {
            var iid = typeof(IPropertyStore).GUID; if (SHGetPropertyStoreForWindow(h, ref iid, out var st) == 0) try { var k = AppIdKey; if (st.GetValue(ref k, out var v) == 0) try { if (v.Type == 31 && v.A != IntPtr.Zero) { var s = Marshal.PtrToStringUni(v.A); if (s.Length > 0) return s; } } finally { PropVariantClear(ref v); } } finally { Marshal.ReleaseComObject(st); }
            var p = OpenProcess(0x1000, false, pid); if (p == IntPtr.Zero) return null; try { uint n = 512; var s = new StringBuilder(512); return GetApplicationUserModelId(p, ref n, s) == 0 ? s.ToString() : null; } finally { CloseHandle(p); }
        }
        public static IntPtr Active() { var h = GetForegroundWindow(); return h == IntPtr.Zero ? h : GetAncestor(h, 3); }
        public static void Activate(IntPtr h) { if (IsIconic(h)) ShowWindowAsync(h, 9); var p = GetLastActivePopup(h); SetForegroundWindow(p == IntPtr.Zero || !IsWindowVisible(p) ? h : p); }
        public static void Minimize(IntPtr h) => ShowWindowAsync(h, 6);
        public static void Close(IntPtr h) => PostMessageW(h, 0x112, new IntPtr(0xF060), IntPtr.Zero); // the same request as the X button, so programs can still ask about unsaved work
        public static ImageSource Icon(IntPtr h)
        {
            var i = IntPtr.Zero; foreach (var kind in new[] { 1, 2, 0 }) { SendMessageTimeoutW(h, 0x7F, new IntPtr(kind), IntPtr.Zero, 2, 80, out i); if (i != IntPtr.Zero) break; } if (i == IntPtr.Zero) i = GetClassLongPtrW(h, -14); if (i == IntPtr.Zero) i = GetClassLongPtrW(h, -34);
            if (i != IntPtr.Zero) try { var s = Imaging.CreateBitmapSourceFromHIcon(i, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); s.Freeze(); return s; } catch (COMException) { } return null;
        }

        /// <summary>Everything in the All apps list, with the program file behind each entry. Takes a moment, so it runs in the background.</summary>
        public static List<App> Installed()
        {
            var r = new List<App>(); dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic items = shell.NameSpace("shell:AppsFolder").Items();
            foreach (dynamic i in items) { string t = null; try { t = i.ExtendedProperty("System.Link.TargetParsingPath") as string; } catch (COMException) { } r.Add(new App { Id = i.Path, Name = i.Name, Target = t }); } return r;
        }

        /// <summary>The program a window belongs to: by identity, by program file, and last by a shared icon, which covers programs whose windows come from a helper process.</summary>
        public static string KeyOf(OpenWindow t, List<App> apps, List<string> order)
        {
            var pinned = new HashSet<string>(order, StringComparer.OrdinalIgnoreCase); // Windows is not consistent about capitals here
            if (t.AppId != null && (pinned.Contains(t.AppId) || apps.Any(a => a.Id.Equals(t.AppId, StringComparison.OrdinalIgnoreCase)))) return t.AppId;
            if (t.AppId == null && t.Exe != null) { var m = apps.Where(a => t.Exe.Equals(a.Target, StringComparison.OrdinalIgnoreCase)).OrderByDescending(a => pinned.Contains(a.Id)).FirstOrDefault(); if (m != null) return m.Id; }
            var icon = AppIcons.Find(t.AppId, t.Exe); if (icon != null && icon != "folder" && icon != "terminal") { var m = apps.Where(a => AppIcons.Find(a.Id, a.Target) == icon).OrderByDescending(a => pinned.Contains(a.Id)).FirstOrDefault(); if (m != null) return m.Id; }
            return t.AppId ?? t.Exe ?? t.Handle.ToString();
        }
    }
}
