using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FrutigerAero.Mail;
using FrutigerAero.Ui;
using Page = FrutigerAero.Mail.Page;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace FrutigerAero.MailApp
{
    /// <summary>
    /// Shows a message in the page viewer that is part of Windows 11. The message gets no scripts, no forms, no cookies and no way to the internet; pictures from there
    /// are only fetched after the user said so. Where the viewer is missing, the message is shown as text with its formats.
    /// </summary>
    sealed class Viewer : Grid, IDisposable
    {
        readonly string _data; WebView2 _web; FlowDocumentScrollViewer _plain; static Task<CoreWebView2Environment> _env; Task _start; Page _page; string _head = ""; bool _pictures, _gone; int _n;
        public event Action<string> Link, Hover; public bool Plain => _plain != null;
        public Viewer(string data) { _data = data; Background = Brushes.White; }
        /// <summary>One viewer process for all messages. "In private" keeps nothing on the disk.</summary>
        static Task<CoreWebView2Environment> Env(string data) => _env ?? (_env = CoreWebView2Environment.CreateAsync(null, Path.Combine(data, "mail", "view"), new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled = false, AllowSingleSignOnUsingOSPrimaryAccount = false }));
        async Task Start()
        {
            try
            {
                if (Motion.Still) throw new WebView2RuntimeNotFoundException(); var env = await Env(_data); if (_gone) return; var w = new WebView2 { DefaultBackgroundColor = System.Drawing.Color.White }; /* must not begin hidden: such a viewer often stays blank for good */ AutomationProperties.SetName(w, "Message"); _web = w; Children.Add(w); var o = env.CreateCoreWebView2ControllerOptions(); o.IsInPrivateModeEnabled = true; o.ProfileName = "message"; await w.EnsureCoreWebView2Async(env, o); if (_gone) return; var c = w.CoreWebView2; var s = c.Settings;
                s.IsScriptEnabled = s.IsWebMessageEnabled = s.AreHostObjectsAllowed = s.AreDevToolsEnabled = s.AreDefaultScriptDialogsEnabled = s.IsStatusBarEnabled = s.IsPasswordAutosaveEnabled = s.IsGeneralAutofillEnabled = s.AreBrowserAcceleratorKeysEnabled = s.IsBuiltInErrorPageEnabled = s.IsSwipeNavigationEnabled = false;
                c.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All); c.WebResourceRequested += Serve; c.PermissionRequested += (x, e) => e.State = CoreWebView2PermissionState.Deny; c.DownloadStarting += (x, e) => e.Cancel = true; c.StatusBarTextChanged += (x, e) => Hover?.Invoke(c.StatusBarText);
                c.NavigationStarting += (x, e) => { if (e.Uri.StartsWith(Page.Host + "message/", StringComparison.Ordinal)) return; e.Cancel = true; if (e.IsUserInitiated) Link?.Invoke(e.Uri); }; c.NewWindowRequested += (x, e) => { e.Handled = true; if (e.IsUserInitiated) Link?.Invoke(e.Uri); }; c.NavigationCompleted += (x, e) => { if (_page != null) w.Visibility = Visibility.Visible; };
                c.ContextMenuRequested += (x, e) => { var keep = new HashSet<string> { "copy", "copyLinkLocation", "copyImage", "saveImageAs", "selectAll" }; for (int i = e.MenuItems.Count - 1; i >= 0; i--) if (!keep.Contains(e.MenuItems[i].Name)) e.MenuItems.RemoveAt(i); if (e.MenuItems.Count == 0) e.Handled = true; };
                c.ProcessFailed += (x, e) => { if (e.ProcessFailedKind != CoreWebView2ProcessFailedKind.BrowserProcessExited) return; _env = null; Dispatcher.BeginInvoke(new Action(() => { if (_gone) return; Children.Remove(w); _web = null; _start = null; if (_page != null) { var _ = Show(_page, _pictures, _head); } })); };
            }
            catch (Exception e) when (e is WebView2RuntimeNotFoundException || e is System.Runtime.InteropServices.COMException || e is DllNotFoundException || e is UnauthorizedAccessException || e is InvalidOperationException || e is FileNotFoundException) { if (_gone) return; if (_web != null) { Children.Remove(_web); _web = null; } _env = null; _plain = new FlowDocumentScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, IsToolBarVisible = false, Background = Brushes.White, Foreground = Flow.Ink }; AutomationProperties.SetName(_plain, "Message"); _plain.AddHandler(Hyperlink.RequestNavigateEvent, new System.Windows.Navigation.RequestNavigateEventHandler((x, a) => { a.Handled = true; Link?.Invoke(a.Uri.AbsoluteUri); })); Children.Add(_plain); }
        }
        /// <summary>The message itself and its own pictures come from memory. Everything else is refused, unless it is a picture and pictures are allowed.</summary>
        void Serve(object o, CoreWebView2WebResourceRequestedEventArgs e)
        {
            var env = _web?.CoreWebView2?.Environment; if (env == null) return; var u = e.Request.Uri; if (_pictures && e.ResourceContext == CoreWebView2WebResourceContext.Image && (u.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || u.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) && !u.StartsWith(Page.Host, StringComparison.OrdinalIgnoreCase)) return; if (u.StartsWith("data:", StringComparison.OrdinalIgnoreCase)) return;
            Stream body = null; string type = "text/plain"; if (_page != null && u == Page.Host + "message/" + _n) { body = new MemoryStream(Encoding.UTF8.GetBytes(Printable())); type = "text/html; charset=utf-8"; } else if (_page != null && u.StartsWith(Page.Host + "part/", StringComparison.Ordinal) && int.TryParse(u.Substring(Page.Host.Length + 5), out var i) && i >= 0 && i < _page.Parts.Count && _page.Parts[i] is MimeKit.MimePart p && p.ContentType.IsMimeType("image", "*") && !p.ContentType.MediaSubtype.StartsWith("svg", StringComparison.OrdinalIgnoreCase)) { body = new MemoryStream(); p.Content?.DecodeTo(body); body.Position = 0; type = p.ContentType.MimeType; }
            e.Response = body == null ? env.CreateWebResourceResponse(null, 403, "Blocked", "") : env.CreateWebResourceResponse(body, 200, "OK", "Content-Type: " + type + "\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nCache-Control: no-store\r\nContent-Security-Policy: " + Page.Policy(_pictures));
        }
        /// <summary>On paper, the message begins with who wrote it and when.</summary>
        string Printable() => _page.Html.Replace("<body>", "<body><style>#aero-head{display:none}@media print{#aero-head{display:block;border-bottom:1px solid #9ccbe6;margin-bottom:12px;padding-bottom:8px}}</style><div id=\"aero-head\">" + _head + "</div>");
        public async Task Show(Page p, bool pictures, string head = "")
        {
            _page = p; _pictures = pictures; _head = head; int n = ++_n; await (_start ?? (_start = Start())); if (_gone || n != _n) return; Zoom(_size);
            if (_plain != null) { _plain.Document = Flow.FromHtml(p.Inner, src => Own(p, src)); _plain.Document.PagePadding = new Thickness(18, 14, 18, 24); } else _web?.CoreWebView2?.Navigate(Page.Host + "message/" + n);
        }
        public static ImageSource Own(Page p, string src) { if (!src.StartsWith(Page.Host + "part/", StringComparison.Ordinal) || !int.TryParse(src.Substring(Page.Host.Length + 5), out var i) || i < 0 || i >= p.Parts.Count || !(p.Parts[i] is MimeKit.MimePart m)) return null; return Picture(m); }
        public static ImageSource Picture(MimeKit.MimePart m) { try { var s = new MemoryStream(); m.Content?.DecodeTo(s); s.Position = 0; var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); b.Freeze(); return b; } catch (Exception e) when (e is NotSupportedException || e is IOException || e is FormatException || e is ArgumentException || e is InvalidOperationException) { return null; } }
        public void Clear() { _page = null; _n++; if (_web != null) _web.Visibility = Visibility.Hidden; if (_plain != null) _plain.Document = null; Hover?.Invoke(""); }
        public void Print() { if (_page == null) return; if (_plain != null) _plain.Print(); else _web?.CoreWebView2?.ShowPrintUI(CoreWebView2PrintDialogKind.System); }
        double _size = Access.TextScale; public void Zoom(double z) { _size = z; if (_web != null) _web.ZoomFactor = z; else if (_plain != null) _plain.Zoom = Math.Max(_plain.MinZoom, Math.Min(_plain.MaxZoom, z * 100)); }
        public double Zoomed => _size;
        public void Dispose() { _gone = true; _web?.Dispose(); _web = null; }
    }
}
