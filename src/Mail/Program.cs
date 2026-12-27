using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero.Mail;
using FrutigerAero.Ui;

namespace FrutigerAero.MailApp
{
    static class Program
    {
        static Hub _hub; static Tray _tray; static Box _lastBox; static Head _lastHead;
        [STAThread] static int Main(string[] a) => AeroProgram.Run("Mail", "Aero Mail", @"Apps\mail", a, Make, Samples.Pictures, () => _hub != null && _hub.Set.Stay && _hub.Boxes.Any(b => b.S != null));

        static GlassWindow Make(AeroContext c, string[] a)
        {
            if (_hub == null) { _hub = new Hub(c); Swept(_hub); _hub.Start(); _hub.Arrived += Arrived; Application.Current.Exit += (s, e) => { _tray?.Dispose(); _hub.Stop(); Swept(_hub); }; } var link = a.FirstOrDefault(MailTo.Is); if (link != null) { ComposeWindow.Open(_hub, MailTo.Parse(link)); return null; } var file = a.FirstOrDefault(x => !x.StartsWith("/")); if (file != null) { OpenFile(_hub, file); return null; } if (a.Contains("/compose")) { ComposeWindow.Open(_hub, new Draft()); return null; }
            var w = Application.Current.Windows.OfType<MailWindow>().FirstOrDefault(); if (w == null) { w = new MailWindow(_hub); w.Closed += (s, e) => Watch(); } else AeroApp.Front(w); return w;
        }
        /// <summary>Files opened from messages were copies; they go when the program starts or ends.</summary>
        static void Swept(Hub h) { var d = Reader.Opened(h); if (Directory.Exists(d)) foreach (var x in Directory.GetDirectories(d)) try { foreach (var f in Directory.GetFiles(x)) { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } Directory.Delete(x); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { } } // still open somewhere: next time
        public static void Exit() { foreach (var w in Application.Current.Windows.OfType<GlassWindow>().ToList()) if (w is ComposeWindow) { w.Close(); if (w.IsVisible) return; } Application.Current.Shutdown(); }
        public static void OpenFile(Hub h, string f) { try { var m = MimeKit.MimeMessage.Load(f); if (m.Headers["X-Unsent"] == "1") ComposeWindow.OpenDraft(h, null, m, 0); else ReadWindow.Open(h, m); } catch (Exception e) when (e is IOException || e is FormatException || e is UnauthorizedAccessException || e is ArgumentException || e is NotSupportedException) { AeroProgram.Ask(null, "Mail", "The file could not be opened.", e.Message, @"Apps\mail", h.C, "OK"); } }
        public static void Answer(Hub h, Reader r, bool all, bool forward) { if (r.Message == null) return; var b = r.Box?.S != null ? r.Box : h.Boxes.FirstOrDefault(x => x.S != null); if (b == null) { ComposeWindow.Open(h, new Draft()); return; } var d = Draft.Answer(r.Message, r.Page, b.A, all, forward); if (!forward && r.Folder != null) { d.Answers = r.Head; d.AnswersFolder = r.Folder.Path; d.AnswersAccount = b.A.Id; } ComposeWindow.Open(h, d, b, r.Page); }
        /// <summary>To Deleted Items; from there, or on request, for good. Null when the user changed their mind.</summary>
        public static Task Delete(Hub h, Window owner, Box b, Folder f, IList<Head> l, bool good)
        {
            var trash = b.S.Find(Role.Trash); good |= trash == null || f == trash || f.Role == Role.Outbox; if (good && AeroProgram.Ask(owner, "Mail", l.Count == 1 ? "Delete this message for good?" : "Delete these " + l.Count + " messages for good?", f.Role == Role.Outbox ? "It has not been sent yet." : "It cannot be brought back.", @"Apps\mail", h.C, "Delete", "Cancel") != 0) return null; return h.Move(b, f, l, good ? null : trash);
        }

        // --- while no window is open -------------------------------------------------------------------------------------------
        static void Watch() { if (AeroApp.Ending || _tray != null || AeroApp.Quiet || !_hub.Set.Stay || _hub.Boxes.All(b => b.S == null)) return; _tray = new Tray(_hub, Open, () => Application.Current.Shutdown()); }
        static void Open() { _tray?.Dispose(); _tray = null; var w = Application.Current.Windows.OfType<MailWindow>().FirstOrDefault(); if (w == null) { w = new MailWindow(_hub); w.Closed += (s, e) => Watch(); } AeroApp.Front(w); if (_lastBox != null) { w.Go(_lastBox, _lastHead); _lastBox = null; } }
        static void Arrived(Box b, List<Head> l) { if (!Hub.MayDisturb) return; if (_hub.Set.Sound) Hub.Ring(); if (!_hub.Set.Notify || Application.Current.Windows.OfType<MailWindow>().Any(w => w.IsActive)) return; new Notice(_hub, b, l, h => { _lastBox = b; _lastHead = h; Open(); }).Show(); }
    }

