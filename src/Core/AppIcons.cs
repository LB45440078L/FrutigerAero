using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Text;

namespace FrutigerAero
{
    /// <summary>Decides which program gets which glossy icon. Only looks at names; it opens nothing.</summary>
    public static class AppIcons
    {
        // icon file, beginnings of application identities, program file names
        static readonly Tuple<string, string[], string[]>[] Rules =
        {
            R("folder", "Microsoft.Windows.Explorer", "explorer.exe"), R("store", "Microsoft.WindowsStore_", ""),
            R("mail", "Microsoft.OutlookForWindows_|microsoft.windowscommunicationsapps_|Microsoft.Office.OUTLOOK.EXE", "olk.exe|outlook.exe|thunderbird.exe"),
            R("terminal", "Microsoft.WindowsTerminal", "windowsterminal.exe|wt.exe|cmd.exe|powershell.exe|pwsh.exe"), R("solidworks", "SolidWorks", "sldworks.exe"),
            R("matlab", "Mathworks.MATLAB", "matlab.exe"), R("vlc", "VideoLAN.VLC", "vlc.exe"), R("vivaldi", "Vivaldi", "vivaldi.exe"), R("edge", "MSEdge", "msedge.exe"),
            R("discord", "com.squirrel.Discord.", "discord.exe"), R("photoshop", "", "photoshop.exe"), R("telegram", "Telegram.TelegramDesktop", "telegram.exe"), R("vscode", "Microsoft.VisualStudioCode", "code.exe"),
            R("autocad", "", "acad.exe"), R("inventor", "", "inventor.exe"), R("creo", "PTC.Creo_Parametric", "parametric.exe|xtop.exe"), R("steam", "Valve.Steam", "steam.exe|steamwebhelper.exe"),
            R("spotify", "SpotifyAB.SpotifyMusic_|Spotify", "spotify.exe"), R("chrome", "Chrome", "chrome.exe"), R("firefox", "Mozilla.Firefox_", "firefox.exe"), R("blender", "BlenderFoundation.Blender", "blender.exe|blender-launcher.exe"),
            R("excel", "Microsoft.Office.EXCEL.EXE", "excel.exe"), R("word", "Microsoft.Office.WINWORD.EXE", "winword.exe"), R("powerpoint", "Microsoft.Office.POWERPNT.EXE", "powerpnt.exe"),
            R("sevenzip", "", "7zfm.exe"), R("obs", "", "obs64.exe|obs32.exe"), R("notepad", "Microsoft.WindowsNotepad_", "notepad.exe"), R("calculator", "Microsoft.WindowsCalculator_", "calculatorapp.exe|calc.exe"), R("paint", "Microsoft.Paint_", "mspaint.exe"),
        };
        static Tuple<string, string[], string[]> R(string icon, string ids, string exes) => Tuple.Create(icon, Split(ids), Split(exes));
        static string[] Split(string s) => s.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
        public static IEnumerable<string> Names => Rules.Select(r => r.Item1).Concat(new[] { "start" });

        /// <summary>The icon for a program, or null when there is none and it keeps its own.</summary>
        public static string Find(string appId, string exe = null)
        {
            var id = appId ?? "";
            if (id.IndexOf("_crx_", StringComparison.OrdinalIgnoreCase) >= 0) return null; // a web page installed as an app has its own icon
            if (id.Length > 0 && id.IndexOf('\\') < 0) foreach (var r in Rules) if (r.Item2.Any(x => id.StartsWith(x, StringComparison.OrdinalIgnoreCase))) return r.Item1;
            if (id.IndexOf('\\') >= 0) return FromFile(id); var f = FromFile(exe);
            return f == "folder" && id.Length > 0 ? null : f; // many things that are not folders are opened by explorer.exe
        }
        static string FromFile(string path)
        {
            if (string.IsNullOrEmpty(path)) return null; var n = path.Substring(path.LastIndexOfAny(new[] { '\\', '/' }) + 1);
            return Rules.FirstOrDefault(r => r.Item3.Contains(n, StringComparer.OrdinalIgnoreCase))?.Item1;
        }
        public static string FileOf(ProductPaths p, string icon) => Path.Combine(p.Icons, "Apps", icon + ".ico");

