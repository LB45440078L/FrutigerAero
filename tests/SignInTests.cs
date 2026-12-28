using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace FrutigerAero.Tests
{
    public class SignInTests
    {
        const string Sid = "S-1-5-21-1-2-3-1001";
        [Fact] public void The_task_is_the_users_own_and_asks_for_no_rights()
        {
            var x = XDocument.Parse(SignIn.Definition(@"C:\A & B\<x>\FrutigerAero.Agent.exe", Sid)); XNamespace n = "http://schemas.microsoft.com/windows/2004/02/mit/task"; string V(string e) => x.Descendants(n + e).Single().Value;
            Assert.Equal(@"C:\A & B\<x>\FrutigerAero.Agent.exe", V("Command")); Assert.Equal(SignIn.Argument, V("Arguments")); Assert.Equal("LeastPrivilege", V("RunLevel")); Assert.Equal("InteractiveToken", V("LogonType")); Assert.All(x.Descendants(n + "UserId"), u => Assert.Equal(Sid, u.Value)); Assert.Equal(2, x.Descendants(n + "UserId").Count());
            Assert.Single(x.Descendants(n + "Triggers").Single().Elements()); Assert.Empty(x.Descendants(n + "Delay")); Assert.Equal("PT0S", V("ExecutionTimeLimit")); Assert.Equal("false", V("DisallowStartIfOnBatteries")); Assert.Equal("false", V("StopIfGoingOnBatteries")); Assert.Equal("4", V("Priority")); // 7, the usual value, would mean below all other programs
        }
        [Theory] [InlineData(true, null, true)] [InlineData(true, new byte[] { 2, 0, 0, 0 }, true)] [InlineData(true, new byte[] { 3, 0, 0, 0 }, false)] [InlineData(true, new byte[0], true)] [InlineData(false, null, false)]
        public void The_switch_in_the_settings_of_Windows_is_respected(bool entry, byte[] approved, bool starts) => Assert.Equal(starts, SignIn.Allowed((k, n) => { Assert.Equal(Planner.RunValue, n); return k == Planner.Run ? entry ? "agent.exe" : null : k == SignIn.Approved ? (object)approved : throw new Exception(k); }));
        [Fact] public void It_waits_for_the_desktop_but_not_for_ever() { int n = 0; Assert.True(SignIn.WaitForDesktop(TimeSpan.FromSeconds(20), () => ++n == 3)); Assert.Equal(3, n); Assert.False(SignIn.WaitForDesktop(TimeSpan.FromMilliseconds(120), () => false)); }
        [Fact] public void A_task_is_made_and_removed_again()
        {
            var name = "Frutiger Aero test " + Guid.NewGuid().ToString("N"); Assert.False(SignIn.Registered(name)); SignIn.Remove(name); // removing what is not there is no error
            try { SignIn.Register(@"C:\Windows\System32\where.exe", name); Assert.True(SignIn.Registered(name)); SignIn.Register(@"C:\Windows\System32\where.exe", name); } finally { SignIn.Remove(name); } Assert.False(SignIn.Registered(name));
        }
        [Fact] public void A_test_with_its_own_data_makes_no_task()
        {
            var dir = Path.Combine(Path.GetTempPath(), "fa-signin-" + Guid.NewGuid().ToString("N")); var p = new ProductPaths(Path.Combine(dir, "app"), Path.Combine(dir, "data")); Assert.True(p.CustomData); bool before = SignIn.Registered();
            var f = new SignInFacet(p, new Log(Path.Combine(dir, "x.log"))); f.Apply(new Settings(), new Dictionary<string, string>()); f.Restore(f.Capture()); Assert.Equal(before, SignIn.Registered()); Assert.True(f.Wanted(new Settings { Gadgets = true })); if (Directory.Exists(dir)) Directory.Delete(dir, true);
        }
        [Fact] public void An_outdated_shared_folder_picture_is_noticed()
        {
            var dir = Path.Combine(Path.GetTempPath(), "fa-old-" + Guid.NewGuid().ToString("N")); var p = new ProductPaths(Path.Combine(dir, "app"), Path.Combine(dir, "data")); var mine = AppIcons.FileOf(p, "folder"); var shared = Path.Combine(dir, "shared"); Directory.CreateDirectory(Path.GetDirectoryName(mine)); Directory.CreateDirectory(shared);
            try { File.WriteAllText(mine, "new"); Assert.Null(SharedIcons.OldFolder(p, shared)); File.WriteAllText(Path.Combine(shared, "folder.ico"), "old one"); Assert.Equal("folder-3", SharedIcons.OldFolder(p, shared).Item2); File.WriteAllText(Path.Combine(shared, "folder.ico"), "new"); Assert.Null(SharedIcons.OldFolder(p, shared)); } finally { Directory.Delete(dir, true); }
        }
    }
}
