using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using FrutigerAero.Mail;
using MimeKit;
using Xunit;

namespace FrutigerAero.Tests
{
    public class MailTests : IDisposable
    {
        readonly string _d = Path.Combine(Path.GetTempPath(), "aeromail-" + Guid.NewGuid().ToString("N")); public MailTests() => Directory.CreateDirectory(_d); public void Dispose() => Directory.Delete(_d, true);
        static MimeMessage Html(string html, string text = null) { var m = new MimeMessage(); m.From.Add(new MailboxAddress("Rossi, Anna", "anna@example.org")); m.To.Add(new MailboxAddress("", "me@example.org")); m.Cc.Add(new MailboxAddress("Ben", "ben@example.org")); m.Subject = "Lunch"; m.MessageId = "one@example.org"; m.Body = new BodyBuilder { HtmlBody = html, TextBody = text }.ToMessageBody(); return m; }
        static readonly Account Me = Account.New(Provider.Of("other"), "me@example.org", "Me");

        // --- messages cannot do anything -------------------------------------------------------------------------------------
        [Theory]
        [InlineData("<script>alert(1)</script>ok")] [InlineData("<img src=x onerror=alert(1)>ok")] [InlineData("<a href='javascript:alert(1)'>ok</a>")] [InlineData("<iframe src='https://a.example/'></iframe>ok")] [InlineData("<svg onload=alert(1)><script>alert(1)</script></svg>ok")]
        [InlineData("<form action='https://a.example/'><input name=p type=password><button>go</button></form>ok")] [InlineData("<meta http-equiv=refresh content='0;url=https://a.example/'>ok")] [InlineData("<base href='https://a.example/'>ok")] [InlineData("<link rel=stylesheet href='https://a.example/x.css'>ok")]
        [InlineData("<object data='https://a.example/x'></object><embed src='https://a.example/x'>ok")] [InlineData("<a href='file:///C:/Windows/win.ini'>ok</a>")] [InlineData("<a href='ms-settings:network'>ok</a>")] [InlineData("<SCRIPT SRC=//a.example/x.js></SCRIPT>ok")] [InlineData("<style>@import 'https://a.example/x.css';</style>ok")] [InlineData("<body onload=alert(1)>ok</body>")] [InlineData("<a ping='https://a.example/' href='#x'>ok</a>")]
        public void Nothing_in_a_message_can_run_or_call_home(string html)
        {
            var p = Page.Of(Html(html)); Assert.Contains("ok", p.Html); foreach (var bad in new[] { "alert", "<script", "javascript:", "<iframe", "<form", "<input", "http-equiv", "<base", "<link", "<object", "<embed", "onerror", "onload", "file:", "ms-settings", "@import", "ping=", "a.example" }) Assert.DoesNotContain(bad, p.Inner, StringComparison.OrdinalIgnoreCase);
        }
        [Fact]
        public void Pictures_from_the_internet_are_counted_and_kept_for_later()
        {
            var p = Page.Of(Html("<img src='https://a.example/p.png'><td background='http://a.example/b.png'><div style=\"background:url('https://a.example/c.png')\">x</div><img src='data:image/png;base64,AAAA'><img src='data:text/html,x'>")); Assert.Equal(3, p.Remote); Assert.Contains("https://a.example/p.png", p.Html); Assert.Contains("data:image/png", p.Html); Assert.DoesNotContain("data:text", p.Html);
            Assert.DoesNotContain("https: http:", Page.Policy(false)); Assert.Contains("https: http:", Page.Policy(true)); Assert.Contains("script-src 'none'", Page.Policy(true)); Assert.Contains("form-action 'none'", Page.Policy(true));
        }
        [Fact]
        public void Pictures_inside_a_message_are_shown_and_not_listed_as_attachments()
        {
            var b = new BodyBuilder { HtmlBody = "<p>Look</p><img src=\"cid:pic@x\">" }; var r = b.LinkedResources.Add("a.png", new byte[] { 1, 2, 3 }, new ContentType("image", "png")); r.ContentId = "pic@x"; b.Attachments.Add("plan.pdf", new byte[] { 4 }, new ContentType("application", "pdf")); var m = Html("x"); m.Body = b.ToMessageBody(); var p = Page.Of(m);
            var at = p.Parts.IndexOf(p.Parts.First(x => x.ContentId == "pic@x")); Assert.Contains(Page.Host + "part/" + at, p.Html); Assert.Equal("plan.pdf", ((MimePart)Assert.Single(p.Files)).FileName);
            var d = Draft.Answer(m, p, Me, false, false); d.Html = "<p>Nice</p>"; d.Text = "Nice"; var built = d.Build(Me); Assert.Contains("cid:pic@x", built.HtmlBody); Assert.Single(built.BodyParts, x => x.ContentId == "pic@x"); Assert.Empty(built.Attachments); // an answer carries the picture it quotes, not the files
            var f = Draft.Answer(m, p, Me, false, true).Build(Me); Assert.Equal("plan.pdf", ((MimePart)Assert.Single(f.Attachments)).FileName);
        }
        [Fact] public void Text_becomes_a_page_with_links() { var m = new MimeMessage { Body = new TextPart("plain") { Text = "Hello <b>\nsee https://example.org/a?b=1&c=2 now" } }; var p = Page.Of(m); Assert.Contains("&lt;b&gt;", p.Html); Assert.Contains("href=\"https://example.org/a?b=1&amp;c=2\"", p.Html); }
        [Fact] public void A_page_becomes_text() => Assert.Equal("Title\n\nOne & two\n\n- a\n- b", Page.ToText("<html><head><style>p{color:red}</style></head><h1>Title</h1><p>One &amp;   two</p><ul><li>a</li><li>b</li></ul>"));
        [Fact] public void Names_cannot_turn_the_text_around() { Assert.Equal("exe.gpj x", Session.Clean("\u202Eexe.gpj\u202C\r\n x")); Assert.Equal("", Session.Clean(null)); }

