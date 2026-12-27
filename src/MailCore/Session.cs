using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using MailKit;
using MailKit.Net.Imap;
using MailKit.Net.Smtp;
using MailKit.Search;
using MailKit.Security;
using MimeKit;

namespace FrutigerAero.Mail
{
    /// <summary>
    /// The connection of one account. Everything it does is asked for one after the other, so nothing here needs a lock of its own, and a lost connection is opened
    /// again by the next wish. Lists and messages are kept in the <see cref="Store"/>, so that they can be read without a connection.
    /// </summary>
    public sealed class Session : IDisposable
    {
        public const int Portion = 150; public readonly Account Account; readonly Store _store; readonly ImapClient _imap; readonly SemaphoreSlim _turn = new SemaphoreSlim(1, 1); readonly CancellationTokenSource _end = new CancellationTokenSource(); OAuth _oauth; public List<Folder> Folders; volatile bool _over;
        public Session(Account a, Store s, OAuth oauth = null) { Account = a; _store = s; _oauth = oauth; _imap = new ImapClient { Timeout = 60000 }; Prepare(_imap, a.ImapHost); Folders = s.Folders(a); }
        public CancellationToken End => _end.Token; public bool Online => _imap.IsAuthenticated;
        public void Dispose() { if (_over) return; _over = true; _end.Cancel(); Task.Run(async () => { if (await _turn.WaitAsync(3000).ConfigureAwait(false)) try { if (_imap.IsConnected) await _imap.DisconnectAsync(true, new CancellationTokenSource(2000).Token).ConfigureAwait(false); } catch (Exception e) when (Ordinary(e)) { } _imap.Dispose(); }); }

        // --- connecting ------------------------------------------------------------------------------------------------------
        public static bool Local(string host) => host != null && (host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || IPAddress.TryParse(host.Trim('[', ']'), out var ip) && IPAddress.IsLoopback(ip));
        /// <summary>Certificates must be right. The two exceptions: a server on this very computer (a mail bridge) may sign for itself, and a list of withdrawn certificates that cannot be reached does not cut the user off.</summary>
        static void Prepare(MailService c, string host) => c.ServerCertificateValidationCallback = (o, cert, chain, e) => e == SslPolicyErrors.None || Local(host) || e == SslPolicyErrors.RemoteCertificateChainErrors && chain != null && chain.ChainStatus.Length > 0 && chain.ChainStatus.All(s => (s.Status & ~(X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.OfflineRevocation)) == 0);
        static SecureSocketOptions Way(Secure s, string host) { if (s == Secure.Tls) return SecureSocketOptions.SslOnConnect; if (s == Secure.StartTls) return SecureSocketOptions.StartTls; if (!Local(host)) throw new SignInException("An unprotected connection is only allowed to a server on this computer. Please choose TLS or STARTTLS."); return SecureSocketOptions.None; }
        async Task Login(MailService c, string user, CancellationToken stop)
        {
            if (Account.Browser)
            {
                if (_oauth == null) throw new SignInException("Please sign in again.", true);
                try { await c.AuthenticateAsync(new SaslMechanismOAuth2(user, await _oauth.Access(stop).ConfigureAwait(false)), stop).ConfigureAwait(false); }
                catch (AuthenticationException) when (c.IsConnected) { await c.AuthenticateAsync(new SaslMechanismOAuth2(user, await _oauth.Access(stop, true).ConfigureAwait(false)), stop).ConfigureAwait(false); } // the token was withdrawn early
            }
            else { var p = Vault.Load(Account.Secret); if (p == null) throw new SignInException("The password is missing. Please enter it again.", true); await c.AuthenticateAsync(user, p, stop).ConfigureAwait(false); }
        }
        async Task Connect(ImapClient c, CancellationToken stop)
        {
            if (c.IsConnected && c.IsAuthenticated) return; if (c.IsConnected) await c.DisconnectAsync(false, stop).ConfigureAwait(false); await c.ConnectAsync(Account.ImapHost, Account.ImapPort, Way(Account.ImapSecure, Account.ImapHost), stop).ConfigureAwait(false);
            try { await Login(c, Account.User, stop).ConfigureAwait(false); }
            catch (AuthenticationException) when (Account.Provider == "icloud" && Account.User.Contains("@")) { if (!c.IsConnected) await c.ConnectAsync(Account.ImapHost, Account.ImapPort, Way(Account.ImapSecure, Account.ImapHost), stop).ConfigureAwait(false); await Login(c, Account.User.Split('@')[0], stop).ConfigureAwait(false); } // some iCloud mailboxes want the name only
        }
        async Task<T> Turn<T>(Func<CancellationToken, Task<T>> work, CancellationToken stop = default(CancellationToken))
        {
            using (var both = CancellationTokenSource.CreateLinkedTokenSource(stop, _end.Token))
            {
                await _turn.WaitAsync(both.Token).ConfigureAwait(false);
                try
                {
                    for (int attempt = 0; ; attempt++) try { await Connect(_imap, both.Token).ConfigureAwait(false); return await work(both.Token).ConfigureAwait(false); }
                        catch (Exception e) when (attempt == 0 && !both.IsCancellationRequested && (e is IOException || e is ServiceNotConnectedException || e is ImapProtocolException || e is SocketException && _imap.IsConnected)) { await Close().ConfigureAwait(false); } // servers hang up after a while: once more from the start
                }
                finally { _turn.Release(); }
            }
        }
        async Task Close() { try { await _imap.DisconnectAsync(false).ConfigureAwait(false); } catch (Exception e) when (Ordinary(e)) { } }
        Task Turn(Func<CancellationToken, Task> work) => Turn(async c => { await work(c).ConfigureAwait(false); return true; });

