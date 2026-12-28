using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero.Ui;
using FrutigerAero.Web;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace FrutigerAero.BrowserApp
{
    /// <summary>One tab: the start page, which is part of the program, or a page of the web in the Chromium engine. The engine is only started for real pages.</summary>
    sealed class PageTab : DockPanel
    {
        public readonly BrowserWindow W; public readonly bool Secret; public WebView2 Web; public CoreWebView2 Core => Web?.CoreWebView2; public string Url = Hub.Start, Title = "New tab", Say = ""; public ImageSource Picture, Thumb; public bool Busy, OnStart = true, Dead; public DateTime Left = DateTime.UtcNow;
        readonly StackPanel _bars = new StackPanel(); readonly Grid _body = new Grid(); readonly StartPane _start; Task _making; string _guess, _safer, _offered, _signal; int _step; ulong _nav;
        public PageTab(BrowserWindow w, bool secret) { W = w; Secret = secret; SetDock(_bars, Dock.Top); Children.Add(Access.Sized(_bars)); Children.Add(_body); _body.Children.Add(_start = new StartPane(this)); }
        void Tell() { if (!Dead) W.Changed(this); }

        // --- moving about -------------------------------------------------------------------------------------------
        public bool CanBack => !OnStart && (Core?.CanGoBack == true || !Popup); public bool CanForward => OnStart ? Core != null && Core.Source != "about:blank" : Core?.CanGoForward == true; public bool Popup;
        public void Back() { if (OnStart) return; if (Core?.CanGoBack == true) Core.GoBack(); else if (!Popup) Home(); }
        public void Forward() { if (OnStart) { if (CanForward) { OnStart = false; Url = Core.Source; Title = Name1(); Picture = Hub.Picture(Url); Swap(); Tell(); } } else if (Core?.CanGoForward == true) Core.GoForward(); }
        public void Reload() { if (OnStart) _start.Fill(); else if (Core != null) Core.Reload(); else Go(Url); } public void Stop() { Core?.Stop(); Busy = false; Tell(); }
        public void Home() { OnStart = true; Busy = false; Url = Hub.Start; Title = "New tab"; Picture = null; Say = ""; _start.Fill(); Swap(); Tell(); }
        void Swap() { _start.Visibility = OnStart ? Visibility.Visible : Visibility.Collapsed; if (Web != null) Aside(Web, OnStart); }
        /// <summary>
        /// Behind the start page the page is moved out of sight, not hidden. When no page at all is visible for some seconds, the engine takes memory for
        /// critically short until it ends: it then keeps no page for going back, in any tab. Out of sight it cannot be reached with the keyboard.
        /// </summary>
        static void Aside(WebView2 w, bool aside) { w.Margin = aside ? new Thickness(-9000, 0, 9000, 0) : new Thickness(0); w.IsEnabled = !aside; }
        /// <param name="typed">The user wrote only a name, and https was assumed.</param>
        public async void Go(string url, bool typed = false)
        {
            if (string.IsNullOrEmpty(url)) return; if (url == Hub.Start) { Home(); return; } int step = ++_step; OnStart = false; Url = url; Title = Address.Site(url); Picture = Hub.Picture(url); Busy = true; _guess = typed && url.StartsWith("https://") ? url : null; Swap(); Tell(); if (Motion.Still) return; await Ready(); if (Core == null || Dead || step != _step) return;
            try { Core.Navigate(url); } catch (ArgumentException) { Busy = false; Bar("warning", "This address cannot be opened."); Tell(); }
        }
        string Name1() { var t = Core?.DocumentTitle; return string.IsNullOrWhiteSpace(t) ? Url == "about:blank" ? "Blank page" : Address.Site(Url) : t; }

        // --- the engine ---------------------------------------------------------------------------------------------
        public Task Ready() => _making ?? (_making = Make());
        async Task Make()
        {
            Web = new WebView2 { DefaultBackgroundColor = W.IsDark ? System.Drawing.Color.FromArgb(32, 33, 36) : System.Drawing.Color.White }; Aside(Web, OnStart); AutomationProperties.SetName(Web, "Page"); _body.Children.Insert(0, Web);
            try
            {
                var env = await Hub.Engine(); if (Dead) return; var o = env.CreateCoreWebView2ControllerOptions(); o.IsInPrivateModeEnabled = Secret; await Web.EnsureCoreWebView2Async(env, o); if (Dead) return; var c = Core; var s = c.Settings;
                s.AreHostObjectsAllowed = s.IsWebMessageEnabled = s.IsStatusBarEnabled = false; s.IsReputationCheckingRequired = true; KeepWindow(Web); Obey(); if (Access.TextScale > 1 || Hub.D.Zoom != 1) Web.ZoomFactor = Math.Min(5, Access.TextScale * Hub.D.Zoom);
                if (!Secret) { await Hub.Prepare(c); if (Dead) return; } Ask(c);
                c.WebResourceRequested += (x, e) => { if (Hub.D.Signal) e.Request.Headers.SetHeader("Sec-GPC", "1"); };
                c.NavigationStarting += (x, e) => { if (Quit || Safer(e)) return; _nav = e.NavigationId; Busy = true; _bars.Children.Clear(); Tell(); }; c.SourceChanged += (x, e) => { if (OnStart) return; Url = c.Source; var p = Hub.Picture(Url); if (p != null || !e.IsNewDocument) Picture = p ?? Picture; else Picture = null; Tell(); Offer(); }; c.HistoryChanged += (x, e) => Tell(); c.NavigationCompleted += (x, e) => Ended(e);
                c.DocumentTitleChanged += (x, e) => { if (OnStart) return; Title = Name1(); if (!Secret) Hub.D.Named(Url, Title); Tell(); }; c.FaviconChanged += (x, e) => Favicon(); c.StatusBarTextChanged += (x, e) => { Say = c.StatusBarText; if (!Dead) W.Say(this); }; c.IsDocumentPlayingAudioChanged += (x, e) => Tell(); c.IsMutedChanged += (x, e) => Tell(); Web.ZoomFactorChanged += (x, e) => Tell();
                if (Hub.C.Paths.CustomData) c.Profile.DefaultDownloadFolderPath = Directory.CreateDirectory(Path.Combine(Hub.C.Paths.Data, "Downloads")).FullName; c.NewWindowRequested += Opened; c.WindowCloseRequested += (x, e) => Dispatcher.BeginInvoke(new Action(() => W.Close(this))); c.PermissionRequested += Asked; c.DownloadStarting += Download; c.ContextMenuRequested += Menu; c.ContainsFullScreenElementChanged += (x, e) => W.PageFills(this, c.ContainsFullScreenElement);
                c.ContentLoading += (x, e) => { if (Web.DefaultBackgroundColor != System.Drawing.Color.White) Web.DefaultBackgroundColor = System.Drawing.Color.White; }; /* dark only until the first page comes: pages without colours of their own count on white paper */ c.ServerCertificateErrorDetected += (x, e) => { if (Uri.TryCreate(e.RequestUri, UriKind.Absolute, out var u)) Hub.Doubtful.Add(u.Host); Tell(); }; c.ProcessFailed += (x, e) => Dispatcher.BeginInvoke(new Action(() => Failed(e.ProcessFailedKind)));
            }
            catch (Exception e) when (e is WebView2RuntimeNotFoundException || e is System.Runtime.InteropServices.COMException || e is UnauthorizedAccessException || e is InvalidOperationException || e is IOException || e is DllNotFoundException) { if (Dead) return; Hub.C.Engine.Log.Error("Aero Browser", e); Hub.EngineGone(); Drop1(); Busy = false; Bar("error", "Pages cannot be shown, because the WebView2 Runtime did not start. Windows 11 normally contains it.", new KeyValuePair<string, Action>("Try again", () => Go(Url))); Tell(); }
        }
        /// <summary>
        /// The part of the engine that sits in a window closes the whole window when a page asks to be closed. In a browser only the tab may go, so this takes
        /// that answer away; the tab has its own.
        /// </summary>
        public static void KeepWindow(WebView2 w)
        {
            const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic; var part = typeof(WebView2).GetField("m_webview2Base", own)?.GetValue(w); var m = part?.GetType().GetMethod("CoreWebView2_WindowCloseRequested", own); if (m != null) { w.CoreWebView2.WindowCloseRequested -= (EventHandler<object>)Delegate.CreateDelegate(typeof(EventHandler<object>), part, m); return; }
            Hub.C.Engine.Log.Warn("Aero Browser: a page that closes itself may close its window.");
        }
        /// <summary>The choices of the user, for this page. Called again whenever one changes.</summary>
        public async void Obey()
        {
            if (Quit) return; try
            {
                var c = Core; var s = c.Settings; var p = c.Profile; s.IsPasswordAutosaveEnabled = Hub.D.Passwords && !Secret; s.IsGeneralAutofillEnabled = Hub.D.Autofill && !Secret; p.PreferredTrackingPreventionLevel = Hub.Level; p.PreferredColorScheme = W.IsDark ? CoreWebView2PreferredColorScheme.Dark : CoreWebView2PreferredColorScheme.Light;
                if (!Hub.C.Paths.CustomData && Hub.D.Into.Length > 0 && Directory.Exists(Hub.D.Into)) p.DefaultDownloadFolderPath = Hub.D.Into; if (_asks) Ask(c); bool dark = Hub.D.Darken && W.IsDark; if (dark != _dark) { _dark = dark; await c.CallDevToolsProtocolMethodAsync("Emulation.setAutoDarkModeOverride", dark ? "{\"enabled\":true}" : "{}"); }
                if (Quit) return; if (Hub.D.Signal && _signal == null) { _signal = ""; _signal = await c.AddScriptToExecuteOnDocumentCreatedAsync("try{Object.defineProperty(Navigator.prototype,'globalPrivacyControl',{get:()=>true,configurable:true,enumerable:true})}catch(e){}"); } else if (!Hub.D.Signal && !string.IsNullOrEmpty(_signal)) { c.RemoveScriptToExecuteOnDocumentCreated(_signal); _signal = null; }
            }
            catch (Exception e) when (Addons.Lost(e)) { Hub.C.Engine.Log.Warn("Aero Browser: " + e.Message); }
        }
        /// <summary>The slow way to send the privacy signal: the engine asks this program about every file. Only for InPrivate windows, where the engine takes no rules.</summary>
        void Ask(CoreWebView2 c)
        {
            _asks = true; bool on = Hub.D.Signal && (Secret || !Hub.Ruled); if (on == _filter) return; _filter = on; if (on) c.AddWebResourceRequestedFilter("http*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All); else c.RemoveWebResourceRequestedFilter("http*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
        }
        /// <summary>A tab without a page yet. Its engine may already be waiting.</summary>
        public bool Fresh => OnStart && (Core == null || Core.Source == "about:blank");
        /// <summary>Gets the engine ready while the user is still looking at the start page, so that the first address does not have to wait for it.</summary>
        public void Warm() { if (Motion.Still || _making != null) return; Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { if (!Dead) _ = Ready(); })); }
        bool _filter, _asks; bool _dark;
        /// <summary>A page without encryption is asked for with encryption first. True when that happens.</summary>
        bool Safer(CoreWebView2NavigationStartingEventArgs e)
        {
            if (!Hub.D.Secure) return false; var to = Address.Safer(e.Uri); if (to == null || Hub.Plain.Contains(new Uri(to).Host)) return false; e.Cancel = true; var plain = e.Uri; bool back = e.IsRedirected && _safer == to; _safer = to;
            Dispatcher.BeginInvoke(new Action(() => { if (Quit) return; if (back) { Busy = false; if (Address.Web(Core.Source)) { Url = Core.Source; Title = Name1(); Picture = Hub.Picture(Url); } /* the page that is still there, not the one that did not come */ Tell(); Unsafe1(plain, Address.Site(plain) + " is only offered without encryption. Others can read what you send."); } else Go(to, true); })); return true;
        }
        void Unsafe1(string plain, string text) => Bar("warning", text, new KeyValuePair<string, Action>("Open without encryption", () => { if (Uri.TryCreate(plain, UriKind.Absolute, out var u)) Hub.Plain.Add(u.Host); Go(plain); }));
        /// <summary>On the page of an extension in one of the two stores the browser offers to add it. The buttons of the stores work only in their own browsers.</summary>
        void Offer()
        {
            var f = Secret || OnStart ? null : Extensions.Find(Url); var id = f?.Value; if (id == _offered) return; _offered = id; if (f == null) return; var shop = f.Value.Key; var have = Addons.Shelf[id]; Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => { if (Quit || _offered != id) return; if (have != null) Bar("extension", have.Name + " is one of your extensions.", new KeyValuePair<string, Action>("Extensions...", () => OptionsWindow.Open(W, "Extensions"))); else Bar("extension", "You can add this extension to Aero Browser.", new KeyValuePair<string, Action>("Add to Aero Browser...", () => { _ = Addons.Add(W, shop, id); })); }));
        }
        public void Unbar(Border b) => _bars.Children.Remove(b);
        bool Quit => Dead || Core == null; void Drop1() { var w = Web; Web = null; _making = null; _signal = _offered = null; _dark = _filter = _asks = false; if (w == null) return; _body.Children.Remove(w); w.Dispose(); }
        async void Ended(CoreWebView2NavigationCompletedEventArgs e)
        {
            if (Quit || e.NavigationId != _nav) return; Busy = false; if (!OnStart) Title = Name1(); var guess = _guess; _guess = null; Tell(); if (e.IsSuccess) { if (!Secret && !OnStart) { Hub.D.Seen(Url, Title, DateTime.Now); Hub.Later(); } var nav = _nav; await Task.Delay(2500); if (nav == _nav && !Busy && W.Tabs.Count > 1) await Shoot(); return; }
            var s = e.WebErrorStatus; if (guess != null && (s == CoreWebView2WebErrorStatus.CannotConnect || s == CoreWebView2WebErrorStatus.ConnectionReset || s == CoreWebView2WebErrorStatus.ConnectionAborted || s == CoreWebView2WebErrorStatus.Disconnected || s == CoreWebView2WebErrorStatus.Timeout || s == CoreWebView2WebErrorStatus.ServerUnreachable || guess == _safer && s.ToString().StartsWith("Certificate"))) Unsafe1("http" + guess.Substring(5), Address.Site(guess) + " does not answer over an encrypted connection.");
        }
        /// <summary>A small picture of the page for Quick Tabs. Only of a page that is visible.</summary>
        public async Task Shoot() { if (Quit || OnStart || !Web.IsVisible || W.WindowState == WindowState.Minimized) return; try { using (var m = new MemoryStream()) { var t = Core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Jpeg, m); if (await Task.WhenAny(t, Task.Delay(2500)) != t) { _ = t.ContinueWith(x => x.Exception, TaskContinuationOptions.OnlyOnFaulted); return; } await t; m.Position = 0; Thumb = Hub.Decode(m, 420) ?? Thumb; } } catch (Exception e) when (e is System.Runtime.InteropServices.COMException || e is InvalidOperationException || e is ObjectDisposedException) { } }
        async void Favicon() { if (Quit || OnStart) return; var url = Url; try { using (var s = await Core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png)) using (var m = new MemoryStream()) { if (s == null) return; await s.CopyToAsync(m); if (m.Length == 0 || Quit || Address.Site(url) != Address.Site(Url)) return; var p = Hub.Decode(new MemoryStream(m.ToArray()), 32); if (p == null) return; Picture = p; if (!Secret) Hub.Keep(url, m.ToArray(), p); Tell(); } } catch (Exception e) when (e is System.Runtime.InteropServices.COMException || e is InvalidOperationException || e is ObjectDisposedException || e is IOException) { } }
        void Failed(CoreWebView2ProcessFailedKind k)
        {
            if (Dead) return; var again = new KeyValuePair<string, Action>("Load it again", () => { if (Core == null) Go(Url); else Core.Reload(); }); if (k == CoreWebView2ProcessFailedKind.BrowserProcessExited) { Hub.EngineGone(); Drop1(); Busy = false; if (!OnStart) Bar("error", "The engine for pages has stopped.", again); Tell(); } else if (k == CoreWebView2ProcessFailedKind.RenderProcessExited || k == CoreWebView2ProcessFailedKind.RenderProcessUnresponsive) { Busy = false; Bar("error", k == CoreWebView2ProcessFailedKind.RenderProcessExited ? "This page has stopped." : "This page does not respond.", again); Tell(); }
        }

        // --- what a page may ask for --------------------------------------------------------------------------------
        async void Opened(object s, CoreWebView2NewWindowRequestedEventArgs e)
        {
            if (Dead) return; var site = Address.Site(Url); var uri = e.Uri; if (Addons.Owns(uri)) { e.Handled = true; if (!Address.Web(e.OriginalSourceFrameInfo?.Source)) W.Add(uri, false); return; } /* only an extension opens its own pages, never a site */ if (!e.IsUserInitiated && !Hub.D.PopUps.Contains(site, StringComparer.OrdinalIgnoreCase))
            {
                e.Handled = true; var open = new KeyValuePair<string, Action>("Open it once", () => { if (Address.Web(uri)) W.Add(uri, Secret); }); if (Address.Web(uri)) Bar("shield", "A window that " + site + " wanted to open was blocked.", open, new KeyValuePair<string, Action>("Always allow here", () => { Hub.D.PopUps.Add(site); Hub.Later(); W.Add(uri, Secret); })); return;
            }
            var d = e.GetDeferral(); try { bool behind = (Keyboard.Modifiers & (ModifierKeys.Control | ModifierKeys.Shift)) == ModifierKeys.Control; var t = W.Add(null, Secret, behind, this); t.Popup = true; t.OnStart = false; t.Url = uri; t.Title = Address.Site(uri); t.Swap(); t.Tell(); await t.Ready(); if (t.Core != null) e.NewWindow = t.Core; e.Handled = true; }
            finally { d.Complete(); }
        }
        static string Wants(CoreWebView2PermissionKind k)
        {
            switch (k) { case CoreWebView2PermissionKind.Microphone: return "use your microphone"; case CoreWebView2PermissionKind.Camera: return "use your camera"; case CoreWebView2PermissionKind.Geolocation: return "know where you are"; case CoreWebView2PermissionKind.Notifications: return "show notifications"; case CoreWebView2PermissionKind.ClipboardRead: return "read what you have copied"; case CoreWebView2PermissionKind.MultipleAutomaticDownloads: return "download several files"; case CoreWebView2PermissionKind.LocalFonts: return "see which fonts you have"; case CoreWebView2PermissionKind.MidiSystemExclusiveMessages: return "control your music devices"; case CoreWebView2PermissionKind.WindowManagement: return "place windows on all your screens"; case CoreWebView2PermissionKind.LocalNetwork: case CoreWebView2PermissionKind.LoopbackNetwork: return "reach devices in your own network"; default: return null; }
        }
        /// <summary>The network has two names in the engine and one for the user.</summary>
        public static string Group(CoreWebView2PermissionKind k) => (k == CoreWebView2PermissionKind.LoopbackNetwork ? CoreWebView2PermissionKind.LocalNetwork : k).ToString();
        public static string Named(CoreWebView2PermissionKind k) { var w = Wants(k); return w == null ? k.ToString() : char.ToUpperInvariant(w[0]) + w.Substring(1); }
        void Asked(object s, CoreWebView2PermissionRequestedEventArgs e)
        {
            var w = Wants(e.PermissionKind); if (w == null) return; e.Handled = true; if (Hub.D.Never.Contains(Group(e.PermissionKind))) { e.State = CoreWebView2PermissionState.Deny; e.SavesInProfile = false; return; } var d = e.GetDeferral(); bool said = false; void Answer(CoreWebView2PermissionState st, bool keep) { if (said) return; said = true; try { e.State = st; e.SavesInProfile = keep && !Secret; d.Complete(); } catch (Exception x) when (x is System.Runtime.InteropServices.COMException || x is InvalidOperationException || x is ObjectDisposedException) { } } // the page may be gone by now
            var b = Bar("shield", Address.Site(e.Uri) + " wants to " + w + ".", new KeyValuePair<string, Action>("Allow", () => Answer(CoreWebView2PermissionState.Allow, true)), new KeyValuePair<string, Action>("Never here", () => Answer(CoreWebView2PermissionState.Deny, true))); b.Unloaded += (x, a) => { if (!_bars.Children.Contains(b)) Answer(CoreWebView2PermissionState.Deny, false); };
        }
        void Download(object s, CoreWebView2DownloadStartingEventArgs e)
        {
            e.Handled = true; if (Hub.D.AskWhere) { var d = e.GetDeferral(); Dispatcher.BeginInvoke(new Action(() => { try { var f = new Microsoft.Win32.SaveFileDialog { FileName = Path.GetFileName(e.ResultFilePath), InitialDirectory = Path.GetDirectoryName(e.ResultFilePath), Filter = "All files|*.*", OverwritePrompt = true }; if (f.ShowDialog(W) == true) { e.ResultFilePath = f.FileName; Follow(e.DownloadOperation, f.FileName); } else e.Cancel = true; } finally { d.Complete(); } })); }
            else Follow(e.DownloadOperation, e.ResultFilePath);
        }
        void Follow(CoreWebView2DownloadOperation op, string file)
        {
            var l = new Load(op, file, Secret); Hub.Loads.Insert(0, l); if (Url == "about:blank" || Popup && Core?.CanGoBack != true && Address.Site(Url).Length == 0) Popup = true; var told = Bar("downloads", l.Name + " is being downloaded.", new KeyValuePair<string, Action>("Show downloads", () => W.Pane("Downloads")));
            l.Ended = x => Dispatcher.BeginInvoke(new Action(() => { if (Dead) return; _bars.Children.Remove(told); if (x.Done) Bar("ok", x.Name + " has been downloaded.", new KeyValuePair<string, Action>("Open", () => W.Run(x.File)), new KeyValuePair<string, Action>("Open folder", () => W.Reveal(x.File))); else if (x.Op.InterruptReason != CoreWebView2DownloadInterruptReason.UserCanceled) Bar("warning", x.Name + ": " + x.State + ".", new KeyValuePair<string, Action>("Show downloads", () => W.Pane("Downloads"))); }));
        }
        /// <summary>The menu of a page in the style of the theme. Its entries are those of the engine, so everything a page needs is there.</summary>
        void Menu(object s, CoreWebView2ContextMenuRequestedEventArgs e)
        {
            var d = e.GetDeferral(); e.Handled = true; var m = new ContextMenu { PlacementTarget = Web, Placement = System.Windows.Controls.Primitives.PlacementMode.MousePoint }; var t = e.ContextMenuTarget; var word = t.HasSelection ? (t.SelectionText ?? "").Trim() : "";
            void Fill(ItemsControl to, IList<CoreWebView2ContextMenuItem> l)
            {
                bool line = false; foreach (var i in l)
                {
                    if (i.Name == "webCapture" || i.Name == "webSelect" || i.Name == "share") continue; if (i.Kind == CoreWebView2ContextMenuItemKind.Separator) { line = to.Items.Count > 0; continue; } if (line) { to.Items.Add(new Separator()); line = false; }
                    var it = i; var label = i.Name == "openLinkInNewWindow" ? "Open link in new tab" : i.Label.Replace("_", "__").Replace("&&", "\u0001").Replace("&", "_").Replace("\u0001", "&"); var x = new MenuItem { Header = label, IsEnabled = i.IsEnabled, IsChecked = i.IsChecked, InputGestureText = i.ShortcutKeyDescription }; to.Items.Add(x); if (i.Kind == CoreWebView2ContextMenuItemKind.Submenu) Fill(x, i.Children); else x.Click += (o, a) => e.SelectedCommandId = it.CommandId;
                }
            }
            Fill(m, e.MenuItems); if (word.Length > 0 && !t.IsEditable) { m.Items.Insert(0, new Separator()); var f = new MenuItem { Header = "Search with " + Hub.D.Engine, ToolTip = word.Length > 80 ? word.Substring(0, 80) + "..." : word }; f.Click += (o, a) => W.Add(Address.Search(word.Length > 300 ? word.Substring(0, 300) : word, Hub.D.Engine), Secret); var p = new MenuItem { Header = "Search pictures with " + Hub.D.Pictures, ToolTip = f.ToolTip }; p.Click += (o, a) => W.Add(Address.Pictures(word.Length > 300 ? word.Substring(0, 300) : word, Hub.D.Pictures), Secret); m.Items.Insert(0, p); m.Items.Insert(0, f); }
            m.Closed += (o, a) => Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(d.Complete)); if (m.Items.Count == 0) { d.Complete(); return; } m.IsOpen = true;
        }

        /// <summary>The information bar above the page: it says what happened, waits, and never covers anything.</summary>
        public Border Bar(string icon, string text, params KeyValuePair<string, Action>[] buttons)
        {
            var b = new Border { BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(10, 4, 6, 4) }; var p = new DockPanel(); var i = new Image { Source = Art.Icon(Hub.C.Paths.Icons, icon, 32), Width = 18, Height = 18, Margin = new Thickness(0, 0, 9, 0), VerticalAlignment = VerticalAlignment.Center }; p.Children.Add(i); void Gone() => _bars.Children.Remove(b); var x = Chrome.Small("M1,1 L8,8 M8,1 L1,8", "Close this message", Gone); ((System.Windows.Shapes.Path)x.Content).Stroke = Yellow.Ink; ((System.Windows.Shapes.Path)x.Content).StrokeThickness = 1.6; SetDock(x, Dock.Right); p.Children.Add(x);
            var r = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var k in buttons) { var a = k; var n = Parts.Button(k.Key, () => { a.Value(); Gone(); }); n.Margin = new Thickness(6, 0, 0, 0); n.Padding = new Thickness(11, 2, 11, 3); r.Children.Add(n); } SetDock(r, Dock.Right); r.Margin = new Thickness(10, 0, 8, 0); p.Children.Add(r); var t = Access.Live(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = text }); p.Children.Add(t); b.Child = p; b.Background = Yellow.Bar; b.BorderBrush = Yellow.BarLine; t.Foreground = Yellow.Ink;
            while (_bars.Children.Count > 2) _bars.Children.RemoveAt(0); _bars.Children.Add(b); Motion.Enter(b, 0, -6); return b;
        }
        public void Rest(bool visible) { if (visible) { Left = DateTime.MaxValue; if (OnStart) _start.Fill(); } else Left = DateTime.UtcNow; if (Core == null) return; try { Core.MemoryUsageTargetLevel = visible ? CoreWebView2MemoryUsageTargetLevel.Normal : CoreWebView2MemoryUsageTargetLevel.Low; } catch (Exception e) when (e is System.Runtime.InteropServices.COMException || e is InvalidOperationException) { } }
        /// <summary>A tab that nobody has looked at for ten minutes sleeps, unless it plays sound. It wakes up when it is shown.</summary>
        public async void Doze() { if (Quit || Web.IsVisible || Busy || Core.IsSuspended || Core.IsDocumentPlayingAudio || DateTime.UtcNow - Left < TimeSpan.FromMinutes(10) || Left == DateTime.MaxValue) return; try { await Core.TrySuspendAsync(); } catch (Exception e) when (e is System.Runtime.InteropServices.COMException || e is InvalidOperationException) { } }
        public void Focus1() { if (OnStart) _start.Field.Focus(); else Web?.Focus(); }
        public void End() { Dead = true; Drop1(); }
    }

    /// <summary>Colours that only a browser needs: the yellow of the information bar.</summary>
    static class Yellow
    {
        static Brush V(string a, string b) { var x = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a), (Color)ColorConverter.ConvertFromString(b), 90); x.Freeze(); return x; }
        static readonly Brush _bar = V("#FFFDEB", "#FCEFA9"), _line = Chrome.Solid("#D8C46A"), _doubt = Chrome.Solid("#F8D5D0"); public static bool Night; public static Brush Bar => Access.Contrast ? SystemColors.InfoBrush : _bar; public static Brush BarLine => _line; public static Brush Ink => Access.Contrast ? SystemColors.InfoTextBrush : Chrome.DayInk; public static Brush Doubt => Access.Contrast ? SystemColors.WindowBrush : Night ? (Brush)Chrome.Art["DoubtNight"] : _doubt;
    }
}