        // --- addresses and answers -------------------------------------------------------------------------------------------
        [Fact]
        public void Addresses_are_read_the_way_people_write_them()
        {
            var l = Draft.Addresses("anna@example.org; Ben Li <ben@example.org>, \"Rossi, Carla\" <carla@example.org>\nANNA@example.org, nobody, x@y", out var wrong); Assert.Equal(new[] { "anna@example.org", "ben@example.org", "carla@example.org" }, l.Select(x => x.Address)); Assert.Equal("Rossi, Carla", l[2].Name); Assert.Equal(new[] { "nobody", "x@y" }, wrong);
        }
        [Fact]
        public void An_answer_goes_to_the_right_people()
        {
            var m = Html("<p>Hi</p>", "Hi"); var p = Page.Of(m); var one = Draft.Answer(m, p, Me, false, false); Assert.Equal("\"Rossi, Anna\" <anna@example.org>", one.To); Assert.Equal("", one.Cc); Assert.Equal("Re: Lunch", one.Subject); Assert.Contains("> Hi", one.QuoteText); var all = Draft.Answer(m, p, Me, true, false); Assert.Equal("Ben <ben@example.org>", all.Cc); // not to oneself
            var b = all.Build(Me); Assert.Equal("one@example.org", b.InReplyTo); Assert.Equal("one@example.org", Assert.Single(b.References)); Assert.EndsWith("@example.org", b.MessageId); Assert.DoesNotContain(Environment.MachineName, b.ToString(), StringComparison.OrdinalIgnoreCase);
            m.Subject = "Re: Lunch"; Assert.Equal("Re: Lunch", Draft.Answer(m, p, Me, false, false).Subject); var f = Draft.Answer(m, p, Me, false, true); Assert.Equal("", f.To); Assert.Equal("Fwd: Re: Lunch", f.Subject); Assert.Null(f.ReplyTo); Assert.DoesNotContain("blockquote", all.Build(Me, false).HtmlBody);
        }
        [Theory]
        [InlineData("a@gmail.com", "gmail")] [InlineData("a@hotmail.it", "outlook")] [InlineData("a@live.com", "outlook")] [InlineData("a@me.com", "icloud")] [InlineData("a@yahoo.it", "yahoo")] [InlineData("a@example.org", null)]
        public void The_address_tells_the_service(string a, string id) => Assert.Equal(id, Provider.ForAddress(a)?.Id);
        [Fact] public void Servers_are_filled_in() { var a = Account.New(Provider.Of("other"), "x@libero.it", ""); Assert.Equal("imapmail.libero.it", a.ImapHost); a = Account.New(Provider.Of("other"), "x@firm.example", ""); Assert.Equal("imap.firm.example", a.ImapHost); a = Account.New(Provider.Of("outlook"), "x@outlook.com", ""); Assert.Equal("smtp-mail.outlook.com", a.SmtpHost); Assert.True(a.Browser); Assert.Equal(Secure.StartTls, a.SmtpSecure); }

