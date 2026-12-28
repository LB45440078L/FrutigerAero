using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace FrutigerAero.Web
{
    /// <summary>What the user typed into the address field, turned into an address.</summary>
    public static class Address
    {
        public sealed class Engine { public string Name, Query, Pictures; }
        /// <summary>Services for a search, for words and for pictures. What is typed goes only to the chosen one, and only after Enter.</summary>
        public static readonly Engine[] Engines =
        {
            new Engine { Name = "DuckDuckGo", Query = "https://duckduckgo.com/?q=", Pictures = "https://duckduckgo.com/?iax=images&ia=images&q=" }, new Engine { Name = "Bing", Query = "https://www.bing.com/search?q=", Pictures = "https://www.bing.com/images/search?q=" },
            new Engine { Name = "Ecosia", Query = "https://www.ecosia.org/search?q=", Pictures = "https://www.ecosia.org/images?q=" }, new Engine { Name = "Startpage", Query = "https://www.startpage.com/do/search?q=", Pictures = "https://www.startpage.com/sp/search?cat=images&query=" },
            new Engine { Name = "Google", Query = "https://www.google.com/search?q=", Pictures = "https://www.google.com/search?udm=2&q=" }, new Engine { Name = "Brave Search", Query = "https://search.brave.com/search?q=", Pictures = "https://search.brave.com/images?q=" },
            new Engine { Name = "Qwant", Query = "https://www.qwant.com/?t=web&q=", Pictures = "https://www.qwant.com/?t=images&q=" }, new Engine { Name = "Wikipedia", Query = "https://en.wikipedia.org/w/index.php?search=", Pictures = "https://commons.wikimedia.org/w/index.php?title=Special:MediaSearch&type=image&search=" },
        };
        /// <summary>A service that the user added. %s in its address stands for the words.</summary>
        public static Engine Own;
        public static IEnumerable<Engine> All => Own == null ? Engines : Engines.Concat(new[] { Own });
        /// <summary>A service from what the user wrote, or null when it cannot work.</summary>
        public static Engine Make(string name, string words, string pictures) { bool Good(string a) => a != null && a.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && a.Contains("%s") && a.IndexOf(' ') < 0 && Uri.TryCreate(a.Replace("%s", "x"), UriKind.Absolute, out var u) && u.Host.Contains("."); name = (name ?? "").Trim(); words = (words ?? "").Trim(); pictures = (pictures ?? "").Trim(); return name.Length == 0 || !Good(words) || pictures.Length > 0 && !Good(pictures) || Engines.Any(e => e.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ? null : new Engine { Name = name, Query = words, Pictures = pictures.Length > 0 ? pictures : null }; }
        public static Engine Find(string name) => All.FirstOrDefault(e => e.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? Engines[0];
        static string With(string address, string words) { var w = Uri.EscapeDataString(words.Trim()); return address.Contains("%s") ? address.Replace("%s", w) : address + w; }
        public static string Search(string words, string engine) => With(Find(engine).Query, words);
        public static string Pictures(string words, string engine) { var e = Find(engine); return With(e.Pictures ?? Engines[0].Pictures, words); }
        /// <summary>Endings under which people register a name below the second level.</summary>
        static readonly HashSet<string> Second = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "co", "com", "org", "net", "gov", "edu", "ac", "or", "ne", "go", "gob", "gouv", "github" };
        /// <summary>The site that a cookie belongs to, without www and other parts in front: mail.example.org is example.org. Only for a list that people read; when in doubt the name stays longer.</summary>
        public static string Family(string domain)
        {
            var d = (domain ?? "").TrimStart('.').ToLowerInvariant(); if (IPAddress.TryParse(d, out _)) return d; var p = d.Split('.'); if (p.Length <= 2) return d; int n = Second.Contains(p[p.Length - 2]) ? 3 : 2; return string.Join(".", p.Skip(Math.Max(0, p.Length - n)));
        }
        /// <summary>The same address with encryption, or null when it has it already or is in the own network, where certificates are rare.</summary>
        public static string Safer(string url)
        {
            if (url == null || !url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || !Uri.TryCreate(url, UriKind.Absolute, out var u)) return null; var h = u.DnsSafeHost.TrimEnd('.').ToLowerInvariant(); if (IPAddress.TryParse(h, out _) || !h.Contains(".") || new[] { ".localhost", ".local", ".lan", ".home", ".internal", ".home.arpa", ".test" }.Any(h.EndsWith)) return null;
            return u.Port == 80 ? "https://" + (u.UserInfo.Length > 0 ? u.UserInfo + "@" : "") + u.Host + u.PathAndQuery + u.Fragment : "https" + url.Substring(4); // a port that is written stays; :80 is the one for pages without encryption
        }
        static readonly Regex Host = new Regex(@"^(?:[\p{L}\p{N}](?:[\p{L}\p{N}_-]*[\p{L}\p{N}])?\.)+(?:\p{L}{2,}|xn--[a-z0-9-]+)\.?(?::\d{1,5})?(?:[/?#]\S*)?$", RegexOptions.CultureInvariant), Local = new Regex(@"^(?:localhost|\[[0-9a-f:.]+\]|[\w-]+(?=:\d))(?::\d{1,5})?(?:[/?#]\S*)?$", RegexOptions.IgnoreCase), Number = new Regex(@"^(\d{1,3}\.\d{1,3}\.\d{1,3}\.\d{1,3})(?::\d{1,5})?(?:[/?#]\S*)?$");
        /// <summary>An address, or a search when it does not look like one. Scripts and other special addresses are never run: they become a search as well.</summary>
        public static string Resolve(string typed, string engine)
        {
            var t = (typed ?? "").Trim().Trim('\u200b', '\ufeff'); if (t.Length == 0) return null; if (t.Equals("about:blank", StringComparison.OrdinalIgnoreCase)) return "about:blank"; if (t.StartsWith("view-source:", StringComparison.OrdinalIgnoreCase)) { var of = Known(t.Substring(12)); if (of != null) return "view-source:" + of; }
            var known = Known(t); if (known != null) return known; if (t.Length > 3 && t[1] == ':' && t[2] == '\\' && char.IsLetter(t[0]) && File.Exists(t)) return new Uri(t).AbsoluteUri;
            if (t.IndexOf(' ') < 0) { if (Number.Match(t) is Match n && n.Success && IPAddress.TryParse(n.Groups[1].Value, out _) || Local.IsMatch(t)) { if (Uri.TryCreate("http://" + t, UriKind.Absolute, out var l)) return l.AbsoluteUri; } if (Host.IsMatch(t) && Uri.TryCreate("https://" + t, UriKind.Absolute, out var u)) return u.AbsoluteUri; }
            return Search(t, engine);
        }
        static string Known(string t) => (t.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || t.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || t.StartsWith("file:///", StringComparison.OrdinalIgnoreCase)) && t.IndexOf(' ') < 0 && Uri.TryCreate(t, UriKind.Absolute, out var u) && (u.IsFile || u.Host.Length > 0) ? u.AbsoluteUri : null;
        static readonly string[] Pages = { ".htm", ".html", ".xhtml", ".shtml", ".mht", ".mhtml", ".svg", ".pdf" };
        /// <summary>What another program may ask us to open: pages of the web, and local files that are pages. Null for everything else.</summary>
        public static string FromOutside(string a)
        {
            if (string.IsNullOrWhiteSpace(a)) return null; a = a.Trim().Trim('"'); if (a.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || a.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return Known(a.Replace(" ", "%20"));
            if (!Uri.TryCreate(a, UriKind.Absolute, out var u) || !u.IsFile || u.IsUnc) return null; return Pages.Contains(Path.GetExtension(u.LocalPath).ToLowerInvariant()) && File.Exists(u.LocalPath) ? new Uri(u.LocalPath).AbsoluteUri : null;
        }
        /// <summary>The address in three pieces: only the middle one, the name of the site, says whom one is talking to.</summary>
        public static string[] Pieces(string url) { if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || u.Host.Length == 0) return new[] { url ?? "", "", "" }; int from = url.IndexOf("://", StringComparison.Ordinal) + 3, end = url.IndexOfAny(new[] { '/', '?', '#', '\\' }, from); if (end < 0) end = url.Length; int name = url.LastIndexOf('@', end - 1, end - from) + 1; int at = url.IndexOf(u.Host, Math.Max(from, name), StringComparison.OrdinalIgnoreCase); return at < 0 ? new[] { url, "", "" } : new[] { url.Substring(0, at), url.Substring(at, u.Host.Length), url.Substring(at + u.Host.Length) }; }
        public static string Site(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Host.Length > 0 ? u.Host.StartsWith("www.") ? u.Host.Substring(4) : u.Host : url ?? "";
        public static bool Web(string url) => url != null && (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));
    }

    [DataContract] public sealed class Visit { [DataMember] public string Url = "", Title = ""; [DataMember] public DateTime Last; [DataMember] public int Count; }

    /// <summary>Choices and history of the browser, in one folder that goes when the product is removed. Private windows never write here.</summary>
    [DataContract] public sealed class BrowserData
    {
        [DataMember] public string Engine = "DuckDuckGo", Home = ""; [DataMember] public bool Bar = true, Passwords, AskWhere, Status = true, KeepHistory = true, Clean = true; [DataMember] public string Tracking = "Balanced"; [DataMember] public List<string> Open = new List<string>(), PopUps = new List<string>(); [DataMember] public double Width = 1120, Height = 780; [DataMember] public bool Full;
        // chosen in the window for settings
        [DataMember] public string Pictures = "DuckDuckGo", OwnName = "", OwnWords = "", OwnPictures = "", Colours = "Theme", Into = ""; [DataMember] public bool Restore, HomeKey, Darken, Edges, Secure = true, Signal = true, Autofill = true, Others = true, EndCookies, EndHistory, Leftover, Fresh = true; [DataMember] public List<string> Keep = new List<string>(), Never = new List<string>(); [DataMember] public double Zoom = 1; [DataMember] public string Asked = "";
        /// <summary>The service of the user goes where the others are.</summary>
        public void UseOwn() => Address.Own = Address.Make(OwnName, OwnWords, OwnPictures);
        /// <summary>Whether cookies of this address stay when the browser closes.</summary>
        public bool Keeps(string domain) { var d = (domain ?? "").TrimStart('.'); return Keep.Any(k => d.Equals(k, StringComparison.OrdinalIgnoreCase) || d.EndsWith("." + k, StringComparison.OrdinalIgnoreCase)); }
        string _dir; List<Visit> _visits = new List<Visit>(); public const int Most = 4000; public IReadOnlyList<Visit> Visits => _visits; public static string Folder(ProductPaths p) => Path.Combine(p.Data, "browser");
        [OnDeserializing] void Start(StreamingContext c) { Engine = "DuckDuckGo"; Home = ""; Bar = Status = KeepHistory = Clean = true; Tracking = "Balanced"; Open = new List<string>(); PopUps = new List<string>(); Width = 1120; Height = 780; Pictures = "DuckDuckGo"; OwnName = OwnWords = OwnPictures = Into = Asked = ""; Colours = "Theme"; Secure = Signal = Autofill = Others = Fresh = true; Keep = new List<string>(); Never = new List<string>(); Zoom = 1; }
        public static BrowserData Load(string dir) { Directory.CreateDirectory(dir); var d = Json.Load<BrowserData>(Path.Combine(dir, "browser.json")) ?? new BrowserData(); d._dir = dir; d._visits = Json.Load<List<Visit>>(Path.Combine(dir, "history.json")) ?? new List<Visit>(); d.Open = d.Open ?? new List<string>(); d.PopUps = d.PopUps ?? new List<string>(); d.Keep = d.Keep ?? new List<string>(); d.Never = d.Never ?? new List<string>(); if (!(d.Zoom >= .25 && d.Zoom <= 5)) d.Zoom = 1; d.UseOwn(); return d; }
        public void Save() => Json.Save(Path.Combine(_dir, "browser.json"), this); public void SaveHistory() => Json.Save(Path.Combine(_dir, "history.json"), _visits);
        public void Seen(string url, string title, DateTime when)
        {
            if (!KeepHistory || !Address.Web(url) || url.Length > 2000) return; var v = _visits.FirstOrDefault(x => x.Url == url); if (v == null) _visits.Insert(0, v = new Visit { Url = url }); else { _visits.Remove(v); _visits.Insert(0, v); } v.Count++; v.Last = when; if (!string.IsNullOrWhiteSpace(title)) v.Title = title; if (_visits.Count > Most) _visits.RemoveRange(Most, _visits.Count - Most);
        }
        public void Named(string url, string title) { var v = _visits.FirstOrDefault(x => x.Url == url); if (v != null && !string.IsNullOrWhiteSpace(title)) v.Title = title; }
        public void Forget(DateTime since) => _visits.RemoveAll(v => v.Last >= since); public void Forget(Visit v) => _visits.Remove(v);
        /// <summary>Sites that are visited most, one entry for each.</summary>
        public List<Visit> Often(int n) => _visits.GroupBy(v => Address.Site(v.Url)).Select(g => new { V = g.OrderBy(v => v.Url.Length).First(), N = g.Sum(v => v.Count) }).Where(x => x.N > 1).OrderByDescending(x => x.N).Take(n).Select(x => x.V).ToList();
        /// <summary>Suggestions while typing. They come only from this computer.</summary>
        public List<Visit> Suggest(string typed, IEnumerable<Favourite> favourites, int n)
        {
            var words = typed.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); if (words.Length == 0) return new List<Visit>(); bool Fits(string url, string title) => words.All(w => url.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0 || title.IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0);
            return favourites.Where(f => Fits(f.Url, f.Name)).Select(f => new Visit { Url = f.Url, Title = f.Name, Count = 1000 }).Concat(_visits.Where(v => Fits(v.Url, v.Title))).GroupBy(v => v.Url).Select(g => g.First()).OrderByDescending(v => Address.Site(v.Url).StartsWith(words[0], StringComparison.OrdinalIgnoreCase)).ThenByDescending(v => v.Count).Take(n).ToList();
        }
    }

    public sealed class Favourite { public string Name = "", Url = "", File = "", Folder = ""; }

    /// <summary>Favourites are small files in the Favourites folder of the user, as they always were in Windows. They stay when the product is removed.</summary>
    public sealed class Favourites
    {
        public readonly string Root; public Favourites(string root) { Root = root; }
        public static string Default => Environment.GetEnvironmentVariable("FRUTIGER_AERO_DATA") is string d && d.Length > 0 ? Path.Combine(d, "Favorites") : Environment.GetFolderPath(Environment.SpecialFolder.Favorites);
        /// <summary>In the folder given, and two levels below it.</summary>
        public List<Favourite> All()
        {
            var r = new List<Favourite>(); void In(string dir, int deep) { try { foreach (var f in Directory.GetFiles(dir, "*.url").OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)) { var u = Read(f); if (u != null) r.Add(new Favourite { Name = Path.GetFileNameWithoutExtension(f), Url = u, File = f, Folder = dir.Length > Root.Length ? dir.Substring(Root.Length + 1) : "" }); } if (deep < 3) foreach (var d in Directory.GetDirectories(dir).OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase)) if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0) In(d, deep + 1); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
            if (Directory.Exists(Root)) In(Root.TrimEnd('\\'), 0); return r;
        }
        public static string Read(string file)
        {
            try { if (new FileInfo(file).Length > 65536) return null; bool here = false; foreach (var line in File.ReadAllLines(file, Encoding.Default)) { var l = line.Trim(); if (l.StartsWith("[")) here = l.Equals("[InternetShortcut]", StringComparison.OrdinalIgnoreCase); else if (here && l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)) { var u = l.Substring(4).Trim(); return Address.Web(u) ? u : null; } } return null; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return null; }
        }
        public static string Clean(string name) { var bad = Path.GetInvalidFileNameChars(); var s = new string((name ?? "").Select(c => bad.Contains(c) || char.IsControl(c) ? ' ' : c).ToArray()); s = Regex.Replace(s, " +", " ").Trim(' ', '.'); if (s.Length > 90) s = s.Substring(0, 90).Trim(' ', '.'); return s.Length == 0 || Regex.IsMatch(s, @"^(con|prn|aux|nul|com\d|lpt\d)(\..*)?$", RegexOptions.IgnoreCase) ? ("Page " + s).Trim() : s; }
        /// <summary>Returns the file. The same address in the same folder is kept once.</summary>
        public string Add(string name, string url, string folder = "")
        {
            if (!Address.Web(url) || url.IndexOfAny(new[] { '\r', '\n' }) >= 0) return null; var dir = Root; foreach (var part in folder.Split('\\').Where(x => x.Length > 0).Take(3)) dir = Path.Combine(dir, Clean(part)); Directory.CreateDirectory(dir); foreach (var f in Directory.GetFiles(dir, "*.url")) if (Read(f) == url) return f;
            var b = Clean(name); var to = Path.Combine(dir, b + ".url"); for (int i = 2; File.Exists(to); i++) to = Path.Combine(dir, b + " (" + i + ").url"); File.WriteAllText(to, "[InternetShortcut]\r\nURL=" + new Uri(url).AbsoluteUri + "\r\n", Encoding.ASCII); return to;
        }
        public string Rename(Favourite f, string name) { var b = Clean(name); var to = Path.Combine(Path.GetDirectoryName(f.File), b + ".url"); if (to.Equals(f.File, StringComparison.OrdinalIgnoreCase)) return f.File; if (File.Exists(to)) return null; File.Move(f.File, to); return to; }
        public void Remove(Favourite f) { if (f.File.StartsWith(Root, StringComparison.OrdinalIgnoreCase) && f.File.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) File.Delete(f.File); }

        // --- from other browsers, when the user asks for it ---------------------------------------------------------
        /// <summary>Browsers on this computer whose favourites can be read.</summary>
        public static List<KeyValuePair<string, string>> Others()
        {
            var l = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); return new[] { new[] { "Microsoft Edge", @"Microsoft\Edge\User Data\Default" }, new[] { "Google Chrome", @"Google\Chrome\User Data\Default" }, new[] { "Vivaldi", @"Vivaldi\User Data\Default" }, new[] { "Brave", @"BraveSoftware\Brave-Browser\User Data\Default" }, new[] { "Chromium", @"Chromium\User Data\Default" } }
                .Select(x => new KeyValuePair<string, string>(x[0], Path.Combine(l, x[1], "Bookmarks"))).Where(x => File.Exists(x.Value)).ToList();
        }
        /// <summary>The bookmark file of browsers with the Chromium engine.</summary>
        public static List<Favourite> FromChromium(byte[] json)
        {
            var r = new List<Favourite>(); try
            {
                XElement x; using (var j = JsonReaderWriterFactory.CreateJsonReader(json, new XmlDictionaryReaderQuotas { MaxDepth = 64, MaxStringContentLength = 1 << 20, MaxArrayLength = 1 << 20 })) x = XElement.Load(j);
                void In(XElement e, string at, int deep) { foreach (var c in e.Element("children")?.Elements() ?? new XElement[0]) { var name = (string)c.Element("name") ?? ""; if ((string)c.Element("type") == "folder") { if (deep < 3) In(c, at.Length == 0 ? name : at + "\\" + name.Replace('\\', ' '), deep + 1); } else { var u = (string)c.Element("url"); if (Address.Web(u) && r.Count < 5000) r.Add(new Favourite { Name = name.Length > 0 ? name : Address.Site(u), Url = u, Folder = at }); } } }
                foreach (var root in x.Element("roots")?.Elements() ?? new XElement[0]) In(root, "", 0);
            }
            catch (Exception e) when (e is XmlException || e is InvalidOperationException || e is SerializationException || e is FormatException) { } return r;
        }
        /// <summary>The file that every browser can export its bookmarks to.</summary>
        public static List<Favourite> FromHtml(string html)
        {
            var r = new List<Favourite>(); var at = new Stack<string>(); string next = null; foreach (Match m in Regex.Matches(html ?? "", @"<h3[^>]*>(?<h>[^<]*)</h3>|(?<open><dl>)|(?<close></dl>)|<a\s[^>]*?href=""(?<u>[^""]+)""[^>]*>(?<t>[^<]*)</a>", RegexOptions.IgnoreCase, TimeSpan.FromSeconds(5)))
            {
                if (m.Groups["h"].Success) next = WebUtility.HtmlDecode(m.Groups["h"].Value).Replace('\\', ' '); else if (m.Groups["open"].Success) { at.Push(next ?? ""); next = null; } else if (m.Groups["close"].Success) { if (at.Count > 0) at.Pop(); }
                else { var u = WebUtility.HtmlDecode(m.Groups["u"].Value); if (Address.Web(u) && r.Count < 5000) { var t = WebUtility.HtmlDecode(m.Groups["t"].Value).Trim(); r.Add(new Favourite { Name = t.Length > 0 ? t : Address.Site(u), Url = u, Folder = string.Join("\\", at.Reverse().Where(x => x.Length > 0).Take(2)) }); } }
            }
            return r;
        }
    }
}
