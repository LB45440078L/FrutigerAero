using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero.Mail;
using FrutigerAero.Ui;
using Page = FrutigerAero.Mail.Page;
using Microsoft.Win32;
using MimeKit;

namespace FrutigerAero.MailApp
{
    /// <summary>A message with its header, notices and attachments; in the main window and in a window of its own.</summary>
    sealed class Reader : DockPanel, IDisposable
    {
        readonly Hub _h; readonly Viewer _v; readonly TextBlock _subject = Parts.Text("", "HeadText", 19), _when = Parts.Text("", "TextSoft", 12); readonly TextBox _from = Line(13.5), _to = Line(12.5), _cc = Line(12.5); readonly DockPanel _ccRow; readonly Border _head, _pics, _warn; readonly TextBlock _warnText = new TextBlock(), _picsText = new TextBlock(), _wait = Parts.Text("", "TextSoft", 13); readonly WrapPanel _files = new WrapPanel { Margin = new Thickness(-3, 6, 0, 0) }; readonly Image _flag = new Image { Width = 18, Height = 18, Source = Glyph.Get("flag") }; readonly DispatcherTimer _seen = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; readonly Button _always, _save; CancellationTokenSource _stop;
        public Box Box; public Folder Folder; public Head Head; public MimeMessage Message; public Page Page; public event Action Shown; public event Action<string> Hover;
        /// <summary>Text that can be selected and copied but looks like a label.</summary>
        static TextBox Line(double size) { var t = new TextBox { IsReadOnly = true, BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(0), FontSize = size, TextWrapping = TextWrapping.Wrap, MaxLines = 4, Focusable = true, IsTabStop = false, MinHeight = 0 }; t.Template = Plain(); return t; }
        static ControlTemplate Plain() { var s = new FrameworkElementFactory(typeof(ScrollViewer)) { Name = "PART_ContentHost" }; s.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Auto); s.SetValue(PaddingProperty(), new Thickness(0)); return new ControlTemplate(typeof(TextBox)) { VisualTree = s }; } static DependencyProperty PaddingProperty() => Control.PaddingProperty;