        /// <summary>Tries both servers, for a new account.</summary>
        public async Task Test(CancellationToken stop)
        {
            await Turn(c => Task.FromResult(true), stop).ConfigureAwait(false); using (var s = new SmtpClient { Timeout = 30000, LocalDomain = "[127.0.0.1]" }) { Prepare(s, Account.SmtpHost); await s.ConnectAsync(Account.SmtpHost, Account.SmtpPort, Way(Account.SmtpSecure, Account.SmtpHost), stop).ConfigureAwait(false); await Login(s, Account.User, stop).ConfigureAwait(false); await s.DisconnectAsync(true, stop).ConfigureAwait(false); }
        }

        // --- folders ---------------------------------------------------------------------------------------------------------
        static readonly Dictionary<Role, string[]> Names = new Dictionary<Role, string[]>
        {
            [Role.Drafts] = new[] { "drafts", "draft", "bozze", "entwürfe", "brouillons", "borradores" }, [Role.Sent] = new[] { "sent", "sent items", "sent messages", "sent mail", "inviata", "posta inviata", "inviati", "gesendet", "gesendete elemente", "envoyés", "enviados" },
            [Role.Junk] = new[] { "junk", "junk email", "junk e-mail", "spam", "bulk mail", "posta indesiderata" }, [Role.Trash] = new[] { "trash", "deleted items", "deleted messages", "deleted", "bin", "cestino", "posta eliminata", "papierkorb", "corbeille", "papelera" }, [Role.Archive] = new[] { "archive", "archivio", "archiv", "archives" },
        };
        public static Role RoleOf(string name, FolderAttributes a)
        {
            if ((a & FolderAttributes.Inbox) != 0 || "INBOX".Equals(name, StringComparison.OrdinalIgnoreCase)) return Role.Inbox; if ((a & FolderAttributes.Drafts) != 0) return Role.Drafts; if ((a & FolderAttributes.Sent) != 0) return Role.Sent; if ((a & FolderAttributes.Junk) != 0) return Role.Junk; if ((a & FolderAttributes.Trash) != 0) return Role.Trash; if ((a & (FolderAttributes.Archive | FolderAttributes.All)) != 0) return Role.Archive; return Role.Normal;
        }
        public static string Label(Role r, string name) => r == Role.Inbox ? "Inbox" : r == Role.Drafts ? "Drafts" : r == Role.Sent ? "Sent Items" : r == Role.Junk ? "Junk E-mail" : r == Role.Trash ? "Deleted Items" : r == Role.Outbox ? "Outbox" : name;
        public Task<List<Folder>> ReadFolders(CancellationToken stop = default(CancellationToken)) => Turn(async c =>
        {
            var all = new List<IMailFolder>(); var items = StatusItems.Unread | StatusItems.Count; IList<IMailFolder> got = await _imap.GetFoldersAsync(_imap.PersonalNamespaces.Count > 0 ? _imap.PersonalNamespaces[0] : new FolderNamespace('/', ""), StatusItems.None, false, c).ConfigureAwait(false); all.AddRange(got); if (_imap.Inbox != null && all.All(f => f.FullName != _imap.Inbox.FullName)) all.Insert(0, _imap.Inbox);
            var list = new List<Folder>(); foreach (var f in all) { if ((f.Attributes & FolderAttributes.NonExistent) != 0) continue; bool holds = (f.Attributes & FolderAttributes.NoSelect) == 0; var x = new Folder { Path = f.FullName, Name = f.Name, Role = RoleOf(f.FullName, f.Attributes), Holds = holds, Depth = Depth(f) }; list.Add(x); if (holds) try { await f.StatusAsync(items, c).ConfigureAwait(false); x.Unread = f.Unread; x.Total = f.Count; } catch (ImapCommandException) { } }
            foreach (var n in Names) if (list.All(x => x.Role != n.Key)) { var x = list.Where(y => y.Role == Role.Normal && y.Holds).OrderBy(y => y.Depth).FirstOrDefault(y => n.Value.Contains(y.Name.ToLowerInvariant())); if (x != null) x.Role = n.Key; }
            var old = Folders; foreach (var x in list) { var o = old.FirstOrDefault(y => y.Path == x.Path); if (o != null) { x.Validity = o.Validity; x.More = o.More; x.Heads = o.Heads; } } Folders = Sorted(list); _store.SaveFolders(Account, Folders); return Folders;
        }, stop);
        static int Depth(IMailFolder f) { int d = 0; for (var p = f.ParentFolder; p != null && !string.IsNullOrEmpty(p.FullName) && !p.FullName.StartsWith("[G", StringComparison.Ordinal); p = p.ParentFolder) d++; return d; }
        /// <summary>The well-known folders first, in the order of Windows Mail, then the others with their sub-folders.</summary>
        public static List<Folder> Sorted(List<Folder> l)
        {
            var first = new[] { Role.Inbox, Role.Drafts, Role.Sent, Role.Archive, Role.Junk, Role.Trash }; var top = new List<Folder>(); foreach (var r in first) { var x = l.Where(f => f.Role == r).OrderBy(f => f.Depth).FirstOrDefault(); if (x != null) { x.Depth = 0; top.Add(x); } } foreach (var x in l.Where(f => f.Role != Role.Normal && !top.Contains(f))) x.Role = Role.Normal;
            var rest = l.Where(f => !top.Contains(f)).ToList(); rest = rest.Where(f => f.Holds || rest.Any(o => o != f && o.Path.StartsWith(f.Path, StringComparison.Ordinal))).OrderBy(f => f.Path, StringComparer.CurrentCultureIgnoreCase).ToList(); foreach (var f in rest) if (f.Depth > 0 && top.Any(t => f.Path.StartsWith(t.Path + "/", StringComparison.Ordinal) || f.Path.StartsWith(t.Path + ".", StringComparison.Ordinal))) f.Depth = Math.Max(0, f.Depth - 1); return top.Concat(rest).ToList();
        }
        public Folder Find(Role r) => Folders.FirstOrDefault(f => f.Role == r);

