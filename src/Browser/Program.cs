using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using FrutigerAero.Ui;
using FrutigerAero.Web;
using Microsoft.Web.WebView2.Core;

namespace FrutigerAero.BrowserApp
{
    static class Program
    {
        [STAThread] static int Main(string[] a) => AeroProgram.Run("Browser", "Aero Browser", @"Apps\browser", a, Make, Pictures);
        static GlassWindow Make(AeroContext c, string[] a)
        {
            bool first = Hub.C == null; Hub.Begin(c); if (first) Application.Current.Exit += (s, e) => Hub.Write(); var pages = a.Where(x => !x.StartsWith("/")).Select(Address.FromOutside).Where(x => x != null).ToList(); bool secret = a.Contains("/private"); var w = Application.Current.Windows.OfType<BrowserWindow>().LastOrDefault(x => x.IsVisible && x.Secret == secret);
            if (w != null && pages.Count > 0) { foreach (var p in pages) if (w.Now.OnStart && w.Now.Core == null) w.Go(p); else w.Add(p, secret); AeroApp.Front(w); return null; }
            var options = a.FirstOrDefault(x => x.StartsWith("/settings")); options = options == null ? null : options.Length > 10 ? options.Substring(10) : "General"; if (w != null && options != null) { AeroApp.Front(w); OptionsWindow.Open(w, options); return null; }
            var n = New(secret); bool again = Hub.Crashed; if (!secret) { if (Hub.Crashed) { Hub.Crashed = false; if (!Hub.D.EndHistory) n.Now.Bar("info", "Aero Browser was not closed properly the last time.", new KeyValuePair<string, Action>("Open those pages again", n.Session)); } Hub.D.Clean = false; Hub.Later(); if (pages.Count == 0 && first && !again && Hub.D.Restore && Hub.Last.Count > 0) n.Session(); else if (pages.Count == 0 && Address.Web(Hub.D.Home) && !Hub.D.HomeKey) n.Go(Hub.D.Home); }
            if (options != null) n.ContentRendered += (s, e) => OptionsWindow.Open(n, options);
            for (int i = 0; i < pages.Count; i++) if (i == 0) n.Go(pages[i]); else n.Add(pages[i], secret, true); return n;
        }
        static BrowserWindow New(bool secret) { var w = new BrowserWindow(secret); w.Add(null, secret); return w; }
        public static BrowserWindow Window(bool secret) { var w = New(secret); if (!secret && Hub.D.Clean) { Hub.D.Clean = false; Hub.Later(); } AeroProgram.Cascade(w); AeroApp.Front(w); return w; }
        /// <summary>One engine of each kind, for choices that concern all pages.</summary>
        public static IEnumerable<CoreWebView2> Engines() => Application.Current.Windows.OfType<BrowserWindow>().SelectMany(w => w.Tabs).Where(t => t.Core != null).Select(t => t.Core).GroupBy(c => c.Profile.IsInPrivateModeEnabled).Select(g => g.First());

        static void Pictures(AeroContext c, string dir)
        {
            Directory.CreateDirectory(dir); Hub.Begin(c); Visit V(string t, string u) => new Visit { Title = t, Url = u }; StartPane.Sample = new List<Visit> { V("Garden calendar", "https://garden.example/"), V("Tides and weather", "https://tides.example/"), V("Recipes for summer", "https://recipes.example/"), V("City library", "https://library.example/"), V("Night sky tonight", "https://sky.example/"), V("Boat timetable", "https://boats.example/"), V("Meadow radio", "https://radio.example/"), V("Local news", "https://news.example/"), V("Bird songs", "https://birds.example/") }; BrowserWindow.Sample = StartPane.Sample.Take(4).Select(v => new Favourite { Name = v.Title, Url = v.Url }).ToList();
            BrowserWindow W(bool secret = false) { var w = new BrowserWindow(secret) { WindowState = WindowState.Normal, Width = 1060, Height = 680 }; w.Add(null, secret); return w; }
            var a = W(); a.Add(null, false, true).Title = "Garden calendar"; a.Changed(a.Tabs[1]); AeroProgram.Shot(a, c, @"Apps\browser", Path.Combine(dir, "browser-start.png")); AeroProgram.Shot(W(true), c, @"Apps\browser", Path.Combine(dir, "browser-private.png"));
            Addons.Sample = new List<Extension> { new Extension { Name = "Meadow filter", Version = "2.4", About = "Blocks advertisements and trackers.", Options = "x" }, new Extension { Name = "Key garden", Version = "1.9", About = "Fills in your passwords.", Options = "x", On = false } }; OptionsWindow.SampleJars = new[] { new[] { "garden.example", "4" }, new[] { "library.example", "12" }, new[] { "news.example", "31" }, new[] { "recipes.example", "2" } }; Hub.D.Keep.Add("library.example"); Hub.D.PopUps.Add("tides.example");
            foreach (var p in OptionsWindow.Pages) { var o = new OptionsWindow(); o.Owned(W()); o.Go(p[0]); AeroProgram.Shot(o, c, "settings", Path.Combine(dir, "browser-settings-" + p[0].ToLowerInvariant() + ".png")); }
            Hub.D.Edges = true; var g = W(); g.Now.Url = "https://garden.example/june"; g.Now.OnStart = false; g.Now.Title = "Garden calendar"; g.Changed(g.Now); g.Pane("Favourites"); g.Bars(); AeroProgram.Shot(g, c, @"Apps\browser", Path.Combine(dir, "browser-glass.png")); Hub.D.Edges = false;
            var b = W(); b.Now.Url = "https://garden.example/june?from=start"; b.Now.OnStart = false; b.Now.Title = "Garden calendar"; b.Changed(b.Now); b.Now.Bar("shield", "garden.example wants to show notifications.", new KeyValuePair<string, Action>("Allow", () => { }), new KeyValuePair<string, Action>("Never here", () => { })); b.Pane("Favourites"); AeroProgram.Shot(b, c, @"Apps\browser", Path.Combine(dir, "browser-page.png"));
        }
    }
}