        public Reader(Hub h)
        {
            _h = h; Access.Live(_wait); Access.SetHeading(_subject, 1); AutomationProperties.SetName(_flag, "Flagged"); Access.Sized(_wait); var head = Access.Sized(new StackPanel()); _subject.TextWrapping = TextWrapping.Wrap; _subject.MaxHeight = 56; var first = new DockPanel(); SetDock(_flag, Dock.Right); first.Children.Add(_flag); first.Children.Add(_subject); head.Children.Add(first); var line = new DockPanel { Margin = new Thickness(0, 6, 0, 0) }; SetDock(_when, Dock.Right); _when.Margin = new Thickness(12, 2, 0, 0); line.Children.Add(_when); line.Children.Add(Named("From:", _from)); head.Children.Add(line); head.Children.Add(Named("To:", _to)); head.Children.Add(_ccRow = Named("Cc:", _cc)); head.Children.Add(_files);
            _head = new Border { Child = head, Padding = new Thickness(16, 10, 16, 10), BorderThickness = new Thickness(0, 0, 0, 1), Visibility = Visibility.Collapsed }; _head.SetResourceReference(Border.BackgroundProperty, "TaskPane"); _head.SetResourceReference(Border.BorderBrushProperty, "TaskLine"); SetDock(_head, Dock.Top); Children.Add(_head);
            _warn = Bar("warn", _warnText); SetDock(_warn, Dock.Top); Children.Add(_warn); _always = AeroProgram.Command("Always from this sender", "Show pictures in every message from this address", () => { if (Head?.Address == null) return; var l = _h.Set.PictureSenders; if (!l.Contains(Head.Address, StringComparer.OrdinalIgnoreCase)) l.Add(Head.Address.ToLowerInvariant()); _h.Store.Save(); Pictures(true); }); _pics = Bar("info", _picsText, AeroProgram.Command("Show pictures", "The sender can then see that the message was opened", () => Pictures(true)), _always); SetDock(_pics, Dock.Top); Children.Add(_pics);
            _save = AeroProgram.Command("Save all...", "Save all attachments", SaveAll); _v = new Viewer(h.C.Paths.Data); _v.Link += Follow; _v.Hover += t => Hover?.Invoke(t); var ground = new Grid(); ground.SetResourceReference(BackgroundProperty, "Page"); _wait.HorizontalAlignment = HorizontalAlignment.Center; _wait.VerticalAlignment = VerticalAlignment.Center; _wait.TextWrapping = TextWrapping.Wrap; _wait.TextAlignment = TextAlignment.Center; _wait.Margin = new Thickness(30); _v.Visibility = Visibility.Collapsed; ground.Children.Add(_wait); ground.Children.Add(_v); Children.Add(ground); _seen.Tick += (s, e) => { _seen.Stop(); if (Head != null && Box != null) { var _ = _h.Seen(Box, Folder, new[] { Head }, true); } };
        }
        static DockPanel Named(string name, TextBox t) { var n = Parts.Text(name, "TextSoft", 12.5); n.Width = 44; n.Margin = new Thickness(0, 1, 0, 0); var d = new DockPanel { Margin = new Thickness(0, 1, 0, 0) }; d.Children.Add(n); d.Children.Add(t); AutomationProperties.SetName(t, name.TrimEnd(':')); return d; }
        public static Border Bar(string icon, TextBlock text, params UIElement[] buttons)
        {
            var d = new DockPanel(); var p = new Image { Source = Glyph.Get(icon), Width = 18, Height = 18, Margin = new Thickness(0, 0, 9, 0) }; d.Children.Add(p); Access.Sized(d); var row = new WrapPanel(); foreach (var b in buttons) row.Children.Add(b); SetDock(row, Dock.Right); d.Children.Add(row); text.VerticalAlignment = VerticalAlignment.Center; d.Children.Add(text); var o = new Border { Child = d, Padding = new Thickness(14, 4, 10, 4), BorderThickness = new Thickness(0, 0, 0, 1), Visibility = Visibility.Collapsed }; o.SetResourceReference(Border.BackgroundProperty, "Header"); o.SetResourceReference(Border.BorderBrushProperty, "TaskLine"); Access.Live(text); return o;
        }
        public void Clear(string text = "") { _stop?.Cancel(); _seen.Stop(); Box = null; Folder = null; Head = null; Message = null; Page = null; _head.Visibility = _pics.Visibility = _warn.Visibility = _v.Visibility = Visibility.Collapsed; _v.Clear(); _wait.Text = text; Shown?.Invoke(); }
        public async Task Show(Box b, Folder f, Head head)
        {
            _stop?.Cancel(); var stop = _stop = new CancellationTokenSource(); _seen.Stop(); Box = b; Folder = f; Head = head; Message = null; Page = null; Top(head); _pics.Visibility = _warn.Visibility = Visibility.Collapsed; Hover?.Invoke(""); bool here = f.Role == Role.Outbox || b.S.Has(f, head.Uid); if (!here) { _v.Visibility = Visibility.Collapsed; _v.Clear(); _wait.Text = "Getting the message..."; } Shown?.Invoke(); MimeMessage m = null; string problem = null;
            try { if (f.Role == Role.Outbox) { var w = _h.Store.Waiting(b.A); if (head.Uid - 1 < w.Length) m = MimeMessage.Load(w[head.Uid - 1]); } else { var s = b.S; m = await Task.Run(() => s.Read(f, head.Uid, stop.Token)); } } catch (Exception e) when (Session.Ordinary(e)) { problem = Session.Explain(e, b.A); }
            if (stop.IsCancellationRequested || Head != head) return; if (m == null) { _v.Visibility = Visibility.Collapsed; _wait.Text = problem ?? "This message is no longer there."; return; } Fill(m); if (!head.Seen && f.Role != Role.Outbox) _seen.Start();
        }
        /// <summary>A message from a file, without a mailbox.</summary>
        public void Show(MimeMessage m) { var from = m.From.Mailboxes.FirstOrDefault(); Head = new Head { From = Session.Clean(string.IsNullOrWhiteSpace(from?.Name) ? from?.Address : from.Name), Address = from?.Address, Subject = Session.Clean(m.Subject), Ticks = m.Date.UtcTicks, Seen = true }; Top(Head); Fill(m); }
        void Top(Head h) { _head.Visibility = Visibility.Visible; _subject.Text = string.IsNullOrEmpty(h.Subject) ? "(no subject)" : h.Subject; _from.Text = Full(h.From, h.Address); _when.Text = h.Date.ToString("f"); _to.Text = h.To ?? ""; _ccRow.Visibility = Visibility.Collapsed; _files.Children.Clear(); Flagged(); }
        public void Flagged() => _flag.Visibility = Head?.Flagged == true ? Visibility.Visible : Visibility.Collapsed;
        static string Full(string name, string address) => string.IsNullOrWhiteSpace(name) || name.Equals(address, StringComparison.OrdinalIgnoreCase) ? address ?? "(unknown sender)" : name + "  <" + address + ">"; static string All(InternetAddressList l) => string.Join("; ", l.Mailboxes.Select(m => Session.Clean(Full(m.Name, m.Address)).Replace("  <", " <")));
        void Fill(MimeMessage m)
        {
            Message = m; Page = Page.Of(m, _h.Set.PlainText); _to.Text = All(m.To); _cc.Text = All(m.Cc); _ccRow.Visibility = _cc.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed; var pretends = Attach.Pretends(Head.From, Head.Address); _warn.Visibility = pretends == null ? Visibility.Collapsed : Visibility.Visible; _warnText.Text = "Be careful: the name shows " + pretends + ", but this message comes from " + Head.Address + ".";
            foreach (var a in Page.Files) _files.Children.Add(Chip(a)); if (Page.Files.Count > 1) _files.Children.Add(_save); bool junk = Folder?.Role == Role.Junk, allow = !junk && Head.Address != null && _h.Set.PictureSenders.Contains(Head.Address, StringComparer.OrdinalIgnoreCase); _picsText.Text = junk ? "Pictures were blocked. This message is in Junk E-mail." : "Pictures were blocked to protect your privacy."; _always.Visibility = junk || Head.Address == null ? Visibility.Collapsed : Visibility.Visible; Pictures(allow); Shown?.Invoke();
        }
        void Pictures(bool on) { _pics.Visibility = on || Page.Remote == 0 ? Visibility.Collapsed : Visibility.Visible; _wait.Text = ""; _v.Visibility = Visibility.Visible; string E(string s) => WebUtility.HtmlEncode(s); var _ = _v.Show(Page, on, "<p style=\"font-size:18px;margin:0 0 6px\">" + E(_subject.Text) + "</p><b>From:</b> " + E(_from.Text) + "<br><b>Sent:</b> " + E(_when.Text) + "<br><b>To:</b> " + E(_to.Text) + (_cc.Text.Length > 0 ? "<br><b>Cc:</b> " + E(_cc.Text) : "")); }