        // --- lists -----------------------------------------------------------------------------------------------------------
        const MessageSummaryItems Wanted = MessageSummaryItems.UniqueId | MessageSummaryItems.Envelope | MessageSummaryItems.Flags | MessageSummaryItems.InternalDate | MessageSummaryItems.Size | MessageSummaryItems.BodyStructure | MessageSummaryItems.PreviewText;
        async Task<IMailFolder> Open(Folder f, bool write, CancellationToken c) { var x = f.Role == Role.Inbox ? _imap.Inbox : await _imap.GetFolderAsync(f.Path, c).ConfigureAwait(false); var way = write ? FolderAccess.ReadWrite : FolderAccess.ReadOnly; if (!x.IsOpen || write && x.Access != FolderAccess.ReadWrite) await x.OpenAsync(way, c).ConfigureAwait(false); return x; }
        static Head Of(IMessageSummary m)
        {
            var e = m.Envelope; var from = e?.From.Mailboxes.FirstOrDefault() ?? e?.Sender.Mailboxes.FirstOrDefault(); var fl = m.Flags ?? MessageFlags.None; var date = m.InternalDate ?? m.Date;
            return new Head { Uid = m.UniqueId.Id, From = Clean(string.IsNullOrWhiteSpace(from?.Name) ? from?.Address : from.Name), Address = from?.Address, To = Clean(string.Join("; ", e?.To.Mailboxes.Select(x => string.IsNullOrWhiteSpace(x.Name) ? x.Address : x.Name) ?? new string[0])), Subject = Clean(e?.Subject), Preview = Clean(m.PreviewText), Ticks = date.UtcTicks, Size = m.Size ?? 0, Seen = (fl & MessageFlags.Seen) != 0, Flagged = (fl & MessageFlags.Flagged) != 0, Answered = (fl & MessageFlags.Answered) != 0, Files = m.Attachments.Any(), MessageId = e?.MessageId };
        }
        /// <summary>One line without control characters and without the marks that turn text around, which could make an address look like another one.</summary>
        public static string Clean(string s) { if (string.IsNullOrEmpty(s)) return ""; var b = new System.Text.StringBuilder(s.Length); bool gap = false; foreach (var c in s) { if (char.IsControl(c) || char.IsWhiteSpace(c)) { gap = b.Length > 0; continue; } if (c >= '\u202A' && c <= '\u202E' || c >= '\u2066' && c <= '\u2069' || c == '\u200B' || c == '\uFEFF' || c == '\u034F' || c == '\u200C' || c == '\u00AD') continue; if (gap) { b.Append(' '); gap = false; } b.Append(c); } return b.ToString(); }

