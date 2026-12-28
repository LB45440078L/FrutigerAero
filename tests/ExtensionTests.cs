using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FrutigerAero.Web;
using Xunit;

namespace FrutigerAero.Tests
{
    /// <summary>Packages of extensions, made and signed here as a store does it, and then spoiled in every way that matters.</summary>
    public sealed class ExtensionTests : IDisposable
    {
        readonly string _dir = Path.Combine(Path.GetTempPath(), "fa-ext-" + Guid.NewGuid().ToString("N")); public ExtensionTests() { Directory.CreateDirectory(_dir); Extensions.Shops[Shop] = Hex(Sha(ShopKey)); } public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }
        const string Shop = "Test shop", Manifest = "{\"manifest_version\":3,\"name\":\"__MSG_title__\",\"default_locale\":\"en\",\"description\":\"A  test\",\"version\":\"1.2\",\"permissions\":[\"tabs\",\"storage\",\"nativeMessaging\"],\"host_permissions\":[\"https://*.garden.example/*\"],\"icons\":{\"16\":\"a.png\",\"64\":\"b.png\"},\"action\":{\"default_popup\":\"panel.html\"},\"options_ui\":{\"page\":\"options.html\"}}";
        static readonly RSACng Maker = new RSACng(2048), Other = new RSACng(2048); static readonly ECDsaCng Store = new ECDsaCng(ECCurve.NamedCurves.nistP256), Thief = new ECDsaCng(ECCurve.NamedCurves.nistP256); static byte[] ShopKey => Spki(Store);
        static byte[] Sha(byte[] b) { using (var h = SHA256.Create()) return h.ComputeHash(b); } static string Hex(byte[] b) => string.Concat(b.Select(x => x.ToString("x2"))); static byte[] J(params byte[][] p) => p.SelectMany(x => x).ToArray();
        static byte[] Der(byte tag, byte[] v) => J(new[] { tag }, v.Length < 128 ? new[] { (byte)v.Length } : v.Length < 256 ? new byte[] { 0x81, (byte)v.Length } : new byte[] { 0x82, (byte)(v.Length >> 8), (byte)v.Length }, v); static byte[] Int(byte[] v) { v = v.SkipWhile(x => x == 0).ToArray(); return Der(2, v[0] > 127 ? J(new byte[] { 0 }, v) : v); }
        static byte[] Spki(RSA r) { var p = r.ExportParameters(false); return Der(0x30, J(new byte[] { 0x30, 13, 6, 9, 0x2A, 0x86, 0x48, 0x86, 0xF7, 13, 1, 1, 1, 5, 0 }, Der(3, J(new byte[] { 0 }, Der(0x30, J(Int(p.Modulus), Int(p.Exponent))))))); }
        static byte[] Spki(ECDsa e) { var q = e.ExportParameters(false).Q; return J(Enumerable.Range(0, 27).Select(i => Convert.ToByte("3059301306072a8648ce3d020106082a8648ce3d03010703420004".Substring(i * 2, 2), 16)).ToArray(), q.X, q.Y); }
        static byte[] Num(int n) { var l = new List<byte>(); while (n > 127) { l.Add((byte)(n & 127 | 128)); n >>= 7; } l.Add((byte)n); return l.ToArray(); } static byte[] Field(int id, byte[] v) => J(Num(id << 3 | 2), Num(v.Length), v);
        static string Id(RSA r) => Extensions.Name(Spki(r)); static byte[] Zip(params string[] files) { var m = new MemoryStream(); using (var z = new ZipArchive(m, ZipArchiveMode.Create, true)) for (int i = 0; i < files.Length; i += 2) using (var w = new StreamWriter(z.CreateEntry(files[i]).Open())) w.Write(files[i + 1]); return m.ToArray(); }
        static byte[] Good(string manifest = Manifest) => Zip("manifest.json", manifest, "_locales/en/messages.json", "{\"Title\":{\"message\":\"Meadow filter\"}}", "b.png", "x", "js/a.js", "let a", "_metadata/verified.json", "{}");
        static byte[] Pack(byte[] zip, RSA maker = null, ECDsa shop = null, string id = null)
        {
            maker = maker ?? Maker; shop = shop ?? Store; var name = Enumerable.Range(0, 16).Select(i => (byte)((id ?? Id(maker))[i * 2] - 'a' << 4 | (id ?? Id(maker))[i * 2 + 1] - 'a')).ToArray(); var data = Field(1, name); var hash = Sha(J(Encoding.ASCII.GetBytes("CRX3 SignedData\0"), BitConverter.GetBytes(data.Length), data, zip));
            var ec = shop.SignHash(hash); var head = J(Field(2, J(Field(1, Spki(maker)), Field(2, maker.SignHash(hash, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)))), Field(3, J(Field(1, Spki(shop)), Field(2, Der(0x30, J(Int(ec.Take(32).ToArray()), Int(ec.Skip(32).ToArray())))))), Field(10000, data)); return J(Encoding.ASCII.GetBytes("Cr24"), BitConverter.GetBytes(3), BitConverter.GetBytes(head.Length), head, zip);
        }
        string To => Path.Combine(_dir, "out"); void Refused(byte[] crx, string why, string id = null) { var e = Assert.Throws<ExtensionProblem>(() => Extensions.Unpack(crx, Shop, id ?? Id(Maker), To)); Assert.Contains(why, e.Message); Assert.False(Directory.Exists(To)); }

