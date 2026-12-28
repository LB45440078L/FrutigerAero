using System;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Automation.Provider;
using System.Windows.Automation.Peers;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FrutigerAero.Mail;
using FrutigerAero.Ui;
using Xunit;

namespace FrutigerAero.Tests
{
    /// <summary>The interface for people who read with their ears, need strong contrast or large text; and the progress bar, whose gleam once ran out of its frame.</summary>
    public class AccessTests
    {
        static void Sta(Action a) { Exception e = null; var t = new Thread(() => { try { a(); } catch (Exception x) { e = x; } finally { Dispatcher.CurrentDispatcher.InvokeShutdown(); } }); t.SetApartmentState(ApartmentState.STA); t.Start(); t.Join(); if (e != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e).Throw(); }
        static ResourceDictionary Theme(Settings s = null) { if (!UriParser.IsKnownScheme("pack")) new Application().Shutdown(); var r = new ResourceDictionary { Source = new Uri("/FrutigerAero.UI;component/Theme.xaml", UriKind.Relative) }; Tokens.Apply(r, s ?? new Settings()); return r; }
        static double Luminance(Color c) { double F(byte b) { double v = b / 255.0; return v <= .03928 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4); } return .2126 * F(c.R) + .7152 * F(c.G) + .0722 * F(c.B); }
        static double Ratio(Color a, Color b) { double x = Luminance(a), y = Luminance(b); return (Math.Max(x, y) + .05) / (Math.Min(x, y) + .05); }

