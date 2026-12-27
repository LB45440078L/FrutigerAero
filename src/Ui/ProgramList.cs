using System;
using System.Collections.Generic;
using System.Linq;

namespace FrutigerAero.Ui
{
    /// <summary>The programs in the Start menu of Windows, for Aero Start and Aero Search.</summary>
    public static class ProgramList
    {
        public sealed class Entry { public string Name, Id; }
        /// <summary>Reads them from Windows. Takes a moment and needs a thread for the shell (STA).</summary>
        public static List<Entry> Read()
        {
            var r = new List<Entry>(); dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic items = sh.NameSpace("shell:AppsFolder").Items();
            foreach (dynamic i in items) { string n = i.Name, p = i.Path; if (!string.IsNullOrWhiteSpace(n) && !string.IsNullOrEmpty(p) && !p.StartsWith("http", StringComparison.OrdinalIgnoreCase)) r.Add(new Entry { Name = n, Id = p }); }
            return r.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        /// <summary>Opens an entry, or the Aero program that stands in for it.</summary>
        public static void Open(Settings s, ProductPaths p, string id, bool windows = false)
        {
            var own = windows ? null : StandIns.Path(s, p, id); if (own != null) { Native.PassFocusOn(); ShellImage.Open(own, StandIns.Args(id)); } else ShellImage.Open("explorer.exe", "\"shell:AppsFolder\\" + id + "\"");
        }
        /// <summary>Our own Notepad is not listed next to the Notepad of Windows when it opens in its place anyway.</summary>
        public static IEnumerable<T> Listed<T>(Settings s, ProductPaths p, IList<T> all, Func<T, string> id)
        {
            var active = new HashSet<string>(all.Select(a => StandIns.Path(s, p, id(a))).Where(x => x != null).Select(System.IO.Path.GetFileName), StringComparer.OrdinalIgnoreCase); return all.Where(a => !(StandIns.Ours(id(a)) is StandIns.Rule r && r.Args == null && active.Contains(r.Exe)));
        }
    }
}
