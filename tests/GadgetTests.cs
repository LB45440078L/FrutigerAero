using System;
using System.IO;
using System.Linq;
using System.Text;
using FrutigerAero.Gadgets;
using Xunit;

namespace FrutigerAero.Tests
{
    public sealed class GadgetTests
    {
        static System.Collections.Generic.List<Headline> Feed(string x, out string t) => FeedReader.Parse(new MemoryStream(Encoding.UTF8.GetBytes(x)), out t);

        [Fact] public void Puzzles_are_shuffled_solvable_and_slide_in_rows()
        {
            for (int seed = 0; seed < 40; seed++) { var p = new SlidePuzzle(4, seed); p.Shuffle(); Assert.False(p.Solved); Assert.Equal(Enumerable.Range(0, 16), p.Tiles.OrderBy(x => x)); Assert.True(Solvable(p.Tiles)); }
            var q = new SlidePuzzle(); Assert.True(q.Slide(12)); Assert.Equal(new[] { 15, 12, 13, 14 }, q.Tiles.Skip(12)); Assert.False(q.Slide(1)); Assert.True(q.Slide(15)); Assert.True(q.Solved); Assert.Equal(2, q.Moves); Assert.True(q.Push(1, 0)); Assert.True(q.Push(-1, 0)); Assert.True(q.Solved); Assert.False(q.Push(-1, 0)); Assert.False(q.Slide(99));
        }
        static bool Solvable(int[] t) { int inv = 0; for (int i = 0; i < 16; i++) for (int j = i + 1; j < 16; j++) if (t[i] != 15 && t[j] != 15 && t[i] > t[j]) inv++; int rowFromBottom = 4 - Array.IndexOf(t, 15) / 4; return (inv + rowFromBottom) % 2 == 1; }

        [Fact] public void Rss_and_atom_are_read_and_only_web_links_survive()
        {
            var r = Feed("<rss><channel><title>News</title><item><title>One &amp;amp; <![CDATA[<b>two</b>]]></title><link>https://example.org/1</link><pubDate>Tue, 22 Dec 2026 10:00:00 GMT</pubDate></item><item><title>Bad</title><link>file:///c:/windows/system32/calc.exe</link></item><item><title>Script</title><link>javascript:alert(1)</link></item></channel></rss>", out var t);
            Assert.Equal("News", t); Assert.Equal(new[] { "One & two", "Bad", "Script" }, r.Select(x => x.Title)); Assert.Equal(new[] { "https://example.org/1", null, null }, r.Select(x => x.Link)); Assert.NotNull(r[0].When);
            r = Feed("<feed xmlns='http://www.w3.org/2005/Atom'><title>Blog</title><entry><title>Post</title><link rel='self' href='https://example.org/self'/><link href='https://example.org/post'/><updated>2026-12-22T10:00:00Z</updated></entry></feed>", out t); Assert.Equal("Blog", t); Assert.Equal("https://example.org/post", r.Single().Link);
        }
        [Fact] public void Feeds_cannot_read_local_files_or_expand_without_limit()
        {
            Assert.ThrowsAny<Exception>(() => Feed("<!DOCTYPE r [<!ENTITY x SYSTEM 'file:///c:/windows/win.ini'>]><rss><channel><item><title>&x;</title></item></channel></rss>", out _));
            Assert.ThrowsAny<Exception>(() => Feed("<rss><channel><item><title>" + new string('a', 5 << 20) + "</title></item></channel></rss>", out _));
        }
        [Fact] public void Weather_and_rates_are_read_from_real_answers()
        {
            var w = Json.Read<Weather>("{\"latitude\":48.8,\"current\":{\"time\":\"2026-12-23T18:15\",\"temperature_2m\":9.5,\"weather_code\":2,\"is_day\":0,\"wind_speed_10m\":10.0,\"relative_humidity_2m\":84},\"daily\":{\"time\":[\"2026-12-23\",\"2026-12-24\"],\"weather_code\":[3,null],\"temperature_2m_max\":[10.2,null],\"temperature_2m_min\":[6.0,6.4]}}");
            Assert.True(w.Usable); Assert.Equal(9.5, w.Current.Temperature); Assert.Null(w.Daily.Max[1]); Assert.Equal("partly", Weather.Describe(w.Current.Code).Item1); Assert.False(Json.Read<Weather>("{\"error\":true}").Usable);
            Assert.Equal(1.0678, Json.Read<Rate>("{\"date\":\"2026-12-23\",\"base\":\"EUR\",\"quote\":\"USD\",\"rate\":1.0678}").Value); Assert.Contains("latitude=44.5&longitude=11.3&", Weather.Url(44.4949, 11.3426, false)); Assert.Contains("name=S%C3%A3o%20Paulo%26x%3D1", Weather.FindUrl("S\u00e3o Paulo&x=1")); Assert.Throws<ArgumentException>(() => Rate.Url("EUR", "../x"));
        }
        [Fact] public void Layouts_survive_damage_and_gadgets_stay_on_screen()
        {
            var g = Json.Read<GadgetData>("{\"Kind\":\"clock\",\"Scale\":9000,\"Opacity\":0}"); Assert.Equal(100, g.Scale); Assert.Equal(100, g.Opacity); Assert.NotNull(g.Values); g["face"] = "2"; Assert.Equal(2, g.Int("face", 0)); g["face"] = null; Assert.Equal(7, g.Int("face", 7));
            double x = 5000, y = -300; GadgetLayout.KeepInside(ref x, ref y, 150, 150, 0, 0, 1920, 1200); Assert.Equal(1770, x); Assert.Equal(0, y);
        }
    }
}
