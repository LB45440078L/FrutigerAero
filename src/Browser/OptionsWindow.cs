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
using FrutigerAero.Ui;
using FrutigerAero.Web;
using Microsoft.Web.WebView2.Core;

namespace FrutigerAero.BrowserApp
{
    /// <summary>All settings of the browser in one window. Every choice is used at once and saved; the few that wait for the next start say so.</summary>
    sealed class OptionsWindow : GlassWindow
    {
        public static readonly string[][] Pages = { new[] { "General", "settings" }, new[] { "Appearance", "personalise" }, new[] { "Search", "search" }, new[] { "Safety", "shield" }, new[] { "Cookies", "cookie" }, new[] { "Extensions", "extension" } };
        static readonly Dictionary<string, string> Titles = new Dictionary<string, string> { ["Safety"] = "Privacy and safety", ["Cookies"] = "Cookies and sites" };
        static OptionsWindow _one; BrowserWindow _w; readonly StackPanel _c = new StackPanel { Margin = new Thickness(26, 18, 26, 24) }; readonly ScrollViewer _scroll; readonly Dictionary<string, RadioButton> _nav = new Dictionary<string, RadioButton>(); string _page; static BrowserData D => Hub.D;
        static ImageSource Pic(string n) => Art.Icon(Hub.C.Paths.Icons, n, 32);

        public static void Open(BrowserWindow w, string page = "General")
        {
            if (_one == null) { _one = new OptionsWindow(); _one.Closed += (s, e) => _one = null; } var o = _one; o._w = w; if (w.IsVisible) o.Owner = w; o.Go(page); if (!o.IsVisible) o.Show(); else if (o.WindowState == WindowState.Minimized) o.WindowState = WindowState.Normal; if (!AeroApp.Quiet) o.Activate();
        }
        /// <summary>For pictures: the window that the settings belong to.</summary>
        public void Owned(BrowserWindow w) => _w = w;
        public OptionsWindow()
        {
            Title = "Settings of Aero Browser"; Icon = Pic("settings"); Width = 860; Height = 640; MinWidth = 560; MinHeight = 380; WindowStartupLocation = WindowStartupLocation.CenterOwner; ShowInTaskbar = false; SetLook(Hub.C.Settings); Access.Grow(this); var side = new StackPanel { Margin = new Thickness(10, 12, 10, 12), Width = 172 };
            foreach (var p in Pages) { var n = p[0]; var d = new StackPanel { Orientation = Orientation.Horizontal, Children = { new Image { Source = Pic(p[1]), Width = 20, Height = 20, Margin = new Thickness(0, 0, 9, 0) }, new TextBlock { Text = Name1(n), VerticalAlignment = VerticalAlignment.Center } } }; var b = new RadioButton { Style = Parts.Style("Nav"), GroupName = "options", Content = d }; AutomationProperties.SetName(b, Name1(n)); b.Checked += (s, e) => { if (_page != n) Go(n); }; _nav[n] = b; side.Children.Add(b); }
            var left = new Border { Child = new ScrollViewer { Content = Access.Sized(side), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }, BorderThickness = new Thickness(0, 0, 1, 0) }; left.SetResourceReference(Border.BackgroundProperty, "TaskPane"); left.SetResourceReference(Border.BorderBrushProperty, "TaskLine"); var wide = new Grid(); wide.ColumnDefinitions.Add(new ColumnDefinition { MaxWidth = 690 }); wide.Children.Add(_c); _scroll = new ScrollViewer { Content = Access.Sized(wide), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }; _scroll.SetResourceReference(BackgroundProperty, "Page");
            var all = new DockPanel(); DockPanel.SetDock(left, Dock.Left); all.Children.Add(left); all.Children.Add(_scroll); Content = all; KeyDown += (s, e) => { if (e.Key == Key.Escape) Close(); }; Addons.Changed += Again; Closed += (s, e) => Addons.Changed -= Again;
        }
        static string Name1(string page) => Titles.TryGetValue(page, out var t) ? t : page;
        void Again() { if (_page == "Extensions") Fill(); }
        public void Go(string page) { if (!_nav.ContainsKey(page)) page = "General"; bool other = _page != page; _page = page; _nav[page].IsChecked = true; Fill(); if (other) { _scroll.ScrollToTop(); Motion.Enter(_c, 10, 0); } }
        void Fill()
        {
            double at = _scroll.VerticalOffset; _c.Children.Clear(); _c.Children.Add(new TextBlock { Text = Name1(_page), Style = Parts.Style("H1") });
            switch (_page) { case "General": General(); break; case "Appearance": Appearance(); break; case "Search": Search(); break; case "Safety": Safety(); break; case "Cookies": Cookies(); break; default: More(); break; } _scroll.ScrollToVerticalOffset(at);
        }

