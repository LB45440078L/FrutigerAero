using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero.Ui;
using FrutigerAero.Web;

namespace FrutigerAero.BrowserApp
{
    /// <summary>The page of a new tab. It is part of the program and loads nothing from the internet.</summary>
    sealed class StartPane : ScrollViewer
    {
        readonly PageTab _t; public readonly TextBox Field = new TextBox { Height = 34, FontSize = 15, VerticalContentAlignment = VerticalAlignment.Center }; readonly StackPanel _more = new StackPanel(); public static List<Visit> Sample;
        public StartPane(PageTab t)
        {
            _t = t; VerticalScrollBarVisibility = ScrollBarVisibility.Auto; SetResourceReference(BackgroundProperty, "Photo"); Focusable = false; var s = new StackPanel { MaxWidth = 760, Margin = new Thickness(32, 40, 32, 30) };
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 18) }; head.Children.Add(new Image { Source = Art.Icon(Hub.C.Paths.Icons, t.Secret ? "security" : @"Apps\browser", 128), Width = 72, Height = 72, Margin = new Thickness(0, 0, 18, 0) }); var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; var h = Parts.Text(t.Secret ? "InPrivate" : "Where would you like to go?", "HeadText", 22); h.TextWrapping = TextWrapping.Wrap; Access.SetHeading(h, 1); words.Children.Add(h);
            var line = Parts.Text(t.Secret ? "Pages, searches and cookies of this window are forgotten when it closes. Files that you download and favourites that you add stay. Your employer, school or internet provider can still see which sites you visit." : "Type an address, or words to search for.", "TextSoft", 12.5); line.TextWrapping = TextWrapping.Wrap; line.Margin = new Thickness(0, 4, 0, 0); words.Children.Add(line); head.Children.Add(words); s.Children.Add(head);
            var go = Parts.Button("Go", () => Send(), true); go.MinWidth = 74; go.Margin = new Thickness(8, 0, 0, 0); var row = new DockPanel(); DockPanel.SetDock(go, Dock.Right); row.Children.Add(go); row.Children.Add(Field); AutomationProperties.SetName(Field, "Address or search"); Field.KeyDown += (o, e) => { if (e.Key == Key.Enter) { e.Handled = true; Send(); } }; s.Children.Add(row); s.Children.Add(_more); Content = Access.Sized(s); Fill(); IsVisibleChanged += (o, e) => { if (IsVisible) Field.Text = ""; };
        }
        void Send() { var u = Address.Resolve(Field.Text, Hub.D.Engine); if (u != null) _t.Go(u, !Field.Text.Contains("://")); }
        public void Fill()
        {
            _more.Children.Clear(); void Tiles(string name, IEnumerable<Visit> l)
            {
                var all = l.ToList(); if (all.Count == 0) return; var h = Parts.Text(name, "HeadText", 15); h.Margin = new Thickness(0, 24, 0, 8); Access.SetHeading(h, 2); _more.Children.Add(h); var w = new WrapPanel(); foreach (var v in all)
                {
                    var x = v; var t = Parts.Text(string.IsNullOrWhiteSpace(v.Title) ? Address.Site(v.Url) : v.Title, null, 12.5); t.TextTrimming = TextTrimming.CharacterEllipsis; var u = Parts.Text(Address.Site(v.Url), "TextSoft", 11); u.TextTrimming = TextTrimming.CharacterEllipsis; var d = new DockPanel(); d.Children.Add(Tile(v)); d.Children.Add(new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { t, u } });
                    var b = AeroProgram.Command("", x.Title.Length > 0 ? x.Title : Address.Site(x.Url), () => { if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) _t.W.Add(x.Url, _t.Secret, true); else _t.Go(x.Url); }); b.Content = d; b.Width = 224; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Padding = new Thickness(8, 7, 8, 7); b.Margin = new Thickness(0, 0, 8, 6); b.ToolTip = x.Url; w.Children.Add(b);
                }
                _more.Children.Add(w);
            }
            if (Sample != null) { Tiles("Favourites", Sample.Take(6)); Tiles("Visited often", Sample.Skip(6)); } else { Tiles("Favourites", Hub.All.Take(9).Select(f => new Visit { Url = f.Url, Title = f.Name })); if (!_t.Secret) Tiles("Visited often", Hub.D.Often(9)); }
            var links = new WrapPanel { Margin = new Thickness(0, 26, 0, 0) }; void L(string text, Action a) { var b = Chrome.Link(text, a); b.Margin = new Thickness(0, 0, 24, 6); links.Children.Add(b); }
            if (!_t.Secret) { if (Hub.Closed.Count > 0) L("Reopen the last closed tab", _t.W.Reopen); if (Hub.Last.Count > 0) L("Reopen the last session", _t.W.Session); L("New InPrivate window", () => Program.Window(true)); if (Hub.All.Count == 0 && Sample == null) L("Bring favourites from another browser", _t.W.Import); } _more.Children.Add(links);
        }
        /// <summary>The picture of the site, or its first letter on glass.</summary>
        static UIElement Tile(Visit v)
        {
            var b = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(5), BorderThickness = new Thickness(1), Margin = new Thickness(0, 0, 10, 0) }; b.SetResourceReference(Border.BorderBrushProperty, "BtnLine"); var p = Hub.Picture(v.Url); if (p != null) { b.SetResourceReference(Border.BackgroundProperty, "KeyFace"); b.Child = new Image { Source = p, Width = 20, Height = 20 }; return b; }
            b.SetResourceReference(Border.BackgroundProperty, "Primary"); b.SetResourceReference(Border.BorderBrushProperty, "PrimaryLine"); var s = Address.Site(v.Url); b.Child = new TextBlock { Text = s.Length > 0 ? s.Substring(0, 1).ToUpperInvariant() : "?", Foreground = Brushes.White, FontSize = 17, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }; return b;
        }
    }

    /// <summary>Favourites, history and downloads beside the page.</summary>
    sealed class SidePane : DockPanel
    {
        readonly BrowserWindow _w; readonly StackPanel _list = new StackPanel { Margin = new Thickness(6, 4, 6, 8) }; readonly WrapPanel _heads = new WrapPanel(); readonly TextBox _find = new TextBox(); readonly Border _search; public string Now; readonly DispatcherTimer _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        public SidePane(BrowserWindow w)
        {
            _w = w; Width = 292; this.SetResourceReference(BackgroundProperty, "Page"); var top = new DockPanel { Margin = new Thickness(4, 3, 4, 3) }; var x = Chrome.Small("M1,1 L8,8 M8,1 L1,8", "Close", () => _w.Pane(null)); var cross = (System.Windows.Shapes.Path)x.Content; cross.StrokeThickness = 1.6; cross.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "Text"); SetDock(x, Dock.Right); top.Children.Add(x); top.Children.Add(_heads);
            foreach (var n in new[] { "Favourites", "History", "Downloads" }) { var name = n; var b = AeroProgram.Command<RadioButton>(n, n, null); b.GroupName = "pane" + GetHashCode(); b.Tag = n; b.Checked += (s, e) => { if (Now != name) Show(name); }; _heads.Children.Add(b); } var bar = AeroProgram.CommandBar(); bar.Child = top; SetDock(bar, Dock.Top); Children.Add(bar);
            _search = new Border { Child = Parts.SearchBox(_find, "Search", Hub.C.Paths), Margin = new Thickness(8, 8, 8, 2) }; SetDock(_search, Dock.Top); Children.Add(_search); _find.TextChanged += (s, e) => Fill(); Children.Add(new ScrollViewer { Content = _list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false }); Hub.FavouritesChanged += Fill; Hub.Loads.CollectionChanged += (s, e) => { if (Now == "Downloads") Fill(); }; _tick.Tick += (s, e) => { if (Now == "Downloads" && IsVisible && Hub.Loads.Any(l => l.Running)) Fill(); }; _tick.Start(); w.Closed += (s, e) => { _tick.Stop(); Hub.FavouritesChanged -= Fill; };
        }
        public void Show(string what) { Now = what; foreach (RadioButton b in _heads.Children) b.IsChecked = (string)b.Tag == what; _search.Visibility = what == "Downloads" ? Visibility.Collapsed : Visibility.Visible; if (_find.Text.Length > 0) _find.Text = ""; else Fill(); }
        void Head(string t) { var h = Parts.Text(t, "Heading", 12, FontWeights.SemiBold); h.Margin = new Thickness(6, 9, 6, 2); Access.SetHeading(h, 2); _list.Children.Add(h); }
        void Say(string t) { var h = Parts.Text(t, "TextSoft"); h.TextWrapping = TextWrapping.Wrap; h.Margin = new Thickness(6, 8, 6, 8); _list.Children.Add(h); }
        Button Line(string title, string url, ImageSource p, Action<ContextMenu> more)
        {
            var t = Parts.Text(title); t.TextTrimming = TextTrimming.CharacterEllipsis; t.VerticalAlignment = VerticalAlignment.Center; var d = new DockPanel(); d.Children.Add(new Image { Source = p ?? Hub.Globe, Width = 16, Height = 16, Margin = new Thickness(0, 0, 8, 0) }); d.Children.Add(t); var b = AeroProgram.Command("", title, () => { if ((Keyboard.Modifiers & ModifierKeys.Control) != 0) _w.Add(url, _w.Secret, true); else _w.Go(url); }); b.Content = d; b.HorizontalContentAlignment = HorizontalAlignment.Stretch; b.Padding = new Thickness(6, 4, 6, 4); b.ToolTip = title + "\n" + url;
            var m = new ContextMenu(); Parts.Item(m, "Open", () => _w.Go(url)); Parts.Item(m, "Open in a new tab", () => _w.Add(url, _w.Secret, true)); Parts.Item(m, "Open InPrivate", () => Program.Window(true).Go(url)); m.Items.Add(new Separator()); more(m); b.ContextMenu = m; _list.Children.Add(b); return b;
        }
        public void Fill()
        {
            if (Now == null) return; _list.Children.Clear(); var q = _find.Text.Trim(); bool Fits(string a, string b) => q.Length == 0 || a.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0 || b.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0;
            if (Now == "Favourites")
            {
                var l = Hub.All.Where(f => Fits(f.Name, f.Url)).ToList(); if (Hub.All.Count == 0) { Say("Add the page you are reading with the star, or with Ctrl+D."); var b = Chrome.Link("Bring favourites from another browser", _w.Import); b.Margin = new Thickness(6); _list.Children.Add(b); }
                foreach (var g in l.GroupBy(f => f.Folder).OrderBy(g => g.Key, StringComparer.CurrentCultureIgnoreCase)) { if (g.Key.Length > 0) Head(g.Key.Replace("\\", " \u203a ")); foreach (var f in g) { var x = f; Line(f.Name, f.Url, Hub.Picture(f.Url), m => { Parts.Item(m, "Change...", () => _w.Edit(x)); Parts.Item(m, "Remove", () => { try { Hub.F.Remove(x); } catch (IOException) { } Hub.Refresh(); }); }); } }
            }
            else if (Now == "History")
            {
                if (_w.Secret) Say("Pages of this InPrivate window are not kept."); var today = DateTime.Today; string When(DateTime t) => t >= today ? "Today" : t >= today.AddDays(-1) ? "Yesterday" : t >= today.AddDays(-7) ? "Last seven days" : t >= today.AddDays(-30) ? "Last thirty days" : "Older"; var l = Hub.D.Visits.Where(v => Fits(v.Title, v.Url)).Take(300).ToList(); if (l.Count == 0) Say(q.Length > 0 ? "Nothing found." : "Nothing here yet.");
                foreach (var g in l.GroupBy(v => When(v.Last))) { Head(g.Key); foreach (var v in g) { var x = v; Line(string.IsNullOrWhiteSpace(v.Title) ? Address.Site(v.Url) : v.Title, v.Url, Hub.Picture(v.Url), m => Parts.Item(m, "Remove from the history", () => { Hub.D.Forget(x); Hub.Later(); Fill(); })); } } if (Hub.D.Visits.Count > 0) { var b = Chrome.Link("Delete browsing history...", _w.Clear); b.Margin = new Thickness(6, 12, 6, 4); _list.Children.Add(b); }
            }
            else
            {
                if (Hub.Loads.Count == 0) Say("Files that you download appear here until the browser is closed."); foreach (var l in Hub.Loads)
                {
                    var x = l; var s = new StackPanel { Margin = new Thickness(6, 8, 6, 4) }; var d = new DockPanel(); d.Children.Add(new Image { Source = ShellImage.ForType(Path.GetExtension(l.Name), false), Width = 16, Height = 16, Margin = new Thickness(0, 0, 8, 0) }); var t = Parts.Text(l.Name, null, 12.5, FontWeights.SemiBold); t.TextTrimming = TextTrimming.CharacterEllipsis; t.ToolTip = l.Name; d.Children.Add(t); s.Children.Add(d); if (l.Running) { var p = new ProgressBar { Height = 12, Margin = new Thickness(0, 5, 0, 3), Maximum = 1, Value = l.Part, IsIndeterminate = l.Op.TotalBytesToReceive == null }; AutomationProperties.SetName(p, l.Name); s.Children.Add(p); }
                    var st = Parts.Text(l.State, "TextSoft", 11.5); st.TextWrapping = TextWrapping.Wrap; s.Children.Add(st); var r = new WrapPanel { Margin = new Thickness(0, 3, 0, 0) }; void L(string n, Action a) { var b = Chrome.Link(n, a); b.Margin = new Thickness(0, 0, 14, 0); AutomationProperties.SetName(b, n + ", " + x.Name); r.Children.Add(b); } if (l.Running) L("Cancel", () => { x.Op.Cancel(); Fill(); }); else if (l.Done) { L("Open", () => _w.Run(x.File)); L("Open folder", () => _w.Reveal(x.File)); } if (!l.Running) L("Remove from list", () => Hub.Loads.Remove(x)); s.Children.Add(r); _list.Children.Add(s);
                }
            }
        }
    }

    /// <summary>All open tabs as small pictures.</summary>
    sealed class QuickTabs : ScrollViewer
    {
        public QuickTabs(BrowserWindow w, IReadOnlyList<PageTab> tabs, PageTab now)
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto; SetResourceReference(BackgroundProperty, "Desk"); Focusable = false; var p = new WrapPanel { Margin = new Thickness(22), HorizontalAlignment = HorizontalAlignment.Center }; foreach (var t in tabs)
            {
                var x = t; var pic = new Border { Height = 146, Margin = new Thickness(0, 6, 0, 0), BorderThickness = new Thickness(1), ClipToBounds = true }; pic.SetResourceReference(Border.BorderBrushProperty, "Line"); pic.SetResourceReference(Border.BackgroundProperty, "Page"); if (t.Thumb != null && !t.OnStart) pic.Child = new Image { Source = t.Thumb, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top }; else pic.Child = new Image { Source = t.Picture ?? Art.Icon(Hub.C.Paths.Icons, @"Apps\browser", 64), Width = 48, Height = 48 };
                var name = Parts.Text(t.Title, null, 12.5, t == now ? FontWeights.SemiBold : FontWeights.Normal); name.TextTrimming = TextTrimming.CharacterEllipsis; name.VerticalAlignment = VerticalAlignment.Center; var head = new DockPanel(); head.Children.Add(new Image { Source = t.Picture ?? Hub.Globe, Width = 16, Height = 16, Margin = new Thickness(0, 0, 7, 0) }); head.Children.Add(name); var s = new DockPanel(); DockPanel.SetDock(head, Dock.Top); s.Children.Add(head); s.Children.Add(pic);
                var b = new RadioButton { Style = Parts.Style("Card"), GroupName = "quick", IsChecked = t == now, Width = 236, Content = s, Margin = new Thickness(8), ToolTip = t.Title }; AutomationProperties.SetName(b, t.Title); b.Click += (o, e) => w.Show(x); b.KeyDown += (o, e) => { if (e.Key == Key.Enter) { e.Handled = true; w.Show(x); } }; if (t == now) b.Loaded += (o, e) => b.Focus(); p.Children.Add(b);
            }
            Content = Access.Sized(p);
        }
    }

    /// <summary>Links side by side. One that does not fit whole is left out; the side pane has them all.</summary>
    sealed class LinkRow : Panel
    {
        protected override Size MeasureOverride(Size s) { double w = 0, h = 0; foreach (UIElement c in InternalChildren) { c.Measure(new Size(double.PositiveInfinity, s.Height)); w += c.DesiredSize.Width; h = Math.Max(h, c.DesiredSize.Height); } return new Size(Math.Min(w, s.Width), h); }
        protected override Size ArrangeOverride(Size s) { double x = 0; bool full = false; foreach (UIElement c in InternalChildren) { var w = c.DesiredSize.Width; full |= x + w > s.Width + .5; c.Arrange(full ? new Rect(0, 0, 0, 0) : new Rect(x, 0, w, s.Height)); c.Opacity = full ? 0 : 1; c.IsEnabled = !full; x += w; } return s; }
    }

    /// <summary>Tabs side by side. They become narrower together, as in every browser, and keep a readable width.</summary>
    sealed class TabRow : Panel
    {
        public double Most = 210, Least = 46; double Wide(double all) => InternalChildren.Count == 0 ? 0 : Math.Max(Least, Math.Min(Most, all / InternalChildren.Count));
        protected override Size MeasureOverride(Size s) { double all = double.IsInfinity(s.Width) ? Most * InternalChildren.Count : s.Width, w = Wide(all), h = 0; foreach (UIElement c in InternalChildren) { c.Measure(new Size(w, s.Height)); h = Math.Max(h, c.DesiredSize.Height); } return new Size(Math.Min(all, w * InternalChildren.Count), h); }
        protected override Size ArrangeOverride(Size s) { double w = Wide(s.Width), x = 0; foreach (UIElement c in InternalChildren) { c.Arrange(new Rect(x, 0, w, s.Height)); x += w; } return s; }
    }
}
