using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero.Mail;
using FrutigerAero.Ui;

namespace FrutigerAero.MailApp
{
    /// <summary>An invented mailbox for the pictures in the documentation. It lives in a temporary folder and never connects to anything.</summary>
    static class Samples
    {
        static void Settle() => Application.Current.Dispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
        static void Wait(Func<bool> done) { var end = DateTime.UtcNow.AddSeconds(5); while (!done() && DateTime.UtcNow < end) { Settle(); System.Threading.Thread.Sleep(20); } Settle(); }
        public static void Pictures(AeroContext c, string folder)
        {
            var temp = Path.Combine(Path.GetTempPath(), "aeromail-pictures-" + Guid.NewGuid().ToString("N")); try
            {
                var h = new Hub(c, temp) { Offline = true }; var none = new MailWindow(h) { Width = 900, Height = 600 }; AeroProgram.Shot(none, c, @"Apps\mail", Path.Combine(folder, "mail-welcome.png")); none.Close(); Fill(h); h.Start(); foreach (var b in h.Boxes) { b.Ready = true; b.Last = DateTime.Today.AddHours(10.5); }
                foreach (var below in new[] { false, true }) { h.Set.Below = below; h.Set.ListHeight = 210; var w = new MailWindow(h) { Width = 1080, Height = 660 }; w.Choose(1); Wait(() => w.Ready); AeroProgram.Shot(w, c, @"Apps\mail", Path.Combine(folder, below ? "mail-below.png" : "mail.png")); w.Close(); }
                var d = new Draft { To = "Marta Keller <marta@example.org>", Subject = "Re: Lake house, the photos are here", Html = "<p>Hi Marta,</p><p>they are <b>wonderful</b>, thank you! My favourites:</p><ul><li>the jetty in the morning</li><li>Leo and the <span style=\"color:#005CB8\">blue boat</span></li></ul><p>See you on Saturday,<br>Sam</p>" }; var cw = new ComposeWindow(h, d, h.Boxes[0], null, 0) { Width = 760, Height = 560 }; AeroProgram.Shot(cw, c, @"Apps\mail", Path.Combine(folder, "mail-compose.png")); 
                foreach (var p in new[] { "gmail", "outlook" }) { var a = new AccountWindow(h, null, Provider.Of(p)) { Height = p == "gmail" ? 440 : 400 }; AeroProgram.Shot(a, c, @"Apps\mail", Path.Combine(folder, "mail-" + p + ".png")); } var o = new OptionsWindow(h, "Accounts"); AeroProgram.Shot(o, c, @"Apps\mail", Path.Combine(folder, "mail-options.png"));
                var n = new Notice(h, h.Boxes[0], h.Boxes[0].Inbox.Heads.Take(1).ToList(), x => { }); var face = (FrameworkElement)n.Content; n.Content = null; AeroApp.Render(face, 350, 112, Path.Combine(folder, "mail-notice.png"), new LinearGradientBrush(Color.FromRgb(150, 208, 232), Color.FromRgb(90, 160, 90), 90)); h.Stop();
            }
            finally { try { Directory.Delete(temp, true); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } }
        }
        static void Fill(Hub h)
        {
            var a = Account.New(Provider.Of("gmail"), "sam@example.org", "Sam Rivers"); var b = Account.New(Provider.Of("other"), "sam.rivers@example.com", "Sam Rivers"); h.Set.Accounts.Add(a); h.Set.Accounts.Add(b); h.Set.Accounts.Add(new Account { Id = "sampleweb", Provider = "outlook", Address = "sam@example.net", Name = "Sam Rivers", Web = true }); uint n = 0; var t = DateTime.Today;
            var inbox = new Folder { Path = "INBOX", Name = "INBOX", Role = Role.Inbox, Validity = 1 }; void Add(string from, string address, string subject, string preview, DateTime when, bool seen, bool files = false, bool flag = false, bool answered = false) => inbox.Heads.Add(new Head { Uid = ++n, From = from, Address = address, To = "Sam Rivers", Subject = subject, Preview = preview, Ticks = when.ToUniversalTime().Ticks, Seen = seen, Files = files, Flagged = flag, Answered = answered });
            Add("Aurora Rail", "tickets@rail.example", "Your ticket for Saturday", "Coach 7, seat 42, window. Departure 8:42 from platform 3.", t.AddHours(10.2), false, true); Add("Marta Keller", "marta@example.org", "Lake house, the photos are here", "Hello Sam, here are the pictures of our weekend at the lake.", t.AddHours(9.1), true, true, true); Add("Leo Brandt", "leo@example.org", "Dinner on Thursday?", "I found a small place by the river. Shall I book a table?", t.AddDays(-1).AddHours(19.4), true, answered: true); Add("City Library", "info@library.example", "Two books are due next week", "You can renew them until Friday.", t.AddDays(-1).AddHours(11), true); Add("Botanical Garden", "news@garden.example", "The orchids are in bloom", "Open until eight in the evening, all week.", t.AddDays(-3).AddHours(15), false); Add("Nina Park", "nina@example.org", "Notes from the workshop", "The slides and my notes, as promised.", t.AddDays(-4).AddHours(12), true, true); Add("Weather Station", "daily@weather.example", "Clear skies ahead", "Sunny, light wind from the west.", t.AddDays(-12).AddHours(7), true);
            inbox.Unread = 2; inbox.Total = inbox.Heads.Count; Folder F(string p, Role r, int unread = 0, int total = 0, int depth = 0) => new Folder { Path = p, Name = p.Split('/').Last(), Role = r, Unread = unread, Total = total, Depth = depth, Validity = 1 }; h.Store.SaveFolders(a, new[] { inbox, F("Drafts", Role.Drafts, 0, 1), F("Sent", Role.Sent, 0, 40), F("Archive", Role.Archive), F("Junk", Role.Junk, 3, 3), F("Trash", Role.Trash), F("Family", Role.Normal), F("Travel", Role.Normal, 1, 12), F("Travel/Lake", Role.Normal, 0, 4, 1) }); h.Store.SaveList(a, inbox); h.Store.SaveFolders(b, new[] { F("INBOX", Role.Inbox, 0, 18), F("Drafts", Role.Drafts), F("Sent", Role.Sent), F("Trash", Role.Trash) });
            var m = new Draft { Subject = "Lake house, the photos are here", To = "Sam Rivers <sam@example.org>", Html = "<p>Hello Sam,</p><p>here are the pictures of our weekend at the lake. The water was so clear that you can see the stones on the ground.</p><p><b>The next dates:</b></p><ul><li>Saturday, 10 o'clock: breakfast on the jetty</li><li>Sunday: the round trip by bike, about 30 km</li></ul><p>Bring a warm jacket, the evenings are cool. All the details are on <a href=\"https://example.org/lake\">our page</a>.</p><p>Best wishes,<br>Marta</p>", Text = "Hello Sam" }; var pics = Path.Combine(h.Store.Root, "p"); Directory.CreateDirectory(pics); foreach (var x in new[] { "jetty.jpg", "round-trip.pdf" }) { var f = Path.Combine(pics, x); File.WriteAllBytes(f, new byte[x.Length * 90000]); m.Files.Add(f); }
            var msg = m.Build(new Account { Name = "Marta Keller", Address = "marta@example.org" }); msg.Date = t.AddHours(9.1); foreach (var u in new uint[] { 1, 2 }) { var file = h.Store.MessageFile(a, inbox, u); Directory.CreateDirectory(Path.GetDirectoryName(file)); msg.WriteTo(file); }
        }
    }
}