        /// <summary>Brings the list of a folder up to date. Returns the messages that are new since the last time (none the first time).</summary>
        public Task<List<Head>> Sync(Folder f, CancellationToken stop = default(CancellationToken)) => Turn(async c =>
        {
            var x = await Open(f, false, c).ConfigureAwait(false); bool never = x.UidValidity != f.Validity; if (never) { lock (f) { f.Heads.Clear(); f.Validity = x.UidValidity; } _store.DropAll(Account, f); } await x.CheckAsync(c).ConfigureAwait(false);
            var fresh = new List<Head>(); List<Head> have; lock (f) have = f.Heads.ToList(); bool first = have.Count == 0;
            if (first) { if (x.Count > 0) { var got = await x.FetchAsync(Math.Max(0, x.Count - Portion), -1, Wanted, c).ConfigureAwait(false); var l = got.Select(Of).ToList(); lock (f) f.Heads = l; if (!never) fresh = l.ToList(); } f.More = x.Count > Portion; }
            else
            {
                uint low = have.Min(h => h.Uid), high = have.Max(h => h.Uid); var now = (await x.FetchAsync(new UniqueIdRange(new UniqueId(low), new UniqueId(high)), MessageSummaryItems.UniqueId | MessageSummaryItems.Flags, c).ConfigureAwait(false)).ToDictionary(m => m.UniqueId.Id, m => m.Flags ?? MessageFlags.None);
                foreach (var gone in have.Where(h => !now.ContainsKey(h.Uid))) _store.Drop(Account, f, gone.Uid);
                fresh = (await x.FetchAsync(new UniqueIdRange(new UniqueId(high + 1), UniqueId.MaxValue), Wanted, c).ConfigureAwait(false)).Where(m => m.UniqueId.Id > high).Select(Of).ToList(); // "n:*" always names the last message, even an old one
                lock (f) { f.Heads.RemoveAll(h => !now.ContainsKey(h.Uid)); foreach (var h in f.Heads) { var fl = now[h.Uid]; h.Seen = (fl & MessageFlags.Seen) != 0; h.Flagged = (fl & MessageFlags.Flagged) != 0; h.Answered = (fl & MessageFlags.Answered) != 0; } f.Heads.AddRange(fresh.Where(n => f.Heads.All(h => h.Uid != n.Uid))); }
            }
            f.Total = x.Count; var unseen = await x.SearchAsync(SearchQuery.NotSeen, c).ConfigureAwait(false); f.Unread = unseen.Count; foreach (var h in first ? f.Heads : fresh) _store.Meet(h.From, h.Address); _store.SaveList(Account, f); _store.SaveFolders(Account, Folders); return fresh;
        }, stop);
        /// <summary>The next older messages.</summary>
        public Task<int> Older(Folder f) => Turn(async c =>
        {
            var x = await Open(f, false, c).ConfigureAwait(false); uint low; lock (f) low = f.Heads.Count == 0 ? uint.MaxValue : f.Heads.Min(h => h.Uid); if (low <= 1) { f.More = false; return 0; } var older = await x.SearchAsync(SearchQuery.Uids(new UniqueIdRange(UniqueId.MinValue, new UniqueId(low - 1))), c).ConfigureAwait(false); var take = older.OrderByDescending(u => u.Id).Take(Portion).ToList(); if (take.Count > 0) { var got = await x.FetchAsync(take, Wanted, c).ConfigureAwait(false); lock (f) f.Heads.AddRange(got.Select(Of).Where(n => f.Heads.All(h => h.Uid != n.Uid))); }
            f.More = older.Count > take.Count; _store.SaveList(Account, f); return take.Count;
        });
        /// <summary>Searches on the server: all messages of the folder, not only those in the list, with their text.</summary>
        public Task<List<Head>> Search(Folder f, string text, CancellationToken stop) => Turn(async c =>
        {
            var x = await Open(f, false, c).ConfigureAwait(false); var q = SearchQuery.SubjectContains(text).Or(SearchQuery.FromContains(text)).Or(SearchQuery.ToContains(text)).Or(SearchQuery.BodyContains(text)); var ids = (await x.SearchAsync(q, c).ConfigureAwait(false)).OrderByDescending(u => u.Id).Take(200).ToList(); List<Head> have; lock (f) have = f.Heads.ToList(); var known = have.ToDictionary(h => h.Uid); var ask = ids.Where(u => !known.ContainsKey(u.Id)).ToList();
            var r = ids.Where(u => known.ContainsKey(u.Id)).Select(u => known[u.Id]).ToList(); if (ask.Count > 0) r.AddRange((await x.FetchAsync(ask, Wanted, c).ConfigureAwait(false)).Select(Of)); return r.OrderByDescending(h => h.Ticks).ToList();
        }, stop);

