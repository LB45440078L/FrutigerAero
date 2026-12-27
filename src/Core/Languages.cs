using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace FrutigerAero
{
    /// <summary>The keyboards of this user. They are read from where Windows notes them, and added and removed with the documented function of Windows, which also tells running programs.</summary>
    public static class Languages
    {
        [DllImport("input.dll", CharSet = CharSet.Unicode), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern bool InstallLayoutOrTip(string list, uint flags);
        [DllImport("shlwapi.dll", CharSet = CharSet.Unicode), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int SHLoadIndirectString(string source, StringBuilder text, int size, IntPtr reserved);
        public sealed class Keyboard { public int Language; public string Layout = "", Name = "", LanguageName = ""; public string Code => Language.ToString("x4") + ":" + Layout; }
        const string All1 = @"SYSTEM\CurrentControlSet\Control\Keyboard Layouts";

        public static string LanguageName(int id) { try { var c = CultureInfo.GetCultureInfo(id); return c.LCID == 0x1000 ? "" : c.DisplayName; } catch (ArgumentException) { return ""; } }
        public static string LayoutName(string id)
        {
            using (var k = Registry.LocalMachine.OpenSubKey(All1 + "\\" + id))
            {
                if (k == null) return ""; if (k.GetValue("Layout Display Name") is string s && s.StartsWith("@")) { var b = new StringBuilder(260); if (SHLoadIndirectString(s, b, b.Capacity, IntPtr.Zero) == 0 && b.Length > 0) return b.ToString(); }
                return k.GetValue("Layout Text") as string ?? "";
            }
        }
        /// <summary>From the two lists of Windows: the order of the keyboards, and which layout stands for each. "d001" and the like only number a second keyboard of one language.</summary>
        public static List<Keyboard> Read(IEnumerable<string> preload, Func<string, string> substitute)
        {
            var r = new List<Keyboard>(); foreach (var p in preload)
            {
                if (p == null || p.Length != 8 || !int.TryParse(p, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var n)) continue; var layout = (substitute(p) ?? p).ToLowerInvariant(); var k = new Keyboard { Language = n & 0xFFFF, Layout = layout }; if (r.All(x => x.Code != k.Code)) r.Add(k);
            }
            return r;
        }
        public static List<Keyboard> Installed()
        {
            using (var p = Registry.CurrentUser.OpenSubKey(@"Keyboard Layout\Preload")) using (var s = Registry.CurrentUser.OpenSubKey(@"Keyboard Layout\Substitutes"))
            {
                if (p == null) return new List<Keyboard>(); var l = Read(p.GetValueNames().Where(n => int.TryParse(n, out _)).OrderBy(int.Parse).Select(n => p.GetValue(n) as string), x => s?.GetValue(x) as string); foreach (var k in l) Name(k); return l;
            }
        }
        static void Name(Keyboard k) { k.Name = LayoutName(k.Layout); if (k.Name.Length == 0) k.Name = "Input method"; k.LanguageName = LanguageName(k.Language); if (k.LanguageName.Length == 0) k.LanguageName = k.Name; }
        /// <summary>Every layout that comes with Windows, under the language it was made for.</summary>
        public static List<Keyboard> Available()
        {
            var r = new List<Keyboard>(); using (var k = Registry.LocalMachine.OpenSubKey(All1)) foreach (var id in k?.GetSubKeyNames() ?? new string[0])
                { if (id.Length != 8 || !int.TryParse(id, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var n) || id[0] == 'e' || id[0] == 'E') continue; var x = new Keyboard { Language = n & 0xFFFF, Layout = id.ToLowerInvariant() }; Name(x); if (LanguageName(x.Language).Length > 0) r.Add(x); }
            return r.OrderBy(x => x.LanguageName, StringComparer.CurrentCulture).ThenBy(x => x.Name, StringComparer.CurrentCulture).ToList();
        }
        public static bool Add(Keyboard k) { try { return InstallLayoutOrTip(k.Code, 0); } catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { return false; } }
        /// <summary>The last keyboard always stays.</summary>
        public static bool Remove(Keyboard k) { if (Installed().Count < 2) return false; try { return InstallLayoutOrTip(k.Code, 1); } catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException) { return false; } }
    }

    /// <summary>Which programs may show notifications: the same per-user values that the Settings app writes.</summary>
    public static class NoticeRules
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings", Push = @"Software\Microsoft\Windows\CurrentVersion\PushNotifications"; public sealed class Rule { public string Id = "", Name = ""; public bool On; }
        public static bool All { get { using (var k = Registry.CurrentUser.OpenSubKey(Push)) return !(k?.GetValue("ToastEnabled") is int i) || i != 0; } set { using (var k = Registry.CurrentUser.CreateSubKey(Push)) if (value) k.DeleteValue("ToastEnabled", false); else k.SetValue("ToastEnabled", 0, RegistryValueKind.DWord); } }
        public static void Set(string id, bool on) { using (var k = Registry.CurrentUser.CreateSubKey(Key + "\\" + id)) if (on) k.DeleteValue("Enabled", false); else k.SetValue("Enabled", 0, RegistryValueKind.DWord); }
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenSCManagerW(string machine, string db, uint access); [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr OpenServiceW(IntPtr m, string name, uint access); [DllImport("advapi32.dll")] static extern bool CloseServiceHandle(IntPtr h); [DllImport("advapi32.dll")] static extern bool QueryServiceStatusEx(IntPtr s, int level, int[] status, int size, out int need); [DllImport("kernel32.dll")] static extern bool ProcessIdToSessionId(int process, out int session);
        static int Process(string service) { var m = OpenSCManagerW(null, null, 1); if (m == IntPtr.Zero) return 0; try { var s = OpenServiceW(m, service, 4); if (s == IntPtr.Zero) return 0; try { var i = new int[9]; return QueryServiceStatusEx(s, 0, i, 36, out _) ? i[7] : 0; } finally { CloseServiceHandle(s); } } finally { CloseServiceHandle(m); } }
        /// <summary>
        /// Windows reads these rules when its notification service of this user starts; until then a program that was off stays off. Every user may start their own
        /// copy of that service again, without administrator rights. False when that did not work: the rules then count from the next sign-in.
        /// </summary>
        public static bool Refresh()
        {
            ProcessIdToSessionId(System.Diagnostics.Process.GetCurrentProcess().Id, out int own); ServiceController mine = null; foreach (var s in ServiceController.GetServices()) { if (mine == null && s.ServiceName.StartsWith("WpnUserService_", StringComparison.OrdinalIgnoreCase) && Process(s.ServiceName) is int p && p != 0 && ProcessIdToSessionId(p, out int its) && its == own) mine = s; else s.Dispose(); } if (mine == null) return false;
            using (mine)
            {
                try { if (mine.DependentServices.Any(d => d.Status != ServiceControllerStatus.Stopped)) return false; mine.Stop(); mine.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(15)); } catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception || e is System.ServiceProcess.TimeoutException) { }
                for (int i = 0; i < 10; i++) try { mine.Refresh(); if (mine.Status == ServiceControllerStatus.Running) return i > 0; if (mine.Status == ServiceControllerStatus.Stopped) mine.Start(); mine.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(5)); return true; } catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception || e is System.ServiceProcess.TimeoutException) { Thread.Sleep(500); }
                return false;
            }
        }
        static int _asked; static readonly object One = new object();
        /// <summary>The same a moment later, once for several changes in a row. The program does not end before the service runs again.</summary>
        public static void RefreshSoon(Action<bool> done) { int n = Interlocked.Increment(ref _asked); new Thread(() => { Thread.Sleep(900); if (n != Volatile.Read(ref _asked)) return; bool ok; lock (One) ok = Refresh(); done(ok); }) { IsBackground = false, Name = "Notification service" }.Start(); }
        /// <summary>Older programs have a path as their id, which the registry keeps as keys inside keys.</summary>
        static IEnumerable<string> Ids(RegistryKey k, string at)
        {
            if (k == null) yield break; foreach (var n in k.GetSubKeyNames()) using (var s = k.OpenSubKey(n)) { if (s == null) continue; if (s.ValueCount > 0 || s.SubKeyCount == 0) yield return at + n; foreach (var x in Ids(s, at + n + "\\")) yield return x; }
        }
        /// <param name="names">Names of the installed programs by their id.</param>
        public static List<Rule> List(IDictionary<string, string> names)
        {
            var r = new List<Rule>(); using (var k = Registry.CurrentUser.OpenSubKey(Key)) foreach (var id in Ids(k, "")) using (var s = k.OpenSubKey(id))
                { var name = names.TryGetValue(id, out var n) ? n : Registry.GetValue(@"HKEY_CLASSES_ROOT\AppUserModelId\" + id, "DisplayName", null) as string; if (string.IsNullOrWhiteSpace(name) || name.StartsWith("@") || name.StartsWith("ms-resource")) name = Plain(id); if (name != null) r.Add(new Rule { Id = id, Name = name, On = !(s?.GetValue("Enabled") is int i) || i != 0 }); }
            return r.OrderBy(x => x.Name, StringComparer.CurrentCulture).ToList();
        }
        /// <summary>"Windows.SystemToast.SecurityAndMaintenance" becomes "Security and maintenance". Null for a program that is gone and left no name.</summary>
        public static string Plain(string id)
        {
            const string own = "Windows.SystemToast."; if (!id.StartsWith(own, StringComparison.OrdinalIgnoreCase)) return null; var b = new StringBuilder(); foreach (var c in id.Substring(own.Length).Replace('.', ' ')) { if (char.IsUpper(c) && b.Length > 0 && b[b.Length - 1] != ' ' && !char.IsUpper(b[b.Length - 1])) b.Append(' '); b.Append(b.Length == 0 ? char.ToUpperInvariant(c) : char.ToLowerInvariant(c)); } return b.ToString();
        }
    }
}
