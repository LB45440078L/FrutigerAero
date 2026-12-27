using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Automation;
using FrutigerAero;

namespace AeroTaskbar
{
    /// <summary>
    /// The taskbar of Windows. It keeps running underneath, fully transparent, and still does the real work: the clock, network,
    /// sound and hidden-icon panels are opened by pressing its own buttons through UI Automation. Explorer is not modified.
    /// </summary>
    static class WindowsBar
    {
        const string Mark = "FrutigerAero.Taskbar"; const int ExStyle = -20, Layered = 0x80000, ClickThrough = 0x20;
        [DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i); [DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h, int i, int v); [DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint key, byte alpha, uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool SetPropW(IntPtr h, string n, IntPtr v); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetPropW(IntPtr h, string n); [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr RemovePropW(IntPtr h, string n);
        [DllImport("user32.dll")] static extern bool RedrawWindow(IntPtr h, IntPtr r, IntPtr rgn, uint f); [DllImport("user32.dll")] static extern IntPtr SendMessageTimeoutW(IntPtr h, int m, IntPtr w, IntPtr l, int f, int ms, out IntPtr r);
        [StructLayout(LayoutKind.Sequential)] struct APPBAR { public int Size; public IntPtr Window; public int Message, Edge; public RECT Rect; public IntPtr Param; } [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(int m, ref APPBAR d);

        public static IntPtr Handle => Native.FindWindowExW(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null);
        public static bool AutoHide { get { var d = new APPBAR { Size = Marshal.SizeOf(typeof(APPBAR)) }; return ((int)SHAppBarMessage(4, ref d) & 1) != 0; } }

        public static bool Hide()
        {
            var h = Handle; if (h == IntPtr.Zero) return false; int ex = GetWindowLongW(h, ExStyle);
            if (GetPropW(h, Mark) == IntPtr.Zero) SetPropW(h, Mark, new IntPtr(1 + ((ex & Layered) != 0 ? 1 : 0))); // remembers whether it was layered before
            if ((ex & (Layered | ClickThrough)) != (Layered | ClickThrough)) SetWindowLongW(h, ExStyle, ex | Layered | ClickThrough); return SetLayeredWindowAttributes(h, 0, 0, 2);
        }
        public static void Show()
        {
            for (var h = Handle; h != IntPtr.Zero; h = Native.FindWindowExW(IntPtr.Zero, h, "Shell_TrayWnd", null))
            {
                var m = GetPropW(h, Mark).ToInt32(); if (m == 0) continue; SetLayeredWindowAttributes(h, 0, 255, 2); int ex = GetWindowLongW(h, ExStyle) & ~ClickThrough; SetWindowLongW(h, ExStyle, m == 1 ? ex & ~Layered : ex); RemovePropW(h, Mark); RedrawWindow(h, IntPtr.Zero, IntPtr.Zero, 0x1 | 0x80 | 0x100);
            }
        }

        // --- the guard: a second, tiny process ------------------------------------------------------------------------
        /// <summary>Waits for the Aero taskbar to end, for whatever reason, and makes the Windows taskbar visible again. Also ends a taskbar that has stopped responding.</summary>
        public static int Guard(int pid)
        {
            try
            {
                using (var p = Process.GetProcessById(pid)) for (int silent = 0; !p.WaitForExit(5000);)
                    {
                        var w = Native.FindWindowExW(IntPtr.Zero, IntPtr.Zero, null, Bar.WindowTitle); bool ok = w == IntPtr.Zero || SendMessageTimeoutW(w, 0, IntPtr.Zero, IntPtr.Zero, 2, 4000, out _) != IntPtr.Zero;
                        if (ok) silent = 0; else if (++silent >= 2) { p.Kill(); p.WaitForExit(3000); break; }
                    }
            }
            catch (ArgumentException) { } catch (System.ComponentModel.Win32Exception) { }
            Show(); return 0;
        }
        public static Process StartGuard() => Process.Start(new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location, "/guard " + Process.GetCurrentProcess().Id) { UseShellExecute = false, CreateNoWindow = true });

        // --- reading and pressing its buttons ---------------------------------------------------------------------------
        public sealed class Item { public string Id, Class, Name; public System.Windows.Rect Box; public AutomationElement Element; }
        public static List<Item> Read()
        {
            var r = new List<Item>(); var h = Handle; if (h == IntPtr.Zero) return r;
            try
            {
                var q = new CacheRequest(); foreach (var p in new[] { AutomationElement.AutomationIdProperty, AutomationElement.ClassNameProperty, AutomationElement.NameProperty, AutomationElement.BoundingRectangleProperty }) q.Add(p);
                using (q.Activate()) foreach (AutomationElement e in AutomationElement.FromHandle(h).FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button)))
                        r.Add(new Item { Id = e.Cached.AutomationId ?? "", Class = e.Cached.ClassName ?? "", Name = e.Cached.Name ?? "", Box = e.Cached.BoundingRectangle, Element = e });
            }
            catch (Exception e) when (e is ElementNotAvailableException || e is COMException || e is TimeoutException || e is InvalidOperationException) { }
            return r;
        }
        public const string AppPrefix = "Appid: ";
        /// <summary>Program identities in the order of the Windows taskbar, so that Windows+1 to 9 match what is shown.</summary>
        public static List<string> Apps() => Read().Where(i => i.Id.StartsWith(AppPrefix, StringComparison.Ordinal)).Select(i => i.Id.Substring(AppPrefix.Length)).ToList();