    /// <summary>The icon near the clock while Aero Mail watches for mail without a window.</summary>
    sealed class Tray : IDisposable
    {
        readonly System.Windows.Forms.NotifyIcon _i;
        public Tray(Hub h, Action open, Action exit) { var f = Path.Combine(h.C.Paths.Icons, @"Apps\mail.ico"); _i = new System.Windows.Forms.NotifyIcon { Text = "Aero Mail watches for new mail", Icon = File.Exists(f) ? new System.Drawing.Icon(f, System.Windows.Forms.SystemInformation.SmallIconSize) : System.Drawing.SystemIcons.Application, Visible = true }; var m = new System.Windows.Forms.ContextMenuStrip(); m.Items.Add("Open Aero Mail", null, (s, e) => open()); m.Items.Add("Exit", null, (s, e) => exit()); _i.ContextMenuStrip = m; _i.MouseClick += (s, e) => { if (e.Button == System.Windows.Forms.MouseButtons.Left) open(); }; }
        public void Dispose() { _i.Visible = false; _i.Dispose(); }
    }

    /// <summary>"You have new mail": a small pane of glass above the clock, which never takes the focus.</summary>
    sealed class Notice : Window
    {
        static Notice _now; readonly DispatcherTimer _t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(8) };
        public Notice(Hub h, Box b, List<Head> l, Action<Head> open)
        {
            _now?.Close(); _now = this; Title = "New mail"; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = false; ShowActivated = false; Topmost = true; Width = 350; SizeToContent = SizeToContent.Height; Focusable = false; Content = Face(h, b, l, open); Closed += (s, e) => { _t.Stop(); if (_now == this) _now = null; }; _t.Tick += (s, e) => { if (IsMouseOver) return; _t.Stop(); Motion.Leave((FrameworkElement)Content, 8, Close); };
            Loaded += (s, e) => { var a = SystemParameters.WorkArea; Left = a.Right - Width - 12; Top = a.Bottom - ActualHeight - 12; Motion.Enter((FrameworkElement)Content, 0, 16); _t.Start(); };
        }
        public FrameworkElement Face(Hub h, Box b, List<Head> l, Action<Head> open)
        {
            var words = new StackPanel(); void Line(string t, double size, FontWeight w, Brush c) => words.Children.Add(new TextBlock { Text = t, FontSize = size, FontWeight = w, Foreground = c, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis }); if (l.Count == 1) { Line(l[0].From, 13.5, FontWeights.SemiBold, Chrome.Ink); Line(string.IsNullOrEmpty(l[0].Subject) ? "(no subject)" : l[0].Subject, 13, FontWeights.Normal, Chrome.Ink); if (!string.IsNullOrEmpty(l[0].Preview)) Line(l[0].Preview, 12, FontWeights.Normal, Chrome.Soft); } else { Line(l.Count + " new messages", 13.5, FontWeights.SemiBold, Chrome.Ink); foreach (var x in l.OrderByDescending(x => x.Ticks).Take(3)) Line(x.From + ": " + x.Subject, 12.5, FontWeights.Normal, Chrome.Ink); } Line(b.A.Address, 11.5, FontWeights.Normal, Chrome.Soft);
            var d = new DockPanel { Margin = new Thickness(12, 10, 10, 11) }; d.Children.Add(new Image { Source = Art.Icon(h.C.Paths.Icons, @"Apps\mail", 48), Width = 44, Height = 44, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Top }); var x1 = new Button { Content = "\u2715", FontSize = 10, Foreground = Chrome.Soft, Style = Parts.Style("Command"), VerticalAlignment = VerticalAlignment.Top, MinHeight = 20, Padding = new Thickness(5, 1, 5, 1), Margin = new Thickness(4, -3, -2, 0), ToolTip = "Close" }; AutomationProperties.SetName(x1, "Close"); x1.Click += (s, e) => { e.Handled = true; Close(); }; DockPanel.SetDock(x1, Dock.Right); d.Children.Add(x1); d.Children.Add(words);
            var gloss = new Border { CornerRadius = new CornerRadius(7, 7, 0, 0), VerticalAlignment = VerticalAlignment.Top, Height = 34, Background = new LinearGradientBrush(Color.FromArgb(200, 255, 255, 255), Color.FromArgb(40, 255, 255, 255), 90), IsHitTestVisible = false }; Color C(string s) => (Color)ColorConverter.ConvertFromString(s); var pane = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), BorderBrush = Chrome.Solid("#7EA6C0"), Background = new LinearGradientBrush(C("#F2EDF8FF"), C("#F2C9E2F3"), 90), Cursor = Cursors.Hand, Margin = new Thickness(8), Effect = new System.Windows.Media.Effects.DropShadowEffect { BlurRadius = 10, ShadowDepth = 2, Direction = 270, Opacity = .4 }, Child = new Grid { Children = { gloss, d } } }; pane.MouseLeftButtonUp += (s, e) => { if (e.Handled) return; Close(); open(l.Count == 1 ? l[0] : null); }; AutomationProperties.SetName(pane, l.Count == 1 ? "New mail from " + l[0].From + ": " + l[0].Subject : l.Count + " new messages"); return pane;
        }
    }
}