        // --- messages --------------------------------------------------------------------------------------------------------
        public bool Has(Folder f, uint uid) => File.Exists(_store.MessageFile(Account, f, uid));
        public async Task<MimeMessage> Read(Folder f, uint uid, CancellationToken stop)
        {
            var file = _store.MessageFile(Account, f, uid); if (File.Exists(file)) try { return await Task.Run(() => MimeMessage.Load(file, stop), stop).ConfigureAwait(false); } catch (FormatException) { File.Delete(file); }
            return await Turn(async c =>
            {
                var x = await Open(f, false, c).ConfigureAwait(false); Directory.CreateDirectory(Path.GetDirectoryName(file)); var part = file + ".part"; using (var s = await x.GetStreamAsync(new UniqueId(uid), "", c).ConfigureAwait(false)) using (var o = File.Create(part)) await s.CopyToAsync(o, 81920, c).ConfigureAwait(false); if (File.Exists(file)) File.Delete(file); File.Move(part, file); return MimeMessage.Load(file, c);
            }, stop).ConfigureAwait(false);
        }
        static IList<UniqueId> Ids(IEnumerable<Head> l) => l.Select(h => new UniqueId(h.Uid)).ToList();
        public Task Mark(Folder f, IList<Head> l, MessageFlags flag, bool on) => Turn(async c => { var x = await Open(f, true, c).ConfigureAwait(false); await x.StoreAsync(Ids(l), new StoreFlagsRequest(on ? StoreAction.Add : StoreAction.Remove, flag) { Silent = true }, c).ConfigureAwait(false); _store.SaveList(Account, f); _store.SaveFolders(Account, Folders); });
        /// <summary>Moves messages, or removes them for good when there is no target.</summary>
        public Task Move(Folder f, IList<Head> l, Folder to) => Turn(async c =>
        {
            var x = await Open(f, true, c).ConfigureAwait(false); if (to != null) await x.MoveToAsync(Ids(l), await _imap.GetFolderAsync(to.Path, c).ConfigureAwait(false), c).ConfigureAwait(false);
            else { await x.StoreAsync(Ids(l), new StoreFlagsRequest(StoreAction.Add, MessageFlags.Deleted) { Silent = true }, c).ConfigureAwait(false); if (_imap.Capabilities.Contains(ImapCapability.UidPlus)) await x.ExpungeAsync(Ids(l), c).ConfigureAwait(false); else await x.ExpungeAsync(c).ConfigureAwait(false); }
            foreach (var h in l) _store.Drop(Account, f, h.Uid); _store.SaveList(Account, f); _store.SaveFolders(Account, Folders);
        });
        public Task Empty(Folder f) => Turn(async c => { var x = await Open(f, true, c).ConfigureAwait(false); if (x.Count > 0) { await x.StoreAsync(await x.SearchAsync(SearchQuery.All, c).ConfigureAwait(false), new StoreFlagsRequest(StoreAction.Add, MessageFlags.Deleted) { Silent = true }, c).ConfigureAwait(false); await x.ExpungeAsync(c).ConfigureAwait(false); } lock (f) f.Heads.Clear(); f.Unread = f.Total = 0; f.More = false; _store.DropAll(Account, f); _store.SaveList(Account, f); _store.SaveFolders(Account, Folders); });
        /// <summary>Saves a draft on the server; returns its number there, or 0 when the server does not tell.</summary>
        public Task<uint> SaveDraft(MimeMessage m, uint replaces) => Turn(async c =>
        {
            var f = Find(Role.Drafts); if (f == null) throw new InvalidOperationException("This mailbox has no folder for drafts."); var x = await _imap.GetFolderAsync(f.Path, c).ConfigureAwait(false); var id = await x.AppendAsync(new AppendRequest(m, MessageFlags.Draft | MessageFlags.Seen), c).ConfigureAwait(false); if (replaces != 0) await Away(f, replaces, c).ConfigureAwait(false); return id?.Id ?? 0;
        });
        async Task Away(Folder f, uint uid, CancellationToken c) { var x = await Open(f, true, c).ConfigureAwait(false); var one = new[] { new UniqueId(uid) }; await x.StoreAsync(one, new StoreFlagsRequest(StoreAction.Add, MessageFlags.Deleted) { Silent = true }, c).ConfigureAwait(false); if (_imap.Capabilities.Contains(ImapCapability.UidPlus)) await x.ExpungeAsync(one, c).ConfigureAwait(false); lock (f) f.Heads.RemoveAll(h => h.Uid == uid); _store.Drop(Account, f, uid); }
        public Task RemoveDraft(uint uid) => Turn(c => Find(Role.Drafts) is Folder f ? Away(f, uid, c) : Task.CompletedTask);