        [Fact] public void A_signed_package_is_unpacked_and_described()
        {
            var e = Extensions.Unpack(Pack(Good()), Shop, Id(Maker), To); Assert.Equal(new[] { "Meadow filter", "1.2", "A test", "panel.html", "options.html", "b.png", Id(Maker), Shop }, new[] { e.Name, e.Version, e.About, e.Panel, e.Options, e.Icon, e.Id, e.Store });
            Assert.Equal(new[] { "Read and change garden.example", "See which pages you open", Extension.Helper }, e.May); Assert.True(File.Exists(Path.Combine(To, "js", "a.js"))); Assert.False(Directory.Exists(Path.Combine(To, "_metadata"))); Assert.Contains(Convert.ToBase64String(Spki(Maker)), File.ReadAllText(Path.Combine(To, "manifest.json")).Replace("\\/", "/"));
        }
        [Fact] public void A_changed_package_is_refused()
        {
            var ok = Pack(Good()); foreach (var at in new[] { ok.Length - 1, ok.Length - 40, ok.Length / 2 + 400 }) { var b = (byte[])ok.Clone(); b[at] ^= 1; Refused(b, "signature"); } Refused(J(ok, new byte[] { 0 }), "signature"); Refused(ok.Take(ok.Length - 10).ToArray(), "signature"); Refused(ok.Take(100).ToArray(), "damaged"); Refused(new byte[5], "not a package"); Refused(Good(), "not a package");
        }
        [Fact] public void Only_the_maker_and_the_shop_together_are_enough()
        {
            Refused(Pack(Good(), null, Thief), "signature of the Test shop"); Refused(Pack(Good(), Other), "belongs to another"); Refused(Pack(Good(), Other, null, Id(Maker)), "its maker"); Refused(Pack(Good()), "belongs to another", Id(Other)); foreach (var known in new[] { Extensions.Google, Extensions.Microsoft }) Assert.Throws<ExtensionProblem>(() => Extensions.Unpack(Pack(Good()), known, Id(Maker), To));
        }
        [Theory] [InlineData("../outside.js")] [InlineData("a/../../outside.js")] [InlineData("c:/outside.js")] [InlineData("/outside.js")] [InlineData("a.js:hidden")] public void Files_stay_in_their_folder(string name) { Refused(Pack(Zip("manifest.json", Manifest, name, "x")), "not allowed"); Assert.False(File.Exists(Path.Combine(_dir, "outside.js"))); }
        [Fact] public void Themes_apps_and_nonsense_are_refused() { Refused(Pack(Good("{\"theme\":{},\"version\":\"1\"}")), "theme"); Refused(Pack(Good("{\"app\":{},\"version\":\"1\"}")), "app"); Refused(Pack(Good("not json")), "damaged"); Refused(Pack(Zip("a.js", "x")), "no description"); Refused(Pack(Encoding.ASCII.GetBytes("no archive")), "damaged"); }
        [Fact] public void Remarks_in_a_manifest_are_no_problem() { var e = Extensions.Unpack(Pack(Good("{ // a remark\n\"name\":\"A // b\", /* more */ \"version\":\"1\",\"manifest_version\":2,\"browser_action\":{\"default_popup\":\"../x.html\"}}")), Shop, Id(Maker), To); Assert.Equal("A // b", e.Name); Assert.Equal(2, e.Kind); Assert.Equal("x.html", e.Panel); /* never above its folder */ }