        /// <summary>Does the taskbar of Windows keep this program when it is closed? Its shortcuts lie in a folder, and apps from the Store are named in the list beside it. Both are only read.</summary>
        public static bool Pinned(string id, string name)
        {
            try
            {
                var d = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"); if (System.IO.Directory.Exists(d) && System.IO.Directory.GetFiles(d, "*.lnk").Any(f => System.IO.Path.GetFileNameWithoutExtension(f).Equals(name, StringComparison.CurrentCultureIgnoreCase))) return true;
                return Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband", "Favorites", null) is byte[] b && (System.Text.Encoding.Unicode.GetString(b).IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0 || b.Length > 1 && System.Text.Encoding.Unicode.GetString(b, 1, b.Length - 1).IndexOf(id, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            catch (Exception e) when (e is System.IO.IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException) { return false; }
        }

        public enum Part { Hidden, Quick, Clock }
        /// <summary>Opens a panel of Windows itself. Falls back to its keyboard shortcut.</summary>
        public static void Press(Part part) => Task.Run(() =>
        {
            var tray = Read().Where(i => i.Class.StartsWith("SystemTray.", StringComparison.Ordinal) && i.Class != "SystemTray.ShowDesktopButton").OrderBy(i => i.Box.X).ToList(); Item x = null;
            if (tray.Count > 0) x = part == Part.Clock ? tray.LastOrDefault(i => i.Class == "SystemTray.OmniButton") : part == Part.Hidden ? tray.FirstOrDefault(i => i.Class == "SystemTray.NormalButton") : tray.FirstOrDefault(i => i.Class == "SystemTray.OmniButtonCenter" || i.Class == "SystemTray.AccentButton") ?? tray.FirstOrDefault(i => i.Class == "SystemTray.OmniButton");
            try { if (x != null && x.Element.TryGetCurrentPattern(InvokePattern.Pattern, out var inv)) { ((InvokePattern)inv).Invoke(); return; } } catch (Exception e) when (e is ElementNotAvailableException || e is COMException || e is InvalidOperationException) { }
            if (part == Part.Hidden) Keys.Send(0x5B, 0x42); else Keys.Send(0x5B, part == Part.Clock ? (byte)0x4E : (byte)0x41);
        });
    }

    static class Keys
    {
        [DllImport("user32.dll")] static extern void keybd_event(byte k, byte scan, uint f, UIntPtr x); [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int k);
        /// <summary>Held down now, or pressed since the last time this was asked.</summary>
        public static bool Recent(int k) => GetAsyncKeyState(k) != 0;
        /// <summary>Presses a key combination, held long enough to be recognised as one.</summary>
        public static void Send(params byte[] keys) { foreach (var k in keys) { keybd_event(k, 0, 0, UIntPtr.Zero); Thread.Sleep(25); } foreach (var k in keys.Reverse()) keybd_event(k, 0, 2, UIntPtr.Zero); }
    }
}
