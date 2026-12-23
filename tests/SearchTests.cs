using System;
using System.IO;
using System.Linq;
using System.Threading;
using FrutigerAero.Search;
using Xunit;
using Xunit.Abstractions;

namespace FrutigerAero.Tests
{
    public sealed class SearchTests : IDisposable
    {
        readonly string _dir = Path.Combine(Path.GetTempPath(), "fa-search-" + Guid.NewGuid().ToString("N")); readonly ITestOutputHelper _out;
        public SearchTests(ITestOutputHelper o)
        {
            _out = o; Make(@"Reports\2025\Invoice March.pdf", 3000); Make(@"Reports\2024\Invoice April.pdf", 10); Make(@"Reports\summary.docx", 10); Make(@"Photos\Città di notte.JPG", 5 << 20); Make(@"Photos\sunset.png", 10); Make(@"AppData\hidden invoice.pdf", 1); Make(@"Music\TheLongSong.mp3", 10); Make("readme.txt", 0);
            File.SetLastWriteTime(P(@"Reports\summary.docx"), new DateTime(2020, 5, 5));
        }
        string P(string r) => Path.Combine(_dir, r);
        void Make(string rel, int size) { var f = P(rel); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, new byte[size]); }
        FileIndex Build() => FileIndex.Build(new[] { _dir }, new[] { "AppData" });
        static string[] Names(FileIndex x, string q, string scope = null) { var p = Query.Parse(q); p.Scope = scope; return x.Search(p).Hits.Select(h => h.Name).ToArray(); }
        public void Dispose() => Directory.Delete(_dir, true);

