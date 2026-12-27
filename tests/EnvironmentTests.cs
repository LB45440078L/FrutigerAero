using System;
using System.Linq;
using Xunit;

namespace FrutigerAero.Tests
{
    public sealed class EnvironmentTests
    {
        [Theory]
        [InlineData(@"C:\Windows;C:\Git", @"C:\Windows;C:\Git;C:\Users\me\.local\bin", @"C:\Windows;C:\Git;C:\Users\me\.local\bin")]
        [InlineData(@"D:\mine;C:\Windows\", @"c:\windows;""C:\Tools""", @"D:\mine;C:\Windows\;""C:\Tools""")]
        [InlineData(@"C:\B;C:\A;;", @"C:\A;C:\B", @"C:\B;C:\A;;")] [InlineData(null, @"C:\A", @"C:\A")] [InlineData(@"C:\A", null, @"C:\A")]
        public void Missing_folders_are_added_and_nothing_else_changes(string now, string windows, string then) => Assert.Equal(then, UserEnvironment.Merge(now, windows));

        [Fact] public void A_program_started_with_a_poor_environment_gets_the_folders_of_the_user()
        {
            string path = Environment.GetEnvironmentVariable("Path"), one = Environment.GetEnvironmentVariable("OneDrive");
            try
            {
                var full = UserEnvironment.Read(); Assert.True(full.ContainsKey("Path") && full.ContainsKey("USERPROFILE")); Environment.SetEnvironmentVariable("Path", @"C:\Windows\system32"); Environment.SetEnvironmentVariable("FA_TEST_OWN", "kept");
                UserEnvironment.Refresh(); var now = Environment.GetEnvironmentVariable("Path").Split(';').Select(x => x.TrimEnd('\\').ToLowerInvariant()).ToList();
                Assert.All(full["Path"].Split(';').Where(x => x.Length > 0), x => Assert.Contains(x.TrimEnd('\\').ToLowerInvariant(), now)); Assert.Equal("kept", Environment.GetEnvironmentVariable("FA_TEST_OWN"));
            }
            finally { Environment.SetEnvironmentVariable("Path", path); Environment.SetEnvironmentVariable("OneDrive", one); Environment.SetEnvironmentVariable("FA_TEST_OWN", null); }
        }
    }
}