        // --- sending ---------------------------------------------------------------------------------------------------------
        readonly SemaphoreSlim _sending = new SemaphoreSlim(1, 1);
        /// <summary>Puts a finished message into the outbox. It stays there until a server has taken it, even if the computer is switched off in between.</summary>
        public string Queue(MimeMessage m) { var d = _store.Outbox(Account); Directory.CreateDirectory(d); var f = Path.Combine(d, DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6)); m.WriteTo(f + ".new"); File.Move(f + ".new", f + ".eml"); return f + ".eml"; }
        /// <summary>Sends what waits in the outbox. Returns how many messages went out.</summary>
        public async Task<int> Flush(CancellationToken stop = default(CancellationToken))
        {
            if (_store.Waiting(Account).Length == 0) return 0; int n = 0; using (var both = CancellationTokenSource.CreateLinkedTokenSource(stop, _end.Token))
            {
                await _sending.WaitAsync(both.Token).ConfigureAwait(false);
                try
                {
                    using (var s = new SmtpClient { Timeout = 120000, LocalDomain = "[127.0.0.1]" }) // not the name of this computer
                    {
                        Prepare(s, Account.SmtpHost); foreach (var file in _store.Waiting(Account))
                        {
                            if (!s.IsConnected) { await s.ConnectAsync(Account.SmtpHost, Account.SmtpPort, Way(Account.SmtpSecure, Account.SmtpHost), both.Token).ConfigureAwait(false); await Login(s, Account.User, both.Token).ConfigureAwait(false); }
                            MimeMessage m = MimeMessage.Load(file); await s.SendAsync(m, both.Token).ConfigureAwait(false); File.Delete(file); n++; foreach (var t in m.To.Mailboxes.Concat(m.Cc.Mailboxes).Concat(m.Bcc.Mailboxes)) _store.Meet(t.Name, t.Address, 5); _store.SavePeople();
                            if (!Account.KeepsSent) try { await Turn(async c => { if (Find(Role.Sent) is Folder f) await (await _imap.GetFolderAsync(f.Path, c).ConfigureAwait(false)).AppendAsync(new AppendRequest(m, MessageFlags.Seen), c).ConfigureAwait(false); }).ConfigureAwait(false); } catch (Exception e) when (Ordinary(e)) { } // it was sent; a missing copy must not send it twice
                        }
                        if (s.IsConnected) await s.DisconnectAsync(true, both.Token).ConfigureAwait(false);
                    }
                }
                finally { _sending.Release(); }
            }
            return n;
        }

