using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Documents;
using FrutigerAero;
using FrutigerAero.Gadgets;
using FrutigerAero.Ui;

namespace AeroGadgets
{
    /// <summary>Shared behaviour of the gadgets that use the internet: nothing is requested until the user has set the gadget up.</summary>
    abstract class OnlineGadget : Gadget
    {
        protected bool Sample => Data["sample"] == "1"; protected readonly ContentControl Body = new ContentControl { Focusable = false }; DateTime _next; bool _busy, _closed; public override TimeSpan? Every => TimeSpan.FromSeconds(20);
        protected abstract bool Ready { get; } protected abstract TimeSpan Fresh { get; } protected abstract Task Load(); protected abstract void Draw(string problem); protected abstract string Invite { get; }
        public override void Close() => _closed = true;
        public override async void Tick()
        {
            if (Sample) { Draw(null); return; } if (!Ready) { Setup(); return; } if (_busy || DateTime.UtcNow < _next) return; _busy = true; string problem = null;
            // Whatever a server sends, only this gadget is affected.
            try { await Load(); _next = DateTime.UtcNow + Fresh; } catch (Exception e) when (!(e is OutOfMemoryException)) { problem = "Not available now"; _next = DateTime.UtcNow.AddMinutes(2); Log?.Warn(GetType().Name + ": " + e.GetType().Name + ": " + e.Message); } finally { _busy = false; } if (!_closed) Draw(problem);
        }
        void Setup() { var s = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; s.Children.Add(new TextBlock { Text = Invite, Foreground = Brushes.White, TextAlignment = TextAlignment.Center, FontSize = 12 }); s.Children.Add(new TextBlock { Text = "Nothing is sent until then.", Foreground = Brushes.White, Opacity = .88, TextAlignment = TextAlignment.Center, FontSize = 10.5, Margin = new Thickness(0, 6, 0, 0) }); Body.Content = s; }
        protected TextBlock Link(string text, string url) { var h = new Hyperlink(new Run(text)) { Foreground = Brushes.White, TextDecorations = null, ToolTip = url }; h.Click += (s, e) => ShellImage.Open(url); return new TextBlock(h) { FontSize = 9.5, Opacity = .92 }; }
    }