        // --- what is kept ----------------------------------------------------------------------------------------------------
        [Fact]
        public void Secrets_are_kept_by_Windows_whatever_their_length()
        {
            var n = "Mail/test-" + Guid.NewGuid().ToString("N"); try { Vault.Save(n, "me", "pässword"); Assert.Equal("pässword", Vault.Load(n)); foreach (var size in new[] { 2399, 2400, 2401, 7000 }) { var s = new string('x', size - 1) + "y"; Vault.Save(n, "me", s); Assert.Equal(s, Vault.Load(n)); } Vault.Save(n, "me", "short"); Assert.Equal("short", Vault.Load(n)); Assert.Equal(1, Vault.RemoveAll(n)); Assert.Null(Vault.Load(n)); } finally { Vault.Remove(n); }
        }
        [System.Runtime.InteropServices.DllImport("advapi32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] static extern bool CredDeleteW(string target, int type, int flags);
        [Fact]
        public void Secrets_go_completely_and_never_those_of_the_installed_program()
        {
            Assert.Equal("Frutiger Aero (test)/", Vault.Prefix); var n = "Mail/test-" + Guid.NewGuid().ToString("N"); try
            {
                Vault.Save(n, "me", new string('x', 7000)); Vault.Save(n + "b", "me", "neighbour"); Assert.True(CredDeleteW(Vault.Prefix + n + " 2", 1, 0)); Assert.True((Vault.Load(n) ?? "").Length < 7000);
                Vault.Remove(n); Assert.Equal("neighbour", Vault.Load(n + "b")); Assert.Equal(1, Vault.RemoveAll(n));
            }
            finally { Vault.RemoveAll(n); }
        }
        [Fact]
        public void No_password_reaches_the_disk_and_removing_an_account_removes_everything()
        {
            var s = new Store(_d); var a = Account.New(Provider.Of("gmail"), "a@gmail.com", "A"); a.Id = "test-" + a.Id; s.Settings.Accounts.Add(a); s.Save(); try { Vault.Save(a.Secret, a.User, "topsecret"); s.SaveFolders(a, new[] { new Folder { Path = "INBOX", Name = "Inbox", Role = Role.Inbox } }); foreach (var f in Directory.GetFiles(_d, "*", SearchOption.AllDirectories)) Assert.DoesNotContain("topsecret", File.ReadAllText(f)); Assert.Single(new Store(_d).Settings.Accounts); s.Remove(a); Assert.False(Directory.Exists(s.Dir(a))); Assert.Null(Vault.Load(a.Secret)); Assert.Empty(new Store(_d).Settings.Accounts); } finally { Vault.Remove(a.Secret); }
        }
        [Fact] public void People_are_suggested_by_name_and_address() { var s = new Store(_d); s.Meet("Anna Rossi", "anna@example.org"); s.Meet("Ben Li", "ben@example.org", 5); s.Meet("", "rosa@example.org"); Assert.Equal(new[] { "anna@example.org", "rosa@example.org" }, s.Suggest("ros").Select(c => c.Address)); Assert.Equal("ben@example.org", s.Suggest("li").Single().Address); s.SavePeople(); Assert.Single(new Store(_d).Suggest("anna")); }
        [Fact] public void Folders_stand_in_the_usual_order() { Folder F(string p, Role r = Role.Normal, int d = 0) => new Folder { Path = p, Name = p, Role = r, Depth = d }; Assert.Equal("INBOX,Drafts,Sent,Trash,Family,Work,Work/2026", string.Join(",", Session.Sorted(new List<Folder> { F("Work"), F("Trash", Role.Trash), F("Family"), F("Sent", Role.Sent), F("INBOX", Role.Inbox), F("Work/2026", Role.Normal, 1), F("Drafts", Role.Drafts) }).Select(f => f.Path))); }
        [Theory] [InlineData("127.0.0.1", true)] [InlineData("localhost", true)] [InlineData("::1", true)] [InlineData("mail.example.org", false)] [InlineData("127.0.0.1.example.org", false)] [InlineData("localhost.example.org", false)] public void Only_this_computer_may_do_without_protection(string host, bool local) => Assert.Equal(local, Session.Local(host));

        // --- signing in with the browser ---------------------------------------------------------------------------------------
        sealed class Service : IDisposable
        {
            readonly HttpListener _l = new HttpListener(); public readonly string Root; public readonly List<Dictionary<string, string>> Asked = new List<Dictionary<string, string>>(); public Func<Dictionary<string, string>, Tuple<int, string>> Reply;
            public Service() { for (int i = 0; ; i++) { Root = "http://127.0.0.1:" + new Random(Guid.NewGuid().GetHashCode()).Next(20000, 60000) + "/"; _l.Prefixes.Clear(); _l.Prefixes.Add(Root); try { _l.Start(); break; } catch (HttpListenerException) when (i < 9) { } } Task.Run(async () => { while (_l.IsListening) try { var c = await _l.GetContextAsync(); var q = OAuth.Query("GET /?" + new StreamReader(c.Request.InputStream).ReadToEnd() + " x"); Asked.Add(q); var r = Reply(q); c.Response.StatusCode = r.Item1; var b = Encoding.UTF8.GetBytes(r.Item2); c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close(); } catch (Exception e) when (e is HttpListenerException || e is ObjectDisposedException || e is InvalidOperationException) { } }); }
            public void Dispose() => _l.Close(); public OAuthService Of() => new OAuthService { Name = "Test", Authorize = "http://unused/auth", Token = Root, Scope = "mail offline", Extra = "", Redirect = "http://127.0.0.1:{0}/", ScopeAgain = true };
        }
        static string B64(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        [Fact]
        public async Task Browser_sign_in_works_and_proves_itself()
        {
            using (var s = new Service()) using (var http = new HttpClient())
            {
                s.Reply = q => Tuple.Create(200, "{\"access_token\":\"A" + s.Asked.Count + "\",\"refresh_token\":\"R" + s.Asked.Count + "\",\"expires_in\":3600,\"token_type\":\"Bearer\"}"); var o = new OAuth(s.Of(), "client", null); string kept = null; o.Renewed += r => kept = r; Dictionary<string, string> ask = null; string page = null; HttpStatusCode stranger = 0;
                await o.SignIn("me@example.org", url => Task.Run(async () => { ask = OAuth.Query("GET " + url.Substring(url.IndexOf("/auth", StringComparison.Ordinal)) + " x"); stranger = (await http.GetAsync(ask["redirect_uri"] + "?code=evil&state=wrong")).StatusCode; page = await http.GetStringAsync(ask["redirect_uri"] + "?code=good%2F1&state=" + ask["state"]); }), CancellationToken.None);
                Assert.Equal(HttpStatusCode.NotFound, stranger); await Task.Delay(100); Assert.Contains("You are signed in", page); Assert.Equal("S256", ask["code_challenge_method"]); Assert.Equal("me@example.org", ask["login_hint"]); var t = Assert.Single(s.Asked); Assert.Equal("good/1", t["code"]); using (var h = System.Security.Cryptography.SHA256.Create()) Assert.Equal(ask["code_challenge"], B64(h.ComputeHash(Encoding.ASCII.GetBytes(t["code_verifier"]))));
                Assert.Equal("R1", kept); Assert.Equal("A1", await o.Access(CancellationToken.None)); Assert.Single(s.Asked); Assert.Equal("A2", await o.Access(CancellationToken.None, true)); Assert.Equal("R1", s.Asked[1]["refresh_token"]); Assert.Equal("R2", kept);
                s.Reply = q => Tuple.Create(400, "{\"error\":\"invalid_grant\",\"error_description\":\"expired\"}"); var e = await Assert.ThrowsAsync<SignInException>(() => o.Access(CancellationToken.None, true)); Assert.True(e.Again); Assert.True(Session.NeedsUser(e));
            }
        }
        [Fact] public async Task Cancelling_in_the_browser_is_understood() { using (var s = new Service()) using (var http = new HttpClient()) { var o = new OAuth(s.Of(), "client", null); var e = await Assert.ThrowsAsync<SignInException>(() => o.SignIn(null, url => Task.Run(async () => { var a = OAuth.Query("GET " + url.Substring(url.IndexOf("/auth", StringComparison.Ordinal)) + " x"); await http.GetAsync(a["redirect_uri"] + "?error=access_denied&state=" + a["state"]); }), CancellationToken.None)); Assert.Contains("cancelled", e.Message); Assert.Empty(s.Asked); } }
        /// <summary>Browsers open connections they never use, and may hang up without reading the reply page.</summary>
        [Fact]
        public async Task A_browser_that_hangs_up_early_does_not_lose_the_answer()
        {
            using (var s = new Service()) { var e = await Assert.ThrowsAsync<SignInException>(() => new OAuth(s.Of(), "client", null).SignIn(null, url => Task.Run(async () =>
            {
                var a = OAuth.Query("GET " + url.Substring(url.IndexOf("/auth", StringComparison.Ordinal)) + " x"); int port = new Uri(a["redirect_uri"]).Port; for (int i = 0; i < 5; i++) using (var c = new System.Net.Sockets.TcpClient()) { c.Connect(IPAddress.Loopback, port); c.LingerState = new System.Net.Sockets.LingerOption(true, 0); }
                var last = new System.Net.Sockets.TcpClient(); last.Connect(IPAddress.Loopback, port); var b = Encoding.ASCII.GetBytes("GET /?error=access_denied&state=" + a["state"] + " HTTP/1.1\r\n\r\n"); await last.GetStream().WriteAsync(b, 0, b.Length); await Task.Delay(300); last.LingerState = new System.Net.Sockets.LingerOption(true, 0); last.Close();
            }), new CancellationTokenSource(20000).Token)); Assert.Contains("cancelled", e.Message); }
        }
        [Fact] public async Task Sign_in_can_be_broken_off() { var c = new CancellationTokenSource(200); await Assert.ThrowsAnyAsync<OperationCanceledException>(() => new OAuth(new OAuthService { Name = "Test", Authorize = "http://unused/auth", Token = "http://127.0.0.1:1/", Scope = "x", Extra = "", Redirect = "http://127.0.0.1:{0}/" }, "client", null).SignIn(null, u => { }, c.Token)); }
    }
}