        // --- small builders ---------------------------------------------------------------------------------------------
        TextBlock H2(string t) { var b = new TextBlock { Text = t, Style = Parts.Style("H2") }; _c.Children.Add(b); return b; }
        TextBlock Note(string t) { var b = new TextBlock { Text = t, Style = Parts.Style("Sub"), Margin = new Thickness(0, 6, 0, 2) }; _c.Children.Add(b); return b; }
        Border Line(FrameworkElement e) { var b = new Border { Child = e, BorderThickness = new Thickness(0, 0, 0, 1) }; b.SetResourceReference(Border.BorderBrushProperty, "Line"); return b; }
        void Row(string title, string sub, FrameworkElement control)
        {
            var d = new DockPanel { Margin = new Thickness(0, 8, 0, 8) }; DockPanel.SetDock(control, Dock.Right); control.VerticalAlignment = VerticalAlignment.Center; control.Margin = new Thickness(18, 0, 0, 0); if (!(control is Button) && !(control is Panel)) { AutomationProperties.SetName(control, title); if (sub != null) AutomationProperties.SetHelpText(control, sub); }
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(new TextBlock { Text = title }); if (sub != null) t.Children.Add(new TextBlock { Text = sub, Style = Parts.Style("Sub") }); d.Children.Add(control); d.Children.Add(t); _c.Children.Add(Line(d));
        }
        void Toggle(string title, string sub, bool now, Action<bool> set)
        {
            var t = new AeroCheck { Content = title, IsChecked = now, Margin = new Thickness(0, 8, 0, sub == null ? 8 : 0) }; AutomationProperties.SetName(t, title); if (sub != null) AutomationProperties.SetHelpText(t, sub); t.Click += (s, e) => { set(t.IsChecked == true); Hub.Obey(); }; _c.Children.Add(t); if (sub != null) _c.Children.Add(new TextBlock { Text = sub, Style = Parts.Style("Sub"), Margin = new Thickness(25, 1, 0, 8) });
        }
        ComboBox Pick(string title, string sub, IEnumerable<string[]> items, string now, Action<string> set) { var c = new ComboBox { MinWidth = 210 }; foreach (var i in items) c.Items.Add(new ComboBoxItem { Content = i[1], Tag = i[0], IsSelected = i[0] == now }); if (c.SelectedIndex < 0) c.SelectedIndex = 0; c.SelectionChanged += (s, e) => { if (c.SelectedItem is ComboBoxItem i) { set((string)i.Tag); Hub.Obey(); } }; Row(title, sub, c); return c; }
        TextBox Write(string title, string sub, string now) { var b = new TextBox { Text = now, Width = 300 }; Row(title, sub, b); return b; }
        WrapPanel Buttons(params Button[] all) { var w = new WrapPanel { Margin = new Thickness(0, 12, 0, 4) }; foreach (var b in all) { b.Margin = new Thickness(0, 0, 9, 8); w.Children.Add(b); } _c.Children.Add(w); return w; }
        TextBlock Said() { var t = Access.Live(new TextBlock { Style = Parts.Style("Sub"), Margin = new Thickness(0, 4, 0, 4) }); _c.Children.Add(t); return t; }

