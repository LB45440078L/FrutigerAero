using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;

namespace FrutigerAero.Mail
{
    public enum Secure { Tls, StartTls, None }
    public enum Role { Normal, Inbox, Drafts, Sent, Junk, Trash, Archive, Outbox }

    [DataContract]
    public sealed class Account
    {
        [DataMember] public string Id, Name, Address, User, Provider, ImapHost, SmtpHost, Signature; [DataMember] public int ImapPort = 993, SmtpPort = 465; [DataMember] public Secure ImapSecure, SmtpSecure;
        /// <summary>Signs in through the browser instead of with a password.</summary>
        [DataMember] public bool Browser;
        /// <summary>Only a web page: Outlook or Gmail on the web.</summary>
        [DataMember] public bool Web; public string WebName => Provider == "gmail" ? "Gmail on the web" : "Outlook on the web";
        /// <summary>The web page may sign in with the account of Windows. Only when the user has asked for it.</summary>
        [DataMember] public bool WindowsAccount;
        /// <summary>The server puts a copy of what is sent into Sent by itself (Gmail, Microsoft).</summary>
        [DataMember] public bool KeepsSent;
        public string Shown => string.IsNullOrWhiteSpace(Name) ? Address : Name; public string Secret => "Mail/" + Id;
        public static Account New(Provider p, string address, string name) { var a = new Account { Id = Guid.NewGuid().ToString("N"), Address = address.Trim(), User = address.Trim(), Name = name?.Trim() }; p.Fill(a); return a; }
    }

    /// <summary>What a mail service needs, so that the user does not have to look for it.</summary>
    public sealed class Provider
    {
        public string Id, Name, Text, Imap, Smtp, PasswordHelp, PasswordPage; public int SmtpPort = 465; public Secure SmtpSecure; public bool Password = true, KeepsSent; public OAuthService Browser; internal string[] Domains = new string[0];
        public void Fill(Account a)
        {
            a.Provider = Id; var d = Domain(a.Address); a.ImapHost = Imap ?? "imap." + d; a.SmtpHost = Smtp ?? "smtp." + d; a.ImapPort = 993; a.ImapSecure = Secure.Tls; a.SmtpPort = SmtpPort; a.SmtpSecure = SmtpSecure; a.KeepsSent = KeepsSent; a.Browser = Browser != null && !Password;
            if (Id == "outlook" && Personal(d)) a.SmtpHost = "smtp-mail.outlook.com"; if (Id == "other" && Known.TryGetValue(d, out var k)) { a.ImapHost = k.Item1; a.SmtpHost = k.Item2; a.SmtpPort = k.Item3; a.SmtpSecure = k.Item3 == 587 ? Secure.StartTls : Secure.Tls; }
        }
        static readonly Dictionary<string, Tuple<string, string, int>> Known = new Dictionary<string, Tuple<string, string, int>>(StringComparer.OrdinalIgnoreCase)
        {
            ["libero.it"] = Tuple.Create("imapmail.libero.it", "smtp.libero.it", 465), ["virgilio.it"] = Tuple.Create("in.virgilio.it", "out.virgilio.it", 465), ["tiscali.it"] = Tuple.Create("imap.tiscali.it", "smtp.tiscali.it", 465), ["fastmail.com"] = Tuple.Create("imap.fastmail.com", "smtp.fastmail.com", 465), ["gmx.net"] = Tuple.Create("imap.gmx.net", "mail.gmx.net", 465),
            ["gmx.de"] = Tuple.Create("imap.gmx.net", "mail.gmx.net", 465), ["gmx.com"] = Tuple.Create("imap.gmx.com", "mail.gmx.com", 465), ["web.de"] = Tuple.Create("imap.web.de", "smtp.web.de", 587), ["zoho.com"] = Tuple.Create("imap.zoho.com", "smtp.zoho.com", 465), ["mail.com"] = Tuple.Create("imap.mail.com", "smtp.mail.com", 587),
        };
        public static string Domain(string address) { int i = (address ?? "").LastIndexOf('@'); return i < 0 ? "" : address.Substring(i + 1).Trim().ToLowerInvariant(); }
        static bool Personal(string d) => d == "msn.com" || new[] { "outlook.", "hotmail.", "live." }.Any(x => d.StartsWith(x, StringComparison.Ordinal));
        public static bool IsAddress(string a) => a != null && a.Length < 255 && System.Text.RegularExpressions.Regex.IsMatch(a.Trim(), @"^[^@\s<>,;""]+@[^@\s<>,;"".]+(\.[^@\s<>,;"".]+)+$");

