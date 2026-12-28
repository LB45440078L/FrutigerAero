using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace FrutigerAero.Web
{
    /// <summary>What went wrong with an extension, in words for the user.</summary>
    public sealed class ExtensionProblem : Exception { public ExtensionProblem(string m, Exception inner = null) : base(m, inner) { } }

    /// <summary>An extension as its manifest describes it.</summary>
    [DataContract] public sealed class Extension
    {
        [DataMember] public string Id = "", Store = "", Version = "", Name = "", About = "", Panel = "", Options = "", Icon = ""; [DataMember] public int Kind = 3; [DataMember] public bool On = true, Fresh; [DataMember] public string Wants = ""; [DataMember] public List<string> May = new List<string>();
        [OnDeserializing] void Start(StreamingContext c) { Wants = Id = Store = Version = Name = About = Panel = Options = Icon = ""; Kind = 3; On = true; May = new List<string>(); }
        public const string Everywhere = "Read and change everything on all websites", Helper = "Talk to other programs on this PC";

        /// <summary>Reads the manifest in a folder.</summary>
        public static Extension Read(string dir)
        {
            var x = Extensions.Tree(File.ReadAllBytes(Path.Combine(dir, "manifest.json"))); string T(XElement e, string n) => e?.Element(n) is XElement v && !v.HasElements ? (string)v : ""; var action = x.Element("action") ?? x.Element("browser_action") ?? x.Element("page_action"); int.TryParse(T(x, "manifest_version"), out var kind);
            var r = new Extension { Version = T(x, "version"), Kind = kind, Name = Words(dir, x, T(x, "name")), About = Words(dir, x, T(x, "description")), Panel = Inside(T(action, "default_popup")), Options = Inside(T(x.Element("options_ui"), "page").Length > 0 ? T(x.Element("options_ui"), "page") : T(x, "options_page")), May = Rights(x) };
            var pics = (x.Element("icons")?.Elements() ?? new XElement[0]).Concat(action?.Element("default_icon")?.Elements() ?? new XElement[0]).Select(e => new { Size = int.TryParse(Key(e), out var n) ? n : 0, File = Inside((string)e) }).Where(i => i.File.Length > 0 && i.File.EndsWith(".png", StringComparison.OrdinalIgnoreCase) && File.Exists(Path.Combine(dir, i.File))).OrderBy(i => i.Size).ToList();
            r.Icon = (pics.FirstOrDefault(i => i.Size >= 48) ?? pics.LastOrDefault())?.File ?? ""; if (r.Name.Length == 0) r.Name = "Extension"; return r;
        }
        internal static string Key(XElement e) => (string)e.Attribute("item") ?? e.Name.LocalName;
        /// <summary>A path below the folder of the extension, or nothing.</summary>
        static string Inside(string p) { p = (p ?? "").TrimStart('/', '.', '\\'); return p.Contains("..") || p.Contains(":") || p.Contains("\\") ? "" : p; }
        /// <summary>Names are often kept apart, in several languages.</summary>
        static string Words(string dir, XElement manifest, string t)
        {
            var m = Regex.Match(t ?? "", "^__MSG_([A-Za-z0-9_@]+)__$"); if (!m.Success) return Short(t); foreach (var l in new[] { "en", "en_US", "en_GB", (string)manifest.Element("default_locale") }.Where(l => l != null && Regex.IsMatch(l, "^[A-Za-z_0-9]+$")))
                try { var f = Path.Combine(dir, "_locales", l, "messages.json"); if (!File.Exists(f)) continue; var e = Extensions.Tree(File.ReadAllBytes(f)).Elements().FirstOrDefault(x => Key(x).Equals(m.Groups[1].Value, StringComparison.OrdinalIgnoreCase)); if (e?.Element("message") != null) return Short((string)e.Element("message")); } catch (ExtensionProblem) { }
            return "";
        }
        static string Short(string t) { t = Regex.Replace(t ?? "", @"[\s\p{C}]+", " ").Trim(); return t.Length > 160 ? t.Substring(0, 159) + "\u2026" : t; }
        static readonly Dictionary<string, string> Meaning = new Dictionary<string, string>
        {
            ["nativeMessaging"] = Helper, ["tabs"] = "See which pages you open", ["webNavigation"] = "See which pages you open", ["history"] = "Read and change your history", ["bookmarks"] = "Read and change bookmarks", ["cookies"] = "Read and change cookies", ["downloads"] = "Manage downloads",
            ["privacy"] = "Change privacy settings", ["proxy"] = "Change how the browser reaches the internet", ["management"] = "Manage other extensions", ["debugger"] = "Control pages completely", ["clipboardRead"] = "Read what you have copied", ["geolocation"] = "Know where you are", ["contentSettings"] = "Change what websites may do", ["desktopCapture"] = "Record the screen", ["tabCapture"] = "Record pages", ["pageCapture"] = "Read pages as a whole", ["topSites"] = "See the pages you visit most", ["notifications"] = "Show notifications", ["userScripts"] = "Run scripts that you add to it",
        };
        static List<string> Rights(XElement x)
        {
            IEnumerable<string> L(XElement e) => (e?.Elements() ?? new XElement[0]).Where(i => !i.HasElements).Select(i => (string)i); var all = L(x.Element("permissions")).Concat(L(x.Element("host_permissions"))).Concat((x.Element("content_scripts")?.Elements() ?? new XElement[0]).SelectMany(c => L(c.Element("matches")))).Distinct().ToList(); var r = new List<string>();
            var hosts = all.Where(p => p == "<all_urls>" || p.Contains("://")).ToList(); string Host(string p) { int a = p.IndexOf("://", StringComparison.Ordinal) + 3, b = p.IndexOf('/', a); return b < 0 ? p.Substring(a) : p.Substring(a, b - a); }
            if (hosts.Any(h => h == "<all_urls>" || Host(h) == "*")) r.Add(Everywhere); else if (hosts.Count > 0) { var l = hosts.Select(h => Host(h).Replace("*.", "")).Where(h => h.Length > 0).Distinct().ToList(); r.Add("Read and change " + string.Join(", ", l.Take(4)) + (l.Count > 4 ? " and " + (l.Count - 4) + " more websites" : "")); }
            foreach (var p in all) if (Meaning.TryGetValue(p, out var w)) r.Add(w); return r.Distinct().ToList();
        }
        /// <summary>What a new version may do that this one may not.</summary>
        public List<string> More(Extension later) => May.Contains(Everywhere) ? later.May.Where(m => !May.Contains(m) && !m.StartsWith("Read and change ") || !May.Contains(m) && Meaning.ContainsValue(m)).ToList() : later.May.Except(May).ToList();
    }

    /// <summary>
    /// The package of an extension (CRX3). It is accepted only when it carries two valid signatures: that of its maker, from whose key
    /// the name of the extension is made, and that of the shop. So nobody between the shop and this computer can change anything.
    /// </summary>
    public static class Extensions
    {
        public const string Google = "Chrome Web Store", Microsoft = "Edge Add-ons";
        /// <summary>SHA-256 of the keys with which the two shops sign.</summary>
        internal static readonly Dictionary<string, string> Shops = new Dictionary<string, string> { [Google] = "61f7f2a6bfcf74cd0bc1fe2497cc9b04254c658f79f2145392867ea8366367cf", [Microsoft] = "675bd8eddd385020177ccfeda25103895799fe41eca5c94e61dc13df359da1dc" };
        const int Most = 200 << 20; const long MostOut = 600L << 20;

        /// <summary>The shop and the name of an extension from the address of its page, or null.</summary>
        public static KeyValuePair<string, string>? Find(string address)
        {
            var t = (address ?? "").Trim(); if (Regex.IsMatch(t, "^[a-p]{32}$")) return new KeyValuePair<string, string>(Google, t); if (!Uri.TryCreate(t, UriKind.Absolute, out var u) || u.Scheme != "https") return null; var h = u.Host.ToLowerInvariant(); var id = Regex.Match(u.AbsolutePath, "/detail/(?:[^/]+/)?([a-p]{32})(?:/|$)"); if (!id.Success) return null;
            if (h == "chromewebstore.google.com" || h == "chrome.google.com" && u.AbsolutePath.StartsWith("/webstore/")) return new KeyValuePair<string, string>(Google, id.Groups[1].Value); return h == "microsoftedge.microsoft.com" && u.AbsolutePath.StartsWith("/addons/") ? new KeyValuePair<string, string>(Microsoft, id.Groups[1].Value) : (KeyValuePair<string, string>?)null;
        }

        internal static XElement Tree(byte[] json)
        {
            try { var t = NoRemarks(new UTF8Encoding(false).GetString(json).TrimStart('\ufeff')); using (var r = JsonReaderWriterFactory.CreateJsonReader(Encoding.UTF8.GetBytes(t), new XmlDictionaryReaderQuotas { MaxDepth = 64, MaxStringContentLength = 1 << 22, MaxArrayLength = 1 << 22, MaxNameTableCharCount = 1 << 22 })) return XElement.Load(r); }
            catch (Exception e) when (e is XmlException || e is FormatException || e is SerializationException || e is ArgumentException) { throw new ExtensionProblem("The package is damaged.", e); }
        }
        /// <summary>Manifests may hold remarks, which JSON does not know.</summary>
        static string NoRemarks(string s)
        {
            if (!s.Contains("//") && !s.Contains("/*")) return s; var b = new StringBuilder(s.Length); bool text = false; for (int i = 0; i < s.Length; i++)
            {
                var c = s[i]; if (text) { b.Append(c); if (c == '\\' && i + 1 < s.Length) b.Append(s[++i]); else if (c == '"') text = false; continue; } if (c == '"') { text = true; b.Append(c); continue; }
                if (c == '/' && i + 1 < s.Length && s[i + 1] == '/') { while (i < s.Length && s[i] != '\n') i++; b.Append('\n'); } else if (c == '/' && i + 1 < s.Length && s[i + 1] == '*') { i = s.IndexOf("*/", i + 2, StringComparison.Ordinal); if (i < 0) break; i++; } else b.Append(c);
            }
            return b.ToString();
        }

        // --- the package ------------------------------------------------------------------------------------------------
        static ExtensionProblem Bad(string why) => new ExtensionProblem("The package was refused, because " + why + ".");
        static ulong Number(byte[] b, ref int i, int end) { ulong r = 0; for (int s = 0; s < 64; s += 7) { if (i >= end) throw Bad("it is damaged"); var c = b[i++]; r |= (ulong)(c & 127) << s; if (c < 128) return r; } throw Bad("it is damaged"); }
        static List<KeyValuePair<int, byte[]>> Fields(byte[] b)
        {
            var r = new List<KeyValuePair<int, byte[]>>(); int i = 0; while (i < b.Length) { var t = Number(b, ref i, b.Length); if ((t & 7) == 0) { Number(b, ref i, b.Length); continue; } if ((t & 7) != 2) throw Bad("it is damaged"); var n = Number(b, ref i, b.Length); if (n > (ulong)(b.Length - i)) throw Bad("it is damaged"); var v = new byte[n]; Buffer.BlockCopy(b, i, v, 0, v.Length); i += v.Length; r.Add(new KeyValuePair<int, byte[]>((int)(t >> 3), v)); }
            return r;
        }
        static byte[] One(byte[] message, int field) => Fields(message).Where(f => f.Key == field).Select(f => f.Value).FirstOrDefault() ?? new byte[0];
        static string Hex(byte[] b) => string.Concat(b.Select(x => x.ToString("x2")));
        internal static string Name(byte[] key) { using (var h = SHA256.Create()) return string.Concat(h.ComputeHash(key).Take(16).Select(b => "" + (char)('a' + (b >> 4)) + (char)('a' + (b & 15)))); }

        /// <summary>One piece of a DER structure: its content begins at i and has n bytes.</summary>
        static int Der(byte[] b, ref int i, byte tag) { if (i + 2 > b.Length || b[i++] != tag) throw Bad("its signature cannot be read"); int n = b[i++]; if (n > 127) { int k = n & 127; if (k > 3 || i + k > b.Length) throw Bad("its signature cannot be read"); n = 0; while (k-- > 0) n = n << 8 | b[i++]; } if (n > b.Length - i) throw Bad("its signature cannot be read"); return n; }
        static byte[] Whole(byte[] b, ref int i, int size) { int n = Der(b, ref i, 2); var v = b.Skip(i).Take(n).SkipWhile(x => x == 0).ToArray(); i += n; if (size > 0) { if (v.Length > size) throw Bad("its signature cannot be read"); v = new byte[size - v.Length].Concat(v).ToArray(); } return v; }
        static bool Rsa(byte[] key, byte[] hash, byte[] signature)
        {
            int i = 0; Der(key, ref i, 0x30); int n = Der(key, ref i, 0x30); i += n; Der(key, ref i, 3); i++; Der(key, ref i, 0x30); var m = Whole(key, ref i, 0); var e = Whole(key, ref i, 0); if (m.Length < 128) return false; using (var r = new RSACng()) { r.ImportParameters(new RSAParameters { Modulus = m, Exponent = e }); return r.VerifyHash(hash, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1); }
        }
        const string Curve = "3059301306072a8648ce3d020106082a8648ce3d03010703420004";
        static bool Ec(byte[] key, byte[] hash, byte[] signature)
        {
            if (key.Length != 91 || Hex(key.Take(27).ToArray()) != Curve) return false; int i = 0; Der(signature, ref i, 0x30); var rs = Whole(signature, ref i, 32).Concat(Whole(signature, ref i, 32)).ToArray(); using (var e = ECDsa.Create(new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = new ECPoint { X = key.Skip(27).Take(32).ToArray(), Y = key.Skip(59).ToArray() } })) return e.VerifyHash(hash, rs);
        }

        /// <summary>Checks both signatures. Returns where the archive begins, and the key of the maker.</summary>
        internal static KeyValuePair<int, byte[]> Check(byte[] crx, string shop, string id)
        {
            if (crx.Length < 16 || Encoding.ASCII.GetString(crx, 0, 4) != "Cr24" || BitConverter.ToUInt32(crx, 4) != 3) throw Bad("it is not a package for extensions"); uint size = BitConverter.ToUInt32(crx, 8); if (size > crx.Length - 12 || size > 1 << 20) throw Bad("it is damaged"); int at = 12 + (int)size; var head = new byte[size]; Buffer.BlockCopy(crx, 12, head, 0, head.Length); var fields = Fields(head); var signed = fields.Where(f => f.Key == 10000).Select(f => f.Value).FirstOrDefault() ?? new byte[0];
            byte[] hash; using (var h = SHA256.Create()) { void Add(byte[] b, int from, int n) => h.TransformBlock(b, from, n, null, 0); Add(Encoding.ASCII.GetBytes("CRX3 SignedData\0"), 0, 16); Add(BitConverter.GetBytes((uint)signed.Length), 0, 4); Add(signed, 0, signed.Length); Add(crx, at, crx.Length - at); h.TransformFinalBlock(new byte[0], 0, 0); hash = h.Hash; }
            if (string.Concat(One(signed, 1).Select(b => "" + (char)('a' + (b >> 4)) + (char)('a' + (b & 15)))) != id) throw Bad("it belongs to another extension"); byte[] maker = null; bool sold = false; try
            {
                foreach (var p in fields.Where(f => f.Key == 2)) { var k = One(p.Value, 1); if (Name(k) == id && Rsa(k, hash, One(p.Value, 2))) maker = k; }
                foreach (var p in fields.Where(f => f.Key == 3)) { var k = One(p.Value, 1); using (var h = SHA256.Create()) if (Hex(h.ComputeHash(k)) == Shops[shop] && Ec(k, hash, One(p.Value, 2))) sold = true; }
            }
            catch (CryptographicException e) { throw new ExtensionProblem("The package was refused, because its signature cannot be read.", e); }
            if (maker == null) throw Bad("the signature of its maker is not valid"); if (!sold) throw Bad("it does not carry a valid signature of the " + shop); return new KeyValuePair<int, byte[]>(at, maker);
        }

        /// <summary>Checks the package and writes its files to an empty folder. The key of the maker goes into the manifest, so that the extension keeps the name it has in the shop.</summary>
        public static Extension Unpack(byte[] crx, string shop, string id, string dir)
        {
            var c = Check(crx, shop, id); var root = Path.GetFullPath(dir).TrimEnd('\\') + "\\"; if (Directory.Exists(dir)) Directory.Delete(dir, true); Directory.CreateDirectory(dir); long all = 0; try
            {
                using (var z = new ZipArchive(new MemoryStream(crx, c.Key, crx.Length - c.Key, false), ZipArchiveMode.Read))
                {
                    if (z.Entries.Count > 30000) throw Bad("it holds too many files"); foreach (var e in z.Entries)
                    {
                        var n = e.FullName.Replace('/', '\\'); if (n.EndsWith("\\") || n.StartsWith("_metadata\\", StringComparison.OrdinalIgnoreCase)) continue; if (n.IndexOfAny(new[] { ':', '*', '?', '"', '<', '>', '|' }) >= 0 || n.Any(char.IsControl) || n.StartsWith("\\")) throw Bad("it holds a file with a name that is not allowed"); var to = Path.GetFullPath(root + n); if (!to.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw Bad("it holds a file with a name that is not allowed");
                        Directory.CreateDirectory(Path.GetDirectoryName(to)); using (var from = e.Open()) using (var f = new FileStream(to, FileMode.Create, FileAccess.Write)) { var b = new byte[81920]; int k; while ((k = from.Read(b, 0, b.Length)) > 0) { if ((all += k) > MostOut) throw Bad("it is too large"); f.Write(b, 0, k); } }
                    }
                }
                var m = Path.Combine(dir, "manifest.json"); if (!File.Exists(m)) throw Bad("it has no description"); var x = Tree(File.ReadAllBytes(m)); if (x.Element("theme") != null) throw new ExtensionProblem("This is a theme for another browser, not an extension."); if (x.Element("app") != null) throw new ExtensionProblem("This is an app for another browser, not an extension."); x.Element("key")?.Remove(); x.Add(new XElement("key", new XAttribute("type", "string"), Convert.ToBase64String(c.Value))); using (var f = File.Create(m)) using (var w = JsonReaderWriterFactory.CreateJsonWriter(f, new UTF8Encoding(false))) x.WriteTo(w);
                var r = Extension.Read(dir); r.Id = id; r.Store = shop; return r;
            }
            catch (Exception e) { try { Directory.Delete(dir, true); } catch (IOException) { } if (e is InvalidDataException || e is NotSupportedException || e is ArgumentException || e is PathTooLongException) throw new ExtensionProblem("The package is damaged.", e); throw; }
        }

        internal static HttpClient Client(HttpMessageHandler h = null) => new HttpClient(h ?? new HttpClientHandler { UseCookies = false, MaxAutomaticRedirections = 5, AutomaticDecompression = DecompressionMethods.GZip }) { Timeout = TimeSpan.FromSeconds(120), MaxResponseContentBufferSize = Most };
        internal static async Task<byte[]> Get(HttpClient http, string url, IProgress<double> part, CancellationToken stop)
        {
            try
            {
                using (var a = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, stop).ConfigureAwait(false))
                {
                    if (!a.IsSuccessStatusCode) throw new ExtensionProblem("The store answered with an error (" + (int)a.StatusCode + ")."); long all = a.Content.Headers.ContentLength ?? 0; if (all > Most) throw Bad("it is too large"); var m = new MemoryStream(); using (var s = await a.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    { var b = new byte[81920]; int n; while ((n = await s.ReadAsync(b, 0, b.Length, stop).ConfigureAwait(false)) > 0) { m.Write(b, 0, n); if (m.Length > Most) throw Bad("it is too large"); if (all > 0) part?.Report(Math.Min(1, m.Length / (double)all)); } } return m.ToArray();
                }
            }
            catch (Exception e) when (e is HttpRequestException || e is IOException || e is TaskCanceledException && !stop.IsCancellationRequested) { throw new ExtensionProblem("The store cannot be reached. Check the internet connection.", e); }
        }
    }

    /// <summary>The extensions of the browser on this disk: one folder for each. An update is put beside the old version and takes its place at the next start, while nothing is using it.</summary>
    public sealed class ExtensionShelf
    {
        readonly string _dir; readonly HttpClient _http; public List<Extension> All { get; private set; } string List => Path.Combine(_dir, "extensions.json");
        public ExtensionShelf(string browser, HttpMessageHandler handler = null) { _dir = Path.Combine(browser, "extensions"); _http = Extensions.Client(handler); All = (Json.Load<List<Extension>>(List) ?? new List<Extension>()).Where(e => Regex.IsMatch(e.Id ?? "", "^[a-p]{32}$") && (Directory.Exists(FolderOf(e.Id)) || Directory.Exists(Next(e.Id)))).ToList(); }
        public string FolderOf(string id) => Path.Combine(_dir, id); string Next(string id) => Path.Combine(_dir, id + ".next"); string New(string id) => Path.Combine(_dir, id + ".new"); public void Save() => Json.Save(List, All);
        public Extension this[string id] => All.FirstOrDefault(e => e.Id == id);

        /// <summary>The version that takes over at the next start, or null.</summary>
        public string Waiting(string id) { try { return Directory.Exists(Next(id)) ? Extension.Read(Next(id)).Version : null; } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ExtensionProblem) { return null; } }
        /// <summary>Asks the shop which version there is. Null when there is nothing newer than the one given.</summary>
        public async Task<KeyValuePair<string, string>?> Newer(string shop, string id, string have, string engine, CancellationToken stop)
        {
            var ask = (shop == Extensions.Google ? "https://clients2.google.com/service/update2/crx?response=updatecheck&acceptformat=crx3&prodversion=" : "https://edge.microsoft.com/extensionwebstorebase/v1/crx?prodversion=") + engine + "&x=id%3D" + id + "%26v%3D" + Uri.EscapeDataString(have) + "%26uc"; var b = await Extensions.Get(_http, ask, null, stop).ConfigureAwait(false);
            try { XNamespace g = "http://www.google.com/update2/response"; using (var r = XmlReader.Create(new MemoryStream(b), new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null })) { var a = XElement.Load(r).Elements(g + "app").FirstOrDefault(x => (string)x.Attribute("appid") == id); var u = a?.Element(g + "updatecheck"); if (u == null || (string)a.Attribute("status") != "ok") throw new ExtensionProblem("This extension is not in the " + shop + "."); var where = (string)u.Attribute("codebase"); return (string)u.Attribute("status") == "noupdate" || string.IsNullOrEmpty(where) ? (KeyValuePair<string, string>?)null : new KeyValuePair<string, string>((string)u.Attribute("version") ?? "", where); } }
            catch (XmlException e) { throw new ExtensionProblem("The store gave an answer that cannot be read.", e); }
        }
        static bool From(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http") && new[] { ".googleusercontent.com", ".google.com", ".gvt1.com", ".microsoft.com" }.Any(h => u.Host.EndsWith(h, StringComparison.OrdinalIgnoreCase));
        /// <summary>Fetches a package and checks it. Nothing is in use yet: the user has to see first what it may do. Null when there is nothing newer.</summary>
        public async Task<Extension> Fetch(string shop, string id, string have, string engine, IProgress<double> part = null, CancellationToken stop = default(CancellationToken))
        {
            var n = await Newer(shop, id, have, engine, stop).ConfigureAwait(false); if (n == null) { if (have == "0") throw new ExtensionProblem("The " + shop + " does not offer this extension for this browser."); return null; } if (!From(n.Value.Value)) throw new ExtensionProblem("The store gave an address that is not its own."); var crx = await Extensions.Get(_http, n.Value.Value, part, stop).ConfigureAwait(false); var e = Extensions.Unpack(crx, shop, id, New(id));
            if (Least(New(id)) > Major(engine)) { Drop(e); throw new ExtensionProblem(e.Name + " needs a newer version of the engine. Windows updates it by itself."); } return e;
        }
        static int Major(string v) => int.TryParse((v ?? "").Split('.')[0], out var n) ? n : 0; static int Least(string dir) => Major((string)Extensions.Tree(File.ReadAllBytes(Path.Combine(dir, "manifest.json"))).Element("minimum_chrome_version"));
        public void Drop(Extension fetched) { try { if (Directory.Exists(New(fetched.Id))) Directory.Delete(New(fetched.Id), true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
        /// <summary>Puts a fetched extension in its place. False when an older version is in use: then it waits for the next start.</summary>
        public bool Take(Extension e)
        {
            var old = this[e.Id]; if (old == null && !Directory.Exists(FolderOf(e.Id))) { Directory.Move(New(e.Id), FolderOf(e.Id)); All.Add(e); Save(); return true; } if (Directory.Exists(Next(e.Id))) Directory.Delete(Next(e.Id), true); Directory.Move(New(e.Id), Next(e.Id)); if (old == null) { All.Add(e); e.Fresh = true; } Save(); return false;
        }
        /// <summary>Before the engine starts: versions that were waiting take their place, and folders without an entry go.</summary>
        public void Settle()
        {
            if (!Directory.Exists(_dir)) return; foreach (var d in Directory.GetDirectories(_dir)) try
            {
                var n = Path.GetFileName(d); var id = n.Split('.')[0]; var e = this[id]; if (n.EndsWith(".new") || n.EndsWith(".old") || e == null) { Directory.Delete(d, true); continue; } if (!n.EndsWith(".next")) continue; var x = Extension.Read(d); var old = FolderOf(id) + ".old"; if (Directory.Exists(old)) Directory.Delete(old, true); if (Directory.Exists(FolderOf(id))) Directory.Move(FolderOf(id), old); Directory.Move(d, FolderOf(id)); x.Id = id; x.Store = e.Store; x.On = e.On; x.Fresh = true; All[All.IndexOf(e)] = x; Save(); if (Directory.Exists(old)) Directory.Delete(old, true);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is ExtensionProblem) { }
        }
        /// <summary>The files go now if nothing holds them, otherwise at the next start.</summary>
        public void Remove(string id) { All.RemoveAll(e => e.Id == id); Save(); foreach (var d in new[] { FolderOf(id), Next(id), New(id) }) try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }

        /// <summary>True when the helper program that iCloud Passwords talks to is known to browsers on this PC.</summary>
        public static bool HelperKnown(string name) { foreach (var root in new[] { global::Microsoft.Win32.Registry.CurrentUser, global::Microsoft.Win32.Registry.LocalMachine }) foreach (var k in new[] { @"Software\Microsoft\Edge\NativeMessagingHosts\", @"Software\Google\Chrome\NativeMessagingHosts\", @"Software\WOW6432Node\Microsoft\Edge\NativeMessagingHosts\", @"Software\WOW6432Node\Google\Chrome\NativeMessagingHosts\" }) using (var x = root.OpenSubKey(k + name)) if (x?.GetValue(null) is string f && File.Exists(f)) return true; return false; }
    }
}
