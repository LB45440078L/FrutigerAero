using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Documents;
using FrutigerAero.Mail;
using FrutigerAero.MailApp;
using MimeKit;
using Xunit;

namespace FrutigerAero.Tests
{
    public class MailTextTests
    {
        static void Sta(Action a) { Exception e = null; var t = new Thread(() => { try { a(); } catch (Exception x) { e = x; } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); if (e != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e).Throw(); }
        static string Round(string html) => Flow.ToHtml(Flow.FromHtml(html));

        [Theory]
        [InlineData("<p>One <b>bold</b> and <i>italic</i></p>", "font-weight:bold\">bold</span>", "font-style:italic\">italic</span>")] [InlineData("<ul><li>a</li><li>b</li></ul>", "<ul><li>a</li><li>b</li></ul>", null)] [InlineData("<ol><li>a</li></ol>", "<ol><li>a</li></ol>", null)] [InlineData("<p style='text-align:center'>x</p>", "text-align:center", null)]
        [InlineData("<span style='color:#c00000;background-color:#fff59d'>x</span>", "color:#c00000", "background-color:#fff59d")] [InlineData("<a href='https://example.org/a?b=1&amp;c=2'>x</a>", "<a href=\"https://example.org/a?b=1&amp;c=2\">x</a>", null)] [InlineData("<blockquote>x</blockquote>", "<blockquote", "</blockquote>")] [InlineData("<p style='font-size:18pt'>x</p>", "font-size:18pt", null)] [InlineData("a &lt;b&gt; &amp; c", "a &lt;b&gt; &amp; c", null)] [InlineData("a<br>b", "a<br>b", null)] [InlineData("<u>x</u><s>y</s>", "underline", "line-through")]
        public void Formats_survive_the_editor(string html, string a, string b) => Sta(() => { var r = Round(html); Assert.Contains(a, r); if (b != null) Assert.Contains(b, r); Assert.Equal(r, Round(r)); }); // saving a draft again changes nothing
        [Theory]
        [InlineData("<script>alert(1)</script>ok")] [InlineData("<style>p{}</style>ok")] [InlineData("<a href='javascript:alert(1)'>ok</a>")] [InlineData("<img src='https://a.example/x.png'>ok")]
        public void Nothing_foreign_gets_into_the_editor(string html) => Sta(() => { var r = Round(html); Assert.Contains("ok", r); foreach (var bad in new[] { "alert", "{}", "javascript", "a.example" }) Assert.DoesNotContain(bad, r); });
        [Theory] [InlineData("<b><i>x")] [InlineData("</p></ul></li>x")] [InlineData("<ul><li>a<ul><li>b</ul><li>c</ul>x")] [InlineData("<table><tr><td>a<td>b</table>x")] [InlineData("<div><div><p>x")] [InlineData("<li>x")] [InlineData("<blockquote><ul>x</blockquote>")] [InlineData("<select><option>a</select>x")] [InlineData("<svg/>x")]
        public void Broken_pages_do_no_harm(string html) => Sta(() => Assert.Contains("x", Flow.ToText(Flow.FromHtml(html))));
        [Fact] public void Empty_text_is_an_empty_line() => Sta(() => { Assert.Equal("", Flow.ToText(Flow.FromHtml(""))); Assert.Contains("<br>", Round("")); });
        [Fact] public void Rows_of_spaces_stay() => Sta(() => { var d = Flow.Empty(); d.Blocks.Add(new Paragraph(new Run("a   b"))); Assert.Contains("a&nbsp;&nbsp; b", Flow.ToHtml(d)); });

        [Fact]
        public void A_link_opens_a_message()
        {
            var d = MailTo.Parse("mailto:anna@example.org,ben%40example.org?subject=Hello%20you&cc=c@example.org&body=One%0D%0A%3Cb%3Etwo&attach=C:%5Csecret.txt&bcc=spy@example.org&attachment=x"); Assert.Equal("anna@example.org; ben@example.org", d.To); Assert.Equal("c@example.org", d.Cc); Assert.Equal("Hello you", d.Subject); Assert.Equal("One\n<b>two", d.Text); Assert.Equal("One<br>&lt;b&gt;two", d.Html); Assert.Empty(d.Files); Assert.Equal("", d.Bcc); // no files, no hidden readers
            Assert.Equal("a+b@example.org", MailTo.Parse("MAILTO:a+b@example.org").To); Assert.Equal("", MailTo.Parse("mailto:").To); Assert.Equal("", MailTo.Parse("mailto:?subject=x%0d%0aBcc:%20a@b.example").To); Assert.DoesNotContain("\n", MailTo.Parse("mailto:?subject=x%0d%0aBcc:%20a@b.example").Subject); Assert.False(MailTo.Is("https://example.org"));
        }
        [Theory] [InlineData("..\\..\\evil.txt", ".._.._evil.txt")] [InlineData("a/b:c.pdf", "a_b_c.pdf")] [InlineData("con.txt", "_con.txt")] [InlineData("name.exe. ", "name.exe")] [InlineData("\u202Efdp.exe", "fdp.exe")] [InlineData("", "Attachment")] [InlineData("...", "Attachment")] public void Names_from_strangers_are_made_harmless(string n, string good) => Assert.Equal(good, Attach.Name(n));
        [Fact] public void Long_names_keep_their_ending() { var n = Attach.Name(new string('a', 300) + ".pdf"); Assert.Equal(120, n.Length); Assert.EndsWith(".pdf", n); }
        [Theory] [InlineData("a.exe", true)] [InlineData("photo.jpg.SCR", true)] [InlineData("x.lnk", true)] [InlineData("x.iso", true)] [InlineData("x.pdf", false)] [InlineData("x.docx", false)] [InlineData("x", false)] public void Files_that_start_programs_are_known(string n, bool risky) => Assert.Equal(risky, Attach.Risky(n));
        [Theory] [InlineData("service@bank.example", "x@evil.example", "service@bank.example")] [InlineData("Anna (anna@example.org)", "anna@example.org", null)] [InlineData("Anna", "anna@example.org", null)] [InlineData(null, null, null)] public void A_false_sender_is_noticed(string name, string address, string shown) => Assert.Equal(shown, Attach.Pretends(name, address));
        [Fact]
        public void Files_are_marked_as_coming_from_the_internet()
        {
            var d = Path.Combine(Path.GetTempPath(), "aeromail-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); try { var f = Path.Combine(d, "a.txt"); Attach.Save(new MimePart("text", "plain") { Content = new MimeContent(new MemoryStream(new byte[] { 65, 66 })) }, f); Assert.Equal("AB", File.ReadAllText(f)); Assert.True(Attach.Marked(f)); Assert.Equal(Path.Combine(d, "a (2).txt"), Attach.Free(d, "a.txt")); } finally { Directory.Delete(d, true); }
        }
        [Fact] public void Plain_messages_stay_plain() { var m = new Draft { To = "a@example.org", Subject = "x", Html = null, Text = "Hello" }.Build(Account.New(Provider.Of("other"), "me@example.org", "Me")); Assert.Null(m.HtmlBody); Assert.Equal("Hello", m.TextBody.Trim()); }
        [Fact] public void Pictures_in_the_text_travel_with_it() { var d = new Draft { To = "a@example.org", Html = "<img src=\"cid:x@picture\">", Text = "" }; d.Pictures.Add(new MimePart("image", "png") { ContentId = "x@picture", Content = new MimeContent(new MemoryStream(new byte[] { 1 })) }); var m = d.Build(Account.New(Provider.Of("other"), "me@example.org", "Me")); var p = Page.Of(m); Assert.Contains(Page.Host + "part/", p.Html); Assert.Empty(p.Files); }

        // --- the rest of the product -------------------------------------------------------------------------------------------
        [Fact]
        public void The_mail_app_of_Windows_is_replaced_only_with_an_account()
        {
            var d = Path.Combine(Path.GetTempPath(), "aeromail-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(d); try
            {
                File.WriteAllText(Path.Combine(d, "AeroMail.exe"), ""); var p = new ProductPaths(d, d); const string id = "Microsoft.OutlookForWindows_8wekyb3d8bbwe!Microsoft.OutlookforWindows"; Assert.Null(StandIns.Path(new Settings(), p, id)); var s = new Store(d); s.Save(); Assert.Null(StandIns.Path(new Settings(), p, id)); var a = Account.New(Provider.Of("gmail"), "a@gmail.com", "A"); s.Settings.Accounts.Add(a); s.Save(); Assert.Equal(Path.Combine(d, "AeroMail.exe"), StandIns.Path(new Settings(), p, id));
                Directory.CreateDirectory(s.Outbox(a)); File.WriteAllText(Path.Combine(s.Outbox(a), "1.eml"), "Subject: x"); File.SetAttributes(Path.Combine(s.Outbox(a), "1.eml"), FileAttributes.ReadOnly); Assert.Equal(1, MailTraces.Remove(p)); Assert.False(Directory.Exists(Path.Combine(d, "mail"))); var left = Path.Combine(d, "Rescued", "Not sent 1.eml"); Assert.True(File.Exists(left)); File.SetAttributes(left, FileAttributes.Normal); // what was never sent is not lost
            }
            finally { Directory.Delete(d, true); }
        }
    }
}
