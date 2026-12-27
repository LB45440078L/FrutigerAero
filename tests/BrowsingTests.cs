using System;
using System.IO;
using System.Linq;
using System.Text;
using FrutigerAero.Web;
using Xunit;

namespace FrutigerAero.Tests
{
    public class BrowsingTests : IDisposable
    {
        readonly string _dir = Path.Combine(Path.GetTempPath(), "fa-web-" + Guid.NewGuid().ToString("N")); public BrowsingTests() { Directory.CreateDirectory(_dir); } public void Dispose() => Directory.Delete(_dir, true);
        [Theory] [InlineData("example.org", "https://example.org/")] [InlineData(" www.example.org/a?b=1 ", "https://www.example.org/a?b=1")] [InlineData("http://example.org/x", "http://example.org/x")] [InlineData("localhost:8080/a", "http://localhost:8080/a")] [InlineData("nas:5000", "http://nas:5000/")] [InlineData("192.168.1.1", "http://192.168.1.1/")] [InlineData("[::1]:80", "http://[::1]/")] [InlineData("ABOUT:blank", "about:blank")] [InlineData("view-source:https://example.org/", "view-source:https://example.org/")] [InlineData("münchen.de", "https://münchen.de/")]
        public void An_address_is_opened(string typed, string url) => Assert.Equal(url, Address.Resolve(typed, "Google"));
        [Theory] [InlineData("garden plants")] [InlineData("weather")] [InlineData("what is example.org")] [InlineData("javascript:alert(1)")] [InlineData("data:text/html,<b>x</b>")] [InlineData("3.14")] [InlineData("999.999.1.1")] [InlineData("ms-settings:x")] [InlineData("view-source:javascript:alert(1)")] [InlineData("https://")] [InlineData("a@b")]
        public void Everything_else_is_a_search(string typed) => Assert.Equal("https://www.google.com/search?q=" + Uri.EscapeDataString(typed), Address.Resolve(typed, "Google"));
        [Fact] public void Nothing_typed_is_nothing() { Assert.Null(Address.Resolve("  ", "Google")); Assert.StartsWith("https://duckduckgo.com/", Address.Resolve("x y", "Unknown")); Assert.All(Address.Engines, e => Assert.StartsWith("https://", e.Query)); }
        [Fact] public void Other_programs_can_only_open_pages()
        {
            var page = Path.Combine(_dir, "a b.html"); var script = Path.Combine(_dir, "a.vbs"); File.WriteAllText(page, ""); File.WriteAllText(script, ""); Assert.Equal(new Uri(page).AbsoluteUri, Address.FromOutside("\"" + page + "\"")); Assert.Equal("https://example.org/a%20b", Address.FromOutside("https://example.org/a b"));
            foreach (var bad in new[] { script, "javascript:alert(1)", "data:text/html,x", "view-source:https://example.org", @"\\server\share\a.html", "ms-settings:x", "", null, "/x", _dir }) Assert.Null(Address.FromOutside(bad));
        }
        [Fact] public void The_name_of_the_site_is_found_even_when_the_address_tries_to_hide_it() { Assert.Equal(new[] { "https://", "example.org", "/a?b=bank.example" }, Address.Pieces("https://example.org/a?b=bank.example")); Assert.Equal("evil.example", Address.Pieces("https://bank.example@evil.example/")[1]); Assert.Equal(new[] { "https://evil.example@", "evil.example", "/x@y" }, Address.Pieces("https://evil.example@evil.example/x@y")); Assert.Equal("a.example", Address.Pieces("https://a.example")[1]); Assert.Equal(new[] { "about:blank", "", "" }, Address.Pieces("about:blank")); }