        public static readonly Provider[] All =
        {
            new Provider { Id = "gmail", Name = "Gmail", Text = "Gmail and Google Workspace", Imap = "imap.gmail.com", Smtp = "smtp.gmail.com", KeepsSent = true, Browser = OAuthService.Google, Domains = new[] { "gmail.com", "googlemail.com" }, PasswordPage = "https://myaccount.google.com/apppasswords", PasswordHelp = "Google does not accept your normal password here. Turn on 2-Step Verification, then create an app password (16 letters) and enter it here." },
            new Provider { Id = "outlook", Name = "Outlook", Text = "Outlook.com, Hotmail and Microsoft 365", Imap = "outlook.office365.com", Smtp = "smtp.office365.com", SmtpPort = 587, SmtpSecure = Secure.StartTls, KeepsSent = true, Password = false, Browser = OAuthService.Microsoft, Domains = new[] { "msn.com" } },
            new Provider { Id = "icloud", Name = "iCloud", Text = "iCloud Mail by Apple", Imap = "imap.mail.me.com", Smtp = "smtp.mail.me.com", SmtpPort = 587, SmtpSecure = Secure.StartTls, Domains = new[] { "icloud.com", "me.com", "mac.com" }, PasswordPage = "https://account.apple.com/account/manage", PasswordHelp = "Apple does not accept your normal password here. Under Sign-In and Security, create an app-specific password and enter it here." },
            new Provider { Id = "yahoo", Name = "Yahoo", Text = "Yahoo Mail", Imap = "imap.mail.yahoo.com", Smtp = "smtp.mail.yahoo.com", Domains = new[] { "yahoo.com", "yahoo.it", "yahoo.co.uk", "yahoo.fr", "yahoo.de", "yahoo.es", "ymail.com", "rocketmail.com" }, PasswordPage = "https://login.yahoo.com/account/security", PasswordHelp = "Yahoo does not accept your normal password here. Under Account Security, create an app password and enter it here." },
            new Provider { Id = "other", Name = "Other", Text = "Any other mailbox with IMAP", PasswordHelp = "The password of your mailbox. If your provider offers app passwords, use one of those." },
        };
        public static Provider Of(string id) => All.FirstOrDefault(p => p.Id == id) ?? All[All.Length - 1];
        public static Provider ForAddress(string address) { var d = Domain(address); return All.FirstOrDefault(p => p.Domains.Contains(d)) ?? (Personal(d) ? Of("outlook") : null); }
    }

    [DataContract]
    public sealed class Folder
    {
        [DataMember] public string Path, Name; [DataMember] public Role Role; [DataMember] public int Depth, Unread, Total; [DataMember] public bool Holds = true; [DataMember] public uint Validity; [DataMember] public bool More; [DataMember] public List<Head> Heads = new List<Head>();
    }
    /// <summary>What the message list shows of a message.</summary>
    [DataContract]
    public sealed class Head
    {
        [DataMember] public uint Uid; [DataMember] public string From, Address, To, Subject, Preview; [DataMember] public long Ticks, Size; [DataMember] public bool Seen, Flagged, Answered, Files; [DataMember] public string MessageId;
        public DateTime Date => new DateTime(Ticks, DateTimeKind.Utc).ToLocalTime();
    }
    [DataContract] public sealed class Contact { [DataMember] public string Name, Address; [DataMember] public int Uses; }

    [DataContract]
    public sealed class MailSettings
    {
        [DataMember] public List<Account> Accounts = new List<Account>(); [DataMember] public List<string> PictureSenders = new List<string>(); [DataMember] public string MicrosoftId, GoogleId;
        [DataMember] public int Minutes = 10; [DataMember] public bool Notify = true, Sound = true, Below, Stay = true, PlainText; [DataMember] public double Width = 1120, Height = 720, ListWidth = 350, ListHeight = 260, FolderWidth = 210; [DataMember] public string Last;
        [OnDeserializing] void Before(StreamingContext c) { Minutes = 10; Notify = Sound = Stay = true; Width = 1120; Height = 720; ListWidth = 350; ListHeight = 260; FolderWidth = 210; Accounts = new List<Account>(); PictureSenders = new List<string>(); }
        [OnDeserialized] void After(StreamingContext c) { if (Accounts == null) Accounts = new List<Account>(); if (PictureSenders == null) PictureSenders = new List<string>(); }
    }