    sealed class WeatherGadget : OnlineGadget
    {
        static readonly Dictionary<string, Tuple<DateTime, Weather>> Kept = new Dictionary<string, Tuple<DateTime, Weather>>(); Weather _w; public override double H => 158; protected override bool Ready => Data["lat"] != null && Data["lon"] != null; protected override TimeSpan Fresh => TimeSpan.FromMinutes(30); protected override string Invite => "Open the options and choose your town."; bool F => Data["unit"] == "F";
        public override FrameworkElement Build() { Body.Content = null; return Tile(Body, new Thickness(10, 7, 10, 5)); }
        protected override async Task Load()
        {
            var url = Weather.Url(double.Parse(Data["lat"], CultureInfo.InvariantCulture), double.Parse(Data["lon"], CultureInfo.InvariantCulture), F); if (Kept.TryGetValue(url, out var k) && DateTime.UtcNow - k.Item1 < Fresh) { _w = k.Item2; return; } // changing the size must not ask again
            var w = await Net.Json<Weather>(url); if (!w.Usable) throw new IOException("Unexpected answer."); Kept[url] = Tuple.Create(DateTime.UtcNow, _w = w);
        }
        protected override void Draw(string problem)
        {
            if (Sample) _w = new Weather { Current = new Weather.Now { Temperature = 24, Code = 1, IsDay = 1, Wind = 11, Humidity = 52 }, Daily = new Weather.Days { Date = new List<string> { "2026-06-21", "2026-06-22", "2026-06-23", "2026-06-24" }, Code = new List<int?> { 1, 2, 61, 0 }, Max = new List<double?> { 26, 25, 21, 27 }, Min = new List<double?> { 15, 14, 13, 16 } } };
            var g = new DockPanel { LastChildFill = true }; if (_w == null) { Body.Content = White(problem ?? "", 12); return; } string T(double? t) => t == null ? "\u2013" : Math.Round(t.Value) + "\u00B0"; var foot = new DockPanel { Margin = new Thickness(0, 2, 0, 0) }; DockPanel.SetDock(foot, Dock.Bottom); foot.Children.Add(problem != null ? White(problem, 9.5) : Link("Weather by Open-Meteo.com", "https://open-meteo.com/")); g.Children.Add(foot);
            var days = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1 }; DockPanel.SetDock(days, Dock.Bottom); for (int i = 1; i < Math.Min(4, _w.Daily.Date.Count); i++) { var s = new StackPanel(); DateTime.TryParse(_w.Daily.Date[i], CultureInfo.InvariantCulture, DateTimeStyles.None, out var d); s.Children.Add(C(White(d.ToString("ddd"), 10.5))); s.Children.Add(Sky(Weather.Describe(_w.Daily.Code[i] ?? 3).Item1, true, 24)); s.Children.Add(C(White(T(_w.Daily.Max[i]) + " " + T(_w.Daily.Min[i]), 10))); days.Children.Add(s); } g.Children.Add(days);
            var now = new Grid(); var sky = Weather.Describe(_w.Current.Code); var pic = Sky(sky.Item1, _w.Current.IsDay == 1, 58); pic.HorizontalAlignment = HorizontalAlignment.Left; pic.VerticalAlignment = VerticalAlignment.Top; pic.Margin = new Thickness(-4, -4, 0, 0); now.Children.Add(pic); var r = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, MaxWidth = 76 }; var big = White(T(_w.Current.Temperature), 27, FontWeights.Light); big.TextAlignment = TextAlignment.Right; r.Children.Add(big); foreach (var t in new[] { Sample ? "Lagoon Bay" : Data["town"] ?? "", sky.Item2 }) { var x = White(t, 10.5); x.TextAlignment = TextAlignment.Right; r.Children.Add(x); } now.Children.Add(r); now.ToolTip = "Wind " + Math.Round(_w.Current.Wind) + (F ? " mph" : " km/h") + ", humidity " + Math.Round(_w.Current.Humidity) + "%"; g.Children.Add(now); Body.Content = g; AutomationProperties.SetName(Body, "Weather, " + T(_w.Current.Temperature) + ", " + sky.Item2);
        }
        static TextBlock C(TextBlock t) { t.TextAlignment = TextAlignment.Center; return t; }
        /// <summary>Original weather pictures, drawn on a 64 by 64 field.</summary>
        static FrameworkElement Sky(string k, bool day, double size)
        {
            var c = new Canvas2 { Width = 64, Height = 64, Paint = d =>
            {
                void Sun(double x, double y, double r) { d.DrawEllipse(new RadialGradientBrush(Color.FromArgb(150, 255, 214, 80), Color.FromArgb(0, 255, 200, 60)), null, new Point(x, y), r * 1.9, r * 1.9); d.DrawEllipse(Pen2.R("#FFFBD6", 0, "#FFD548", .6, "#F29A1C", 1), Pen2.P("#A0C87410", .8), new Point(x, y), r, r); d.DrawGeometry(Pen2.V("#C0FFFFFF", 0, "#10FFFFFF", 1), null, Pen2.Upper(x, y, r - 1, .7)); }
                void Moon(double x, double y, double r) { var m = Geometry.Combine(new EllipseGeometry(new Point(x, y), r, r), new EllipseGeometry(new Point(x + r * .5, y - r * .25), r * .86, r * .86), GeometryCombineMode.Exclude, null); d.DrawGeometry(Pen2.V("#FFFFFF", 0, "#C9DDF0", 1), Pen2.P("#60486888", .8), m); }
                void Cloud(double x, double y, double s, bool dark) { d.PushTransform(new TranslateTransform(x, y)); d.PushTransform(new ScaleTransform(s, s)); Geometry g = new EllipseGeometry(new Point(13, 24), 11, 9); foreach (var e in new[] { new[] { 25.0, 16, 13, 13 }, new[] { 38.0, 22, 11, 10 } }) g = Geometry.Combine(g, new EllipseGeometry(new Point(e[0], e[1]), e[2], e[3]), GeometryCombineMode.Union, null); g = Geometry.Combine(g, new RectangleGeometry(new Rect(6, 22, 40, 11), 5.5, 5.5), GeometryCombineMode.Union, null); d.DrawGeometry(dark ? Pen2.V("#D7E1E8", 0, "#9DB0BD", .55, "#7D93A2", 1) : Pen2.V("#FFFFFF", 0, "#EAF4FA", .5, "#BFD5E2", 1), Pen2.P("#705A7488", .8), g); d.DrawGeometry(Pen2.V("#B0FFFFFF", 0, "#00FFFFFF", 1), null, Geometry.Combine(g, new EllipseGeometry(new Point(25, 8), 20, 11), GeometryCombineMode.Intersect, null)); d.Pop(); d.Pop(); }
                void Orb(double x, double y, double r) { if (day) Sun(x, y, r); else Moon(x, y, r); }
                if (k == "clear") { Orb(32, 32, 19); return; } if (k == "partly") { Orb(40, 23, 15); Cloud(4, 22, 1, false); return; } if (k == "cloud") { Cloud(17, 8, .85, true); Cloud(4, 19, 1.05, false); return; } if (k == "fog") { Cloud(6, 6, 1, false); for (int i = 0; i < 3; i++) d.DrawLine(Pen2.P("#D0E4EEF4", 3), new Point(10 + i * 3, 45 + i * 6), new Point(52 - i * 4, 45 + i * 6)); return; }
                Cloud(5, 6, 1.08, true); for (int i = 0; i < 4; i++) { double x = 14 + i * 11, y = 47 + i % 2 * 5; if (k == "snow") { for (int a = 0; a < 3; a++) d.DrawLine(Pen2.P("#FFFFFF", 1.3), Pen2.On(x, y, a * 60, 4), Pen2.On(x, y, a * 60 + 180, 4)); } else if (k == "rain" || i != 1 && i != 2) d.DrawGeometry(Pen2.V("#D4F2FF", 0, "#3AA4DC", 1), Pen2.P("#80206890", .6), Geometry.Parse(FormattableString.Invariant($"M{x},{y - 5} C{x + 4},{y + 1} {x + 3},{y + 5} {x},{y + 5} C{x - 3},{y + 5} {x - 4},{y + 1} {x},{y - 5} Z"))); } if (k == "storm") d.DrawGeometry(Pen2.V("#FFF6B0", 0, "#FFC21E", 1), Pen2.P("#B0A86400", .8), Geometry.Parse("M33,34 L24,48 L31,48 L27,61 L41,44 L33,44 L38,34 Z"));
            } };
            return new Viewbox { Child = c, Width = size, Height = size };
        }
        public override bool Options(OptionsPanel p)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal }; var t = new TextBox { Width = 150, Text = Data["town"] ?? "", MaxLength = 60 }; var list = new ComboBox { MinWidth = 260, Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Left }; var say = new TextBlock { Style = Parts.Style("Sub") }; List<Place> found = null; AutomationProperties.SetName(t, "Town"); AutomationProperties.SetName(list, "Places found");
            async void Find() { if (t.Text.Trim().Length < 2) return; say.Text = "Looking..."; try { found = (await Net.Json<Places>(Weather.FindUrl(t.Text.Trim()))).Results ?? new List<Place>(); } catch (Exception e) when (Net.IsNetworkError(e)) { say.Text = "Open-Meteo could not be reached. Check the connection and try again."; return; } say.Text = found.Count == 0 ? "No town of that name was found." : ""; list.Items.Clear(); foreach (var x in found) list.Items.Add(new ComboBoxItem { Content = x.ToString() }); list.Visibility = found.Count > 0 ? Visibility.Visible : Visibility.Collapsed; if (found.Count > 0) list.SelectedIndex = 0; }
            var b = Parts.Button("Find", Find); b.Margin = new Thickness(6, 0, 0, 0); row.Children.Add(t); row.Children.Add(b); t.KeyDown += (s, e) => { if (e.Key == Key.Enter) { Find(); e.Handled = true; } }; p.Row("Town", row); p.Children.Add(list); p.Children.Add(say); list.SelectionChanged += (s, e) => { if (list.SelectedIndex < 0) return; var x = found[list.SelectedIndex]; Data["town"] = x.Name; Data["lat"] = x.Latitude.ToString("0.0", CultureInfo.InvariantCulture); Data["lon"] = x.Longitude.ToString("0.0", CultureInfo.InvariantCulture); p.Changed(); };
            p.Pick("Temperature", new[] { "Celsius", "Fahrenheit" }, F ? 1 : 0, i => Data["unit"] = i == 1 ? "F" : null); p.Note("The town name, and then its position rounded to about 10 km, are sent to open-meteo.com, together with your internet address as with any web page. Free for non-commercial use."); return true;
        }
    }

    sealed class HeadlinesGadget : OnlineGadget
    {
        List<Headline> _all; string _title; int _page; public override double H => 160; protected override bool Ready => FeedReader.WebLink(Data["url"]) != null; protected override TimeSpan Fresh => TimeSpan.FromMinutes(30); protected override string Invite => "Open the options and enter the address of a news feed."; const int Per = 4;
        public override FrameworkElement Build() => Tile(Body, new Thickness(10, 7, 10, 6));
        protected override async Task Load() { var url = Data["url"]; var b = await Net.Get(url); string t = null; _all = await Task.Run(() => FeedReader.Parse(new MemoryStream(b), out t)); _title = t; if (_all.Count == 0) throw new IOException("Empty feed."); }
        protected override void Draw(string problem)
        {
            if (Sample) { _title = "Harbour News"; _all = new[] { "Turtles return to the lagoon", "Sunrise ferry adds a new stop", "Glass greenhouse opens its doors", "Clear skies through the weekend", "Reef gardeners plant new coral" }.Select(x => new Headline { Title = x }).ToList(); }
            if (_all == null) { Body.Content = new TextBlock { Text = problem == null ? "" : "This feed could not be read. Check the address in the options.", Foreground = Brushes.White }; return; }
            int pages = (_all.Count + Per - 1) / Per; _page = (_page + pages) % pages; var g = new DockPanel(); var h = White(string.IsNullOrEmpty(_title) ? "Headlines" : _title, 12, FontWeights.SemiBold); h.Margin = new Thickness(0, 0, 0, 3); DockPanel.SetDock(h, Dock.Top); g.Children.Add(h); var f = new DockPanel(); DockPanel.SetDock(f, Dock.Bottom); void B(string s, string n, int d, Dock k) { var b = Round(s, n, () => { _page += d; Draw(null); }, 18); DockPanel.SetDock(b, k); f.Children.Add(b); } B("\u25C0", "Previous headlines", -1, Dock.Left); B("\u25B6", "Next headlines", 1, Dock.Right); var c = White(problem ?? _page + 1 + " / " + pages, 10.5); c.TextAlignment = TextAlignment.Center; c.VerticalAlignment = VerticalAlignment.Center; f.Children.Add(c); g.Children.Add(f);
            var l = new StackPanel(); foreach (var i in _all.Skip(_page * Per).Take(Per)) { FrameworkElement e; if (i.Link == null) e = White(i.Title, 11); else { var a = new Hyperlink(new Run(i.Title)) { Foreground = Brushes.White, TextDecorations = null }; a.Click += (s, x) => ShellImage.Open(i.Link); e = new TextBlock(a) { FontSize = 11, Foreground = Brushes.White, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis }; } e.ToolTip = i.Title + (i.When == null ? "" : "\n" + i.When.Value.ToString("g")); l.Children.Add(new Border { Child = e, Padding = new Thickness(0, 4, 0, 4), BorderBrush = new SolidColorBrush(Color.FromArgb(60, 255, 255, 255)), BorderThickness = new Thickness(0, 1, 0, 0) }); } g.Children.Add(l); Body.Content = g;
        }
        public override bool Options(OptionsPanel p)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal }; var t = new TextBox { Width = 210, Text = Data["url"] ?? "" }; AutomationProperties.SetName(t, "Feed address"); var say = new TextBlock { Style = Parts.Style("Sub") }; var b = Parts.Button("Use", () => { var u = t.Text.Trim(); if (u.Length > 0 && u.IndexOf("://", StringComparison.Ordinal) < 0) u = "https://" + u; if (FeedReader.WebLink(u) == null) { say.Text = "That is not a web address."; return; } Data["url"] = t.Text = u; say.Text = "Saved."; p.Changed(); }); b.Margin = new Thickness(6, 0, 0, 0); row.Children.Add(t); row.Children.Add(b); p.Row("Feed address", row); p.Children.Add(say); p.Note("RSS or Atom. Many news sites and blogs list the address under \u201cRSS\u201d. Only that site is contacted, every 30 minutes. A headline opens in your browser."); return true;
        }
    }

    sealed class CurrencyGadget : OnlineGadget
    {
        static readonly Dictionary<string, Tuple<DateTime, Rate>> Kept = new Dictionary<string, Tuple<DateTime, Rate>>(); Rate _r; public override double H => 108; protected override bool Ready => Data["on"] == "1"; protected override TimeSpan Fresh => TimeSpan.FromHours(6); protected override string Invite => "Open the options to turn on exchange rates."; string From => Rate.Codes.Contains(Data["from"]) ? Data["from"] : "EUR"; string To => Rate.Codes.Contains(Data["to"]) ? Data["to"] : "USD"; TextBox _amount; TextBlock _result;
        public override FrameworkElement Build() => Tile(Body, new Thickness(10, 8, 10, 6));
        protected override async Task Load() { if (From == To) { _r = new Rate { Value = 1, Date = DateTime.Today.ToString("yyyy-MM-dd") }; return; } var url = Rate.Url(From, To); if (Kept.TryGetValue(url, out var k) && DateTime.UtcNow - k.Item1 < Fresh) { _r = k.Item2; return; } var r = await Net.Json<Rate>(url); if (r.Value <= 0) throw new IOException("Unexpected answer."); Kept[url] = Tuple.Create(DateTime.UtcNow, _r = r); }
        protected override void Draw(string problem)
        {
            if (Sample) _r = new Rate { Value = 1.25, Date = "2026-06-21" }; if (_r == null) { Body.Content = White(problem ?? "", 12); return; } var s = new StackPanel(); var a = new DockPanel(); var ac = White(From, 13, FontWeights.SemiBold); ac.VerticalAlignment = VerticalAlignment.Center; ac.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(ac, Dock.Right); a.Children.Add(ac); _amount = new TextBox { Text = Data["amount"] ?? "100", TextAlignment = TextAlignment.Right, FontSize = 14, Padding = new Thickness(5, 2, 5, 2), MaxLength = 12 }; AutomationProperties.SetName(_amount, "Amount in " + From); _amount.TextChanged += (o, e) => { Data["amount"] = _amount.Text; Save(); Sum(); }; a.Children.Add(_amount); s.Children.Add(a);
            var b = new DockPanel { Margin = new Thickness(0, 6, 0, 4) }; var bc = White(To, 13, FontWeights.SemiBold); bc.VerticalAlignment = VerticalAlignment.Center; bc.Margin = new Thickness(8, 0, 0, 0); DockPanel.SetDock(bc, Dock.Right); b.Children.Add(bc); _result = White("", 17); _result.TextAlignment = TextAlignment.Right; b.Children.Add(_result); s.Children.Add(b); s.Children.Add(White(problem ?? "Reference rate, " + _r.Date, 9.5, null, .92)); s.Children.Add(Link("Rates by Frankfurter", "https://frankfurter.dev/")); Body.Content = s; Sum();
        }
        void Sum() { bool ok = decimal.TryParse(_amount.Text, NumberStyles.Number, CultureInfo.CurrentCulture, out var v) && v < 1e12m; _result.Text = ok ? (v * (decimal)_r.Value).ToString("N2") : "\u2013"; AutomationProperties.SetName(_result, _result.Text + " " + To); }
        public override bool Options(OptionsPanel p) { p.Switch("Get exchange rates from frankfurter.dev", Data["on"] == "1", v => Data["on"] = v ? "1" : null); p.Pick("From", Rate.Codes, Array.IndexOf(Rate.Codes, From), i => Data["from"] = Rate.Codes[i]); p.Pick("To", Rate.Codes, Array.IndexOf(Rate.Codes, To), i => Data["to"] = Rate.Codes[i]); p.Note("Only the two currency codes are sent, never the amount. Reference rates from central banks, updated on working days; not for trading."); return true; }
    }
}