        [Theory] [InlineData("https://chromewebstore.google.com/detail/ublock-origin-lite/ddkjiahejlhfcafbddmgiahcphecmpfh?hl=en", Extensions.Google)] [InlineData("https://chromewebstore.google.com/detail/ddkjiahejlhfcafbddmgiahcphecmpfh", Extensions.Google)] [InlineData("https://chrome.google.com/webstore/detail/x/ddkjiahejlhfcafbddmgiahcphecmpfh", Extensions.Google)] [InlineData("https://microsoftedge.microsoft.com/addons/detail/x/ddkjiahejlhfcafbddmgiahcphecmpfh", Extensions.Microsoft)] [InlineData("ddkjiahejlhfcafbddmgiahcphecmpfh", Extensions.Google)]
        public void The_page_of_an_extension_is_recognised(string url, string shop) { var f = Extensions.Find(url); Assert.Equal(shop, f.Value.Key); Assert.Equal("ddkjiahejlhfcafbddmgiahcphecmpfh", f.Value.Value); }
        [Theory] [InlineData("https://chromewebstore.google.com.evil.example/detail/x/ddkjiahejlhfcafbddmgiahcphecmpfh")] [InlineData("http://chromewebstore.google.com/detail/x/ddkjiahejlhfcafbddmgiahcphecmpfh")] [InlineData("https://chromewebstore.google.com/detail/x/ddkjiahejlhfcafbddmgiahcphecmpfz")] [InlineData("https://example.org/detail/x/ddkjiahejlhfcafbddmgiahcphecmpfh")] [InlineData("https://chromewebstore.google.com/category/extensions")] [InlineData("")] [InlineData(null)]
        public void Other_pages_are_not(string url) => Assert.Null(Extensions.Find(url));

        [Fact] public void What_a_new_version_may_do_beyond_the_old_is_noticed()
        {
            Extension E(params string[] may) => new Extension { May = may.ToList() }; Assert.Empty(E("a", "b").More(E("b"))); Assert.Equal(new[] { "c" }, E("a").More(E("a", "c"))); Assert.Empty(E(Extension.Everywhere).More(E("Read and change garden.example"))); Assert.Equal(new[] { Extension.Helper }, E(Extension.Everywhere).More(E(Extension.Everywhere, Extension.Helper))); Assert.Equal(new[] { "Read and change cookies" }, E(Extension.Everywhere).More(E("Read and change cookies"))); Assert.Equal(new[] { Extension.Everywhere }, E("Read and change garden.example").More(E(Extension.Everywhere)));
        }

