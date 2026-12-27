using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace FrutigerAero
{
    /// <summary>
    /// The programs of this project that a person opens, with their names in the Start menu and other words people use for them. The installer must have a
    /// shortcut for each, which a test checks, and both searches find them by any of these words.
    /// </summary>
    public static class OwnPrograms
    {
        public sealed class Item
        {
            public string Name, Exe, Words;
            /// <summary>True when every word that was typed begins a word of the name or one of the other words.</summary>
            public bool Answers(string typed)
            {
                var have = (Name + " " + Words).Split(' '); var want = (typed ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                return want.Length > 0 && want.All(w => have.Any(h => h.StartsWith(w, StringComparison.CurrentCultureIgnoreCase)));
            }
        }
        static Item I(string name, string exe, string words) => new Item { Name = name, Exe = exe, Words = words };
        public static readonly Item[] All =
        {
            I("Aero Control Panel", "FrutigerAero.exe", "settings options theme personalise personalize updates system"), I("Aero Browser", "AeroBrowser.exe", "web internet www chromium online sites explorer"),
            I("Aero Explorer", "AeroExplorer.exe", "files folders file manager"), I("Aero Mail", "AeroMail.exe", "email e-mail gmail outlook post inbox"), I("Aero Start", "AeroStart.exe", "menu programs"), I("Aero Search", "AeroSearch.exe", "find files"),
            I("Aero Gadgets", "AeroGadgets.exe", "widgets clock calendar weather notes sidebar"), I("Aero Flip", "AeroFlip.exe", "3d switch windows"), I("Aero Calculator", "AeroCalculator.exe", "sums maths numbers"), I("Aero Notepad", "AeroNotepad.exe", "text editor write"),
            I("Aero Paint", "AeroPaint.exe", "draw drawing picture"), I("Aero Photo Viewer", "AeroPhotos.exe", "pictures images photos slide show"), I("Aero Snipping Tool", "AeroSnip.exe", "screenshot screen capture snip"), I("Aero Task Manager", "AeroTasks.exe", "processes performance memory cpu"),
            I("Aero Terminal", "AeroTerminal.exe", "console command prompt powershell cmd shell"), I("Aero Store", "AeroStore.exe", "apps install programs winget download"),
        };
        /// <summary>The program behind a path or an identity of the Start menu, or null.</summary>
        public static Item Of(string path) { if (string.IsNullOrEmpty(path)) return null; var n = path.Substring(path.LastIndexOf('\\') + 1); return All.FirstOrDefault(x => x.Exe.Equals(n, StringComparison.OrdinalIgnoreCase)); }
        /// <summary>Whether an entry of the Start menu fits what was typed: by its name, or by the names of the Aero program that opens in its place.</summary>
        public static bool Fits(Settings s, ProductPaths p, string name, string id, string typed)
        {
            if (string.IsNullOrWhiteSpace(typed)) return false; if ((name ?? "").IndexOf(typed.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0) return true;
            return (Of(StandIns.Path(s, p, id) ?? id) ?? All.FirstOrDefault(x => x.Name == name))?.Answers(typed) == true; // by its name: a link with arguments, like that of Aero Gadgets, gets an identity made up by Windows
        }
        /// <summary>The folder with all Aero programs in the Start menu of Windows.</summary>
        public static string Menu => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Frutiger Aero");
    }

    /// <summary>One link on the desktop to all Aero programs. Who deletes it by hand does not get it back with the next update.</summary>
    public sealed class DesktopLinkFacet : IFacet
    {
        readonly ProductPaths _p; readonly string _menu, _link; string Made => Path.Combine(_p.Data, "desktop-link");
        public DesktopLinkFacet(ProductPaths p, string menu = null, string desktop = null) { _p = p; _menu = menu ?? OwnPrograms.Menu; _link = Path.Combine(desktop ?? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Aero programs.lnk"); }
        public string Id => "DesktopLink"; public bool Wanted(Settings s) => s.DesktopLink; public Dictionary<string, string> Capture() => new Dictionary<string, string> { ["existed"] = File.Exists(_link) ? "1" : "0" };
        public void Apply(Settings s, IReadOnlyDictionary<string, string> o)
        {
            if (o.TryGetValue("existed", out var e) && e == "1" || File.Exists(Made) || !Directory.Exists(_menu)) return; // a file of the user with this name stays as it is
            Directory.CreateDirectory(_p.Data); if (!File.Exists(_link)) using (var l = new ShellLink(_link, true)) { l.SetTarget(_menu, ""); l.SetIcon(AppIcons.FileOf(_p, "start"), 0); l.Save(); } File.WriteAllText(Made, ""); Native.ItemChanged(_link);
        }
        public void Restore(IReadOnlyDictionary<string, string> o) { if (!File.Exists(Made)) return; if (File.Exists(_link)) { File.Delete(_link); Native.ItemGone(_link); } File.Delete(Made); }
    }
}
