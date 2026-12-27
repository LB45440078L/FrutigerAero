using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Xunit;

namespace FrutigerAero.Tests
{
    public class TrayTests
    {
        readonly List<IntPtr> _freed = new List<IntPtr>(); readonly HashSet<IntPtr> _dead = new HashSet<IntPtr>(); int _copies; TrayIcons New() => new TrayIcons(h => new IntPtr(1000 + ++_copies), h => _freed.Add(h), h => !_dead.Contains(h), h => @"C:\Programs\Sample.exe");
        /// <summary>An announcement as Explorer receives it.</summary>
        static byte[] Say(uint what, uint window = 7, uint id = 1, uint flags = 7, uint callback = 0x8001, uint icon = 55, string tip = "Sample\r\nTwo new", uint state = 0, uint mask = 0, uint version = 0, Guid guid = default(Guid))
        {
            var b = new byte[8 + 956]; void U(int at, uint v) => BitConverter.GetBytes(v).CopyTo(b, at); U(0, TrayIcons.Mark); U(4, what); U(8, 956); U(12, window); U(16, id); U(20, flags); U(24, callback); U(28, icon); Encoding.Unicode.GetBytes(tip).CopyTo(b, 32); U(8 + 280, state); U(8 + 284, mask); U(8 + 800, version); guid.ToByteArray().CopyTo(b, 8 + 936); return b;
        }
        [Fact] public void An_icon_is_added_changed_and_removed()
        {
            var t = New(); int news = 0; t.Changed += () => news++; Assert.True(t.Read(Say(0))); var i = Assert.Single(t.All); Assert.Equal("Sample", i.Name); Assert.Equal("Sample\r\nTwo new", i.Tip); Assert.Equal(0x8001u, i.Callback); Assert.Equal(new IntPtr(1001), i.Picture);
            Assert.True(t.Read(Say(1, flags: 4, tip: "Quiet"))); Assert.Equal("Quiet", i.Tip); Assert.Equal(new IntPtr(1001), i.Picture); Assert.True(t.Read(Say(1, flags: 2))); Assert.Equal(new IntPtr(1002), i.Picture); Assert.Contains(new IntPtr(1001), _freed); Assert.True(t.Read(Say(2))); Assert.Empty(t.All); Assert.Contains(new IntPtr(1002), _freed); Assert.Equal(4, news);
        }
        [Fact] public void Icons_are_told_apart_by_window_and_number_or_by_their_guid()
        {
            var t = New(); t.Read(Say(0)); t.Read(Say(0, id: 2)); t.Read(Say(0, window: 8)); Assert.Equal(3, t.All.Count); var g = Guid.NewGuid(); t.Read(Say(0, id: 9, flags: 0x27, guid: g)); t.Read(Say(1, window: 12, id: 9, flags: 0x24, guid: g, tip: "Moved")); Assert.Equal(4, t.All.Count); Assert.Equal("Moved", t.All.Last().Tip); Assert.Equal(new IntPtr(12), t.All.Last().Window);
        }
        [Fact] public void Hidden_icons_are_not_shown() { var t = New(); t.Read(Say(0, flags: 15, state: 1, mask: 1)); Assert.Empty(t.Visible); t.Read(Say(1, flags: 8, state: 0, mask: 1)); Assert.Single(t.Visible); }
        [Fact] public void An_icon_that_was_there_before_us_appears_with_its_next_change() { var t = New(); Assert.True(t.Read(Say(1))); Assert.Single(t.Visible); Assert.False(t.Read(Say(2, id: 99))); }
        [Fact] public void Icons_of_programs_that_have_ended_are_forgotten() { var t = New(); t.Read(Say(0)); t.Read(Say(0, window: 8)); _dead.Add(new IntPtr(7)); t.Sweep(); Assert.Equal(new IntPtr(8), Assert.Single(t.All).Window); Assert.False(t.Read(Say(0))); }
        [Fact] public void Nonsense_is_ignored()
        {
            var t = New(); var r = new Random(5); Assert.False(t.Read(null)); Assert.False(t.Read(new byte[0])); for (int n = 0; n < 4000; n++) { var b = new byte[r.Next(0, 1200)]; r.NextBytes(b); if (n % 2 == 0 && b.Length > 12) { BitConverter.GetBytes(TrayIcons.Mark).CopyTo(b, 0); BitConverter.GetBytes((uint)r.Next(0, 5)).CopyTo(b, 4); } t.Read(b); } // must not throw
            var cut = Say(0).Take(8 + 24).ToArray(); t = New(); Assert.True(t.Read(cut)); Assert.Equal("", t.All[0].Tip);
        }
        [Theory] [InlineData(0u, new[] { 0x201, 0x202 }, new[] { 0x204, 0x205 })] [InlineData(3u, new[] { 0x201, 0x202, 0x400 }, new[] { 0x204, 0x205, 0x7B })]
        public void Older_programs_get_the_number_and_the_message(uint version, int[] left, int[] right)
        {
            var i = new TrayIcon { Id = 5, Callback = 0x8001, Version = version }; foreach (var c in new[] { Tuple.Create(TrayIcons.Click.Left, left), Tuple.Create(TrayIcons.Click.Right, right) }) { var m = TrayIcons.Messages(i, c.Item1, 100, 200); Assert.Equal(c.Item2, m.Select(x => x.Item3.ToInt32())); Assert.All(m, x => Assert.Equal(new IntPtr(5), x.Item2)); }
        }
        [Fact] public void Newer_programs_get_the_place_too() { var i = new TrayIcon { Id = 5, Callback = 0x8001, Version = 4 }; var m = TrayIcons.Messages(i, TrayIcons.Click.Right, -20, 300).Last(); Assert.Equal(-20, (short)(m.Item2.ToInt64() & 0xFFFF)); Assert.Equal(300, (short)(m.Item2.ToInt64() >> 16 & 0xFFFF)); Assert.Equal(0x7B, m.Item3.ToInt32() & 0xFFFF); Assert.Equal(5, m.Item3.ToInt32() >> 16); }
        [Fact] public void Icons_of_windows_that_have_a_button_already_are_left_out() { var t = New(); t.Read(Say(0, flags: 0x27, guid: new Guid("7820ae74-23e3-4229-82c1-e41cb67d5b9c"))); t.Read(Say(0, id: 2, flags: 0x27, guid: new Guid("7820ae78-23e3-4229-82c1-e41cb67d5b9c"))); Assert.Equal(2, t.All.Count); Assert.Equal(2u, Assert.Single(t.Visible).Id); }
        [Fact] public void White_symbols_are_recognised() { Assert.True(TrayIcons.IsPale(new byte[] { 255, 255, 255, 255, 0, 0, 0, 0 })); Assert.False(TrayIcons.IsPale(new byte[] { 200, 90, 20, 255, 255, 255, 255, 255 })); Assert.False(TrayIcons.IsPale(new byte[8])); }
        [Fact] public void Setting_the_version_is_remembered() { var t = New(); t.Read(Say(0)); t.Read(Say(4, version: 4)); Assert.Equal(4u, t.All[0].Version); }

