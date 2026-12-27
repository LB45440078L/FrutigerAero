using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FrutigerAero.Mail;
using MailKit;
using MimeKit;
using Xunit;

namespace FrutigerAero.Tests
{
    /// <summary>Run only while a throw-away mail server (GreenMail) listens on this computer: FRUTIGER_AERO_MAILSERVER=1. No real mailbox is ever used.</summary>
    public sealed class ServerFactAttribute : FactAttribute { public ServerFactAttribute() { if (Environment.GetEnvironmentVariable("FRUTIGER_AERO_MAILSERVER") != "1") Skip = "Needs the local test mail server"; } }

    public class MailServerTests : IDisposable
    {
        readonly string _d = Path.Combine(Path.GetTempPath(), "aeromail-" + Guid.NewGuid().ToString("N")); readonly Store _s; readonly System.Collections.Generic.List<Account> _made = new System.Collections.Generic.List<Account>(); static int _n;
        public MailServerTests() { Directory.CreateDirectory(_d); _s = new Store(_d); } public void Dispose() { foreach (var a in _made) Vault.Remove(a.Secret); try { Directory.Delete(_d, true); } catch (IOException) { } }
        /// <summary>The server is started with the mailboxes u1 to u20; every test takes fresh ones.</summary>
        Account Box(bool tls = true) { var name = "u" + Interlocked.Increment(ref _n) + "@example.org"; var a = Account.New(Provider.Of("other"), name, "Test"); a.Id = "test-" + a.Id; a.ImapHost = a.SmtpHost = "127.0.0.1"; a.ImapPort = tls ? 3993 : 3143; a.SmtpPort = tls ? 3465 : 3025; a.ImapSecure = a.SmtpSecure = tls ? Secure.Tls : Secure.None; Vault.Save(a.Secret, a.User, "pw"); _made.Add(a); return a; }
        async Task Put(Session from, Account to, string subject, string html = null, string file = null) { var d = new Draft { To = to.Address, Subject = subject, Html = html ?? "<p>Hello</p>", Text = "Hello" }; if (file != null) d.Files.Add(file); from.Queue(d.Build(from.Account)); Assert.Equal(1, await from.Flush()); }

