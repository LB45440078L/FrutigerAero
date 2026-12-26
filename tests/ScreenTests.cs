using System;
using System.IO;
using System.Linq;
using System.Text;
using Xunit;

namespace FrutigerAero.Tests
{
    public sealed class ScreenTests
    {
        /// <summary>Up to 1.3 the manifest was silently left out, so frames and bars were misplaced after moving between displays of different scale.</summary>
        [Fact] public void Every_finished_program_knows_the_scale_of_each_display()
        {
            var d = new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory); while (d != null && !File.Exists(Path.Combine(d.FullName, "build.ps1"))) d = d.Parent; Assert.NotNull(d); var src = Path.Combine(d.FullName, "src");
            var exes = Directory.GetDirectories(src).Select(x => Path.Combine(x, @"bin\Release\net48")).Where(Directory.Exists).SelectMany(x => Directory.GetFiles(x, "*.exe")).Where(x => { var p = Path.GetFileNameWithoutExtension(x); return p.StartsWith("Aero", StringComparison.Ordinal) || p == "FrutigerAero"; }).ToList(); Assert.NotEmpty(exes);
            foreach (var e in exes) Assert.True(Encoding.ASCII.GetString(File.ReadAllBytes(e)).Contains("PerMonitorV2"), Path.GetFileName(e) + " has no display manifest.");
        }
        [Fact] public void Programs_that_hold_the_users_work_are_not_closed_with_the_theme() { Assert.Empty(Companion.All.Intersect(Companion.Programs)); foreach (var r in StandIns.All.Where(x => !x.Foreign && x.Args == null)) Assert.Contains(Path.GetFileNameWithoutExtension(r.Exe).Substring(4), Companion.Programs); }
    }
}
