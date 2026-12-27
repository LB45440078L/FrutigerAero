using System;
using System.IO;
using System.Linq;

namespace FrutigerAero.SetupHelper
{
    /// <summary>
    /// Runs before setup looks at the installed files. Explorer and other programs may still have one of them loaded. Windows Installer would then close
    /// those programs, and once it could not start Explorer again: the screen stayed black. Windows allows a loaded file to be moved, so it is moved to the
    /// temporary folder, and an identical copy that nobody uses takes its place. Nothing has to be closed.
    /// </summary>
    public static class Program
    {
        public static string Leaving => Path.Combine(Path.GetTempPath(), "FrutigerAero-leaving");
        static int Main(string[] a)
        {
            try { if (a.Length == 2 && a[0] == "free") Free(Path.GetFullPath(a[1]), Leaving); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException) { }
            return 0; // whatever happens here, setup goes on
        }
        /// <summary>Returns the number of files that were in use and are free now.</summary>
        public static int Free(string folder, string leaving)
        {
            Sweep(leaving); if (!Directory.Exists(folder)) return 0; int n = 0;
            foreach (var f in Directory.GetFiles(folder, "*", SearchOption.AllDirectories).Where(InUse))
            {
                Directory.CreateDirectory(leaving); var aside = Path.Combine(leaving, Guid.NewGuid().ToString("N") + ".old"); try { File.Move(f, aside); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { continue; }
                try { File.Copy(aside, f); File.SetLastWriteTimeUtc(f, File.GetLastWriteTimeUtc(aside)); n++; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { try { if (File.Exists(f)) File.Delete(f); File.Move(aside, f); } catch (IOException) { } }
            }
            return n;
        }
        public static bool InUse(string f) { try { using (File.Open(f, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) return false; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return true; } }
        /// <summary>Removes what an earlier update left behind and nobody uses any more.</summary>
        static void Sweep(string leaving) { if (Directory.Exists(leaving)) foreach (var f in Directory.GetFiles(leaving, "*.old")) try { File.Delete(f); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
    }
}
