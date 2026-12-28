using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace FrutigerAero
{
    /// <summary>A newer package on the release page.</summary>
    public sealed class Update { public Version Version; public string Notes, Page, File, Sum; public long Size; }

    /// <summary>What the user chose, and when the page was last asked.</summary>
    [DataContract] public sealed class UpdateChoice
    {
        [DataMember] public bool Auto; [DataMember] public string Last = "";
        /// <summary>True once the user has been asked whether to look every day. Nobody is asked twice.</summary>
        [DataMember] public bool Asked;
        /// <summary>A version the user does not want to hear about.</summary>
        [DataMember] public string Skip = "";
        /// <summary>Shortcuts of all users for which the administrator step was offered already, by the name of their icon. Only new ones are a reason to ask again.</summary>
        [DataMember] public string Shared = "";
        public bool Offered(string icon) => (Shared ?? "").Split('|').Contains(icon);
        public static string FileOf(ProductPaths p) => Path.Combine(p.Data, "updates.json"); public static UpdateChoice Load(ProductPaths p) => Json.Load<UpdateChoice>(FileOf(p)) ?? new UpdateChoice();
        /// <summary>At most once a day, and only when the user has turned it on.</summary>
        public bool Due(DateTime now) => Auto && !(DateTime.TryParse(Last, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) && t <= now && now - t < TimeSpan.FromDays(1));
        /// <summary>Whether there is a reason to open the small window: the one question, or the daily look.</summary>
        public bool Wake(DateTime now) => !Auto && !Asked || Due(now);
        public bool Wants(Update u) => u != null && u.Version.ToString() != Skip;
    }

    /// <summary>What the small window should be opened for, and when to ask again. It looks at nothing itself, so that tests can go through a day in a moment.</summary>
    public sealed class OfferPlan
    {
        bool _told, _shared; public static readonly TimeSpan First = TimeSpan.FromMinutes(3), Soon = TimeSpan.FromMinutes(1), Calm = TimeSpan.FromMinutes(30);
        public TimeSpan Wait { get; private set; } = First;
        /// <param name="free">False while something fills the screen or a window of the theme is open that says the same. Then it is only put off for a minute.</param>
        /// <param name="held">File Explorer still holds a part of an earlier version.</param>
        /// <param name="wake">Whether it is time to ask about new versions or to look for one.</param>
        public string Next(bool free, bool held, Func<bool> wake)
        {
            Wait = Soon; if (!free) return null; if (held && !_told) { _told = true; return "explorer"; } if (!_shared) { _shared = true; return "shared"; }
            Wait = Calm; return wake() ? "version" : null;
        }
    }

    /// <summary>
    /// Looks for a newer version on the GitHub page of the project. It asks only when the user presses the button or has turned the check on, sends no name and no
    /// identifier, and installs nothing by itself. A package is used only when it has the length and the SHA-256 that GitHub states for it.
    /// </summary>
    public sealed class Updates
    {
        public const string Owner = "LB45440078L", Repository = "FrutigerAero", Home = "https://github.com/" + Owner + "/" + Repository, Package = "FrutigerAero-Setup.msi"; const string Latest = "https://api.github.com/repos/" + Owner + "/" + Repository + "/releases/latest"; const long Most = 200L << 20;
        public sealed class Problem : Exception { public Problem(string m, Exception e = null) : base(m, e) { } }

        [DataContract] sealed class Asset { [DataMember] public string name = null, browser_download_url = null, digest = null; [DataMember] public long size = 0; }
        [DataContract] sealed class Release { [DataMember] public string tag_name = null, body = null, html_url = null; [DataMember] public bool draft = false, prerelease = false; [DataMember] public Asset[] assets = null; }

        readonly ProductPaths _p; readonly string _dir; readonly HttpClient _http; public UpdateChoice Choice { get; private set; }
        public Updates(ProductPaths p, HttpMessageHandler handler = null)
        {
            _p = p; _dir = Path.Combine(p.Data, "updates"); Choice = UpdateChoice.Load(p);
            _http = new HttpClient(handler ?? new HttpClientHandler { UseCookies = false, MaxAutomaticRedirections = 5, AutomaticDecompression = DecompressionMethods.GZip }) { Timeout = TimeSpan.FromSeconds(30) }; _http.DefaultRequestHeaders.UserAgent.ParseAdd("FrutigerAero"); // GitHub asks every program for a name
        }
        public static Version Own { get { var v = typeof(Updates).Assembly.GetName().Version; return new Version(v.Major, v.Minor, v.Build); } }
        /// <summary>Which state of the source this build was made from, for reports: two builds can have the same version number.</summary>
        public static string Build { get { var v = (typeof(Updates).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false).FirstOrDefault() as System.Reflection.AssemblyInformationalVersionAttribute)?.InformationalVersion ?? ""; int i = v.IndexOf('+'); return i < 0 ? "" : v.Substring(i + 1, Math.Min(7, v.Length - i - 1)); } }
        /// <summary>Changes the choice. The file is read again first, because the Control Panel and the small window both write it.</summary>
        public void Change(Action<UpdateChoice> what) { var c = UpdateChoice.Load(_p); what(c); Choice = c; try { Directory.CreateDirectory(_p.Data); Json.Save(UpdateChoice.FileOf(_p), c); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
        public bool Due(DateTime now) => Choice.Due(now);

        /// <summary>Reads the answer of GitHub. Null when there is nothing newer.</summary>
        public static Update Read(string json, Version own)
        {
            Release r; try { r = Json.Read<Release>(json); } catch (SerializationException e) { throw new Problem("The answer of GitHub could not be read.", e); }
            var m = Regex.Match(r?.tag_name ?? "", @"^v?(\d{1,5})\.(\d{1,5})\.(\d{1,5})$"); if (!m.Success || r.draft || r.prerelease) return null; var v = new Version(int.Parse(m.Groups[1].Value), int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value)); if (v <= own) return null;
            var a = r.assets?.FirstOrDefault(x => x?.name == Package); var sum = Regex.Match(a?.digest ?? "", "^sha256:([0-9a-fA-F]{64})$"); bool good = sum.Success && a.size > 0 && a.size <= Most && (a.browser_download_url ?? "").StartsWith(Home + "/releases/download/", StringComparison.OrdinalIgnoreCase);
            return new Update { Version = v, Notes = Plain(r.body), Page = Home + "/releases/tag/" + r.tag_name, File = good ? a.browser_download_url : null, Sum = good ? sum.Groups[1].Value.ToLowerInvariant() : null, Size = good ? a.size : 0 };
        }
        /// <summary>The notes are written for a web page. Here they become plain text.</summary>
        static string Plain(string s) { s = (s ?? "").Replace("\r", ""); if (s.Length > 20000) s = s.Substring(0, 20000); s = Regex.Replace(s, @"\[([^\]\n]*)\]\([^)\n]*\)", "$1"); s = Regex.Replace(s, @"(?m)^#+ *", ""); s = Regex.Replace(s, @"(?m)^[-*] +", "\u2022 "); return s.Replace("**", "").Replace("`", "").Trim(); }

        public async Task<Update> Look(CancellationToken stop = default(CancellationToken))
        {
            try
            {
                using (var a = await _http.GetAsync(Latest, stop).ConfigureAwait(false))
                {
                    if (a.StatusCode == HttpStatusCode.NotFound) throw new Problem("No version has been published yet."); if (a.StatusCode == HttpStatusCode.Forbidden || (int)a.StatusCode == 429) throw new Problem("GitHub does not answer more questions from this network for now. Please try again in an hour."); if (!a.IsSuccessStatusCode) throw new Problem("GitHub answered with error " + (int)a.StatusCode + ".");
                    var u = Read(await a.Content.ReadAsStringAsync().ConfigureAwait(false), Own); Change(c => c.Last = DateTime.UtcNow.ToString("o")); return u;
                }
            }
            catch (Exception e) when (e is HttpRequestException || e is IOException || e is OperationCanceledException && !stop.IsCancellationRequested) { throw new Problem("GitHub cannot be reached. Please check your connection.", e); }
        }
        static bool Trusted(Uri u) => u != null && u.Scheme == "https" && (u.Host == "github.com" || u.Host.EndsWith(".githubusercontent.com", StringComparison.Ordinal));

        /// <summary>Fetches the package and proves that it is the published one. Nothing is started.</summary>
        public async Task<string> Fetch(Update u, IProgress<double> progress = null, CancellationToken stop = default(CancellationToken))
        {
            if (u.File == null) throw new Problem("This version has no package with a checksum. Please get it from the release page."); Clean(); Directory.CreateDirectory(_dir); string file = Path.Combine(_dir, "FrutigerAero-Setup-" + u.Version + ".msi"), part = file + ".part";
            try
            {
                using (var a = await _http.GetAsync(u.File, HttpCompletionOption.ResponseHeadersRead, stop).ConfigureAwait(false))
                {
                    if (!a.IsSuccessStatusCode) throw new Problem("The package could not be fetched (error " + (int)a.StatusCode + ")."); if (!Trusted(a.RequestMessage?.RequestUri)) throw new Problem("The package came from an unexpected address. It was not used.");
                    using (var from = await a.Content.ReadAsStreamAsync().ConfigureAwait(false)) using (var to = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None))
                    {
                        var b = new byte[1 << 16]; long done = 0; while (true)
                        {
                            var read = from.ReadAsync(b, 0, b.Length, stop); if (await Task.WhenAny(read, Task.Delay(30000, stop)).ConfigureAwait(false) != read) { stop.ThrowIfCancellationRequested(); throw new Problem("The connection stopped. Please try again."); } // the time limit of HttpClient covers only the beginning
                            int n = await read.ConfigureAwait(false); if (n == 0) break; if ((done += n) > u.Size) throw new Problem("The package is not the published one. It was deleted."); await to.WriteAsync(b, 0, n, stop).ConfigureAwait(false); progress?.Report((double)done / u.Size);
                        }
                    }
                }
                if (!Matches(part, u)) throw new Problem("The package is not the published one. It was deleted."); File.Move(part, file); return file;
            }
            catch (Exception e) when (e is HttpRequestException || e is IOException || e is OperationCanceledException && !stop.IsCancellationRequested) { throw new Problem("The package could not be fetched. Please check your connection and the free space.", e); }
            finally { try { if (File.Exists(part)) File.Delete(part); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
        }
        public static bool Matches(string file, Update u) { using (var f = File.OpenRead(file)) using (var h = SHA256.Create()) return f.Length == u.Size && BitConverter.ToString(h.ComputeHash(f)).Replace("-", "").Equals(u.Sum, StringComparison.OrdinalIgnoreCase); }
        /// <summary>Old packages are not kept.</summary>
        public void Clean() { if (!Directory.Exists(_dir)) return; foreach (var f in Directory.GetFiles(_dir, "FrutigerAero-Setup-*.msi*")) try { File.Delete(f); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }

        /// <summary>Hands the package to Windows Installer, which shows its progress. The caller has asked the user, and closes afterwards.</summary>
        public void Install(string file, Update u)
        {
            if (!Matches(file, u)) throw new Problem("The package was changed after it had been checked. It was not used.");
            try { Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "msiexec.exe"), Arguments(file)) { UseShellExecute = false, WorkingDirectory = Environment.SystemDirectory })?.Dispose(); } catch (System.ComponentModel.Win32Exception e) { throw new Problem("Windows Installer could not be started: " + e.Message, e); }
        }
        internal static string Arguments(string file) => "/i \"" + file + "\" /passive /norestart /lew \"" + Path.ChangeExtension(file, ".log") + "\" AEROOPEN=1";
    }
}