        // --- attachments ------------------------------------------------------------------------------------------------------
        Button Chip(MimeEntity a)
        {
            var name = Attach.Name(a); bool risky = Attach.Risky(name); var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(new Image { Source = Glyph.Get(risky ? "warn" : "clip"), Width = 16, Height = 16, Margin = new Thickness(0, 0, 6, 0) }); var t = Parts.Text(name, null, 12.5); t.MaxWidth = 260; p.Children.Add(t); long size = Attach.Size(a); if (size > 0) { var s = Parts.Text("  " + Parts.Bytes(size), "TextSoft", 12); p.Children.Add(s); }
            var b = new Button { Content = p, Padding = new Thickness(9, 3, 10, 3), MinHeight = 28, Margin = new Thickness(3, 2, 3, 2), ToolTip = name + (risky ? "\nThis kind of file can start a program. Aero Mail only saves it." : "\nOpen, or right-click to save") }; AutomationProperties.SetName(b, "Attachment " + name); b.Click += (s, e) => { if (risky) Save(a, true); else OpenFile(a); }; var m = new ContextMenu(); var open = Parts.Item(m, "Open", () => OpenFile(a)); open.IsEnabled = !risky; Parts.Item(m, "Save As...", () => Save(a, risky)); if (Page.Files.Count > 1) Parts.Item(m, "Save All...", SaveAll); b.ContextMenu = m; return b;
        }
        public static string Opened(Hub h) => Path.Combine(h.C.Paths.Data, "mail", "opened");
        void OpenFile(MimeEntity a) => Try(() => { if (a is MessagePart mp) { ReadWindow.Open(_h, mp.Message); return; } var d = Path.Combine(Opened(_h), Guid.NewGuid().ToString("N").Substring(0, 8)); Directory.CreateDirectory(d); var f = Path.Combine(d, Attach.Name(a)); Attach.Save(a, f); File.SetAttributes(f, FileAttributes.ReadOnly); if (!AeroApp.Quiet && !ShellImage.Open(f)) Say("The file could not be opened.", "No program is set for this kind of file. You can save it instead."); });
        void Save(MimeEntity a, bool risky) { var name = Attach.Name(a); if (risky && AeroProgram.Ask(Window.GetWindow(this), "Mail", "Do you trust this file?", name + " can start a program on your computer. Only save it when you know the sender and expected the file.", @"Apps\mail", _h.C, "Do not save", "Save") != 1) return; var d = new SaveFileDialog { FileName = name, Filter = "All Files (*.*)|*.*", OverwritePrompt = true }; if (d.ShowDialog(Window.GetWindow(this)) == true) Try(() => Attach.Save(a, d.FileName)); }
        void SaveAll() { using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Save all attachments in" }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) Try(() => { int left = 0; foreach (var a in Page.Files) { var n = Attach.Name(a); if (Attach.Risky(n)) { left++; continue; } Attach.Save(a, Attach.Free(d.SelectedPath, n)); } if (left > 0) Say(left == 1 ? "One file was not saved." : left + " files were not saved.", "They can start a program. Save them one by one if you trust them."); }); }
        void Try(Action a) { try { a(); } catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is FormatException) { Say("The file could not be saved.", e.Message); } }
        void Say(string main, string text) => AeroProgram.Ask(Window.GetWindow(this), "Mail", main, text, @"Apps\mail", _h.C, "OK");

        void Follow(string link) { if (MailTo.Is(link)) { ComposeWindow.Open(_h, MailTo.Parse(link), Box); return; } if (Page.Link(link) is string l && !AeroApp.Quiet) { Native.PassFocusOn(); ShellImage.Open(l); } LastLink = link; } /// <summary>For the tests, which open no browser.</summary>
        public string LastLink;
        public void Print() => _v.Print(); public void Zoom(int d) => _v.Zoom(d == 0 ? 1 : Math.Max(.5, Math.Min(4, _v.Zoomed * (d > 0 ? 1.15 : 1 / 1.15))));
        public void SaveMessage() { if (Message == null) return; var d = new SaveFileDialog { FileName = Attach.Name(string.IsNullOrEmpty(Head?.Subject) ? "Message" : Head.Subject) + ".eml", Filter = "Mail (*.eml)|*.eml" }; if (d.ShowDialog(Window.GetWindow(this)) == true) Try(() => Message.WriteTo(d.FileName)); }
        public void Dispose() { _stop?.Cancel(); _seen.Stop(); _v.Dispose(); }
    }
}
