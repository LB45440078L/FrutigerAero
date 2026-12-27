using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32.SafeHandles;
using MimeKit;

namespace FrutigerAero.Mail
{
    /// <summary>Files that come with a message. The sender chooses the name, so it is never used as it is.</summary>
    public static class Attach
    {
        static readonly string[] Runs = "exe com scr pif bat cmd vbs vbe vb js jse wsf wsh ws ps1 psm1 psd1 ps1xml msi msp mst msix appx msixbundle appxbundle appinstaller application hta cpl jar lnk url reg inf dll ocx sys drv iso img vhd vhdx chm hlp scf gadget settingcontent-ms library-ms search-ms searchconnector-ms xll wll ade adp mde msc rdp diagcab theme themepack deskthemepack website py pyw".Split(' ');
        /// <summary>True for files that can start something by being opened.</summary>
        public static bool Risky(string name) => Runs.Contains(Path.GetExtension(name ?? "").TrimStart('.').ToLowerInvariant());
        public static string Name(MimeEntity e)
        {
            var n = e is MessagePart m ? (Session.Clean(m.Message?.Subject) is string s && s.Length > 0 ? s : "Message") + ".eml" : e.ContentDisposition?.FileName ?? e.ContentType.Name; return Name(string.IsNullOrWhiteSpace(n) ? "Attachment" + Ending(e.ContentType) : n);
        }
        static string Ending(ContentType t) => MimeTypes.TryGetExtension(t.MimeType, out var x) ? x : "";
        public static string Name(string n)
        {
            n = Session.Clean(n); n = string.Concat(n.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)).Trim().TrimEnd('.', ' '); if (Regex.IsMatch(n, @"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase)) n = "_" + n; if (n.Length == 0) n = "Attachment"; if (n.Length > 120) { var x = Path.GetExtension(n); if (x.Length > 20) x = ""; n = n.Substring(0, 120 - x.Length) + x; } return n;
        }
        public static long Size(MimeEntity e) { if (e is MimePart p && p.Content?.Stream != null) try { long n = p.Content.Stream.Length; return p.ContentTransferEncoding == ContentEncoding.Base64 ? n * 73 / 100 : n; } catch (NotSupportedException) { } return 0; }
        /// <summary>A name that is still free in the folder: "plan (2).pdf".</summary>
        public static string Free(string folder, string name) { var f = Path.Combine(folder, name); for (int i = 2; File.Exists(f); i++) f = Path.Combine(folder, Path.GetFileNameWithoutExtension(name) + " (" + i + ")" + Path.GetExtension(name)); return f; }
        /// <summary>Writes the file and marks it as coming from the internet, so that Windows and Office treat it with care.</summary>
        public static void Save(MimeEntity e, string file) { using (var o = File.Create(file)) if (e is MessagePart m) m.Message.WriteTo(o); else ((MimePart)e).Content?.DecodeTo(o); Mark(file); }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern SafeFileHandle CreateFileW(string n, uint access, uint share, IntPtr sec, uint how, uint flags, IntPtr t);
        static void Mark(string file) { using (var h = CreateFileW(file + ":Zone.Identifier", 0x40000000, 0, IntPtr.Zero, 2, 0x80, IntPtr.Zero)) if (!h.IsInvalid) using (var s = new FileStream(h, FileAccess.Write)) { var b = System.Text.Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n"); s.Write(b, 0, b.Length); } } // file systems without marks (a USB stick) simply have none
        public static bool Marked(string file) { using (var h = CreateFileW(file + ":Zone.Identifier", 0x80000000, 1, IntPtr.Zero, 3, 0x80, IntPtr.Zero)) return !h.IsInvalid; }

        /// <summary>A sender who writes somebody else's address into the name. Returns that address, or null.</summary>
        public static string Pretends(string name, string address) { var m = Regex.Match(name ?? "", @"[^\s<>""'(),;]+@[^\s<>""'(),;]+\.[a-z]{2,}", RegexOptions.IgnoreCase); return m.Success && !m.Value.Equals(address, StringComparison.OrdinalIgnoreCase) ? m.Value : null; }
    }
}