        [Fact] public void A_screen_reader_switches_a_check_box_as_the_mouse_does() => Sta(() =>
        {
            Theme(); int told = 0; void Press(ToggleButton b, bool on) { b.Click += (s, e) => told++; ((IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(b).GetPattern(PatternInterface.Toggle)).Toggle(); Assert.Equal(on, b.IsChecked); }
            Press(new CheckBox(), true); Assert.Equal(0, told); /* the fault of WPF, for which the next two exist */ Press(new AeroCheck(), true); Assert.Equal(1, told); Press(new AeroCheck { IsChecked = true }, false); Press(new AeroToggle(), true); Assert.Equal(3, told); Assert.Throws<ElementNotEnabledException>(() => Press(new AeroCheck { IsEnabled = false }, true));
        });
        [Fact] public void The_strip_of_glass_is_readable_at_night() => Sta(() =>
        {
            Theme(); var a = new ResourceDictionary { Source = new Uri("/FrutigerAero.UI;component/Chrome.xaml", UriKind.Relative) }; foreach (var time in new[] { "Day", "Night" }) { var ground = (Color)a["Ground" + time]; Assert.True(Ratio((Color)a["Ink" + time], ground) >= 7); Assert.True(Ratio((Color)a["Soft" + time], ground) >= 4.5); } foreach (var s in ((LinearGradientBrush)a["TabOnNight"]).GradientStops) Assert.True(Ratio((Color)a["InkNight"], s.Color) >= 4.5);
        });
        [Fact]
        public void The_gleam_of_the_progress_bar_stays_inside_at_every_width() => Sta(() =>
        {
            var theme = Theme(); foreach (var width in new[] { 60, 110, 220, 552 })
            {
                var bar = new ProgressBar { IsIndeterminate = true, Width = width, Height = 13, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(40, 10, 0, 0) }; var host = new Grid { Width = width + 400, Height = 40, Resources = theme }; host.Children.Add(bar); host.Measure(new Size(width + 400, 40)); host.Arrange(new Rect(0, 0, width + 400, 40)); host.UpdateLayout();
                bar.ApplyTemplate(); var run = (Border)bar.Template.FindName("run", bar); Assert.Equal(Visibility.Visible, run.Visibility); bool moved = false; for (double x = -.82; x <= .83; x += .164)
                {
                    var mask = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(0, 255, 255, 255), .18), new GradientStop(Colors.White, .45), new GradientStop(Colors.White, .55), new GradientStop(Color.FromArgb(0, 255, 255, 255), .82) }, new Point(0, 0), new Point(1, 0)) { RelativeTransform = new TranslateTransform(x, 0) }; run.OpacityMask = mask; run.Opacity = 1; host.UpdateLayout();
                    var b = new RenderTargetBitmap(width + 400, 40, 96, 96, PixelFormats.Pbgra32); b.Render(host); var px = new byte[(width + 400) * 40 * 4]; b.CopyPixels(px, (width + 400) * 4, 0); for (int i = 0; i < px.Length; i += 4) { int cx = i / 4 % (width + 400), cy = i / 4 / (width + 400); bool inside = cx >= 40 && cx < 40 + width && cy >= 10 && cy < 23; if (!inside) Assert.True(px[i + 3] == 0, "painted at " + cx + "," + cy + " with width " + width); else if (px[i + 1] > px[i + 2] + 60) moved = true; }
                }
                Assert.True(moved, "no green at width " + width);
            }
        });

        [Fact]
        public void The_gleam_moves_while_it_is_seen_and_rests_otherwise() => Sta(() =>
        {
            var bar = new ProgressBar { IsIndeterminate = true, Width = 110, Height = 11 }; var w = new Window { Content = bar, Resources = Theme(), Width = 200, Height = 80, Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None }; w.Show(); try
            {
                var run = (Border)bar.Template.FindName("run", bar); if (!Motion.On) { Assert.Null(run.OpacityMask); Assert.Equal(.45, run.Opacity); return; } double X() => ((TranslateTransform)run.OpacityMask.RelativeTransform).X; void Pass(int ms) { var f = new DispatcherFrame(); var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) }; t.Tick += (s, e) => { t.Stop(); f.Continue = false; }; t.Start(); Dispatcher.PushFrame(f); }
                var seen = new System.Collections.Generic.HashSet<double>(); for (int i = 0; i < 12; i++) { Pass(60); double x = X(); Assert.InRange(x, -.83, .83); seen.Add(x); } Assert.True(seen.Count > 4, "it stands still"); Assert.True(run.RenderTransform == Transform.Identity); bar.Visibility = Visibility.Hidden; Assert.Null(run.OpacityMask); bar.Visibility = Visibility.Visible; Assert.NotNull(run.OpacityMask); bar.IsIndeterminate = false; Assert.Null(run.OpacityMask);
            }
            finally { w.Close(); }
        });

        [Fact]
        public void A_live_text_is_announced_once_per_change_and_only_while_visible() => Sta(() =>
        {
            var t = Access.Live(new TextBlock()); void Settle() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle); Assert.Equal(AutomationLiveSetting.Polite, AutomationProperties.GetLiveSetting(t));
            var w = new Window { Content = t, Width = 120, Height = 60, Left = -4000, Top = -4000, ShowActivated = false, ShowInTaskbar = false, WindowStyle = WindowStyle.None }; w.Show(); try { Settle(); int n = Access.Announced; t.Text = "Installing"; Settle(); Assert.Equal(n + 1, Access.Announced); t.Text = "a"; t.Text = "Installed"; Settle(); Assert.Equal(n + 2, Access.Announced); t.Text = ""; Settle(); Assert.Equal(n + 2, Access.Announced); t.Visibility = Visibility.Collapsed; t.Text = "hidden"; Settle(); Assert.Equal(n + 2, Access.Announced); t.Visibility = Visibility.Visible; Settle(); Assert.Equal(n + 3, Access.Announced); } finally { w.Close(); }
        });

        [Fact]
        public void Headings_are_marked() => Sta(() =>
        {
            var r = Theme(); foreach (var x in new[] { "H1", "H2" }) { var t = new TextBlock { Style = (Style)r[x] }; Assert.Equal(x == "H1" ? 1 : 2, Access.GetHeading(t)); var p = typeof(AutomationProperties).GetField("HeadingLevelProperty")?.GetValue(null) as DependencyProperty; if (p != null) Assert.Equal(x == "H1" ? 1 : 2, Convert.ToInt32(t.GetValue(p)) % 10); }
        });

        [Theory, InlineData(false), InlineData(true)]
        public void Text_is_readable_on_its_ground(bool dark) => Sta(() =>
        {
            foreach (var accent in new[] { "#1E90C8", "#2F9E44", "#D9480F", "#F2C200", "#7048E8" })
            {
                var r = Theme(new Settings { DarkApps = dark, AccentHex = accent }); Color C(string k) => ((SolidColorBrush)r[k]).Color; var page = C("Page"); foreach (var k in new[] { "Text", "TextSoft", "HeadText", "LinkText", "Bad", "Warn", "Good" }) Assert.True(Ratio(C(k), page) >= 4.5, k + " on Page is " + Ratio(C(k), page).ToString("0.0") + " with " + accent);
                foreach (var g in ((LinearGradientBrush)r["Primary"]).GradientStops) Assert.True(Ratio(C("PrimaryText"), g.Color) >= 3, "PrimaryText with " + accent + ": " + Ratio(C("PrimaryText"), g.Color).ToString("0.0"));
            }
        });

        [Fact]
        public void A_contrast_theme_leaves_only_colours_of_windows() => Sta(() =>
        {
            try
            {
                Access.ForceContrast = true; var r = Theme(); var ok = new[] { SystemColors.WindowBrush, SystemColors.WindowTextBrush, SystemColors.HighlightBrush, SystemColors.HighlightTextBrush, SystemColors.HotTrackBrush, SystemColors.GrayTextBrush }.Select(b => b.Color).ToList(); ok.Add(Colors.Transparent);
                foreach (string k in r.Keys.OfType<string>().Where(k => r[k] is Brush)) { Assert.True(r[k] is SolidColorBrush, k + " is still a gradient"); Assert.True(ok.Contains(((SolidColorBrush)r[k]).Color), k + " is " + r[k]); } Assert.Same(SystemColors.WindowTextBrush, Chrome.Ink); Assert.IsType<SolidColorBrush>(Chrome.Brush("DetailsGlass"));
            }
            finally { Access.ForceContrast = null; }
        });

        [Fact]
        public void Large_text_enlarges_a_part_and_the_window() => Sta(() =>
        {
            try { Access.ForceText = 1.5; var t = Access.Sized(new TextBlock()); Assert.Equal(1.5, ((ScaleTransform)t.LayoutTransform).ScaleX); var w = new Window { Width = 200, Height = 100 }; Access.Grow(w); Assert.Equal(300, w.Width); Assert.Equal(150, w.Height); w.Close(); Access.ForceText = 1; Assert.Same(Transform.Identity, Access.Sized(new TextBlock()).LayoutTransform); } finally { Access.ForceText = null; }
        });
    }

    /// <summary>Finding the mail service of an address.</summary>
    public class DiscoverTests
    {
        static Discover.Record R(string n, int port) => new Discover.Record { Name = n, Port = port };
        [Theory]
        [InlineData("example-org.mail.protection.outlook.com", "outlook")] [InlineData("example.p-v1.mx.microsoft", "outlook")] [InlineData("autodiscover.outlook.com.", "outlook")] [InlineData("ASPMX.L.GOOGLE.COM", "gmail")] [InlineData("alt1.aspmx.l.google.com", "gmail")] [InlineData("aspmx2.googlemail.com", "gmail")] [InlineData("mx01.mail.icloud.com", "icloud")] [InlineData("mta5.am0.yahoodns.net", "yahoo")]
        [InlineData("mail.example.org", null)] [InlineData("google.com.evil.example", null)] [InlineData("notgoogle.com", null)] [InlineData("", null)] [InlineData(null, null)]
        public void The_mail_server_tells_the_service(string host, string id) => Assert.Equal(id, Discover.ByServer(host)?.Id);
        [Fact]
        public void Published_servers_count_only_inside_the_domain()
        {
            var f = Discover.FromServers("example.org", new[] { R("imap.example.org", 993) }, new[] { R("smtp.example.org", 465) }, new Discover.Record[0]); Assert.Equal("imap.example.org", f.Imap); Assert.Equal("smtp.example.org", f.Smtp); Assert.Equal(Secure.Tls, f.SmtpSecure); f = Discover.FromServers("example.org", new[] { R("imap.example.org", 993) }, new Discover.Record[0], new[] { R("smtp.example.org", 587) }); Assert.Equal(587, f.SmtpPort); Assert.Equal(Secure.StartTls, f.SmtpSecure);
            Assert.Null(Discover.FromServers("example.org", new[] { R("imap.evil.example", 993) }, new[] { R("smtp.example.org", 465) }, new Discover.Record[0])); Assert.Null(Discover.FromServers("example.org", new[] { R("imap.example.org", 993) }, new[] { R("smtp.badexample.org", 465) }, new Discover.Record[0])); Assert.Null(Discover.FromServers("example.org", new[] { R("imap.example.org", 0) }, new[] { R("smtp.example.org", 465) }, new Discover.Record[0]));
        }
        [Theory, InlineData("a@gmail.com", "gmail"), InlineData("a@hotmail.it", "outlook"), InlineData("a@msn.com", "outlook"), InlineData("a@me.com", "icloud"), InlineData("a@yahoo.it", "yahoo")]
        public void Well_known_addresses_need_no_question(string address, string id) { var t = Discover.Look(address, 0); Assert.True(t.IsCompleted); Assert.Equal(id, t.Result.Provider.Id); }
        [Theory, InlineData("a@b"), InlineData("a@-x.example"), InlineData("nothing"), InlineData("a@x y.example")]
        public void Odd_domains_are_not_asked_for(string address) => Assert.Null(Discover.Look(address, 200).Result);
        [Theory, InlineData("https://login.live.com/x", true), InlineData("http://localhost:50123/?code=1", true), InlineData("http://127.0.0.1:50123/", true), InlineData("about:blank", true), InlineData("http://example.org/", false), InlineData("http://localhost.example.org/", false), InlineData("file:///C:/x", false), InlineData("ms-settings:x", false), InlineData("javascript:alert(1)", false), InlineData(null, false)]
        public void Web_pages_in_Aero_Mail_are_protected_ones(string address, bool ok) => Assert.Equal(ok, WebRules.Allowed(address));
        [Theory, InlineData("https://accounts.google.com/v3/signin/rejected?rrk=46", true), InlineData("https://accounts.google.com/signin/oauth/error?authError=x&disallowed_useragent", true), InlineData("https://accounts.google.com/v3/signin/identifier", false), InlineData("https://mail.google.com/mail/rejected", false), InlineData("nothing", false)]
        public void A_refusal_by_Google_is_noticed(string address, bool refused) => Assert.Equal(refused, WebRules.Refused(address));
        [Theory, InlineData("gmail", "a+b@gmail.com", "accounts.google.com", "Email=a%2Bb%40gmail.com"), InlineData("outlook", "a@hotmail.com", "login.live.com", "username=a%40hotmail.com"), InlineData("outlook", "a@example.org", "outlook.office.com", "login_hint=a%40example.org")]
        public void The_web_page_begins_with_the_sign_in(string p, string address, string host, string part) { var u = WebRules.Start(Account.New(Provider.Of(p), address, "")); Assert.Equal(host, new Uri(u).Host); Assert.Contains(part, u); }
        [Theory, InlineData("Classic Aero", "Classic Glass"), InlineData("vista glass", "Deep Glass"), InlineData("Deep Glass", "Deep Glass"), InlineData("Frutiger Aero", "Frutiger Aero")]
        public void Names_of_looks_from_before_1_7_still_work(string old, string now) { Assert.Equal(now, Profiles.Create(old).Profile); Assert.Equal(now, new Settings { Profile = old }.Normalize().Profile); Assert.Contains(now, Profiles.Names); }
    }
}