        [Theory]
        [InlineData("invoice", "Invoice March.pdf|Invoice April.pdf")]
        [InlineData("INVOICE 2024", "Invoice April.pdf")]             // a word may match a folder above
        [InlineData("citta", "Città di notte.JPG")]                   // accents and case are ignored
        [InlineData("\"città di\"", "Città di notte.JPG")]
        [InlineData("invoice -april", "Invoice March.pdf")]
        [InlineData("*.pdf march", "Invoice March.pdf")]
        [InlineData("ext:png,jpg", "Città di notte.JPG|sunset.png")]
        [InlineData("kind:music", "TheLongSong.mp3")]
        [InlineData("kind:folder reports", "Reports")]
        [InlineData("size:>1mb", "Città di notte.JPG")]
        [InlineData("date:2020", "summary.docx")]
        [InlineData("size:empty", "readme.txt")]
        [InlineData("in:photos sunset", "sunset.png")]
        [InlineData("nothing like this", "")]
        public void Queries_find_exactly_the_right_items(string q, string expected) => Assert.Equal(expected.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries).OrderBy(x => x), Names(Build(), q).OrderBy(x => x));

        [Fact] public void Unknown_filters_are_reported_and_drive_letters_are_not_filters() { Assert.Equal(new[] { "size:lots" }, Query.Parse("size:lots").Unknown); Assert.Equal(new[] { "C:X" }, Query.Parse("c:x").Words); }
        [Fact] public void Better_matches_come_first() { Make("song.txt", 1); Make("my song.txt", 1); Make("resonging.txt", 1); Assert.Equal(new[] { "song.txt", "my song.txt" }, Names(Build(), "song").Take(2)); }
        [Fact] public void Skipped_folders_are_not_listed() => Assert.DoesNotContain("hidden invoice.pdf", Names(Build(), "invoice"));
        [Fact] public void Scope_limits_the_search_to_one_folder() { Assert.Equal(new[] { "Invoice April.pdf" }, Names(Build(), "invoice", P(@"Reports\2024"))); Assert.Empty(Names(Build(), "invoice", @"C:\not indexed")); }

        [Fact]
        public void Changes_on_disk_are_followed()
        {
            var x = Build(); int n = x.Count; Make(@"New\Deep\fresh.txt", 4); Assert.True(x.Sync(new[] { _dir })); Assert.Equal(new[] { "fresh.txt" }, Names(x, "fresh")); Assert.Equal(n + 3, x.Count);
            Directory.Move(P("Reports"), P("Archive")); x.Sync(new[] { _dir }); Assert.Contains(x.Search(Query.Parse("march")).Hits, h => h.FullPath == P(@"Archive\2025\Invoice March.pdf")); Assert.Single(Names(x, "march")); Assert.Equal(n + 3, x.Count);
            Directory.Delete(P("Archive"), true); x.Sync(new[] { _dir }); Assert.Empty(Names(x, "invoice")); Assert.False(x.Sync(new[] { _dir, @"C:\elsewhere" }));
        }
        [Fact]
        public void The_saved_index_answers_the_same_and_damage_is_rejected()
        {
            var f = P("index.bin"); var x = Build(); x.Save(f); var y = FileIndex.Load(f, new[] { _dir }, new[] { "AppData" }); Assert.Equal(Names(x, "invoice"), Names(y, "invoice")); Assert.Equal(x.Count, y.Count); Make("later.txt", 1); y.Sync(new[] { _dir }); Assert.Single(Names(y, "later"));
            Assert.Null(FileIndex.Load(f, new[] { @"C:\other" }, new[] { "AppData" })); var b = File.ReadAllBytes(f); File.WriteAllBytes(f, b.Take(b.Length - 9).ToArray()); Assert.Null(FileIndex.Load(f, new[] { _dir }, new[] { "AppData" })); var rnd = new Random(1); for (int i = 0; i < 60; i++) { var c = (byte[])b.Clone(); c[rnd.Next(c.Length)] ^= (byte)rnd.Next(1, 255); File.WriteAllBytes(f, c); FileIndex.Load(f, new[] { _dir }, new[] { "AppData" })?.Search(Query.Parse("invoice")); }
        }
        [Fact]
        public void The_service_notices_new_files_by_itself()
        {
            var p = new ProductPaths(null, P("data")); var s = new Settings(); s.SearchFolders.Add(_dir);
            using (var v = new SearchService(p, s)) { v.Start(TimeSpan.Zero); Assert.True(SpinWait.SpinUntil(() => v.Index != null && !v.Building, 5000)); Make("arrives later.txt", 1); Assert.True(SpinWait.SpinUntil(() => Names(v.Index, "arrives").Length == 1, 5000)); }
            Assert.NotNull(FileIndex.Load(SearchService.IndexFile(p), new[] { _dir }, s.SearchSkip));
        }
        [Fact] public void Text_typed_by_the_user_cannot_break_out_of_the_content_query() { var q = ContentSearch.Sql("a' OR \"b\") --", 5); Assert.EndsWith("'\"a*\" AND \"OR*\" AND \"b*\"') ORDER BY System.Search.Rank DESC", q); Assert.Null(ContentSearch.Sql("'\"", 5)); }

        [Fact]
        public void A_million_names_are_searched_quickly()
        {
            var x = Synthetic(1000000); x.Search(Query.Parse("warm up")); foreach (var q in new[] { "report", "zeta 77", "kind:picture alpha", "*.docx beta", "a" }) { var r = Enumerable.Range(0, 5).Select(_ => x.Search(Query.Parse(q))).OrderBy(t => t.Milliseconds).First(); _out.WriteLine(q + ": " + r.Total + " hits, " + r.Milliseconds.ToString("0.0") + " ms"); Assert.InRange(r.Milliseconds, 0, 400); }
        }
        static FileIndex Synthetic(int n)
        {
            var x = FileIndex.Build(new string[0], new string[0]); var add = typeof(FileIndex).GetMethod("Add", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); var f = (Func<int, string, byte, long, uint, int>)add.CreateDelegate(typeof(Func<int, string, byte, long, uint, int>), x);
            var rnd = new Random(7); var w = "alpha beta gamma delta report holiday invoice zeta notes budget photo draft final".Split(' '); var e = ".docx .pdf .jpg .png .txt .xlsx .mp3 .cs".Split(' '); int root = f(-1, @"C:\synthetic", 5, 0, 0), dir = root; for (int i = 0; i < n; i++) { if (i % 12 == 0) dir = f(rnd.Next(3) == 0 ? root : dir, w[rnd.Next(w.Length)] + " " + i, 1, 0, 1700000000); f(dir, w[rnd.Next(w.Length)] + "_" + w[rnd.Next(w.Length)] + " " + rnd.Next(100000) + e[rnd.Next(e.Length)], 0, rnd.Next(1 << 24), (uint)(1600000000 + rnd.Next(150000000))); } return x;
        }
    }
}
