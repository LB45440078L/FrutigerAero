using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace FrutigerAero.Tests
{
    public sealed class UpdateTests : IDisposable
    {
        readonly string _dir = Path.Combine(Path.GetTempPath(), "fa-update-" + Guid.NewGuid().ToString("N")); readonly byte[] _file = Enumerable.Range(0, 200000).Select(i => (byte)(i * 7)).ToArray(); static readonly Version Old = new Version(1, 8, 0);
        public UpdateTests() { Directory.CreateDirectory(_dir); } public void Dispose() => Directory.Delete(_dir, true);
        ProductPaths Paths => new ProductPaths(null, _dir);
        sealed class Web : HttpMessageHandler { public Func<HttpRequestMessage, HttpResponseMessage> Answer; public int Asked; protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) { Asked++; var a = Answer(r); if (a.RequestMessage == null) a.RequestMessage = r; return Task.FromResult(a); } }
        static string Sum(byte[] b) { using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }
        string Json(string tag = "v1.9.0", string sum = null, string url = null, string more = "", long? size = null) => "{\"tag_name\":\"" + tag + "\",\"unknown\":{\"x\":[1]},\"draft\":false,\"prerelease\":false" + more + ",\"body\":\"## New\\r\\n- **Glass** in [Mail](docs/MAIL.md)\",\"assets\":[{\"name\":\"SHA256SUMS.txt\",\"size\":3},{\"name\":\"FrutigerAero-Setup.msi\",\"size\":" + (size ?? _file.Length) + ",\"digest\":\"" + (sum ?? "sha256:" + Sum(_file)) + "\",\"browser_download_url\":\"" + (url ?? Updates.Home + "/releases/download/v1.9.0/FrutigerAero-Setup.msi") + "\"}]}";

        [Theory] [InlineData("v1.9.0", true)] [InlineData("1.8.1", true)] [InlineData("v1.10.0", true)] [InlineData("v1.8.0", false)] [InlineData("v1.7.9", false)] [InlineData("nightly", false)] [InlineData("v2.0.0-beta", false)] [InlineData("v99999999999.0.0", false)]
        public void Only_a_higher_version_counts(string tag, bool newer) => Assert.Equal(newer, Updates.Read(Json(tag), Old) != null);
        [Fact] public void Drafts_and_previews_are_left_out() { Assert.Null(Updates.Read(Json(more: "").Replace("\"draft\":false", "\"draft\":true"), Old)); Assert.Null(Updates.Read(Json().Replace("\"prerelease\":false", "\"prerelease\":true"), Old)); }
        [Fact] public void Notes_become_plain_text() => Assert.Equal("New\n\u2022 Glass in Mail", Updates.Read(Json(), Old).Notes);
        [Theory] [InlineData("", null)] [InlineData("md5:123", null)] [InlineData(null, "https://example.org/FrutigerAero-Setup.msi")] [InlineData(null, "http://github.com/LB45440078L/FrutigerAero/releases/download/v1.9.0/FrutigerAero-Setup.msi")] [InlineData(null, "https://github.com/LB45440078L/FrutigerAero-evil/releases/download/v1/FrutigerAero-Setup.msi")]
        public void A_package_without_proof_or_from_elsewhere_is_not_offered(string sum, string url) { var u = Updates.Read(Json(sum: sum, url: url), Old); Assert.NotNull(u); Assert.Null(u.File); Assert.StartsWith(Updates.Home, u.Page); }
        [Fact] public void Nonsense_is_a_problem_and_not_a_crash() { Assert.Throws<Updates.Problem>(() => Updates.Read("<html>", Old)); Assert.Null(Updates.Read("{}", Old)); }

        [Fact]
        public async Task The_right_package_is_fetched_once_checked()
        {
            var u = Updates.Read(Json(), Old); var web = new Web { Answer = r => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_file) } }; var n = new Updates(Paths, web); var f = await n.Fetch(u); Assert.Equal(_file, File.ReadAllBytes(f)); Assert.True(Updates.Matches(f, u)); Assert.Empty(Directory.GetFiles(Path.GetDirectoryName(f), "*.part"));
            File.WriteAllText(f, "changed"); Assert.Throws<Updates.Problem>(() => n.Install(f, u)); n.Clean(); Assert.False(File.Exists(f));
        }
        [Theory] [InlineData(0)] [InlineData(1)] [InlineData(2)] [InlineData(3)]
        public async Task A_wrong_package_is_deleted(int kind)
        {
            var bad = kind == 0 ? _file.Take(1000).ToArray() : kind == 1 ? _file.Concat(new byte[10]).ToArray() : _file.Select((b, i) => i == 5 ? (byte)~b : b).ToArray(); var web = new Web { Answer = r => { var a = new HttpResponseMessage(kind == 3 ? HttpStatusCode.NotFound : HttpStatusCode.OK) { Content = new ByteArrayContent(bad) }; return a; } };
            await Assert.ThrowsAsync<Updates.Problem>(() => new Updates(Paths, web).Fetch(Updates.Read(Json(), Old))); Assert.Empty(Directory.GetFiles(Path.Combine(_dir, "updates")));
        }
        [Fact]
        public async Task A_detour_to_another_address_is_refused()
        {
            var web = new Web { Answer = r => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_file), RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://githubusercontent.com.example.org/x") } }; await Assert.ThrowsAsync<Updates.Problem>(() => new Updates(Paths, web).Fetch(Updates.Read(Json(), Old)));
            web.Answer = r => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_file), RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://release-assets.githubusercontent.com/x") }; Assert.True(File.Exists(await new Updates(Paths, web).Fetch(Updates.Read(Json(), Old))));
        }
        [Theory] [InlineData(404)] [InlineData(403)] [InlineData(429)] [InlineData(500)] [InlineData(0)]
        public async Task Trouble_is_explained(int code) { var web = new Web { Answer = r => code == 0 ? throw new HttpRequestException("no net") : new HttpResponseMessage((HttpStatusCode)code) }; var e = await Assert.ThrowsAsync<Updates.Problem>(() => new Updates(Paths, web).Look()); Assert.EndsWith(".", e.Message); }
        [Fact]
        public async Task It_asks_by_itself_only_when_told_to_and_once_a_day()
        {
            var web = new Web { Answer = r => { Assert.Equal("api.github.com", r.RequestUri.Host); Assert.Equal("FrutigerAero", r.Headers.UserAgent.ToString()); return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Json("v0.1.0")) }; } }; var n = new Updates(Paths, web); var now = DateTime.UtcNow; Assert.False(n.Due(now)); Assert.Equal(0, web.Asked); n.Change(c => c.Auto = true); Assert.True(n.Due(now)); Assert.Null(await n.Look()); Assert.False(n.Due(now.AddHours(1))); Assert.True(n.Due(now.AddHours(25))); Assert.True(new Updates(Paths, web).Choice.Auto); Assert.True(n.Due(now.AddDays(-3)), "a clock that was wrong does not block it");
        }
        [Fact] public void Windows_Installer_gets_a_quoted_path_and_no_silent_mode() { var a = Updates.Arguments(@"C:\a b\FrutigerAero-Setup-1.9.0.msi"); Assert.StartsWith("/i \"C:\\a b\\FrutigerAero-Setup-1.9.0.msi\" /passive", a); Assert.DoesNotContain("/q", a); }

        [Fact]
        public void Every_icon_is_our_own_idea_or_names_its_source()
        {
            var root = AppDomain.CurrentDomain.BaseDirectory; while (!File.Exists(Path.Combine(root, "TRADEMARKS.md"))) root = Path.GetDirectoryName(root); var icons = Directory.GetFiles(Path.Combine(root, "assets", "Icons", "Apps"), "*.ico").Select(Path.GetFileNameWithoutExtension).ToList(); var named = Credit.All.SelectMany(c => c.Icons).ToList(); var text = File.ReadAllText(Path.Combine(root, "TRADEMARKS.md"));
            Assert.Equal(named.Count, named.Distinct().Count()); Assert.Empty(named.Intersect(Credit.Own)); Assert.Equal(icons.OrderBy(x => x, StringComparer.Ordinal), named.Concat(Credit.Own).OrderBy(x => x, StringComparer.Ordinal)); foreach (var c in Credit.All) Assert.Contains("| " + c.Program + " | " + c.Owner + " |", text);
        }
    }
}