        /// <summary>A store in memory.</summary>
        sealed class Net : HttpMessageHandler
        {
            public string Version = "1.2", Where = "https://clients2.googleusercontent.com/x.crx", Status = "ok"; public byte[] Crx; public readonly List<string> Asked = new List<string>(); public string Id;
            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) { var u = r.RequestUri.ToString(); Asked.Add(u); var have = Uri.UnescapeDataString(r.RequestUri.Query).Contains("v=" + Version); HttpContent b = u.Contains("x.crx") ? new ByteArrayContent(Crx) : (HttpContent)new StringContent("<?xml version=\"1.0\"?><gupdate xmlns=\"http://www.google.com/update2/response\"><app appid=\"" + Id + "\" status=\"" + Status + "\">" + (have ? "<updatecheck status=\"noupdate\"/>" : "<updatecheck status=\"ok\" version=\"" + Version + "\" codebase=\"" + Where + "\"/>") + "</app></gupdate>"); return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = b }); }
        }
        [Fact] public async Task The_shelf_fetches_keeps_and_replaces()
        {
            var id = Id(Maker); var net = new Net { Id = id, Crx = Pack(Good()) }; var s = new ExtensionShelf(_dir, net); var e = await s.Fetch(Shop, id, "0", "159.0.1.2"); Assert.Empty(s.All); Assert.True(s.Take(e)); Assert.Single(s.All); Assert.True(File.Exists(Path.Combine(s.FolderOf(id), "manifest.json"))); Assert.Null(await s.Fetch(Shop, id, "1.2", "159.0.1.2"));
            net.Version = "1.3"; net.Crx = Pack(Good(Manifest.Replace("1.2", "1.3"))); s[id].On = false; var n = await s.Fetch(Shop, id, "1.2", "159.0.1.2"); Assert.Null(s.Waiting(id)); Assert.False(s.Take(n)); Assert.Equal("1.3", s.Waiting(id)); Assert.Equal("1.2", s[id].Version); Assert.Equal("1.2", Extension.Read(s.FolderOf(id)).Version); // still in use
            s = new ExtensionShelf(_dir, net); s.Settle(); Assert.Equal("1.3", s[id].Version); Assert.True(s[id].Fresh); Assert.False(s[id].On); Assert.Equal(Shop, s[id].Store); Assert.Equal("1.3", Extension.Read(s.FolderOf(id)).Version); Assert.Single(Directory.GetDirectories(Path.Combine(_dir, "extensions"))); s.Remove(id); Assert.Empty(new ExtensionShelf(_dir, net).All); Assert.Empty(Directory.GetDirectories(Path.Combine(_dir, "extensions")));
        }
        [Fact] public async Task The_shelf_refuses_what_a_store_should_not_say()
        {
            var id = Id(Maker); var net = new Net { Id = id, Crx = Pack(Good()), Where = "https://evil.example/x.crx" }; var s = new ExtensionShelf(_dir, net); await Assert.ThrowsAsync<ExtensionProblem>(() => s.Fetch(Shop, id, "0", "159")); Assert.DoesNotContain(net.Asked, u => u.Contains("evil")); net.Where = "file:///c:/x.crx"; await Assert.ThrowsAsync<ExtensionProblem>(() => s.Fetch(Shop, id, "0", "159")); net.Status = "error-unknownApplication"; await Assert.ThrowsAsync<ExtensionProblem>(() => s.Fetch(Shop, id, "0", "159"));
            net.Status = "ok"; net.Where = "https://clients2.googleusercontent.com/x.crx"; net.Crx = Pack(Good("{\"version\":\"1\",\"minimum_chrome_version\":\"200\"}")); Assert.Contains("newer version of the engine", (await Assert.ThrowsAsync<ExtensionProblem>(() => s.Fetch(Shop, id, "0", "159.0.1.2"))).Message); Assert.Empty(Directory.GetDirectories(Path.Combine(_dir, "extensions"))); File.WriteAllText(Path.Combine(_dir, "extensions", "extensions.json"), "[{\"Id\":\"..\\\\..\\\\x\"},{\"Id\":\"" + id + "\"}]"); Assert.Empty(new ExtensionShelf(_dir, net).All);
        }
    }
}