    /// <summary>Everything the mail program keeps on this computer: settings, lists of messages, and the messages that were read. Passwords are not among it (see <see cref="Vault"/>).</summary>
    public sealed class Store
    {
        public readonly string Root; public MailSettings Settings; readonly object _lock = new object(); List<Contact> _people;
        public Store(string data) { Root = System.IO.Path.Combine(data, "mail"); Settings = Json.Load<MailSettings>(File1) ?? new MailSettings(); }
        string File1 => System.IO.Path.Combine(Root, "mail.json"); public void Save() { lock (_lock) Json.Save(File1, Settings); }
        public string Dir(Account a) => System.IO.Path.Combine(Root, a.Id); public string WebDir(Account a) => System.IO.Path.Combine(Root, "web-" + a.Id);
        /// <summary>A folder name on the server may contain anything; on disk it becomes a short number.</summary>
        static string Key(string path) { ulong h = 14695981039346656037; foreach (var c in path) h = unchecked((h ^ c) * 1099511628211); return h.ToString("x16"); }
        string ListFile(Account a, Folder f) => System.IO.Path.Combine(Dir(a), Key(f.Path), "list.json");

        public List<Folder> Folders(Account a) => Json.Load<List<Folder>>(System.IO.Path.Combine(Dir(a), "folders.json")) ?? new List<Folder>();
        public void SaveFolders(Account a, IEnumerable<Folder> l) { lock (_lock) Json.Save(System.IO.Path.Combine(Dir(a), "folders.json"), l.Select(f => new Folder { Path = f.Path, Name = f.Name, Role = f.Role, Depth = f.Depth, Unread = f.Unread, Total = f.Total, Holds = f.Holds, Validity = f.Validity, More = f.More, Heads = null }).ToList()); }
        public void LoadList(Account a, Folder f) { var l = Json.Load<Folder>(ListFile(a, f)); f.Heads = l?.Heads ?? new List<Head>(); f.Validity = l?.Validity ?? 0; f.More = l?.More ?? false; }
        public void SaveList(Account a, Folder f) { lock (_lock) { Folder copy; lock (f) copy = new Folder { Path = f.Path, Name = f.Name, Validity = f.Validity, More = f.More, Heads = f.Heads.ToList() }; Json.Save(ListFile(a, f), copy); } }
        public string MessageFile(Account a, Folder f, uint uid) => System.IO.Path.Combine(Dir(a), Key(f.Path), f.Validity + "-" + uid + ".eml");
        public void Drop(Account a, Folder f, uint uid) { try { File.Delete(MessageFile(a, f, uid)); } catch (IOException) { } }
        public void DropAll(Account a, Folder f) { try { var d = System.IO.Path.GetDirectoryName(ListFile(a, f)); if (Directory.Exists(d)) foreach (var x in Directory.GetFiles(d, "*.eml")) File.Delete(x); } catch (IOException) { } }

        /// <summary>Messages that wait for a connection.</summary>
        public string Outbox(Account a) => System.IO.Path.Combine(Dir(a), "outbox");
        public string[] Waiting(Account a) => Directory.Exists(Outbox(a)) ? Directory.GetFiles(Outbox(a), "*.eml").OrderBy(x => x).ToArray() : new string[0];

        public void Remove(Account a) { Settings.Accounts.RemoveAll(x => x.Id == a.Id); Save(); Vault.Remove(a.Secret); foreach (var d in new[] { Dir(a), WebDir(a) }) try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }

        // --- people --------------------------------------------------------------------------------------------------------
        string PeopleFile => System.IO.Path.Combine(Root, "people.json"); List<Contact> People => _people ?? (_people = Json.Load<List<Contact>>(PeopleFile) ?? new List<Contact>());
        /// <summary>Remembers somebody the user wrote to, or who wrote to the user; the first counts more.</summary>
        public void Meet(string name, string address, int uses = 1) { if (!Provider.IsAddress(address)) return; lock (_lock) { var c = People.FirstOrDefault(x => x.Address.Equals(address, StringComparison.OrdinalIgnoreCase)); if (c == null) People.Add(c = new Contact { Address = address }); c.Uses += uses; if (!string.IsNullOrWhiteSpace(name) && !name.Contains("@")) c.Name = name.Trim(); } }
        public void SavePeople() { lock (_lock) if (_people != null) Json.Save(PeopleFile, _people.OrderByDescending(x => x.Uses).Take(3000).ToList()); }
        public List<Contact> Suggest(string start, int most = 6) { start = (start ?? "").Trim(); if (start.Length == 0) return new List<Contact>(); lock (_lock) return People.Where(p => p.Address.StartsWith(start, StringComparison.OrdinalIgnoreCase) || (p.Name ?? "").Split(' ').Any(w => w.StartsWith(start, StringComparison.CurrentCultureIgnoreCase)) || (p.Name ?? "").StartsWith(start, StringComparison.CurrentCultureIgnoreCase)).OrderByDescending(p => p.Uses).Take(most).ToList(); }
        public static string Full(Contact c) => string.IsNullOrWhiteSpace(c.Name) ? c.Address : "\"" + c.Name.Replace("\"", "") + "\" <" + c.Address + ">";
    }
}
