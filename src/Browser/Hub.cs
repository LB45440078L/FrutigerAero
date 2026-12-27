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
            if (C != null) return; C = c; _dir = BrowserData.Folder(c.Paths); D = BrowserData.Load(_dir); F = new Favourites(c.Paths.CustomData ? Path.Combine(c.Paths.Data, "Favourites") : Favourites.Default); Crashed = !D.Clean && D.Open.Count > 0; Last = D.Open.ToList(); _save.Tick += (s, e) => { _save.Stop(); Write(); };
        }
        public static List<Favourite> All => _all ?? (_all = F.All()); public static void Refresh() { _all = null; FavouritesChanged?.Invoke(); }
        public static void Later() { _save.Stop(); _save.Start(); }
        public static void Write() { try { D.Save(); D.SaveHistory(); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { C.Engine.Log.Warn("Aero Browser could not save: " + e.Message); } }
        /// <summary>The Chromium engine of Windows (WebView2). Windows keeps it up to date by itself. Never signs in with the account of Windows.</summary>
        public static Task<CoreWebView2Environment> Engine() { if (_env == null || _env.IsFaulted) _env = CoreWebView2Environment.CreateAsync(null, Path.Combine(_dir, "profile"), new CoreWebView2EnvironmentOptions { AllowSingleSignOnUsingOSPrimaryAccount = false, AreBrowserExtensionsEnabled = false, EnableTrackingPrevention = true }); return _env; }
        public static void EngineGone() => _env = null;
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
