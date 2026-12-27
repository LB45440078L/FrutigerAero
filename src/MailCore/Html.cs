using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using MimeKit;
using MimeKit.Text;

namespace FrutigerAero.Mail
{
    /// <summary>A message made ready for showing: clean HTML, its pictures, its attachments, and whether something on the internet was left out.</summary>
    public sealed class Page
    {
        /// <summary>The address under which the viewer finds the page. It belongs to nobody and never leaves this computer.</summary>
        public const string Host = "https://mail.aero.invalid/";
        public string Html, Text; public int Remote; public readonly List<MimeEntity> Parts = new List<MimeEntity>(); public readonly List<MimeEntity> Files = new List<MimeEntity>();

        /// <summary>The second lock on the door, next to the filter: whatever is left in a message may run nothing, send nothing and load nothing that is not allowed here.</summary>
        public static string Policy(bool pictures) => "default-src 'none'; style-src 'unsafe-inline'; font-src data:; img-src " + Host + " data:" + (pictures ? " https: http:" : "") + "; form-action 'none'; base-uri 'none'; frame-src 'none'; object-src 'none'; script-src 'none'";

        public static Page Of(MimeMessage m, bool plain = false)
        {
            var p = new Page(); foreach (var x in m.BodyParts) p.Parts.Add(x); string html = plain ? null : m.HtmlBody, text = null; try { text = m.TextBody; } catch (FormatException) { }
            if (string.IsNullOrEmpty(html) && !string.IsNullOrEmpty(m.HtmlBody) && string.IsNullOrWhiteSpace(text)) text = ToText(m.HtmlBody);
            p.Html = Frame(string.IsNullOrEmpty(html) ? FromText(text ?? "") : p.Clean(html), string.IsNullOrEmpty(html)); p.Text = !string.IsNullOrWhiteSpace(text) ? text : ToText(m.HtmlBody ?? "");
            var used = new HashSet<MimeEntity>(p._used); foreach (var a in m.BodyParts.Where(x => x.IsAttachment || !(x is TextPart) && !used.Contains(x) && !(x is Multipart))) if (!used.Contains(a) && !p.Files.Contains(a)) p.Files.Add(a); return p;
        }
        readonly List<MimeEntity> _used = new List<MimeEntity>();
        static readonly HashSet<string> Away = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "script", "iframe", "frame", "frameset", "object", "embed", "applet", "link", "meta", "base", "form", "input", "button", "select", "textarea", "option", "svg", "math", "audio", "video", "source", "track", "portal", "noscript", "template", "xml", "title" }, Whole = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "script", "iframe", "object", "applet", "svg", "math", "noscript", "template", "select", "textarea", "xml", "title", "audio", "video" };

        public string Clean(string html)
        {
            var o = new StringWriter(); new HtmlToHtml { HtmlTagCallback = Tag, FilterComments = true }.Convert(new StringReader(html ?? ""), o); return Css(o.ToString());
        }
        void Tag(HtmlTagContext c, HtmlWriter w)
        {
            if (Away.Contains(c.TagName)) { c.DeleteTag = true; c.DeleteEndTag = true; if (Whole.Contains(c.TagName) && !c.IsEmptyElementTag) c.SuppressInnerContent = true; return; }
            if (c.IsEndTag) { c.WriteTag(w, false); return; } bool body = c.TagId == HtmlTagId.Html || c.TagId == HtmlTagId.Head || c.TagId == HtmlTagId.Body; if (body && c.TagId != HtmlTagId.Body) { c.DeleteTag = c.DeleteEndTag = true; return; }
            if (body) { c.DeleteTag = c.DeleteEndTag = true; w.WriteStartTag(HtmlTagId.Div); foreach (var a in c.Attributes) if (Is(a, "style") || Is(a, "class")) w.WriteAttribute(a.Name, a.Value ?? ""); else if (Is(a, "bgcolor") && Regex.IsMatch(a.Value ?? "", "^#?[A-Za-z0-9]{3,20}$")) w.WriteAttribute("style", "background-color:" + a.Value); w.WriteEndTag(HtmlTagId.Div); return; } // the page has a body of its own
            c.WriteTag(w, false); foreach (var a in c.Attributes)
            {
                var n = a.Name.ToLowerInvariant(); var v = a.Value ?? ""; if (n.StartsWith("on", StringComparison.Ordinal) || n == "srcset" || n == "ping" || n == "formaction" || n == "action" || n == "srcdoc" || n == "target" || n == "id" && v.Length > 200) continue;
                if (n == "href") { if (c.TagId == HtmlTagId.A || c.TagId == HtmlTagId.Area) { var l = Link(v); if (l != null) { w.WriteAttribute("href", l); if (!l.StartsWith("#", StringComparison.Ordinal)) w.WriteAttribute("title", Uri.UnescapeDataString(Shown(l))); } } continue; }
                if (n == "src" || n == "background" || n == "poster" || n == "lowsrc") { var s = Source(v); if (s != null) w.WriteAttribute(n, s); continue; } if (n == "xlink:href" || n == "data" || n == "cite" || n == "longdesc") continue; w.WriteAttribute(a.Name, v);
            }
        }
        static bool Is(HtmlAttribute a, string n) => a.Name.Equals(n, StringComparison.OrdinalIgnoreCase);
        /// <summary>Links lead to the web or to a new message; nothing else can be clicked.</summary>
        public static string Link(string v) { v = (v ?? "").Trim(); if (v.StartsWith("#", StringComparison.Ordinal)) return v; if (v.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) v = "http://" + v; return Uri.TryCreate(v, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http" || u.Scheme == "mailto") ? u.AbsoluteUri : null; }
        static string Shown(string l) => l.Length > 300 ? l.Substring(0, 300) + "..." : l;
        string Source(string v)
        {
            v = (v ?? "").Trim(); if (v.StartsWith("cid:", StringComparison.OrdinalIgnoreCase)) { var id = Uri.UnescapeDataString(v.Substring(4)).Trim('<', '>'); int i = Parts.FindIndex(p => p.ContentId != null && p.ContentId.Trim('<', '>').Equals(id, StringComparison.OrdinalIgnoreCase)); if (i < 0) return null; if (Parts[i] is MimePart m && m.ContentType.IsMimeType("image", "*") && !_used.Contains(m)) _used.Add(m); return Host + "part/" + i; }
            if (Regex.IsMatch(v, @"^data:image/(png|jpe?g|gif|webp|bmp);", RegexOptions.IgnoreCase)) return v; if (v.StartsWith("//", StringComparison.Ordinal)) v = "https:" + v; if (!Uri.TryCreate(v, UriKind.Absolute, out var u) || u.Scheme != "http" && u.Scheme != "https") return null; Remote++; return u.AbsoluteUri;
        }
        static readonly Regex Url = new Regex(@"url\(\s*(['""]?)(.*?)\1\s*\)", RegexOptions.IgnoreCase | RegexOptions.Singleline);
        /// <summary>Counts pictures that style sheets would load, and takes out what they could use to load more. The policy blocks them anyway.</summary>
        string Css(string html) { html = Regex.Replace(html, @"@import[^;<]*;?", "", RegexOptions.IgnoreCase); foreach (Match m in Url.Matches(html)) if (Regex.IsMatch(m.Groups[2].Value.Trim(), "^(https?:)?//", RegexOptions.IgnoreCase)) Remote++; return html; }

        static string FromText(string t) { var o = new StringWriter(); new TextToHtml { OutputHtmlFragment = true }.Convert(new StringReader(t.Length > 2000000 ? t.Substring(0, 2000000) : t), o); return Regex.Replace(o.ToString(), "<a href=\"([^\"]*)\"", m => Link(WebUtility.HtmlDecode(m.Groups[1].Value)) is string l ? "<a href=\"" + WebUtility.HtmlEncode(l) + "\"" : "<a"); }
        /// <summary>The page around a message. Text without a design of its own gets the type of the theme; the ground is always white, because senders count on that.</summary>
        static string Frame(string inner, bool text) => "<!doctype html><html><head><meta charset=\"utf-8\"><style>html{background:#fff;color:#14263a;font:" + (text ? "14px/1.5" : "14.5px/1.4") + " 'Segoe UI Variable Text','Segoe UI',sans-serif}body{margin:14px 18px 24px;overflow-wrap:break-word}img{max-width:100%}a{color:#005cb8}blockquote{margin:6px 0 6px 4px;padding-left:10px;border-left:2px solid #9ccbe6}::selection{background:#3399ff;color:#fff}::-webkit-scrollbar{width:17px;height:17px}::-webkit-scrollbar-track{background:linear-gradient(90deg,#e3e8ec,#f2f5f7 30%,#f6f8fa)}::-webkit-scrollbar-thumb{border:1px solid #979fa8;border-radius:3px;background:linear-gradient(90deg,#f8fafb,#e8edf1 49%,#cfd9e0 50%,#dce5ea)}::-webkit-scrollbar-thumb:hover{border-color:#3c7fb1;background:linear-gradient(90deg,#e9f8ff,#cdeefc 49%,#9fdbf6 50%,#bde8fa)}::-webkit-scrollbar-corner{background:#f2f5f7}</style></head><body>" + inner + "</body></html>";

        public static string ToText(string html)
        {
            var h = Regex.Replace(html ?? "", @"<(script|style|head|title)\b.*?</\1\s*>", "", RegexOptions.IgnoreCase | RegexOptions.Singleline); h = Regex.Replace(h, @"<!--.*?-->", "", RegexOptions.Singleline); h = Regex.Replace(h, @"\s+", " "); h = Regex.Replace(h, @"<li\b[^>]*>", "\n- ", RegexOptions.IgnoreCase); h = Regex.Replace(h, @"<br\s*/?>|</?(p|div|tr|h[1-6]|ul|ol|table|blockquote)\b[^>]*>", "\n", RegexOptions.IgnoreCase); h = Regex.Replace(h, @"</td>", " ", RegexOptions.IgnoreCase);
            h = WebUtility.HtmlDecode(Regex.Replace(h, "<[^>]*>", "")).Replace('\u00A0', ' '); h = Regex.Replace(h, @"[ \t]*\n[ \t]*", "\n"); return Regex.Replace(h, @"\n{3,}", "\n\n").Trim();
        }
        /// <summary>The inner part of the page, to quote it in an answer.</summary>
        public string Inner { get { int a = Html.IndexOf("<body>", StringComparison.Ordinal) + 6, b = Html.LastIndexOf("</body>", StringComparison.Ordinal); return Html.Substring(a, b - a); } }
    }

    /// <summary>Puts a message together.</summary>
    public sealed class Draft
    {
        public string To = "", Cc = "", Bcc = "", Subject = "", Html = "", Text = "", ReplyTo; public List<string> References = new List<string>(); public List<string> Files = new List<string>(); public List<MimeEntity> Carried = new List<MimeEntity>(); public Head Answers; public string AnswersFolder, AnswersAccount; public bool Important;
        /// <summary>The original below an answer: shown to the user, sent along unless they take it out.</summary>
        public string Quote, QuoteText; public List<MimePart> QuotePictures = new List<MimePart>(), Pictures = new List<MimePart>();

        /// <summary>Reads addresses the way people write them: separated by commas, semicolons or lines, with or without names. The second list holds what is not an address.</summary>
        public static List<MailboxAddress> Addresses(string text, out List<string> wrong)
        {
            var r = new List<MailboxAddress>(); wrong = new List<string>(); foreach (var piece in Split(text)) { MailboxAddress m = null; var t = piece.Trim(); if (t.Length == 0) continue; int a = t.LastIndexOf('<'); var address = a >= 0 && t.EndsWith(">", StringComparison.Ordinal) ? t.Substring(a + 1, t.Length - a - 2).Trim() : t; var name = a > 0 ? t.Substring(0, a).Trim().Trim('"').Trim() : ""; if (Provider.IsAddress(address)) m = new MailboxAddress(name, address); if (m == null) wrong.Add(t); else if (r.All(x => !x.Address.Equals(m.Address, StringComparison.OrdinalIgnoreCase))) r.Add(m); }
            return r;
        }
        public static IEnumerable<string> Split(string text) { var b = new StringBuilder(); bool quoted = false, angle = false; foreach (var c in text ?? "") { if (c == '"') quoted = !quoted; else if (c == '<' && !quoted) angle = true; else if (c == '>' && !quoted) angle = false; if ((c == ',' || c == ';' || c == '\n' || c == '\r') && !quoted && !angle) { yield return b.ToString(); b.Clear(); } else b.Append(c); } yield return b.ToString(); }
        static string Show(IEnumerable<MailboxAddress> l) => string.Join("; ", l.Select(m => string.IsNullOrWhiteSpace(m.Name) ? m.Address : (m.Name.IndexOfAny(new[] { ',', ';', '<', '"' }) >= 0 ? "\"" + m.Name.Replace("\"", "") + "\"" : m.Name) + " <" + m.Address + ">"));

        public static Draft Answer(MimeMessage m, Page page, Account me, bool all, bool forward)
        {
            var d = new Draft(); var from = m.From.Mailboxes.FirstOrDefault() ?? m.Sender; var subject = m.Subject ?? ""; bool own(MailboxAddress x) => x.Address.Equals(me.Address, StringComparison.OrdinalIgnoreCase);
            if (!forward)
            {
                var to = (m.ReplyTo.Mailboxes.Any() ? m.ReplyTo.Mailboxes : from == null ? new MailboxAddress[0] : new[] { from }).ToList(); if (to.Count > 0 && to.All(own)) to = m.To.Mailboxes.ToList(); // an answer to one's own message goes to its readers
                var cc = all ? m.To.Mailboxes.Concat(m.Cc.Mailboxes).Where(x => !own(x) && to.All(t => !t.Address.Equals(x.Address, StringComparison.OrdinalIgnoreCase))).GroupBy(x => x.Address.ToLowerInvariant()).Select(g => g.First()).ToList() : new List<MailboxAddress>();
                d.To = Show(to); d.Cc = Show(cc); d.ReplyTo = m.MessageId; d.References = m.References.ToList(); if (m.MessageId != null) d.References.Add(m.MessageId);
            }
            else d.Carried.AddRange(page.Files);
            d.Subject = Regex.IsMatch(subject, forward ? @"^\s*(fwd?|i|wg|tr)\s*:" : @"^\s*(re|r|aw|sv|rif)\s*:", RegexOptions.IgnoreCase) ? subject : (forward ? "Fwd: " : "Re: ") + subject; string who = from == null ? "" : string.IsNullOrWhiteSpace(from.Name) ? from.Address : from.Name + " <" + from.Address + ">", when = m.Date.ToLocalTime().ToString("f"); string E(string s) => WebUtility.HtmlEncode(s);
            var lines = new List<string> { "From: " + who, "Sent: " + when, "To: " + Show(m.To.Mailboxes) }; if (m.Cc.Mailboxes.Any()) lines.Add("Cc: " + Show(m.Cc.Mailboxes)); lines.Add("Subject: " + subject);
            var inner = page.Inner; foreach (Match x in Regex.Matches(inner, Regex.Escape(Page.Host) + "part/(\\d+)")) { int i = int.Parse(x.Groups[1].Value); if (i < page.Parts.Count && page.Parts[i] is MimePart p && !d.QuotePictures.Contains(p)) d.QuotePictures.Add(p); }
            inner = Regex.Replace(inner, Regex.Escape(Page.Host) + "part/(\\d+)", x => { int i = int.Parse(x.Groups[1].Value); return i < page.Parts.Count ? "cid:" + page.Parts[i].ContentId.Trim('<', '>') : ""; });
            if (forward) { d.QuoteText = "---- Original message ----\n" + string.Join("\n", lines) + "\n\n" + page.Text; d.Quote = "<hr style=\"border:0;border-top:1px solid #9ccbe6\"><p>" + string.Join("<br>", lines.Select(l => "<b>" + E(l.Substring(0, l.IndexOf(':') + 1)) + "</b>" + E(l.Substring(l.IndexOf(':') + 1)))) + "</p>" + inner; }
            else { var intro = "On " + when + ", " + who + " wrote:"; d.QuoteText = intro + "\n" + string.Join("\n", page.Text.Replace("\r\n", "\n").Split('\n').Select(l => l.StartsWith(">", StringComparison.Ordinal) ? ">" + l : "> " + l)); d.Quote = "<p>" + E(intro) + "</p><blockquote style=\"margin:6px 0 6px 4px;padding-left:10px;border-left:2px solid #9ccbe6\">" + inner + "</blockquote>"; }
            return d;
        }

        /// <summary>A saved draft, opened again.</summary>
        public static Draft From(MimeMessage m) { var p = Page.Of(m); var d = new Draft { To = Show(m.To.Mailboxes), Cc = Show(m.Cc.Mailboxes), Bcc = Show(m.Bcc.Mailboxes), Subject = m.Subject ?? "", Html = m.HtmlBody, Text = p.Text, ReplyTo = m.InReplyTo, References = m.References.ToList(), Important = m.Importance == MessageImportance.High }; d.Carried.AddRange(p.Files); return d; }

        public MimeMessage Build(Account me, bool quote = true)
        {
            var m = new MimeMessage(); m.From.Add(new MailboxAddress(me.Name ?? "", me.Address)); foreach (var x in Addresses(To, out _)) m.To.Add(x); foreach (var x in Addresses(Cc, out _)) m.Cc.Add(x); foreach (var x in Addresses(Bcc, out _)) m.Bcc.Add(x);
            m.Subject = Session.Clean(Subject); m.Date = DateTimeOffset.Now; m.MessageId = MimeKit.Utils.MimeUtils.GenerateMessageId(Provider.Domain(me.Address)); if (ReplyTo != null) m.InReplyTo = ReplyTo; foreach (var r in References.Distinct()) m.References.Add(r); if (Important) { m.Importance = MessageImportance.High; m.Priority = MessagePriority.Urgent; }
            bool q = quote && Quote != null; var b = new BodyBuilder { TextBody = Text + (q ? "\n\n" + QuoteText : ""), HtmlBody = Html == null ? null : "<!doctype html><html><head><meta charset=\"utf-8\"></head><body style=\"font-family:'Segoe UI',sans-serif;font-size:11pt\">" + Html + (q ? "<br>" + Quote : "") + "</body></html>" };
            foreach (var p in Pictures) b.LinkedResources.Add(p); if (q) foreach (var p in QuotePictures) b.LinkedResources.Add(p); foreach (var c in Carried) b.Attachments.Add(c); foreach (var f in Files) b.Attachments.Add(f); m.Body = b.ToMessageBody(); return m;
        }
    }
}
