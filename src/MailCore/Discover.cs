using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace FrutigerAero.Mail
{
    /// <summary>
    /// Finds out which service keeps the mail of a domain, so that nobody has to know it. Only the domain is asked for, in the DNS that Windows uses anyway:
    /// first who receives its mail, then the servers its owner has published (RFC 6186).
    /// </summary>
    public static class Discover
    {
        public sealed class Found { public Provider Provider; public string Imap, Smtp; public int ImapPort = 993, SmtpPort = 465; public Secure SmtpSecure; }
        internal struct Record { public string Name; public int Order, Port; }
        const ushort CName = 5, Mx = 15, Srv = 33;
        [DllImport("dnsapi.dll", CharSet = CharSet.Unicode)] static extern int DnsQuery_W(string name, ushort type, uint options, IntPtr extra, out IntPtr records, IntPtr reserved);
        [DllImport("dnsapi.dll")] static extern void DnsFree(IntPtr p, int type);

        static List<Record> Ask(string name, ushort type)
        {
            var l = new List<Record>(); if (DnsQuery_W(name, type, 0, IntPtr.Zero, out var first, IntPtr.Zero) != 0) return l;
            try
            {
                int data = IntPtr.Size * 2 + 16; for (var p = first; p != IntPtr.Zero; p = Marshal.ReadIntPtr(p)) { if ((ushort)Marshal.ReadInt16(p, IntPtr.Size * 2) != type) continue; var target = Marshal.PtrToStringUni(Marshal.ReadIntPtr(p, data)); if (string.IsNullOrEmpty(target) || target == ".") continue; int after = data + IntPtr.Size; l.Add(new Record { Name = target.TrimEnd('.').ToLowerInvariant(), Order = type == CName ? 0 : (ushort)Marshal.ReadInt16(p, after), Port = type == Srv ? (ushort)Marshal.ReadInt16(p, after + 4) : 0 }); }
            }
            finally { DnsFree(first, 1); }
            return l.OrderBy(r => r.Order).ToList();
        }
        static bool In(string host, string domain) => host == domain || host.EndsWith("." + domain, StringComparison.Ordinal);
        /// <summary>The service behind a mail server name, or null.</summary>
        public static Provider ByServer(string host)
        {
            host = (host ?? "").TrimEnd('.').ToLowerInvariant(); string id = In(host, "mail.protection.outlook.com") || In(host, "mx.microsoft") || host == "autodiscover.outlook.com" ? "outlook" : In(host, "google.com") || In(host, "googlemail.com") ? "gmail" : In(host, "mail.icloud.com") ? "icloud" : In(host, "yahoodns.net") ? "yahoo" : null; return id == null ? null : Provider.Of(id);
        }
        /// <summary>DNS answers are not protected against forgery. A server is therefore only taken when it belongs to the domain itself; its certificate is checked later.</summary>
        internal static Found FromServers(string domain, IList<Record> imap, IList<Record> tls, IList<Record> start)
        {
            bool Own(Record r) => r.Port > 0 && In(r.Name, domain); var i = imap.Where(Own).ToList(); if (i.Count == 0) return null; var s = tls.Where(Own).ToList(); bool first = s.Count > 0; if (!first) s = start.Where(Own).ToList(); if (s.Count == 0) return null;
            return new Found { Provider = Provider.Of("other"), Imap = i[0].Name, ImapPort = i[0].Port, Smtp = s[0].Name, SmtpPort = s[0].Port, SmtpSecure = first ? Secure.Tls : Secure.StartTls };
        }
        static readonly System.Text.RegularExpressions.Regex Good = new System.Text.RegularExpressions.Regex(@"^[a-z0-9]([a-z0-9.-]{0,250})\.[a-z0-9-]{2,}$");
        /// <summary>Null when nothing is known; then the usual names are tried.</summary>
        public static async Task<Found> Look(string address, int milliseconds = 5000)
        {
            var known = Provider.ForAddress(address); if (known != null) return new Found { Provider = known }; var d = Provider.Domain(address); try { d = new System.Globalization.IdnMapping().GetAscii(d); } catch (ArgumentException) { return null; } if (!Good.IsMatch(d)) return null;
            var work = Task.Run(() => { var p = Ask(d, Mx).Select(r => ByServer(r.Name)).FirstOrDefault(x => x != null) ?? Ask("autodiscover." + d, CName).Select(r => ByServer(r.Name)).FirstOrDefault(x => x != null); return p != null ? new Found { Provider = p } : FromServers(d, Ask("_imaps._tcp." + d, Srv), Ask("_submissions._tcp." + d, Srv), Ask("_submission._tcp." + d, Srv)); });
            return await Task.WhenAny(work, Task.Delay(milliseconds)) == work ? await work : null;
        }
    }
}