        [ServerFact]
        public async Task A_message_goes_out_and_arrives()
        {
            Account a = Box(), b = Box(false); using (var sa = new Session(a, _s)) using (var sb = new Session(b, _s))
            {
                await sa.Test(CancellationToken.None); await sb.Test(CancellationToken.None); var folders = await sb.ReadFolders(); var inbox = folders[0]; Assert.Equal(Role.Inbox, inbox.Role); Assert.Empty(await sb.Sync(inbox)); Assert.Empty(inbox.Heads);
                var file = Path.Combine(_d, "plan.txt"); File.WriteAllText(file, "the plan"); await Put(sa, b, "Grüße 你好", "<p><b>Hello</b></p>", file); Assert.Empty(_s.Waiting(a)); await sb.Sync(inbox); var h = Assert.Single(inbox.Heads); Assert.Equal("Grüße 你好", h.Subject); Assert.Equal("Test", h.From); Assert.True(h.Files); Assert.False(h.Seen); Assert.Equal(1, inbox.Unread);
                var m = await sb.Read(inbox, h.Uid, CancellationToken.None); var p = Page.Of(m); Assert.Contains("<b>Hello</b>", p.Html); Assert.Equal("plan.txt", ((MimePart)Assert.Single(p.Files)).FileName); Assert.DoesNotContain(Environment.MachineName, m.ToString(), StringComparison.OrdinalIgnoreCase); Assert.True(sb.Has(inbox, h.Uid));
                await Put(sa, b, "Second"); var fresh = await sb.Sync(inbox); Assert.Equal("Second", Assert.Single(fresh).Subject); Assert.Equal(2, inbox.Heads.Count); Assert.Empty(await sb.Sync(inbox)); Assert.Contains(_s.Suggest(b.Address.Split('@')[0]), c => c.Address == b.Address);
            }
        }
        [ServerFact]
        public async Task Flags_folders_deleting_and_the_kept_list()
        {
            Account a = Box(), b = Box(); using (var sa = new Session(a, _s)) using (var sb = new Session(b, _s)) using (var other = new Session(b, new Store(Path.Combine(_d, "second"))))
            {
                for (int i = 1; i <= 3; i++) await Put(sa, b, "No " + i); var inbox = (await sb.ReadFolders())[0]; await sb.Sync(inbox); var first = inbox.Heads.First(h => h.Subject == "No 1"); await sb.Mark(inbox, new[] { first }, MessageFlags.Seen, true); await sb.Mark(inbox, new[] { first }, MessageFlags.Flagged, true); var i2 = (await other.ReadFolders())[0]; await other.Sync(i2); var o = i2.Heads.First(h => h.Subject == "No 1"); Assert.True(o.Seen && o.Flagged); Assert.Equal(2, i2.Unread);
                var gone = inbox.Heads.First(h => h.Subject == "No 2"); await sb.Read(inbox, gone.Uid, CancellationToken.None); await sb.Move(inbox, new[] { gone }, null); Assert.False(sb.Has(inbox, gone.Uid)); await other.Sync(i2); Assert.DoesNotContain(i2.Heads, h => h.Subject == "No 2"); Assert.Equal(2, i2.Heads.Count);
                var again = new Folder { Path = inbox.Path, Role = Role.Inbox }; new Store(_d).LoadList(b, again); Assert.Equal(inbox.Validity, again.Validity); Assert.Contains(again.Heads, h => h.Subject == "No 3"); // there without a connection
                Assert.Equal("No 3", Assert.Single(await sb.Search(inbox, "No 3", CancellationToken.None)).Subject); await sb.Empty(inbox); await other.Sync(i2); Assert.Empty(i2.Heads);
            }
        }
        [ServerFact]
        public async Task Without_a_server_mail_waits_in_the_outbox()
        {
            Account a = Box(), b = Box(); var port = a.SmtpPort; a.SmtpPort = 1; using (var sa = new Session(a, _s)) using (var sb = new Session(b, _s))
            {
                sa.Queue(new Draft { To = b.Address, Subject = "Later", Html = "x", Text = "x" }.Build(a)); var e = await Assert.ThrowsAnyAsync<Exception>(() => sa.Flush()); Assert.True(Session.Ordinary(e)); Assert.Contains("does not answer", Session.Explain(e, a)); Assert.Single(_s.Waiting(a)); a.SmtpPort = port; Assert.Equal(1, await sa.Flush()); Assert.Empty(_s.Waiting(a)); var inbox = (await sb.ReadFolders())[0]; await sb.Sync(inbox); Assert.Equal("Later", Assert.Single(inbox.Heads).Subject);
            }
        }
        [ServerFact]
        public async Task New_mail_is_noticed_at_once_and_a_wrong_password_is_explained()
        {
            Account a = Box(), b = Box(); using (var sa = new Session(a, _s)) using (var sb = new Session(b, _s))
            {
                await sb.ReadFolders(); var rang = new TaskCompletionSource<bool>(); var watch = sb.Watch(() => rang.TrySetResult(true)); await Task.Delay(1500); await Put(sa, b, "Ring"); Assert.Same(rang.Task, await Task.WhenAny(rang.Task, Task.Delay(8000)));
                Vault.Save(b.Secret, b.User, "wrong"); using (var bad = new Session(b, _s)) { var e = await Assert.ThrowsAnyAsync<Exception>(() => bad.ReadFolders()); Assert.True(Session.NeedsUser(e)); Assert.Contains("not accepted", Session.Explain(e, b)); }
            }
        }
        [ServerFact]
        public async Task Long_lists_come_in_portions_and_drafts_are_replaced()
        {
            Account a = Box(false); using (var s = new Session(a, _s))
            {
                await s.ReadFolders(); using (var c = new MailKit.Net.Imap.ImapClient()) { await c.ConnectAsync("127.0.0.1", 3143, MailKit.Security.SecureSocketOptions.None); await c.AuthenticateAsync(a.User, "pw"); var top = c.GetFolder(c.PersonalNamespaces[0]); await top.CreateAsync("Drafts", true); for (int i = 1; i <= 170; i++) await c.Inbox.AppendAsync(new AppendRequest(new Draft { To = a.Address, Subject = "n" + i, Html = "x", Text = "x" }.Build(a))); await c.DisconnectAsync(true); }
                var f = await s.ReadFolders(); await s.Sync(f[0]); Assert.Equal(Session.Portion, f[0].Heads.Count); Assert.True(f[0].More); Assert.Equal(20, await s.Older(f[0])); Assert.False(f[0].More); Assert.Equal(170, f[0].Heads.Select(h => h.Uid).Distinct().Count());
                Assert.Equal(Role.Drafts, s.Find(Role.Drafts).Role); var one = await s.SaveDraft(new Draft { Subject = "v1", Html = "a", Text = "a" }.Build(a), 0); await s.SaveDraft(new Draft { Subject = "v2", Html = "b", Text = "b" }.Build(a), one); var d = s.Find(Role.Drafts); await s.Sync(d); if (one != 0) Assert.Equal("v2", Assert.Single(d.Heads).Subject); else Assert.Contains(d.Heads, h => h.Subject == "v2");
            }
        }
    }
}
