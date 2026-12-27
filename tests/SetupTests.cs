using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Xunit;

namespace FrutigerAero.Tests
{
    public sealed class SetupTests : IDisposable
    {
        readonly string _d = Path.Combine(Path.GetTempPath(), "fa-setup-" + Guid.NewGuid().ToString("N")); public SetupTests() => Directory.CreateDirectory(Path.Combine(_d, "app", "sub")); public void Dispose() { try { Directory.Delete(_d, true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
        string App => Path.Combine(_d, "app"); string Out => Path.Combine(_d, "leaving");
        [System.Runtime.InteropServices.DllImport("kernel32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern IntPtr LoadLibraryW(string f); [System.Runtime.InteropServices.DllImport("kernel32.dll")] static extern bool FreeLibrary(IntPtr h);

        [Fact]
        public void A_library_that_a_program_has_loaded_can_be_replaced_without_closing_it()
        {
            var f = Path.Combine(App, "sub", "x.dll"); File.Copy(Path.Combine(Environment.SystemDirectory, "version.dll"), f); var before = File.ReadAllBytes(f); var time = File.GetLastWriteTimeUtc(f); File.WriteAllText(Path.Combine(App, "free.txt"), "a"); var h = LoadLibraryW(f); Assert.NotEqual(IntPtr.Zero, h);
            try
            {
                Assert.True(SetupHelper.Program.InUse(f)); Assert.Equal(1, SetupHelper.Program.Free(App, Out)); Assert.False(SetupHelper.Program.InUse(f)); Assert.Equal(before, File.ReadAllBytes(f)); Assert.Equal(time, File.GetLastWriteTimeUtc(f)); File.WriteAllText(f, "new version"); Assert.Equal("new version", File.ReadAllText(f));
                Assert.Single(Directory.GetFiles(Out)); Assert.Equal(0, SetupHelper.Program.Free(App, Out)); Assert.Single(Directory.GetFiles(Out)); // still loaded, so it stays for now
            }
            finally { FreeLibrary(h); }
            SetupHelper.Program.Free(App, Out); Assert.Empty(Directory.GetFiles(Out));
        }
        [Fact] public void A_file_that_cannot_be_moved_stays_where_it_is() { var f = Path.Combine(App, "a.exe"); File.WriteAllText(f, "a"); using (File.Open(f, FileMode.Open, FileAccess.Read, FileShare.Read)) Assert.Equal(0, SetupHelper.Program.Free(App, Out)); Assert.Equal("a", File.ReadAllText(f)); Assert.Equal(0, SetupHelper.Program.Free(Path.Combine(_d, "missing"), Out)); }

        [Fact]
        public void Explorer_is_started_when_it_stays_away_and_left_alone_otherwise()
        {
            var log = new Log(null); int n = 0; bool there = false; Assert.Equal(1, ExplorerControl.KeepAlive(log, TimeSpan.Zero, () => there, () => { n++; there = true; }, 80)); Assert.Equal(1, n);
            Assert.Equal(0, ExplorerControl.KeepAlive(log, TimeSpan.FromMilliseconds(200), () => true, () => n++, 80)); Assert.Equal(1, n);
            int asked = 0; Assert.Equal(0, ExplorerControl.KeepAlive(log, TimeSpan.Zero, () => ++asked > 2, () => n++, 2000)); Assert.Equal(1, n); // Windows brought it back by itself
            Assert.Equal(3, ExplorerControl.KeepAlive(log, TimeSpan.Zero, () => false, () => n++, 40)); Assert.Equal(4, n); // gives up instead of starting it for ever
        }
        [Fact]
        public void Setup_never_closes_other_programs()
        {
            var x = File.ReadAllText(Path.Combine(Root, "installer", "Package.wxs")); Assert.Contains("Id=\"MSIRESTARTMANAGERCONTROL\" Value=\"DisableShutdown\"", x); int stop = x.IndexOf("Custom Action=\"StopAgent\" Before=\"InstallValidate\"", StringComparison.Ordinal), free = x.IndexOf("Custom Action=\"FreeFiles\" After=\"StopAgent\"", StringComparison.Ordinal); Assert.True(stop > 0 && free > stop);
        }
        static string Root { get { var d = AppDomain.CurrentDomain.BaseDirectory; while (!File.Exists(Path.Combine(d, "Directory.Build.props"))) d = Path.GetDirectoryName(d); return d; } }
    }
}
