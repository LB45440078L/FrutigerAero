using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero.Ui;
using FrutigerAero.Web;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace FrutigerAero.BrowserApp
{
    /// <summary>The extensions of the browser while it runs. The engine does the work; it lets them run in ordinary windows only, never in InPrivate ones.</summary>
    static class Addons
    {
        public static ExtensionShelf Shelf; static Task _start; public static event Action Changed; public static void Tell() => Changed?.Invoke();
        public const string Apple = "com.apple.passwordmanager"; static readonly string[] AppleIds = { "pejdijmoenmkgeppbflobdenhhabjlaj", "mfbcdcnpokpoajjciilocoachedjkima" };
        public static bool Lost(Exception e) => e is COMException || e is InvalidOperationException || e is ObjectDisposedException || e is ArgumentException || e is IOException || e is UnauthorizedAccessException;
        /// <summary>Once for each run of the engine, before the first page: new versions are taken over, and each extension is on or off as chosen.</summary>
        public static Task Start(CoreWebView2Profile p) => _start ?? (_start = Begin(p)); public static void Gone() => _start = null;
        static async Task Begin(CoreWebView2Profile p)
        {
            if (Shelf.All.Count > 0) try
            {
                var have = (await p.GetBrowserExtensionsAsync()).ToList(); foreach (var e in Shelf.All.ToList())
                {
                    try { var x = have.FirstOrDefault(h => h.Id == e.Id); if (x == null || e.Fresh) x = await p.AddBrowserExtensionAsync(Shelf.FolderOf(e.Id)); if (x.IsEnabled != e.On) await x.EnableAsync(e.On); e.Fresh = false; }
                    catch (Exception x) when (Lost(x)) { Hub.C.Engine.Log.Warn("Aero Browser: the extension " + e.Name + " did not start: " + x.Message); }
                }
                Shelf.Save();
            }
            catch (Exception e) when (Lost(e)) { Hub.C.Engine.Log.Warn("Aero Browser: extensions did not start: " + e.Message); }
            if (Hub.D.Fresh && !Hub.C.Paths.CustomData && Shelf.All.Count > 0 && !(DateTime.TryParse(Hub.D.Asked, null, System.Globalization.DateTimeStyles.RoundtripKind, out var t) && DateTime.UtcNow - t < TimeSpan.FromHours(20) && t <= DateTime.UtcNow)) _ = Update();
        }
        /// <summary>Asks the shops for new versions. One that may do no more than the old is taken over at the next start; one that wants more waits for the user.</summary>
        public static async Task<string> Update()
        {
            int n = 0, more = 0; string bad = null; Hub.D.Asked = DateTime.UtcNow.ToString("o"); Hub.Later(); foreach (var e in Shelf.All.ToList())
                try { var there = await Shelf.Newer(e.Store, e.Id, e.Version, Hub.Version, default(System.Threading.CancellationToken)); if (there == null) continue; if (there.Value.Key == e.Wants) { more++; continue; } if (there.Value.Key == Shelf.Waiting(e.Id)) { n++; continue; } var x = await Shelf.Fetch(e.Store, e.Id, e.Version, Hub.Version); if (x == null || Shelf[e.Id] == null) continue; if (e.More(x).Count > 0) { e.Wants = x.Version; more++; Shelf.Drop(x); Shelf.Save(); } else { Shelf.Take(x); n++; } }
                catch (Exception x) when (x is ExtensionProblem || Lost(x)) { bad = x.Message; Hub.C.Engine.Log.Warn("Aero Browser: " + e.Name + ": " + x.Message); }
            Tell(); return more > 0 ? "A new version wants to do more than before. See below." : n > 0 ? (n == 1 ? "One new version is" : n + " new versions are") + " ready. They are used from the next start of the browser." : bad ?? "All extensions are up to date.";
        }

        // --- adding, turning off, removing --------------------------------------------------------------------------
        /// <summary>From the shop to the toolbar. The user sees what it may do before anything of it runs.</summary>
        public static async Task<bool> Add(BrowserWindow w, string shop, string id, Action<string> say = null, Window over = null)
        {
            var t = w.Now; var old = Shelf[id]; Border bar = null; if (say == null) bar = t.Bar("extension", "The extension is being fetched from the " + shop + " and checked..."); else say("The extension is being fetched from the " + shop + " and checked..."); void Say(string icon, string text, params KeyValuePair<string, Action>[] b) { if (bar != null) t.Unbar(bar); if (say == null) t.Bar(icon, text, b); else say(text); }
            Extension e = null; try
            {
                e = await Shelf.Fetch(shop, id, old != null && old.Wants.Length > 0 ? old.Version : "0", Hub.Version); if (e == null) { Say("ok", "You have the newest version."); return false; }
                var text = "Version " + e.Version + " from the " + shop + ". Both signatures are valid. It may:\n\n" + (e.May.Count == 0 ? "\u2022 nothing that needs a permission" : string.Join("\n", e.May.Select(m => "\u2022 " + m))) + "\n\nAdd only extensions whose makers you trust. " + (Hub.D.Fresh ? "New versions come from the store by themselves; one that wants to do more asks you first. " : "") + "It does not run in InPrivate windows." + (e.Kind < 3 ? "\n\nIt is built in the older way (Manifest V2), which Microsoft is phasing out. It may stop working after an update of the engine." : "");
                if (AeroProgram.Ask(over ?? w, "Add extension", "Add \u201c" + e.Name + "\u201d to Aero Browser?", text, "extension", Hub.C, old == null ? "Add the extension" : "Update", "Cancel") != 0) { Shelf.Drop(e); Say("info", "Nothing was added."); return false; }
                if (!Shelf.Take(e)) { if (old != null) { old.Wants = ""; Shelf.Save(); } Say("ok", e.Name + " is ready. It is used from the next start of the browser."); Tell(); return true; }
                var c = await Hub.Normal(); if (c == null) { e.Fresh = true; Shelf.Save(); Say("ok", e.Name + " has been added. It starts with the next normal window."); } else { await c.Profile.AddBrowserExtensionAsync(Shelf.FolderOf(id)); Say("ok", e.Name + " has been added." + Hint(e), new KeyValuePair<string, Action>("Extensions...", () => OptionsWindow.Open(w, "Extensions"))); } Tell(); return true;
            }
            catch (Exception x) when (x is ExtensionProblem || Lost(x)) { if (e != null && Shelf[id] == e) Shelf.Remove(id); Hub.C.Engine.Log.Warn("Aero Browser: extension " + id + ": " + x.Message); Say("warning", "The extension was not added. " + x.Message); return false; }
        }
        /// <summary>iCloud Passwords needs the program of Apple on this PC.</summary>
        public static string Hint(Extension e) => AppleIds.Contains(e.Id) && !ExtensionShelf.HelperKnown(Apple) ? " It needs iCloud for Windows: open that program and turn on Passwords for browsers." : "";
        static async Task With(string id, Func<CoreWebView2BrowserExtension, Task> what) { var c = await Hub.Normal(); if (c == null) return; try { var x = (await c.Profile.GetBrowserExtensionsAsync()).FirstOrDefault(h => h.Id == id); if (x != null) await what(x); } catch (Exception e) when (Lost(e)) { Hub.C.Engine.Log.Warn("Aero Browser: " + e.Message); } }
        public static async Task Turn(Extension e, bool on) { e.On = on; Shelf.Save(); await With(e.Id, x => x.EnableAsync(on)); Tell(); }
        public static async Task Remove(Extension e) { await With(e.Id, x => x.RemoveAsync()); Shelf.Remove(e.Id); Tell(); }

        static readonly Dictionary<string, ImageSource> _pics = new Dictionary<string, ImageSource>(); public static List<Extension> Sample; public static IEnumerable<Extension> All => Sample ?? Shelf.All;
        public static ImageSource Picture(Extension e) { var k = e.Id + e.Version; if (_pics.TryGetValue(k, out var p)) return p; try { var f = Path.Combine(Shelf.FolderOf(e.Id), e.Icon); if (e.Icon.Length > 0 && File.Exists(f)) p = Hub.Decode(new MemoryStream(File.ReadAllBytes(f)), 0); } catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { } return _pics[k] = p ?? Art.Icon(Hub.C.Paths.Icons, "extension", 32); }
        public static string Page(Extension e, string file) => "chrome-extension://" + e.Id + "/" + file; public static bool Owns(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == "chrome-extension" && Shelf[u.Host] != null;
    }

    /// <summary>The panel that an extension shows when its button is pressed: a page of the extension in a small window that goes when one clicks elsewhere.</summary>
    sealed class AddonPanel : Window
    {
        readonly BrowserWindow _w; readonly Extension _e; readonly WebView2 _web = new WebView2(); readonly string _front; readonly UIElement _by; bool _done; public static AddonPanel Now;
        public AddonPanel(BrowserWindow w, Extension e, UIElement by)
        {
            Now?.Leave(); Now = this; _w = w; _e = e; _by = by; _front = w.Now.Url; Owner = w; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; ShowInTaskbar = false; Title = e.Name; ShowActivated = !AeroApp.Quiet; WindowStartupLocation = WindowStartupLocation.Manual; Width = 340; Height = 200; UseLayoutRounding = true; AutomationProperties.SetName(this, e.Name); AutomationProperties.SetName(_web, e.Name);
            _web.DefaultBackgroundColor = w.IsDark ? System.Drawing.Color.FromArgb(32, 33, 36) : System.Drawing.Color.White; var b = new Border { BorderThickness = new Thickness(1), Child = _web }; b.SetResourceReference(Border.BorderBrushProperty, "BtnLine"); b.SetResourceReference(Border.BackgroundProperty, "Page"); Content = b; Place();
            SourceInitialized += (s, a) => Native.SetDwm(new System.Windows.Interop.WindowInteropHelper(this).Handle, Native.DWMWA_WINDOW_CORNER_PREFERENCE, 3); Loaded += (s, a) => Load(); Deactivated += (s, a) => { if (!AeroApp.Quiet) Dispatcher.BeginInvoke(new Action(Leave)); }; PreviewKeyDown += (s, a) => { if (a.Key == System.Windows.Input.Key.Escape) { a.Handled = true; Dispatcher.BeginInvoke(new Action(Leave)); } };
        }
        void Place() { if (PresentationSource.FromVisual(_by) == null) return; var k = VisualTreeHelper.GetDpi(_w); var p = _by.PointToScreen(new Point(_by.RenderSize.Width, _by.RenderSize.Height)); var a = Screens.Work; Left = Math.Max(a.Left + 4, Math.Min(p.X / k.DpiScaleX - Width, a.Right - Width - 4)); Top = Math.Max(a.Top, Math.Min(p.Y / k.DpiScaleY + 4, a.Bottom - Height - 4)); }
        public void Leave() { if (_done) return; _done = true; if (Now == this) Now = null; _web.Dispose(); Close(); }
        /// <summary>
        /// A panel asks the engine which page is in front. Here every page has a window of its own for the engine, and the panel too, so it would get
        /// itself as the answer. This tells it the page that the user sees. A panel that closes itself and one that changes its size say so.
        /// </summary>
        const string Script = @"(()=>{const front=FRONT,own=location.origin;if(!own.startsWith('chrome-extension:')||window.top!==window)return;const way=chrome.webview,tell=m=>way.postMessage(m);const v=chrome.extension;if(v&&v.getViews){const g=v.getViews.bind(v);v.getViews=o=>o&&o.type==='popup'?[window]:g(o)}
window.close=()=>tell('close');
const t=window.chrome&&chrome.tabs;if(t&&t.getCurrent)t.getCurrent=cb=>{if(typeof cb==='function')cb();else return Promise.resolve()};if(t&&t.query){const q=t.query.bind(t),other=l=>l.filter(x=>!(x.url||x.pendingUrl||'').startsWith(own));const pick=async i=>{i=Object.assign({},i||{});if(!(i.active||i.currentWindow||i.lastFocusedWindow))return q(i);for(const k of['currentWindow','lastFocusedWindow','windowId','highlighted'])delete i[k];const l=other(await q(i)),m=l.filter(x=>x.url===front);if(m.length)return m.slice(0,1);const f=other(await q({active:true,lastFocusedWindow:true}));return f.length?f:l.slice(0,1)};t.query=function(i,cb){const r=pick(i);if(typeof cb==='function'){r.then(cb);return}return r}}
let was='',most=0;const size=()=>{const b=document.body,d=document.documentElement;if(!b)return;const o=d.style.getPropertyValue('width'),p=d.style.getPropertyPriority('width');d.style.setProperty('width','min-content','important');const w=Math.ceil(Math.max(d.getBoundingClientRect().width,b.getBoundingClientRect().width));o?d.style.setProperty('width',o,p):d.style.removeProperty('width');
const r=b.getBoundingClientRect(),c=getComputedStyle(b);let h=Math.ceil(r.height+parseFloat(c.marginTop)+parseFloat(c.marginBottom));const over=Math.max(d.scrollHeight,b.scrollHeight);if(over>innerHeight+1)most=over;h=Math.max(h,most);const s='size '+w+' '+h;if(s!==was){was=s;tell(s)}};
addEventListener('DOMContentLoaded',()=>{size();new ResizeObserver(size).observe(document.body);new ResizeObserver(size).observe(document.documentElement)});addEventListener('load',()=>{size();setTimeout(size,250);setTimeout(size,1000)})})();";
        async void Load()
        {
            try
            {
                var env = await Hub.Engine(); if (_done) return; await _web.EnsureCoreWebView2Async(env); if (_done) return; var c = _web.CoreWebView2; PageTab.KeepWindow(_web); c.Settings.IsStatusBarEnabled = c.Settings.AreHostObjectsAllowed = false; c.Settings.IsZoomControlEnabled = false;
                c.WebMessageReceived += (s, a) => { if (_done || !a.Source.StartsWith("chrome-extension://" + _e.Id + "/", StringComparison.Ordinal)) return; string m; try { m = a.TryGetWebMessageAsString(); } catch (ArgumentException) { return; } if (m == "close") Dispatcher.BeginInvoke(new Action(Leave)); else if (m.StartsWith("size ")) Fit(m.Split(' ')); };
                c.ContentLoading += (s, a) => { if (!_done) _web.DefaultBackgroundColor = System.Drawing.Color.White; }; c.WindowCloseRequested += (s, a) => Dispatcher.BeginInvoke(new Action(Leave)); c.NewWindowRequested += (s, a) => { a.Handled = true; Out(a.Uri); }; c.NavigationStarting += (s, a) => { if (!a.Uri.StartsWith("chrome-extension://" + _e.Id + "/", StringComparison.Ordinal)) { a.Cancel = true; Out(a.Uri); } };
                c.NavigationCompleted += (s, a) => { if (!_done && !AeroApp.Quiet) Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { if (!_done) _web.Focus(); })); }; // not before: the extension may ask which window was used last
                await c.AddScriptToExecuteOnDocumentCreatedAsync(Script.Replace("FRONT", Json.Write(_front))); if (!_done) c.Navigate(Addons.Page(_e, _e.Panel));
            }
            catch (Exception x) when (Addons.Lost(x) || x is WebView2RuntimeNotFoundException) { Hub.C.Engine.Log.Warn("Aero Browser: the panel of " + _e.Name + ": " + x.Message); Leave(); }
        }
        void Out(string url) => Dispatcher.BeginInvoke(new Action(() => { if (Address.Web(url) || Addons.Owns(url)) _w.Add(url, false); Leave(); }));
        /// <summary>The same limits as in other browsers.</summary>
        void Fit(string[] m) { if (m.Length != 3 || !double.TryParse(m[1], out var w) || !double.TryParse(m[2], out var h)) return; double z = _web.ZoomFactor; Width = Math.Max(220, Math.Min(800, w * z)) + 2; Height = Math.Max(60, Math.Min(Math.Min(600, Screens.Work.Height - 80), h * z)) + 2; Place(); }
    }
}
