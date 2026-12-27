using System;
using System.IO;
using System.Linq;
using System.Threading;

namespace FrutigerAero
{
    /// <summary>What Aero Mail keeps on this computer, as far as the rest of the product has to know about it.</summary>
    public static class MailTraces
    {
        static string Folder(ProductPaths p) => Path.Combine(p.Data, "mail");
        /// <summary>True once an account is set up. Before that, the mail app of Windows is not replaced: nobody should lose the way to their mail.</summary>
        public static bool Used(ProductPaths p) { try { var f = Path.Combine(Folder(p), "mail.json"); return File.Exists(f) && System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(f), "\"Accounts\"\\s*:\\s*\\[\\s*\\{"); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; } }
        /// <summary>
        /// When the product is removed: passwords, copies of messages and sign-ins go. Messages still waiting to be sent exist nowhere else, so they are kept
        /// as files in Documents. Returns their number.
        /// </summary>
        public static int Remove(ProductPaths p, string keep = null)
        {
            int kept = 0; var d = Folder(p); if (Directory.Exists(d))
            {
                foreach (var f in Directory.GetDirectories(d).Select(a => Path.Combine(a, "outbox")).Where(Directory.Exists).SelectMany(o => Directory.GetFiles(o, "*.eml"))) { keep = keep ?? (p.CustomData ? Path.Combine(p.Data, "Rescued") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Rescued by Frutiger Aero")); Directory.CreateDirectory(keep); File.Copy(f, Path.Combine(keep, "Not sent " + Path.GetFileName(f)), true); kept++; }
                Drop(d);
            }
            if (!p.CustomData) Vault.RemoveAll(); return kept;
        }
        /// <summary>What the page viewer of a program has kept: history, cookies, signed-in sites, copies of pages.</summary>
        internal static void Drop(string d)
        {
            for (int i = 0; ; i++) try { foreach (var f in Directory.GetFiles(d, "*", SearchOption.AllDirectories)) if ((File.GetAttributes(f) & FileAttributes.ReadOnly) != 0) File.SetAttributes(f, FileAttributes.Normal); Directory.Delete(d, true); break; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { if (i >= 12) break; Thread.Sleep(300); } // the page viewer lets go of its files a moment after the program has ended
        }
    }
}