        [Fact] public void History_counts_forgets_and_suggests()
        {
            var d = BrowserData.Load(_dir); var t = new DateTime(2026, 1, 1, 12, 0, 0); d.Seen("https://a.example/", "Garden", t); d.Seen("https://b.example/x", "Boats", t.AddHours(1)); d.Seen("https://a.example/", "", t.AddHours(2)); d.Seen("file:///c:/x.html", "Local", t); d.Seen("about:blank", "", t);
            Assert.Equal(2, d.Visits.Count); Assert.Equal("Garden", d.Visits[0].Title); Assert.Equal(2, d.Visits[0].Count); Assert.Equal("https://a.example/", Assert.Single(d.Often(5)).Url); Assert.Equal("https://b.example/x", d.Suggest("boa", new Favourite[0], 5).Single().Url); Assert.Equal("Best boats", d.Suggest("boats", new[] { new Favourite { Name = "Best boats", Url = "https://c.example/" } }, 5).First().Title); Assert.Empty(d.Suggest(" ", new Favourite[0], 5));
            d.SaveHistory(); d.Save(); Assert.Equal(2, BrowserData.Load(_dir).Visits.Count); d.Forget(t.AddMinutes(90)); Assert.Equal("https://b.example/x", Assert.Single(d.Visits).Url); d.KeepHistory = false; d.Seen("https://c.example/", "C", t); Assert.Single(d.Visits); for (int i = 0; i < 3; i++) { d.KeepHistory = true; d.Seen("https://d.example/" + i, "", t); } Assert.Equal(4, d.Visits.Count);
        }
        [Fact] public void Settings_of_the_browser_have_safe_defaults() { File.WriteAllText(Path.Combine(_dir, "browser.json"), "{}"); var d = BrowserData.Load(_dir); Assert.False(d.Passwords); Assert.Equal("Balanced", d.Tracking); Assert.True(d.KeepHistory); Assert.Equal("DuckDuckGo", d.Engine); Assert.Empty(d.Open); }

        [Fact] public void Favourites_are_ordinary_files()
        {
            var f = new Favourites(_dir); var a = f.Add("Garden: plants / trees?", "https://example.org/ä"); Assert.Equal("Garden plants trees.url", Path.GetFileName(a)); Assert.Equal(a, f.Add("Again", Favourites.Read(a))); f.Add("CON", "https://b.example/", "Work\\..\\x"); var all = f.All(); Assert.Equal(2, all.Count); Assert.Equal("Page CON", all[1].Name); Assert.StartsWith(_dir, all[1].File);
            Assert.Null(f.Add("Bad", "javascript:alert(1)")); Assert.Null(f.Add("Bad", "https://a.example/\r\nIconFile=x")); File.WriteAllText(Path.Combine(_dir, "Program.url"), "[InternetShortcut]\r\nURL=file:///c:/windows/system32/calc.exe\r\n"); Assert.Equal(2, f.All().Count); // a favourite never starts a program
            Assert.NotNull(f.Rename(all[0], "New name")); Assert.Contains(f.All(), x => x.Name == "New name"); foreach (var x in f.All()) f.Remove(x); Assert.Empty(f.All()); f.Remove(new Favourite { File = @"C:\Windows\win.ini" }); Assert.True(File.Exists(@"C:\Windows\win.ini"));
        }
        [Fact] public void Favourites_of_other_browsers_are_read()
        {
            var json = "{\"roots\":{\"bookmark_bar\":{\"children\":[{\"type\":\"url\",\"name\":\"One\",\"url\":\"https://one.example/\"},{\"type\":\"folder\",\"name\":\"Trips\",\"children\":[{\"type\":\"url\",\"name\":\"Two é\",\"url\":\"https://two.example/\"},{\"type\":\"url\",\"name\":\"Bad\",\"url\":\"javascript:alert(1)\"}]}],\"name\":\"Bar\",\"type\":\"folder\"}},\"version\":1}"; var l = Favourites.FromChromium(Encoding.UTF8.GetBytes(json)); Assert.Equal(new[] { "/One", "Trips/Two é" }, l.Select(x => x.Folder + "/" + x.Name).ToArray()); Assert.Empty(Favourites.FromChromium(Encoding.UTF8.GetBytes("{oops"))); Assert.Empty(Favourites.FromChromium(new byte[0]));
            var h = Favourites.FromHtml("<!DOCTYPE NETSCAPE-Bookmark-file-1><DL><p><DT><H3 ADD_DATE=\"1\">Trips &amp; more</H3><DL><p><DT><A HREF=\"https://two.example/?a=1&amp;b=2\" ADD_DATE=\"1\">Two</A></DL><p><DT><A HREF=\"javascript:x\">Bad</A><DT><A HREF=\"https://one.example/\">One</A></DL>"); Assert.Equal(new[] { "Trips & more/Two/https://two.example/?a=1&b=2", "/One/https://one.example/" }, h.Select(x => x.Folder + "/" + x.Name + "/" + x.Url).ToArray());
        }
    }
}