        // --- General -----------------------------------------------------------------------------------------------------
        void General()
        {
            Pick("When the browser starts", null, new[] { new[] { "", "Show the start page" }, new[] { "home", "Open my home page" }, new[] { "last", "Open the pages of the last time" } }, D.Restore ? "last" : Address.Web(D.Home) && !D.HomeKey ? "home" : "", v => { D.Restore = v == "last"; D.HomeKey = v == ""; });
            var home = new TextBox { Text = D.Home, Width = 236 }; AutomationProperties.SetName(home, "Home page"); void Keep() { var u = home.Text.Trim().Length == 0 ? "" : Address.Resolve(home.Text, D.Engine); if (u == null || u.Length > 0 && (!Address.Web(u) || u == Address.Search(home.Text, D.Engine))) { home.Text = D.Home; return; } home.Text = D.Home = u; Hub.Obey(); } home.LostFocus += (s, e) => Keep(); home.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; Keep(); } };
            var use = Parts.Button("Present page", () => { if (Address.Web(_w.Now.Url)) { home.Text = D.Home = _w.Now.Url; Hub.Obey(); } }, false, "Use the page that is open now"); use.IsEnabled = Address.Web(_w.Now.Url); use.Margin = new Thickness(8, 0, 0, 0); Row("Home page", "For the button with the house. Empty means the start page.", new StackPanel { Orientation = Orientation.Horizontal, Children = { home, use } });
            Pick("Size of pages", "For pages that you open from now on", new[] { 75, 90, 100, 110, 125, 150, 175, 200 }.Select(z => new[] { "" + z, z + "%" }), "" + (int)Math.Round(D.Zoom * 100), v => D.Zoom = int.Parse(v) / 100.0);
            H2("Bars"); Toggle("Favourites bar", null, D.Bar, v => D.Bar = v); Toggle("Status bar", null, D.Status, v => D.Status = v);
            H2("Downloads"); Toggle("Ask where to save each file", null, D.AskWhere, v => D.AskWhere = v); var into = Parts.Button("Change...", () => { using (var f = new System.Windows.Forms.FolderBrowserDialog { Description = "Where should downloads be saved?", SelectedPath = D.Into }) if (f.ShowDialog() == System.Windows.Forms.DialogResult.OK) { D.Into = f.SelectedPath; Hub.Obey(); Fill(); } }); Row("Folder for downloads", D.Into.Length > 0 ? D.Into : "The folder Downloads of Windows", into);
            H2("More"); Buttons(Parts.Button("Bring favourites from another browser...", () => _w.Import()), Parts.Button("Choose the default browser...", () => _w.Run("ms-settings:defaultapps?registeredAppUser=Aero%20Browser"), false, "Opens the settings of Windows, where you decide"));
        }
        // --- Appearance --------------------------------------------------------------------------------------------------
        void Appearance()
        {
            Pick("Colours", "For the browser, and for pages that offer both", new[] { new[] { "Theme", "The same as Windows" }, new[] { "Light", "Light" }, new[] { "Dark", "Dark" } }, D.Colours, v => { D.Colours = v; Hub.Dress(); });
            Toggle("Darken pages that have no dark version", "Only while the browser is dark. Colours are turned round by the engine; a few pages may look odd.", D.Darken, v => D.Darken = v);
            Toggle("Glass edges", "The frame around the page and all bars are glass, so that the desktop shines through. It needs the transparency effects of Windows.", D.Edges, v => D.Edges = v);
        }
        // --- Search ------------------------------------------------------------------------------------------------------
        void Search()
        {
            Pick("Search words with", "For the address, the search field and selected words", Address.All.Select(e => new[] { e.Name, e.Name }), Address.Find(D.Engine).Name, v => D.Engine = v); Pick("Search pictures with", "In the menu of the search field, and with a right click on selected words", Address.All.Where(e => e.Pictures != null).Select(e => new[] { e.Name, e.Name }), Address.Find(D.Pictures).Name, v => D.Pictures = v);
            Note("What you type goes to the chosen service only after you press Enter. Suggestions come from your own favourites and history."); H2("Your own service"); Note("Write %s where the words belong. Example: https://search.example/find?q=%s"); var n = Write("Name", null, D.OwnName); var w = Write("Address for words", null, D.OwnWords); var p = Write("Address for pictures", "May stay empty", D.OwnPictures); TextBlock say = null;
            Buttons(Parts.Button("Save", () => { if (Address.Make(n.Text, w.Text, p.Text) == null) { say.Text = "This cannot be used. It needs a name of its own, and addresses that begin with https:// and contain %s."; return; } bool was = Address.Own != null && D.Engine == Address.Own.Name, pics = Address.Own != null && D.Pictures == Address.Own.Name; D.OwnName = n.Text.Trim(); D.OwnWords = w.Text.Trim(); D.OwnPictures = p.Text.Trim(); D.UseOwn(); if (was) D.Engine = D.OwnName; if (pics) D.Pictures = Address.Own.Pictures == null ? Address.Engines[0].Name : D.OwnName; Hub.Obey(); Fill(); }, true),
                Parts.Button("Remove", () => { if (Address.Own != null) { if (D.Engine == Address.Own.Name) D.Engine = Address.Engines[0].Name; if (D.Pictures == Address.Own.Name) D.Pictures = Address.Engines[0].Name; } D.OwnName = D.OwnWords = D.OwnPictures = ""; D.UseOwn(); Hub.Obey(); Fill(); })); say = Said();
        }
        // --- Privacy and safety ------------------------------------------------------------------------------------------
        void Safety()
        {
            Toggle("Use encrypted connections only", "Pages are opened with https. When a site has none, the browser asks before it goes on. Devices in your own network are left alone.", D.Secure, v => D.Secure = v);
            Pick("Tracking protection", "Part of the engine", new[] { new[] { "Basic", "Basic: harmful trackers" }, new[] { "Balanced", "Balanced (recommended)" }, new[] { "Strict", "Strict: some pages may break" }, new[] { "None", "Off" } }, D.Tracking, v => D.Tracking = v); TextBlock later = null;
            Toggle("Block cookies of other sites", "Advertisers use them to follow you from site to site. A few sign-in windows need them.", D.Others, v => { D.Others = v; later.Visibility = v != Hub.OthersNow ? Visibility.Visible : Visibility.Collapsed; }); later = Said(); later.Text = "This is used from the next start of the browser, after all its windows have been closed."; later.Margin = new Thickness(25, 0, 0, 8); later.SetResourceReference(TextBlock.ForegroundProperty, "Warn"); later.Visibility = Hub.OthersNow is bool b && b != D.Others ? Visibility.Visible : Visibility.Collapsed;
            Toggle("Tell sites not to sell or share my data", "Sends the signal Global Privacy Control. Some laws oblige sites to respect it; nothing can force them.", D.Signal, v => D.Signal = v);
            Row("SmartScreen", "Checks pages and downloads for fraud and malware. Part of the engine by Microsoft; it is always on.", new TextBlock { Text = "On" });
            H2("Passwords and forms"); Toggle("Offer to remember passwords", "They are kept by the engine and protected by your Windows account. Leave this off when an extension does it.", D.Passwords, v => D.Passwords = v); Toggle("Fill in names and addresses", "What you typed into forms before is offered again. It stays on this PC.", D.Autofill, v => D.Autofill = v);
            H2("Traces"); Toggle("Keep a history of pages", null, D.KeepHistory, v => D.KeepHistory = v); Toggle("Delete the history when the browser closes", "Also the list of downloads and copies of pages. The files that you downloaded stay.", D.EndHistory, v => { D.EndHistory = v; Hub.Mark(); }); Toggle("Delete cookies when the browser closes", "You are signed out everywhere, except on the sites to be kept in \u201cCookies and sites\u201d.", D.EndCookies, v => { D.EndCookies = v; Hub.Mark(); });
            Buttons(Parts.Button("Delete browsing history now...", () => _w.Clear()), Parts.Button("New InPrivate window", () => Program.Window(true)));
        }
        // --- Cookies and sites -------------------------------------------------------------------------------------------
        static readonly string[][] Kinds = { new[] { "Notifications", "Show notifications" }, new[] { "Geolocation", "Know where you are" }, new[] { "Camera", "Use the camera" }, new[] { "Microphone", "Use the microphone" }, new[] { "ClipboardRead", "Read what you have copied" }, new[] { "LocalNetwork", "Reach devices in your own network" } };
        sealed class Jar { public string Site; public List<CoreWebView2Cookie> All; } List<Jar> _jars; public static string[][] SampleJars;
        void Cookies()
        {
            Note("A cookie is a small note that a site leaves on this PC, for example to know that you are signed in."); H2("Sites with cookies"); var find = new TextBox { Width = 250, HorizontalAlignment = HorizontalAlignment.Left }; var box = Parts.SearchBox(find, "Find a site", Hub.C.Paths); box.HorizontalAlignment = HorizontalAlignment.Left; box.Margin = new Thickness(0, 4, 0, 8); _c.Children.Add(box); var list = new StackPanel(); _c.Children.Add(list); var say = Said(); WrapPanel all = null; find.TextChanged += (s, e) => Jars(list, find.Text, say, all);
            all = Buttons(Parts.Button("Delete all cookies...", async () => { if (AeroProgram.Ask(this, "Cookies", "Delete the cookies of all sites?", D.Keep.Count > 0 ? "You are signed out of most sites. The " + D.Keep.Count + " kept ones are left alone." : "You are signed out of most sites.", "cookie", Hub.C, "Delete them", "Cancel") != 0) return; foreach (var j in (_jars ?? new List<Jar>()).Where(j => !D.Keeps(j.Site)).ToList()) await Empty(j); await Look1(list, find.Text, say, all); })); _ = Look1(list, "", say, all);
            H2("What sites may ask for"); Note("\u201cNever\u201d refuses without asking you. What you decided for single sites is listed below."); foreach (var k in Kinds) { var x = k; Pick(k[1], null, new[] { new[] { "", "Ask me" }, new[] { "n", "Never" } }, D.Never.Contains(k[0]) ? "n" : "", v => { D.Never.Remove(x[0]); if (v == "n") D.Never.Add(x[0]); }); }
            H2("Decided for single sites"); var rights = new StackPanel(); _c.Children.Add(rights); _ = Rights(rights);
        }
        static async Task Empty(Jar j) { var c = await Hub.Normal(); if (c != null) try { await Hub.Forget(c, j.Site, j.All); } catch (Exception e) when (Addons.Lost(e)) { Hub.C.Engine.Log.Warn("Aero Browser: " + e.Message); } }
        async Task Look1(StackPanel list, string find, TextBlock say, WrapPanel all)
        {
            if (SampleJars != null) { _jars = SampleJars.Select(s => new Jar { Site = s[0], All = new CoreWebView2Cookie[int.Parse(s[1])].ToList() }).ToList(); Jars(list, "", say, all); return; }
            say.Text = "Looking..."; all.Visibility = Visibility.Collapsed; try { var c = await Hub.Normal(); if (c == null) { say.Text = "Open a normal window to see them. InPrivate windows forget theirs by themselves."; return; } _jars = (await c.CookieManager.GetCookiesAsync("")).GroupBy(x => Address.Family(x.Domain)).Select(g => new Jar { Site = g.Key, All = g.ToList() }).OrderBy(j => j.Site, StringComparer.OrdinalIgnoreCase).ToList(); Jars(list, find, say, all); } catch (Exception e) when (Addons.Lost(e)) { say.Text = "The cookies cannot be read now."; }
        }
        void Jars(StackPanel list, string find, TextBlock say, WrapPanel all)
        {
            if (_jars == null) return; list.Children.Clear(); var l = _jars.Where(j => j.Site.IndexOf(find.Trim(), StringComparison.OrdinalIgnoreCase) >= 0).ToList(); all.Visibility = _jars.Count > 0 ? Visibility.Visible : Visibility.Collapsed; say.Text = _jars.Count == 0 ? "No site has left cookies." : l.Count == 0 ? "No site with this name." : l.Count > 60 ? "And " + (l.Count - 60) + " more. Type a part of the name to find them." : "";
            foreach (var j in l.Take(60))
            {
                var x = j; var keep = new AeroCheck { Content = "Keep", IsChecked = D.Keeps(j.Site), VerticalAlignment = VerticalAlignment.Center, ToolTip = "Not deleted when the browser closes" }; AutomationProperties.SetName(keep, "Keep the cookies of " + j.Site); keep.Click += (s, e) => { D.Keep.RemoveAll(k => k.Equals(x.Site, StringComparison.OrdinalIgnoreCase)); if (keep.IsChecked == true) D.Keep.Add(x.Site); Hub.Later(); };
                var no = Parts.Button("Delete", async () => { await Empty(x); _jars.Remove(x); Jars(list, find, say, all); }); no.Margin = new Thickness(12, 0, 0, 0); AutomationProperties.SetName(no, "Delete the cookies of " + j.Site); var d = new DockPanel { Margin = new Thickness(0, 5, 0, 5) }; var r = new StackPanel { Orientation = Orientation.Horizontal, Children = { keep, no } }; DockPanel.SetDock(r, Dock.Right); d.Children.Add(r); d.Children.Add(new Image { Source = Hub.Picture("https://" + j.Site + "/") ?? Hub.Globe, Width = 16, Height = 16, Margin = new Thickness(0, 0, 9, 0) });
                var name = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Text = j.Site }; var n = Parts.Text(j.All.Count == 1 ? "1 cookie" : j.All.Count + " cookies", "TextSoft", 12); n.VerticalAlignment = VerticalAlignment.Center; n.Margin = new Thickness(10, 0, 0, 0); d.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { name, n } }); list.Children.Add(Line(d));
            }
        }
        async Task Rights(StackPanel to)
        {
            to.Children.Clear(); void One(string site, string what, Func<Task> forget) { var b = Parts.Button("Forget", async () => { try { await forget(); } catch (Exception e) when (Addons.Lost(e)) { } await Rights(to); }, false, "The site has to ask again"); AutomationProperties.SetName(b, "Forget: " + site + ", " + what); var d = new DockPanel { Margin = new Thickness(0, 5, 0, 5) }; DockPanel.SetDock(b, Dock.Right); d.Children.Add(b); var s = Parts.Text(what, "TextSoft", 12); s.Margin = new Thickness(10, 0, 0, 0); s.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Children = { new TextBlock { Text = site, VerticalAlignment = VerticalAlignment.Center }, s } }); to.Children.Add(Line(d)); }
            var found = new List<CoreWebView2PermissionSetting>(); CoreWebView2 c = null; if (SampleJars == null) try { c = await Hub.Normal(); if (c != null) found = (await c.Profile.GetNonDefaultPermissionSettingsAsync()).ToList(); } catch (Exception e) when (Addons.Lost(e)) { }
            to.Children.Clear(); foreach (var p in found) { var x = p; One(Address.Site(p.PermissionOrigin), PageTab.Named(p.PermissionKind) + (p.PermissionState == CoreWebView2PermissionState.Allow ? ": allowed" : ": never"), () => c.Profile.SetPermissionStateAsync(x.PermissionKind, x.PermissionOrigin, CoreWebView2PermissionState.Default)); }
            foreach (var s in D.PopUps.ToList()) { var x = s; One(s, "Open windows: allowed", () => { D.PopUps.Remove(x); Hub.Later(); return Task.CompletedTask; }); } if (to.Children.Count == 0) to.Children.Add(new TextBlock { Text = "Nothing has been decided yet.", Style = Parts.Style("Sub") });
        }
        // --- Extensions --------------------------------------------------------------------------------------------------
        static readonly string[][] Known =
        {
            new[] { Extensions.Google, "ddkjiahejlhfcafbddmgiahcphecmpfh", "uBlock Origin Lite", "Blocks advertisements and trackers. The version with a future." }, new[] { Extensions.Microsoft, "odfafepnkmbhccpbejgmiehpchacaeak", "uBlock Origin", "The full version. Microsoft is phasing out its kind of extension." }, new[] { Extensions.Google, "pejdijmoenmkgeppbflobdenhhabjlaj", "iCloud Passwords", "Fills in the passwords of your Apple devices. Needs iCloud for Windows." },
            new[] { Extensions.Google, "nngceckbapebfimnlniiiahkandclblb", "Bitwarden", "An open password manager." }, new[] { Extensions.Google, "eimadpbcbfnmbkopoojfekhnkhdbieeh", "Dark Reader", "Makes every page dark." },
        };
        string _said = "", _busy;
        void More()
        {
            Note("Extensions add abilities to the browser. They come from the stores for Chrome and Edge, and their signatures are checked. They do not run in InPrivate windows."); var mine = Addons.All.ToList(); H2("Your extensions"); if (mine.Count == 0) Note("There are none yet.");
            foreach (var e in mine)
            {
                var x = e; var d = new DockPanel { Margin = new Thickness(0, 9, 0, 9) }; var pic = new Image { Source = Addons.Picture(e), Width = 32, Height = 32, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top }; d.Children.Add(pic); var on = new AeroCheck { Content = "On", IsChecked = e.On, VerticalAlignment = VerticalAlignment.Center }; AutomationProperties.SetName(on, e.Name + " is on"); on.Click += async (s, a) => await Addons.Turn(x, on.IsChecked == true); var r = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Children = { on } }; void B(string t, Action a) { var b = Parts.Button(t, a); b.Margin = new Thickness(9, 0, 0, 0); AutomationProperties.SetName(b, t.TrimEnd('.') + ": " + x.Name); r.Children.Add(b); }
                if (e.Options.Length > 0) B("Options", () => { _w.Add(Addons.Page(x, x.Options), false); _w.Activate(); }); B("Remove", async () => { if (AeroProgram.Ask(this, "Remove extension", "Remove \u201c" + x.Name + "\u201d?", "Its settings on this PC are deleted as well.", "extension", Hub.C, "Remove it", "Cancel") == 0) await Addons.Remove(x); }); DockPanel.SetDock(r, Dock.Right); d.Children.Add(r);
                var t1 = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; t1.Children.Add(new TextBlock { Text = e.Name + "  " + e.Version }); t1.Children.Add(new TextBlock { Text = e.About, Style = Parts.Style("Sub") }); var hint = Addons.Sample == null ? Addons.Hint(e).Trim() : ""; if (e.Fresh) hint = "It starts with the next start of the browser."; if (hint.Length > 0) { var h = new TextBlock { Text = hint, Style = Parts.Style("Sub"), Margin = new Thickness(0, 3, 0, 0) }; h.SetResourceReference(TextBlock.ForegroundProperty, "Warn"); t1.Children.Add(h); }
                if (e.Wants.Length > 0) { var b = Chrome.Link("Version " + e.Wants + " wants to do more than before. Look at it...", () => Get(x.Store, x.Id)); t1.Children.Add(b); } d.Children.Add(t1); _c.Children.Add(Line(d));
            }
            var say = Said(); say.Text = _said; H2("Add an extension"); var where = new TextBox { Width = 330 }; AutomationProperties.SetName(where, "Address of the extension in the store"); void Take() { var f = Extensions.Find(where.Text); if (f == null) { say.Text = _said = "This is not the address of an extension in one of the two stores."; return; } Get(f.Value.Key, f.Value.Value); } where.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; Take(); } };
            Note("Open a store, go to the page of an extension, and the browser offers to add it. Or paste the address of that page here."); var put = Parts.Button("Add...", Take); put.Margin = new Thickness(8, 0, 0, 0); _c.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0), Children = { where, put } });
            Buttons(Parts.Button("Open the Chrome Web Store", () => { _w.Add("https://chromewebstore.google.com/category/extensions", false); _w.Activate(); }), Parts.Button("Open Edge Add-ons", () => { _w.Add("https://microsoftedge.microsoft.com/addons/Microsoft-Edge-Extensions-Home", false); _w.Activate(); }));
            var rest = Known.Where(k => mine.All(m => m.Id != k[1])).ToList(); if (rest.Count > 0) { H2("Often used"); foreach (var k in rest) { var x = k; var b = Parts.Button("Add...", () => Get(x[0], x[1])); AutomationProperties.SetName(b, "Add " + k[2]); b.IsEnabled = _busy == null; Row(k[2], k[3], b); } Note("These are the work of others. Aero Browser contains none of them; they are fetched from the store when you add them."); }
            H2("New versions"); Toggle("Get new versions by themselves", "Once a day, from the same store. They are used from the next start. A version that wants to do more than before waits for your decision.", D.Fresh, v => D.Fresh = v); Buttons(Parts.Button("Look for new versions now", async () => { _said = "Looking..."; Fill(); _said = await Addons.Update(); Fill(); }));
        }
        async void Get(string shop, string id) { if (_busy != null) return; _busy = id; try { await Addons.Add(_w, shop, id, t => { _said = t; Fill(); }, this); } finally { _busy = null; Fill(); } }
    }
}