        // --- wireless networks ------------------------------------------------------------------------------------------------
        [Fact] public void A_network_profile_is_valid_and_its_text_is_escaped()
        {
            var x = System.Xml.Linq.XDocument.Parse(Wireless.ProfileFor("Café <1> & \"Co\"", Wireless.Lock.Personal, "a<b>&'\"secret", true)); System.Xml.Linq.XNamespace n = "http://www.microsoft.com/networking/WLAN/profile/v1"; string V(string e) => x.Descendants(n + e).First().Value;
            Assert.Equal("Café <1> & \"Co\"", V("name")); Assert.Equal("a<b>&'\"secret", V("keyMaterial")); Assert.Equal("WPA2PSK", V("authentication")); Assert.Equal("passPhrase", V("keyType")); Assert.Equal("auto", V("connectionMode")); Assert.Equal(string.Concat(Encoding.UTF8.GetBytes("Café <1> & \"Co\"").Select(b => b.ToString("X2"))), V("hex"));
            Assert.Contains("WPA3SAE", Wireless.ProfileFor("a", Wireless.Lock.Personal3, "12345678", false)); Assert.DoesNotContain("sharedKey", Wireless.ProfileFor("a", Wireless.Lock.Open, null, false)); Assert.Contains("networkKey", Wireless.ProfileFor("a", Wireless.Lock.Personal, new string('a', 64), true));
        }
        [Theory] [InlineData("1234567", false)] [InlineData("12345678", true)] [InlineData(null, false)] public void Keys_have_the_length_that_the_standard_asks_for(string k, bool ok) => Assert.Equal(ok, Wireless.KeyFits(k));
        [Fact] public void Long_keys_are_hexadecimal() { Assert.True(Wireless.KeyFits(new string('x', 63))); Assert.True(Wireless.KeyFits(new string('F', 64))); Assert.False(Wireless.KeyFits(new string('x', 64))); }
        [Fact] public void Each_network_is_listed_once_and_the_connected_one_first()
        {
            var l = Wireless.Tidy(new[] { new Wireless.Network { Name = "B", Quality = 95 }, new Wireless.Network { Name = "A", Quality = 40, Profile = "A", Connected = true }, new Wireless.Network { Name = "A", Quality = 60 }, new Wireless.Network { Name = "C", Quality = 10 } }); Assert.Equal(new[] { "A", "B", "C" }, l.Select(n => n.Name)); Assert.True(l[0].Connected && l[0].Known); Assert.Equal(4, l[0].Bars);
        }
        [Fact] public void Only_locks_that_we_can_open_are_offered() { Assert.Equal(Wireless.Lock.Open, Wireless.LockOf(false, 1)); Assert.Equal(Wireless.Lock.Personal, Wireless.LockOf(true, 7)); Assert.Equal(Wireless.Lock.Personal3, Wireless.LockOf(true, 9)); Assert.Equal(Wireless.Lock.Other, Wireless.LockOf(true, 6)); }
        [Fact] public void Settings_of_older_versions_get_the_panels() => Assert.True(Json.Read<Settings>("{\"Profile\":\"Custom\"}").Normalize().AeroPanels);
    }
}