        // --- waiting for mail ------------------------------------------------------------------------------------------------
        /// <summary>Stays connected to the inbox and calls back the moment something changes there. Ends quietly when the server cannot do that; then the regular check remains.</summary>
        public async Task Watch(Action changed)
        {
            int wait = 5; bool again = false; while (!_end.IsCancellationRequested) try
                {
                    using (var i = new ImapClient { Timeout = 60000 })
                    {
                        Prepare(i, Account.ImapHost); await Connect(i, _end.Token).ConfigureAwait(false); if (!i.Capabilities.Contains(ImapCapability.Idle)) return; await i.Inbox.OpenAsync(FolderAccess.ReadOnly, _end.Token).ConfigureAwait(false); bool seen = false; CancellationTokenSource done = null; void Now(object s, EventArgs e) { seen = true; done?.CancelAfter(400); } i.Inbox.CountChanged += Now; i.Inbox.MessageExpunged += Now; i.Inbox.MessageFlagsChanged += Now; if (again) { again = false; changed(); } // something may have come in the meantime
                        while (!_end.IsCancellationRequested) { using (done = new CancellationTokenSource(TimeSpan.FromMinutes(9))) await i.IdleAsync(done.Token, _end.Token).ConfigureAwait(false); done = null; wait = 5; if (seen) { seen = false; changed(); } }
                    }
                }
                catch (SignInException) { return; } catch (AuthenticationException) { return; }
                catch (Exception e) when (Ordinary(e)) { again = true; try { await Task.Delay(TimeSpan.FromSeconds(wait), _end.Token).ConfigureAwait(false); } catch (OperationCanceledException) { return; } wait = Math.Min(600, wait * 3); }
        }

        // --- what went wrong -------------------------------------------------------------------------------------------------
        /// <summary>Errors that belong to the network, the server or the disk, not to this program.</summary>
        public static bool Ordinary(Exception e) => e is IOException || e is SocketException || e is OperationCanceledException || e is HttpRequestException || e is SignInException || e is AuthenticationException || e is SslHandshakeException || e is CommandException || e is ProtocolException || e is ServiceNotConnectedException || e is ServiceNotAuthenticatedException || e is FolderNotFoundException || e is MessageNotFoundException || e is TimeoutException || e is UnauthorizedAccessException || e is ObjectDisposedException || e is NotSupportedException || e is InvalidOperationException || e is FormatException;
        /// <summary>True when only the user can help, by signing in again.</summary>
        public static bool NeedsUser(Exception e) => e is AuthenticationException || e is SignInException s && s.Again;
        public static string Explain(Exception e, Account a)
        {
            if (e is AggregateException g) e = g.GetBaseException(); if (e is SignInException) return e.Message; bool ms = a?.Provider == "outlook";
            if (e is AuthenticationException) return a?.Browser == true ? (ms ? "Microsoft accepted you, but the mailbox did not. Mail programs may be switched off for this account: Outlook on the web shows this under Settings, Forwarding and IMAP. In a school or company, the administrator decides." : "The mailbox did not accept the sign-in. Please sign in again.") : "The user name or the password was not accepted." + (Provider.Of(a?.Provider).PasswordPage != null ? " This service wants an app password, not your normal one." : "");
            if (e is SslHandshakeException) return "The connection is not safe: the certificate of the server is not valid, or the port does not match the kind of protection. Nothing was sent."; if (e is SocketException s1) return s1.SocketErrorCode == SocketError.HostNotFound || s1.SocketErrorCode == SocketError.NoData ? "The server was not found. Check the internet connection and the name of the server." : "The server does not answer. Check the internet connection, the name and the port."; if (e is TimeoutException || e is OperationCanceledException) return "The server took too long to answer.";
            if (e is SmtpCommandException m) return m.ErrorCode == SmtpErrorCode.RecipientNotAccepted ? "The server does not accept the recipient " + m.Mailbox?.Address + "." : ms && m.Message.IndexOf("SmtpClientAuthentication", StringComparison.OrdinalIgnoreCase) >= 0 ? "Microsoft has switched off sending through mail programs for this account." : "The server did not take the message: " + Clean(m.Message); if (e is IOException) return "The connection was interrupted."; return Clean(e.Message);
        }
    }
}
