using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FrutigerAero.Mail;
using MimeKit;
using Page = FrutigerAero.Mail.Page;
using MimeKit.Text;

namespace FrutigerAero.MailApp
{
    /// <summary>Between the text editor and mail: a document becomes HTML that every mail program understands, and HTML becomes a document (for drafts, and for reading where the page viewer of Windows is missing).</summary>
    static class Flow
    {
        public static readonly FontFamily Font = new FontFamily("Segoe UI"); public const double Size = 14.667; /* 11 pt */ public static readonly Brush Ink = Freeze("#14263A");
        static Brush Freeze(string c) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)); b.Freeze(); return b; }
        public static FlowDocument Empty() => new FlowDocument { FontFamily = Font, FontSize = Size, Foreground = Ink, PagePadding = new Thickness(0), TextAlignment = TextAlignment.Left };

        // --- document to HTML -------------------------------------------------------------------------------------------------
        public static string ToHtml(FlowDocument d, List<MimePart> pictures = null) { var b = new StringBuilder(); Blocks(d.Blocks, b, pictures); return b.ToString(); }
        static void Blocks(IEnumerable<Block> l, StringBuilder b, List<MimePart> pics)
        {
            foreach (var x in l) switch (x)
                {
                    case Paragraph p: b.Append("<p style=\"margin:0 0 ").Append(Num(Bottom(p))).Append("px 0").Append(p.TextAlignment == TextAlignment.Center ? ";text-align:center" : p.TextAlignment == TextAlignment.Right ? ";text-align:right" : "").Append(p.Margin.Left > 0 && !double.IsNaN(p.Margin.Left) ? ";margin-left:" + Num(p.Margin.Left) + "px" : "").Append("\">"); if (!Any(p.Inlines)) b.Append("<br>"); else Inlines(p.Inlines, b, pics); b.Append("</p>"); break;
                    case List t: bool num = t.MarkerStyle == TextMarkerStyle.Decimal; b.Append(num ? "<ol>" : "<ul>"); foreach (var i in t.ListItems) { b.Append("<li>"); if (i.Blocks.Count == 1 && i.Blocks.FirstBlock is Paragraph one) Inlines(one.Inlines, b, pics); else Blocks(i.Blocks, b, pics); b.Append("</li>"); } b.Append(num ? "</ol>" : "</ul>"); break;
                    case Table t: b.Append("<table cellpadding=\"4\" style=\"border-collapse:collapse\">"); foreach (var g in t.RowGroups) foreach (var r in g.Rows) { b.Append("<tr>"); foreach (var c in r.Cells) { b.Append("<td style=\"border:1px solid #b0cae2\">"); Blocks(c.Blocks, b, pics); b.Append("</td>"); } b.Append("</tr>"); } b.Append("</table>"); break;
                    case Section s: bool quote = (s.Tag as string) == "quote"; if (quote) b.Append("<blockquote style=\"margin:6px 0 6px 4px;padding-left:10px;border-left:2px solid #9ccbe6\">"); Blocks(s.Blocks, b, pics); if (quote) b.Append("</blockquote>"); break;
                    case BlockUIContainer u: Picture(u.Child, b, pics); break;
                }
        }
        static double Bottom(Paragraph p) => double.IsNaN(p.Margin.Bottom) ? 0 : p.Margin.Bottom; static string Num(double v) => Math.Round(v, 1).ToString(CultureInfo.InvariantCulture);
        static bool Any(InlineCollection l) => l.Any(i => !(i is Run r) || r.Text.Length > 0);
        static void Inlines(InlineCollection l, StringBuilder b, List<MimePart> pics)
        {
            foreach (var x in l) switch (x)
                {
                    case Run r: if (r.Text.Length > 0) { var css = Css(r); var text = Text(r.Text); if (css.Length > 0) b.Append("<span style=\"").Append(css).Append("\">").Append(text).Append("</span>"); else b.Append(text); } break;
                    case LineBreak _: b.Append("<br>"); break;
                    case Hyperlink h: var to = Page.Link(h.NavigateUri?.OriginalString); if (to != null) b.Append("<a href=\"").Append(WebUtility.HtmlEncode(to)).Append("\">"); Inlines(h.Inlines, b, pics); if (to != null) b.Append("</a>"); break;
                    case Span s: Inlines(s.Inlines, b, pics); break;
                    case InlineUIContainer u: Picture(u.Child, b, pics); break;
                }
        }
        /// <summary>Spaces at the edges and in rows survive, which HTML would swallow.</summary>
        static string Text(string t) { t = WebUtility.HtmlEncode(t).Replace("\t", "&nbsp;&nbsp;&nbsp; "); t = Regex.Replace(t, " {2,}", m => string.Concat(Enumerable.Repeat("&nbsp;", m.Length - 1)) + " "); return t.StartsWith(" ", StringComparison.Ordinal) ? "&nbsp;" + t.Substring(1) : t; }
        static string Css(Run r)
        {
            var l = new List<string>(); if (r.FontWeight.ToOpenTypeWeight() >= 600) l.Add("font-weight:bold"); if (r.FontStyle != FontStyles.Normal) l.Add("font-style:italic"); bool under = false, strike = false, link = false; for (DependencyObject o = r; o is Inline i; o = i.Parent) { if (o is Hyperlink) link = true; else foreach (var d in i.TextDecorations) { under |= d.Location == TextDecorationLocation.Underline; strike |= d.Location == TextDecorationLocation.Strikethrough; } } if (under || strike) l.Add("text-decoration:" + (under ? "underline" : "") + (under && strike ? " " : "") + (strike ? "line-through" : ""));
            if (Math.Abs(r.FontSize - Size) > .4) l.Add("font-size:" + Num(r.FontSize * .75) + "pt"); var f = r.FontFamily.Source; if (f != Font.Source && Regex.IsMatch(f, @"^[\w .,\-]+$")) l.Add("font-family:'" + f.Split(',')[0].Trim() + "'"); if (!link && r.Foreground is SolidColorBrush c && c.Color != ((SolidColorBrush)Ink).Color) l.Add("color:" + Hex(c.Color)); if (Back(r) is SolidColorBrush k && k.Color.A > 0) l.Add("background-color:" + Hex(k.Color)); return string.Join(";", l);
        }
        static Brush Back(Inline r) { for (DependencyObject o = r; o is Inline i; o = i.Parent) if (i.Background != null) return i.Background; return null; }
        static string Hex(Color c) => "#" + c.R.ToString("x2") + c.G.ToString("x2") + c.B.ToString("x2");
        static void Picture(UIElement e, StringBuilder b, List<MimePart> pics)
        {
            if (pics == null || !(e is Image i) || !(i.Source is BitmapSource s)) return; var en = new PngBitmapEncoder(); en.Frames.Add(BitmapFrame.Create(s)); var m = new MemoryStream(); en.Save(m); m.Position = 0; var id = Guid.NewGuid().ToString("N") + "@picture"; pics.Add(new MimePart("image", "png") { Content = new MimeContent(m), ContentId = id, FileName = "picture" + (pics.Count + 1) + ".png", ContentTransferEncoding = ContentEncoding.Base64, ContentDisposition = new ContentDisposition(ContentDisposition.Inline) });
            double w = !double.IsNaN(i.Width) ? i.Width : i.ActualWidth > 0 ? i.ActualWidth : s.Width; b.Append("<img src=\"cid:").Append(id).Append("\" width=\"").Append((int)Math.Round(w)).Append("\" alt=\"\">");
        }
        public static string ToText(FlowDocument d) => new TextRange(d.ContentStart, d.ContentEnd).Text.Replace("\r\n", "\n").TrimEnd('\n');

        // --- HTML to document -------------------------------------------------------------------------------------------------
        sealed class Look { public bool Bold, Italic, Under, Strike, Keep; public Brush Color, Back; public double Size = Flow.Size; public FontFamily Font; public Uri Link; public Look Copy() => (Look)MemberwiseClone(); }
        static readonly HashSet<string> Block = new HashSet<string> { "p", "div", "h1", "h2", "h3", "h4", "h5", "h6", "tr", "table", "center", "address", "section", "article", "header", "footer", "pre", "dl", "dt", "dd" }, Skip = new HashSet<string> { "script", "style", "head", "title", "svg", "noscript", "template", "select", "textarea" }, Void = new HashSet<string> { "br", "img", "hr", "meta", "link", "input", "base", "col", "area", "wbr", "source" };
        /// <summary>Reads HTML into a document. Pictures come only from the message itself, through the function given; nothing is loaded from anywhere.</summary>
        public static FlowDocument FromHtml(string html, Func<string, ImageSource> picture = null, FlowDocument into = null)
        {
            var d = into ?? Empty(); d.Blocks.Clear(); var boxes = new Stack<Tuple<string, Action<Block>, List>>(); boxes.Push(Tuple.Create("", (Action<Block>)d.Blocks.Add, (List)null)); var looks = new Stack<Tuple<string, Look>>(); looks.Push(Tuple.Create("", new Look())); Paragraph p = null; TextAlignment align = TextAlignment.Left; double gap = 0; string skip = null; int depth = 0;
            Paragraph P() { if (p == null) { p = new Paragraph { Margin = new Thickness(0, 0, 0, gap), TextAlignment = align }; boxes.Peek().Item2(p); } return p; } void Close() { if (p != null) { while (p.Inlines.LastInline is Run r && string.IsNullOrWhiteSpace(r.Text)) p.Inlines.Remove(r); if (p.Inlines.LastInline is LineBreak b && p.Inlines.Count == 1) p.Inlines.Remove(b); } p = null; }
            var t = new HtmlTokenizer(new StringReader(html ?? "")); while (t.ReadNextToken(out var k))
            {
                if (skip != null) { if (k is HtmlTagToken e && e.Name.Equals(skip, StringComparison.OrdinalIgnoreCase)) { if (!e.IsEndTag) { if (!e.IsEmptyElement) depth++; } else if (--depth == 0) skip = null; } continue; }
                if (k is HtmlDataToken x)
                {
                    var l = looks.Peek().Item2; var s = x.Data; if (l.Keep) { var lines = s.Replace("\r\n", "\n").Split('\n'); for (int i = 0; i < lines.Length; i++) { if (i > 0) P().Inlines.Add(new LineBreak()); if (lines[i].Length > 0) P().Inlines.Add(Styled(lines[i], l)); } continue; }
                    s = Regex.Replace(s, @"[ \t\r\n]+", " "); if (p == null || p.Inlines.Count == 0 || p.Inlines.LastInline is LineBreak || Ends(p.Inlines.LastInline)) s = s.TrimStart(' '); if (s.Length > 0) P().Inlines.Add(Styled(s.Replace('\u00A0', ' '), l)); continue;
                }
                if (!(k is HtmlTagToken g)) continue; var n = g.Name.ToLowerInvariant(); string A(string a) => g.Attributes.FirstOrDefault(y => y.Name.Equals(a, StringComparison.OrdinalIgnoreCase))?.Value;
                if (g.IsEndTag)
                {
                    if (Block.Contains(n)) Close(); else if (n == "li" || n == "ul" || n == "ol" || n == "blockquote") { Close(); if (boxes.Any(b => b.Item1 == n)) while (boxes.Count > 1 && boxes.Pop().Item1 != n) { } } else if ((n == "td" || n == "th") && p != null) P().Inlines.Add(new Run("  "));
                    if (looks.Any(y => y.Item1 == n)) while (looks.Count > 1 && looks.Pop().Item1 != n) { } if (Block.Contains(n)) { align = TextAlignment.Left; gap = 0; } continue;
                }
                if (Skip.Contains(n)) { if (!g.IsEmptyElement) { skip = n; depth = 1; } continue; } if (n == "br") { P().Inlines.Add(new LineBreak()); continue; }
                if (n == "img") { var src = A("src"); var pic = src == null || picture == null ? null : picture(src); if (pic != null) { var i = new Image { Source = pic, Stretch = Stretch.Uniform }; i.Width = Math.Min(640, int.TryParse(A("width"), out var w) && w > 0 ? w : pic.Width); P().Inlines.Add(new InlineUIContainer(i)); } else if (!string.IsNullOrWhiteSpace(A("alt"))) P().Inlines.Add(new Run("[" + A("alt").Trim() + "]") { Foreground = Brushes.Gray }); continue; }
                if (n == "hr") { Close(); var line = new Paragraph { FontSize = 2, Margin = new Thickness(0, 4, 0, 6), BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = Brushes.LightSteelBlue }; boxes.Peek().Item2(line); continue; } if (Void.Contains(n)) continue;
                var look = looks.Peek().Item2.Copy(); var css = Style(A("style"));
                if (Block.Contains(n)) { Close(); align = TextAlignment.Left; gap = n == "p" || n[0] == 'h' && n.Length == 2 ? 10 : 0; if (css.TryGetValue("margin", out var m) && Regex.Match(m, @"^\S+\s+\S+\s+([\d.]+)(px|pt)?") is Match mm && mm.Success) gap = double.Parse(mm.Groups[1].Value, CultureInfo.InvariantCulture); else if (css.TryGetValue("margin", out m) && m.Trim() == "0") gap = 0; var al = (css.TryGetValue("text-align", out var ta) ? ta : A("align"))?.ToLowerInvariant(); if (al == "center" || n == "center") align = TextAlignment.Center; else if (al == "right") align = TextAlignment.Right; if (n[0] == 'h' && n.Length == 2 && char.IsDigit(n[1])) { look.Bold = true; look.Size = Flow.Size * (n[1] == '1' ? 1.7 : n[1] == '2' ? 1.4 : 1.15); } if (n == "pre") { look.Keep = true; look.Font = new FontFamily("Consolas"); } }
                else if (n == "ul" || n == "ol") { Close(); var list = new List { MarkerStyle = n == "ol" ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(30, 0, 0, 0) }; boxes.Peek().Item2(list); boxes.Push(Tuple.Create(n, (Action<Block>)(b => { var i = new ListItem(); i.Blocks.Add(b); list.ListItems.Add(i); }), list)); }
                else if (n == "li") { Close(); if (boxes.Peek().Item1 == "li") boxes.Pop(); if (boxes.Peek().Item3 is List list) { var i = new ListItem(); list.ListItems.Add(i); boxes.Push(Tuple.Create(n, (Action<Block>)i.Blocks.Add, (List)null)); } }
                else if (n == "blockquote") { Close(); var s = new Section { Tag = "quote", BorderBrush = Freeze("#9CCBE6"), BorderThickness = new Thickness(2, 0, 0, 0), Padding = new Thickness(10, 0, 0, 0), Margin = new Thickness(4, 6, 0, 6) }; boxes.Peek().Item2(s); boxes.Push(Tuple.Create(n, (Action<Block>)s.Blocks.Add, (List)null)); }
                else if (n == "b" || n == "strong" || n == "th") look.Bold = true; else if (n == "i" || n == "em") look.Italic = true; else if (n == "u" || n == "ins") look.Under = true; else if (n == "s" || n == "strike" || n == "del") look.Strike = true; else if (n == "code" || n == "tt") look.Font = new FontFamily("Consolas"); else if (n == "small") look.Size *= .85; else if (n == "big") look.Size *= 1.2; else if (n == "a" && Page.Link(A("href")) is string to && !to.StartsWith("#", StringComparison.Ordinal)) look.Link = new Uri(to); else if (n == "font") { look.Color = Colour(A("color")) ?? look.Color; if (Family(A("face")) is FontFamily ff) look.Font = ff; }
                Use(css, look); if (!g.IsEmptyElement) looks.Push(Tuple.Create(n, look));
            }
            Close(); if (d.Blocks.Count == 0) d.Blocks.Add(new Paragraph { Margin = new Thickness(0) }); return d;
        }
        static bool Ends(Inline i) => i is Run r ? r.Text.EndsWith(" ", StringComparison.Ordinal) : i is Span s && s.Inlines.LastInline != null && Ends(s.Inlines.LastInline);
        static Inline Styled(string s, Look l)
        {
            var r = new Run(s); if (l.Bold) r.FontWeight = FontWeights.Bold; if (l.Italic) r.FontStyle = FontStyles.Italic; if (l.Under || l.Strike) { var t = new TextDecorationCollection(); if (l.Under) t.Add(TextDecorations.Underline); if (l.Strike) t.Add(TextDecorations.Strikethrough); r.TextDecorations = t; } if (Math.Abs(l.Size - Size) > .4) r.FontSize = l.Size; if (l.Font != null) r.FontFamily = l.Font; if (l.Color != null) r.Foreground = l.Color; if (l.Back != null) r.Background = l.Back; if (l.Link == null) return r; r.ClearValue(TextElement.ForegroundProperty); return new Hyperlink(r) { NavigateUri = l.Link, ToolTip = l.Link.AbsoluteUri };
        }
        static Dictionary<string, string> Style(string s) { var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); foreach (var x in (s ?? "").Split(';')) { int i = x.IndexOf(':'); if (i > 0) d[x.Substring(0, i).Trim()] = x.Substring(i + 1).Trim(); } return d; }
        static void Use(Dictionary<string, string> css, Look l)
        {
            foreach (var c in css) { var v = c.Value.ToLowerInvariant(); switch (c.Key.ToLowerInvariant()) { case "font-weight": l.Bold = v == "bold" || v == "bolder" || int.TryParse(v, out var w) && w >= 600; break; case "font-style": l.Italic = v == "italic" || v == "oblique"; break; case "text-decoration": case "text-decoration-line": l.Under = v.Contains("underline"); l.Strike = v.Contains("line-through"); break; case "color": l.Color = Colour(v) ?? l.Color; break; case "background-color": case "background": l.Back = Colour(v) ?? l.Back; break; case "font-family": l.Font = Family(c.Value) ?? l.Font; break; case "font-size": var m = Regex.Match(v, @"^([\d.]+)(px|pt)$"); if (m.Success && double.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var z)) l.Size = Math.Max(8, Math.Min(72, m.Groups[2].Value == "pt" ? z / .75 : z)); break; } }
        }
        static FontFamily Family(string v) { var n = (v ?? "").Split(',')[0].Trim(' ', '\'', '"'); return n.Length == 0 || n.Length > 60 || !Regex.IsMatch(n, @"^[\w \-]+$") || n == Font.Source || n.StartsWith("Segoe UI", StringComparison.OrdinalIgnoreCase) ? null : new FontFamily(n); }
        static Brush Colour(string v)
        {
            v = (v ?? "").Trim(); var m = Regex.Match(v, @"^rgba?\(\s*(\d+)\D+(\d+)\D+(\d+)", RegexOptions.IgnoreCase); Color c; if (m.Success) { byte B(int i) => (byte)Math.Min(255, int.Parse(m.Groups[i].Value.PadLeft(1, '0').Substring(0, Math.Min(3, m.Groups[i].Value.Length)))); c = Color.FromRgb(B(1), B(2), B(3)); } else if (Regex.IsMatch(v, @"^(#[0-9a-f]{3}|#[0-9a-f]{6}|[a-z]{3,20})$", RegexOptions.IgnoreCase)) try { c = (Color)ColorConverter.ConvertFromString(v); } catch (FormatException) { return null; } else return null;
            if (c.A == 0) return null; var b = new SolidColorBrush(c); b.Freeze(); return b;
        }
    }
}