        /// <summary>For a shortcut. Launchers such as cmd.exe often start something else, so a shortcut that brings its own picture keeps it.</summary>
        public static string ForShortcut(string target, string arguments, string iconFile)
        {
            var icon = Find(null, target); if (icon == null) return null;
            if (icon == "folder" || icon == "terminal")
            {
                if (!string.IsNullOrEmpty(iconFile)) { var f = Environment.ExpandEnvironmentVariables(iconFile); if (!string.Equals(Path.GetFileName(f), Path.GetFileName(target), StringComparison.OrdinalIgnoreCase)) return null; }
                if (icon == "folder" && !string.IsNullOrEmpty(arguments)) return null;
            }
            return icon;
        }
    }

    /// <summary>One .lnk file, through the documented shell interface.</summary>
    public sealed class ShellLink : IDisposable
    {
        [ComImport, Guid("000214F9-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int n, IntPtr fd, uint flags); void GetIDList(out IntPtr p); void SetIDList(IntPtr p);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, uint r); void Resolve(IntPtr h, uint f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
        }
        readonly object _o = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("00021401-0000-0000-C000-000000000046"))); readonly string _file;
        public string Target, Arguments, IconFile; public int IconIndex;
        public ShellLink(string file, bool create = false)
        {
            _file = file; if (create) return; ((System.Runtime.InteropServices.ComTypes.IPersistFile)_o).Load(file, 0); var l = (IShellLinkW)_o; var s = new StringBuilder(2048);
            l.GetPath(s, s.Capacity, IntPtr.Zero, 4); Target = s.ToString(); s.Clear(); l.GetArguments(s, s.Capacity); Arguments = s.ToString(); s.Clear(); l.GetIconLocation(s, s.Capacity, out IconIndex); IconFile = s.ToString();
        }
        public void SetTarget(string path, string args) { var l = (IShellLinkW)_o; l.SetPath(path); l.SetArguments(args ?? ""); }
        public void SetIcon(string file, int index) { ((IShellLinkW)_o).SetIconLocation(file, index); }
        public void Save() => ((System.Runtime.InteropServices.ComTypes.IPersistFile)_o).Save(_file, true);
        public void Dispose() => Marshal.FinalReleaseComObject(_o);
    }

    [DataContract] public sealed class ShortcutBackup { [DataMember] public string Path, Original, Written; [DataMember] public long Time; }

    /// <summary>
    /// Gives this user's own shortcuts the glossy icons. The complete original file is kept, so restoring is exact to the byte.
    /// Shortcuts shared by all users are not touched here: see <see cref="SharedIcons"/>.
    /// </summary>
    public sealed class ShortcutIcons
    {
        readonly ProductPaths _p; readonly Log _log; readonly string[] _roots; static readonly object Gate = new object();
        public ShortcutIcons(ProductPaths p, Log log, string[] roots = null) { _p = p; _log = log; _roots = roots ?? Roots(); }
        public static string[] Roots() => new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"),
        };
        public string StoreFile => Path.Combine(_p.BackupDir, "shortcuts.json");
        List<ShortcutBackup> Load() => Json.Load<List<ShortcutBackup>>(StoreFile) ?? new List<ShortcutBackup>();
        static string Read(string f) => Convert.ToBase64String(File.ReadAllBytes(f));

        internal static IEnumerable<string> Links(string root)
        {
            // Own walk: one unreadable folder must not end the whole search, and links to other places are not followed.
            var todo = new Stack<string>(); if (Directory.Exists(root)) todo.Push(root);
            while (todo.Count > 0)
            {
                string[] files, dirs; var d = todo.Pop(); try { files = Directory.GetFiles(d, "*.lnk"); dirs = Directory.GetDirectories(d); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { continue; }
                foreach (var f in files) yield return f; foreach (var s in dirs) { FileAttributes a; try { a = File.GetAttributes(s); } catch (IOException) { continue; } if ((a & FileAttributes.ReparsePoint) == 0) todo.Push(s); }
            }
        }
        static bool Expected(Exception e) => e is IOException || e is UnauthorizedAccessException || e is COMException || e is ArgumentException;
        bool Ours(string icon) => !string.IsNullOrEmpty(icon) && icon.StartsWith(Path.Combine(_p.Icons, "Apps"), StringComparison.OrdinalIgnoreCase);

        /// <returns>How many shortcuts were changed this time.</returns>
        public int Apply()
        {
            lock (Gate)
            {
                var store = Load(); var known = store.ToDictionary(x => x.Path, StringComparer.OrdinalIgnoreCase); int n = 0;
                foreach (var f in _roots.SelectMany(Links).Distinct(StringComparer.OrdinalIgnoreCase))
                    try
                    {
                        string icon, before; using (var l = new ShellLink(f)) { icon = Ours(l.IconFile) ? null : AppIcons.ForShortcut(l.Target, l.Arguments, l.IconFile); if (icon == null || !File.Exists(AppIcons.FileOf(_p, icon))) continue; }
                        if ((File.GetAttributes(f) & FileAttributes.ReadOnly) != 0) continue; before = Read(f); var time = File.GetLastWriteTimeUtc(f).Ticks;
                        // Not ours now: either new, or its program rewrote it since. In both cases this is the file to go back to.
                        if (known.TryGetValue(f, out var b)) { b.Original = before; b.Time = time; } else { b = new ShortcutBackup { Path = f, Original = before, Time = time }; store.Add(b); known[f] = b; }
                        b.Written = null; Json.Save(StoreFile, store); // the original is on disk before the shortcut changes
                        using (var l = new ShellLink(f)) { l.SetIcon(AppIcons.FileOf(_p, icon), 0); l.Save(); }
                        b.Written = Read(f); Json.Save(StoreFile, store); Native.ItemChanged(f); n++;
                    }
                    catch (Exception e) when (Expected(e)) { _log.Warn("Shortcut left as it was: " + Path.GetFileName(f) + " (" + e.Message + ")"); }
                if (n > 0) _log.Info(n + " shortcut(s) have glossy icons now.");
                return n;
            }
        }

        public void Restore()
        {
            lock (Gate)
            {
                var store = Load(); var failed = new List<ShortcutBackup>();
                foreach (var b in store)
                    try
                    {
                        if (!File.Exists(b.Path)) continue; var ours = b.Written != null && Read(b.Path) == b.Written; if (!ours) using (var l = new ShellLink(b.Path)) ours = Ours(l.IconFile);
                        if (!ours) continue; // changed by its program or by the user since: that version is the one to keep
                        File.WriteAllBytes(b.Path, Convert.FromBase64String(b.Original)); File.SetLastWriteTimeUtc(b.Path, new DateTime(b.Time, DateTimeKind.Utc)); Native.ItemChanged(b.Path);
                    }
                    catch (Exception e) when (Expected(e)) { failed.Add(b); _log.Error("Shortcut " + b.Path, e); }
                if (failed.Count > 0) { Json.Save(StoreFile, failed); throw new IOException(failed.Count + " shortcut(s) could not be put back."); }
                foreach (var x in new[] { StoreFile, StoreFile + ".bak" }) File.Delete(x);
            }
        }
    }

    public sealed class ShortcutFacet : IFacet
    {
        readonly ShortcutIcons _i; public ShortcutFacet(ShortcutIcons i) { _i = i; }
        public string Id => "Shortcuts"; public bool Wanted(Settings s) => s.AppIcons;
        public Dictionary<string, string> Capture() => new Dictionary<string, string> { ["store"] = Path.GetFileName(_i.StoreFile) }; // every shortcut is backed up at the moment it changes
        public void Apply(Settings s, IReadOnlyDictionary<string, string> o) => _i.Apply(); public void Restore(IReadOnlyDictionary<string, string> o) => _i.Restore();
    }
}
