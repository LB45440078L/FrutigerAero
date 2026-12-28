using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;

namespace FrutigerAero
{
    [DataContract] public sealed class SharedLink { [DataMember] public string Path, Icon; [DataMember] public int Index; }
    [DataContract] public sealed class SharedState { [DataMember] public List<SharedLink> Links = new List<SharedLink>(); [DataMember] public string Folder3, Folder4; [DataMember] public bool Folders; }

    /// <summary>
    /// The optional step that needs an administrator: shortcuts that belong to all users, and the picture of ordinary folders.
    /// It runs only when the user presses the button and agrees in the User Account Control prompt. Icons and originals are
    /// kept in ProgramData, writable by administrators only, so nothing breaks if the theme is removed without undoing this.
    /// </summary>
    public static class SharedIcons
    {
        const string ShellIcons = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Icons";
        static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "FrutigerAero"); static string StateFile => Path.Combine(Dir, "shared.json");
        static string[] Roots => new[] { Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu) };
        public static bool Active => File.Exists(StateFile);
        static readonly SecurityIdentifier Admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), Local = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null), Users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);

        /// <summary>Shortcuts that belong to all users and still have another icon, although the theme has one for them: their names and the names of the icons. Only reads.</summary>
        public static List<Tuple<string, string>> Waiting(ProductPaths p, IEnumerable<string> roots = null, string dir = null) => Plan(roots ?? Roots, dir ?? Dir).Select(x => Tuple.Create(Path.GetFileNameWithoutExtension(x.Item1.Path), Path.GetFileNameWithoutExtension(x.Item2))).Where(x => File.Exists(AppIcons.FileOf(p, x.Item2))).GroupBy(x => x.Item2).Select(g => g.First()).ToList(); // what lies on the desktop comes first, because the user sees it all the time

        /// <summary>The folder picture that all programs share was put there by an older version and looks different by now. Only reads. The key holds the size, so that the user is asked once for each new picture.</summary>
        public static Tuple<string, string> OldFolder(ProductPaths p, string dir = null)
        {
            var now = AppIcons.FileOf(p, "folder"); var there = Path.Combine(dir ?? Dir, "folder.ico"); try { if (!File.Exists(there) || !File.Exists(now)) return null; var a = File.ReadAllBytes(now); return a.SequenceEqual(File.ReadAllBytes(there)) ? null : Tuple.Create("Ordinary folders", "folder-" + a.Length); }
            catch (Exception e) when (Odd(e)) { return null; }
        }
        /// <summary>Everything that waits for the administrator step.</summary>
        public static List<Tuple<string, string>> AllWaiting(ProductPaths p) { var l = Waiting(p); var f = OldFolder(p); if (f != null) l.Insert(0, f); return l; }

        /// <summary>Answers of the elevated part. <see cref="Partly"/>: it ran, but some shortcuts could not be saved.</summary>
        public const int Done = 0, Partly = 3, Refused = -1;
        /// <summary>What can go wrong with one shortcut. It must not stop the others. ArgumentException: a path with characters that no path may have, such as quotes.</summary>
        public static bool Odd(Exception e) => e is COMException || e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException;

        /// <summary>Starts the elevated part and waits for its answer.</summary>
        public static int Run(ProductPaths p, bool on)
        {
            try { using (var x = Process.Start(new ProcessStartInfo(p.AppExe, "/shared-icons " + (on ? "on" : "off")) { UseShellExecute = true, Verb = "runas", WorkingDirectory = p.Install })) { x.WaitForExit(); return x.ExitCode; } }
            catch (System.ComponentModel.Win32Exception) { return Refused; }
        }

        /// <summary>The elevated part.</summary>
        public static int Execute(bool on, ProductPaths p)
        {
            using (var me = WindowsIdentity.GetCurrent()) if (!new WindowsPrincipal(me).IsInRole(WindowsBuiltInRole.Administrator)) return 5;
            if (Directory.Exists(Dir) && !Trusted()) return 6; // someone without rights made this folder: do not believe what is in it
            return (on ? Apply(p) : Undo()) ? Done : Partly;
        }
        static bool Trusted() { if ((File.GetAttributes(Dir) & FileAttributes.ReparsePoint) != 0) return false; var o = Directory.GetAccessControl(Dir, AccessControlSections.Owner).GetOwner(typeof(SecurityIdentifier)); return o.Equals(Admins) || o.Equals(Local); }

        static bool Apply(ProductPaths p)
        {
            var acl = new DirectorySecurity(); acl.SetAccessRuleProtection(true, false); acl.SetOwner(Admins); var all = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;
            foreach (var a in new[] { Admins, Local }) acl.AddAccessRule(new FileSystemAccessRule(a, FileSystemRights.FullControl, all, PropagationFlags.None, AccessControlType.Allow)); acl.AddAccessRule(new FileSystemAccessRule(Users, FileSystemRights.ReadAndExecute, all, PropagationFlags.None, AccessControlType.Allow));
            if (!Directory.Exists(Dir)) Directory.CreateDirectory(Dir, acl); foreach (var f in Directory.GetFiles(Path.Combine(p.Icons, "Apps"), "*.ico")) File.Copy(f, Path.Combine(Dir, Path.GetFileName(f)), true);
            var st = Json.Load<SharedState>(StateFile) ?? new SharedState(); bool every = true;
            foreach (var x in Plan(Roots, Dir)) { if (st.Links.All(l => !l.Path.Equals(x.Item1.Path, StringComparison.OrdinalIgnoreCase))) st.Links.Add(x.Item1); Json.Save(StateFile, st); every &= SetIcon(x.Item1.Path, x.Item2, 0); }
            using (var k = Machine().CreateSubKey(ShellIcons))
            {
                if (!st.Folders) { st.Folder3 = k.GetValue("3") as string; st.Folder4 = k.GetValue("4") as string; st.Folders = true; Json.Save(StateFile, st); }
                var icon = Path.Combine(Dir, "folder.ico") + ",0"; k.SetValue("3", icon); k.SetValue("4", icon);
            }
            Native.IconsChanged(); return every;
        }
        static RegistryKey Machine() => RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);

        /// <summary>Shortcuts to change, with the original icon of each.</summary>
        public static List<Tuple<SharedLink, string>> Plan(IEnumerable<string> roots, string icons)
        {
            var r = new List<Tuple<SharedLink, string>>();
            foreach (var f in roots.SelectMany(ShortcutIcons.Links))
                try { using (var l = new ShellLink(f)) { var i = (l.IconFile ?? "").StartsWith(icons, StringComparison.OrdinalIgnoreCase) ? null : AppIcons.ForShortcut(l.Target, l.Arguments, l.IconFile); if (i != null) r.Add(Tuple.Create(new SharedLink { Path = f, Icon = l.IconFile, Index = l.IconIndex }, Path.Combine(icons, i + ".ico"))); } }
                catch (Exception e) when (Odd(e)) { }
            return r;
        }
        /// <summary>A shortcut that is read-only is changed as well and stays read-only. False when it could not be saved.</summary>
        public static bool SetIcon(string file, string icon, int index)
        {
            try
            {
                var a = File.GetAttributes(file); bool locked = (a & FileAttributes.ReadOnly) != 0; if (locked) File.SetAttributes(file, a & ~FileAttributes.ReadOnly);
                try { using (var l = new ShellLink(file)) { l.SetIcon(icon ?? "", index); l.Save(); } } finally { if (locked) File.SetAttributes(file, a); }
                Native.ItemChanged(file); return true;
            }
            catch (Exception e) when (Odd(e)) { return false; }
        }

        static bool Undo()
        {
            var st = Json.Load<SharedState>(StateFile); if (st == null) return true; var left = new List<SharedLink>();
            foreach (var l in st.Links)
            {
                // Only shortcuts in the two shared places, and only while they still show our picture.
                var full = Path.GetFullPath(l.Path); if (!File.Exists(full) || !full.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || !Roots.Any(r => full.StartsWith(r + "\\", StringComparison.OrdinalIgnoreCase))) continue;
                bool ours; try { using (var x = new ShellLink(full)) ours = (x.IconFile ?? "").StartsWith(Dir, StringComparison.OrdinalIgnoreCase); } catch (Exception e) when (Odd(e)) { left.Add(l); continue; } if (ours && !SetIcon(full, l.Icon, l.Index)) left.Add(l);
            }
            if (st.Folders) using (var k = Machine().OpenSubKey(ShellIcons, true)) if (k != null) { void Back(string n, string v) { if (((k.GetValue(n) as string) ?? "").StartsWith(Dir, StringComparison.OrdinalIgnoreCase)) { if (v == null) k.DeleteValue(n, false); else k.SetValue(n, v); } } Back("3", st.Folder3); Back("4", st.Folder4); }
            using (var k = Machine().OpenSubKey(ShellIcons)) if (k != null && k.ValueCount == 0 && k.SubKeyCount == 0) { k.Close(); Machine().DeleteSubKey(ShellIcons, false); }
            // A shortcut that could not be put back still needs our picture, so the folder and the list stay until the next try.
            if (left.Count > 0) { st.Links = left; st.Folders = false; st.Folder3 = st.Folder4 = null; Json.Save(StateFile, st); } else Directory.Delete(Dir, true);
            Native.IconsChanged(); return left.Count == 0;
        }
    }
}
