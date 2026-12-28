using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FrutigerAero.Ui;
using FrutigerAero.Web;
using Microsoft.Web.WebView2.Core;

namespace FrutigerAero.BrowserApp
{
    /// <summary>What all windows of the browser share: the engine, the choices of the user, the favourites and the downloads.</summary>
    static class Hub
    {
        public const string Start = "aero:start"; public static AeroContext C; public static BrowserData D; public static Favourites F; public static readonly ObservableCollection<Load> Loads = new ObservableCollection<Load>(); public static readonly List<string> Closed = new List<string>(); public static List<string> Last = new List<string>(); public static bool Crashed;
        /// <summary>Sites whose certificate Windows did not accept, for this run.</summary>
        public static readonly HashSet<string> Doubtful = new HashSet<string>(StringComparer.OrdinalIgnoreCase); static List<Favourite> _all; public static event Action FavouritesChanged; static string _dir; static Task<CoreWebView2Environment> _env; static readonly DispatcherTimer _save = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3) };
        public static void Begin(AeroContext c)
        {
            if (C != null) return; C = c; _dir = BrowserData.Folder(c.Paths); D = BrowserData.Load(_dir); Addons.Shelf = new ExtensionShelf(_dir); GlassWindow.Adapt = Look; F = new Favourites(c.Paths.CustomData ? Path.Combine(c.Paths.Data, "Favourites") : Favourites.Default); Crashed = !D.Clean && D.Open.Count > 0; Last = D.Open.ToList(); _save.Tick += (s, e) => { _save.Stop(); Write(); };
        }
        /// <summary>The look of the theme, with the browser's own choice of light or dark.</summary>
        static Settings Look(Settings s) { var c = s.Clone(); c.DarkApps = D.Colours == "Dark" || D.Colours != "Light" && s.DarkApps; Chrome.Night(Yellow.Night = c.DarkApps); return c; }
        public static void Dress() { foreach (var w in Application.Current.Windows.OfType<GlassWindow>().ToList()) w.SetLook(C.Settings); }
        /// <summary>A choice was changed: every page follows it at once.</summary>
        public static void Obey() { Later(); Signal(); foreach (var w in Application.Current.Windows.OfType<BrowserWindow>().ToList()) { w.Bars(); foreach (var t in w.Tabs) t.Obey(); } }
        /// <summary>The engine of an ordinary window, which is started if need be. Null when only InPrivate windows are open.</summary>
        public static async Task<CoreWebView2> Normal() { var c = Program.Engines().FirstOrDefault(x => !x.Profile.IsInPrivateModeEnabled); if (c != null) return c; var w = Application.Current.Windows.OfType<BrowserWindow>().LastOrDefault(x => !x.Secret && x.IsVisible); if (w == null) return null; var t = w.Now; await t.Ready(); return t.Core; }
        /// <summary>Sites that the user wants to see without encryption, for this run.</summary>
        public static readonly HashSet<string> Plain = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>What has to go when the browser closes. If it could not go then, because the computer was turned off, it goes before the first page of the next run.</summary>
        static Task _ready; static bool _run;
        /// <summary>Before the first page of a run: extensions start, and what should have gone at the end of the last run goes now.</summary>
        public static Task Prepare(CoreWebView2 c) => _ready ?? (_ready = Prepare1(c)); static async Task Prepare1(CoreWebView2 c) { await Rule(c.Profile); await Addons.Start(c.Profile); if (!_run && D.Leftover) await Wipe(c); _run = true; if (Tidy) { D.Leftover = true; Write(); } }
        /// <summary>
        /// The signal of Global Privacy Control as a rule inside the engine: a tiny extension of our own without any code. Asking this program for every single file
        /// of a page made pages with many files take up to twice as long. False when the engine did not take the rule; then the pages ask as before.
        /// </summary>
        public static bool Ruled { get; private set; }
        static CoreWebView2BrowserExtension _rule; static async Task Rule(CoreWebView2Profile p)
        {
            const string name = "Aero Browser: Global Privacy Control"; try
            {
                var d = Path.Combine(_dir, "signal"); var files = new Dictionary<string, string> { { "manifest.json", "{\"manifest_version\":3,\"name\":\"" + name + "\",\"version\":\"1\",\"permissions\":[\"declarativeNetRequestWithHostAccess\"],\"host_permissions\":[\"<all_urls>\"],\"declarative_net_request\":{\"rule_resources\":[{\"id\":\"gpc\",\"enabled\":true,\"path\":\"rules.json\"}]}}" }, { "rules.json", "[{\"id\":1,\"action\":{\"type\":\"modifyHeaders\",\"requestHeaders\":[{\"header\":\"Sec-GPC\",\"operation\":\"set\",\"value\":\"1\"}]},\"condition\":{\"resourceTypes\":[\"main_frame\",\"sub_frame\",\"stylesheet\",\"script\",\"image\",\"font\",\"object\",\"xmlhttprequest\",\"ping\",\"csp_report\",\"media\",\"websocket\",\"other\"]}}]" } };
                Directory.CreateDirectory(d); bool same = true; foreach (var f in files) { var to = Path.Combine(d, f.Key); if (File.Exists(to) && File.ReadAllText(to) == f.Value) continue; same = false; File.WriteAllText(to, f.Value); }
                var x = same ? (await p.GetBrowserExtensionsAsync()).FirstOrDefault(e => e.Name == name) : null; if (x == null) { if (!D.Signal) { Ruled = true; _made = () => p.AddBrowserExtensionAsync(d); return; } x = await p.AddBrowserExtensionAsync(d); } _rule = x; if (x.IsEnabled != D.Signal) await x.EnableAsync(D.Signal); Ruled = true;
            }
            catch (Exception e) when (Addons.Lost(e)) { Ruled = false; C.Engine.Log.Warn("Aero Browser: the rule for the privacy signal was not taken: " + e.Message); }
        }
        static Func<Task<CoreWebView2BrowserExtension>> _made;
        static async void Signal() { if (!Ruled) return; try { if (_rule == null) { if (!D.Signal || _made == null) return; var m = _made; _made = null; _rule = await m(); } if (_rule.IsEnabled != D.Signal) await _rule.EnableAsync(D.Signal); } catch (Exception e) when (Addons.Lost(e)) { C.Engine.Log.Warn("Aero Browser: " + e.Message); } }
        /// <summary>The last window has closed. If another one opens before the program ends, that is a new run.</summary>
        public static void Over() { _ready = null; _run = false; _rule = null; Ruled = false; }
        public static bool Tidy => D.EndCookies || D.EndHistory;
        public static async Task Wipe(CoreWebView2 c)
        {
            if (D.EndHistory) { D.Forget(DateTime.MinValue); D.Open.Clear(); Last.Clear(); Closed.Clear(); ForgetPictures(); } if (c == null) { Write(); return; } try
            {
                if (D.EndHistory) await c.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.BrowsingHistory | CoreWebView2BrowsingDataKinds.DownloadHistory | CoreWebView2BrowsingDataKinds.DiskCache);
                if (D.EndCookies) { if (D.Keep.Count == 0) await c.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.AllSite); else foreach (var g in (await c.CookieManager.GetCookiesAsync("")).Where(x => !D.Keeps(x.Domain)).GroupBy(x => x.Domain.TrimStart('.')).ToList()) await Forget(c, g.Key, g); } D.Leftover = false;
            }
            catch (Exception e) when (Addons.Lost(e)) { C.Engine.Log.Warn("Aero Browser could not tidy up: " + e.Message); } Write();
        }
        /// <summary>Deletes the cookies of a site and what it keeps on this PC.</summary>
        public static async Task Forget(CoreWebView2 c, string site, IEnumerable<CoreWebView2Cookie> cookies) { foreach (var x in cookies) c.CookieManager.DeleteCookie(x); foreach (var o in new[] { "https://" + site, "https://www." + site, "http://" + site }) await c.CallDevToolsProtocolMethodAsync("Storage.clearDataForOrigin", "{\"origin\":" + Json.Write(o) + ",\"storageTypes\":\"all\"}"); }
        public static List<Favourite> All => _all ?? (_all = F.All()); public static void Refresh() { _all = null; FavouritesChanged?.Invoke(); }
        /// <summary>Saves within three seconds. The wait is not begun anew by later changes, or a page that never rests would keep everything from being saved.</summary>
        public static void Later() { if (!_save.IsEnabled) _save.Start(); }
        public static void Write() { try { D.Save(); D.SaveHistory(); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { C.Engine.Log.Warn("Aero Browser could not save: " + e.Message); } }
        /// <summary>The Chromium engine of Windows (WebView2). Windows keeps it up to date by itself. Never signs in with the account of Windows.</summary>
        public static Task<CoreWebView2Environment> Engine() { if (_env == null || _env.IsFaulted) _env = Begin1(); return _env; }
        /// <summary>What the engine was started with, or null before that.</summary>
        public static bool? OthersNow { get; private set; }
        /// <summary>From now on something has to be deleted at the end, or no longer.</summary>
        public static void Mark() { D.Leftover = Tidy; Later(); }
        static Task<CoreWebView2Environment> Begin1() { Addons.Shelf.Settle(); OthersNow = D.Others; return CoreWebView2Environment.CreateAsync(null, Path.Combine(_dir, "profile"), new CoreWebView2EnvironmentOptions { AllowSingleSignOnUsingOSPrimaryAccount = false, AreBrowserExtensionsEnabled = true, EnableTrackingPrevention = true, AdditionalBrowserArguments = "--enable-features=BackForwardCache" + (D.Others ? " --test-third-party-cookie-phaseout" : "") }); } // the switch with which browsers test pages without cookies of other sites
        public static void EngineGone() { _env = null; _ready = null; _rule = null; Ruled = false; Addons.Gone(); }
        public static string Version { get { try { return CoreWebView2Environment.GetAvailableBrowserVersionString(); } catch (WebView2RuntimeNotFoundException) { return null; } } }
        public static CoreWebView2TrackingPreventionLevel Level => Enum.TryParse(D.Tracking, out CoreWebView2TrackingPreventionLevel l) ? l : CoreWebView2TrackingPreventionLevel.Balanced;

        // --- small pictures of sites, kept so that favourites look the same tomorrow ---
        static string PictureFile(string url) { using (var h = SHA256.Create()) return Path.Combine(_dir, "icons", BitConverter.ToString(h.ComputeHash(Encoding.UTF8.GetBytes(Address.Site(url).ToLowerInvariant())), 0, 10).Replace("-", "") + ".png"); }
        static readonly Dictionary<string, ImageSource> _pics = new Dictionary<string, ImageSource>(); public static ImageSource Globe => Art.Icon(C.Paths.Icons, "globe", 16);
        public static ImageSource Picture(string url) { if (!Address.Web(url)) return null; var f = PictureFile(url); if (_pics.TryGetValue(f, out var p)) return p; try { p = File.Exists(f) ? Decode(new MemoryStream(File.ReadAllBytes(f)), 32) : null; } catch (IOException) { p = null; } return _pics[f] = p; }
        public static ImageSource Decode(Stream s, int width) { try { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; if (width > 0) b.DecodePixelWidth = width; b.StreamSource = s; b.EndInit(); b.Freeze(); return b; } catch (Exception e) when (e is NotSupportedException || e is IOException || e is FileFormatException || e is InvalidOperationException || e is ArgumentException || e is System.Runtime.InteropServices.COMException || e is OverflowException) { return null; } }
        public static void Keep(string url, byte[] png, ImageSource p) { if (!Address.Web(url) || png.Length > 200000) return; var f = PictureFile(url); _pics[f] = p; try { Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, png); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
        public static void ForgetPictures() { _pics.Clear(); try { var d = Path.Combine(_dir, "icons"); if (Directory.Exists(d)) foreach (var f in Directory.GetFiles(d, "*.png")) File.Delete(f); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
    }

    /// <summary>A file on its way to this computer.</summary>
    sealed class Load
    {
        public readonly string Name, File, From; public readonly bool Secret; public readonly CoreWebView2DownloadOperation Op; public event Action Changed; DateTime _last; long _at; double _speed; bool _told; public Action<Load> Ended;
        public Load(CoreWebView2DownloadOperation op, string file, bool secret) { Op = op; File = file; Name = Path.GetFileName(file); From = Address.Site(op.Uri); Secret = secret; _last = DateTime.UtcNow; op.BytesReceivedChanged += (s, e) => Pace(); op.StateChanged += (s, e) => { Changed?.Invoke(); if (!Running && !_told) { _told = true; Ended?.Invoke(this); } }; }
        void Pace() { var now = DateTime.UtcNow; var t = (now - _last).TotalSeconds; if (t < .5) return; _speed = (Op.BytesReceived - _at) / t; _at = Op.BytesReceived; _last = now; Changed?.Invoke(); }
        public bool Running => Op.State == CoreWebView2DownloadState.InProgress; public bool Done => Op.State == CoreWebView2DownloadState.Completed; public double Part => Op.TotalBytesToReceive is ulong n && n > 0 ? Math.Min(1, Op.BytesReceived / (double)n) : Done ? 1 : 0;
        public string State => Done ? Parts.Bytes(Op.BytesReceived) + " from " + From : Running ? Parts.Bytes(Op.BytesReceived) + (Op.TotalBytesToReceive is ulong n && n > 0 ? " of " + Parts.Bytes((long)n) : "") + (_speed > 0 ? ", " + Parts.Bytes((long)_speed) + " a second" : "") : Why(Op.InterruptReason);
        static string Why(CoreWebView2DownloadInterruptReason r)
        {
            switch (r)
            {
                case CoreWebView2DownloadInterruptReason.FileMalicious: case CoreWebView2DownloadInterruptReason.FileSecurityCheckFailed: case CoreWebView2DownloadInterruptReason.FileBlockedByPolicy: return "Blocked, because the file was reported as dangerous";
                case CoreWebView2DownloadInterruptReason.UserCanceled: case CoreWebView2DownloadInterruptReason.UserShutdown: return "Cancelled"; case CoreWebView2DownloadInterruptReason.UserPaused: return "Paused";
                case CoreWebView2DownloadInterruptReason.FileNoSpace: return "There is not enough space on the disk"; case CoreWebView2DownloadInterruptReason.FileAccessDenied: return "This folder cannot be written to"; default: return "The connection was interrupted";
            }
        }
    }
}
