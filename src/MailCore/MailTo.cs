using System;
using System.Collections.Generic;
using System.Net;

namespace FrutigerAero.Mail
{
    /// <summary>Reads a mailto: link. Only what a stranger's web page may fill in is taken: never a file, never a hidden recipient.</summary>
    public static class MailTo
    {
        public static bool Is(string s) => s != null && s.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);
        static string D(string s) { try { return Uri.UnescapeDataString(s); } catch (UriFormatException) { return s; } }
        public static Draft Parse(string link)
        {
            var d = new Draft(); if (!Is(link)) return d; var s = link.Substring(7); int q = s.IndexOf('?'); var to = new List<string>(); var cc = new List<string>(); void Add(List<string> l, string v) { foreach (var x in v.Split(',')) { var a = D(x).Trim(); if (a.Length > 0) l.Add(a); } } Add(to, q < 0 ? s : s.Substring(0, q));
            if (q >= 0) foreach (var p in s.Substring(q + 1).Split('&')) { int e = p.IndexOf('='); if (e < 1) continue; var v = p.Substring(e + 1); switch (D(p.Substring(0, e)).ToLowerInvariant()) { case "to": Add(to, v); break; case "cc": Add(cc, v); break; case "subject": d.Subject = Session.Clean(D(v)); break; case "body": d.Text = D(v).Replace("\r\n", "\n"); if (d.Text.Length > 60000) d.Text = d.Text.Substring(0, 60000); d.Html = WebUtility.HtmlEncode(d.Text).Replace("\n", "<br>"); break; } }
            d.To = string.Join("; ", to); d.Cc = string.Join("; ", cc); return d;
        }
    }
}
