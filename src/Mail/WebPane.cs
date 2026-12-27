using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using FrutigerAero.Mail;
using FrutigerAero.Ui;
using Page = FrutigerAero.Mail.Page;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace FrutigerAero.MailApp
{
    /// <summary>
    /// Outlook on the web inside Aero Mail. It is Microsoft's own page with the user's own sign-in, kept apart from the browser and from other accounts.
    /// The address is always shown, so that the user can see to whom they give a password.
    /// </summary>
    sealed class WebPane : DockPanel, IDisposable
    {
        static readonly string[] Home = { "outlook.live.com", "outlook.office.com", "outlook.office365.com", "outlook.cloud.microsoft", "login.live.com", "login.microsoftonline.com", "account.live.com" };
        readonly WebView2 _web = new WebView2(); readonly TextBlock _where = Parts.Text("", null, 12.5), _wait = Parts.Text("Opening Outlook on the web...", "TextSoft"); readonly Image _lock = new Image { Width = 16, Height = 16, Margin = new Thickness(6, 0, 6, 0) }; readonly Button _back; readonly string _start; bool _gone; public readonly Account Account;
        public static string Start(string address) => Provider.ForAddress(address)?.Id == "outlook" ? "https://login.live.com/login.srf?wa=wsignin1.0&id=292841&wreply=https%3A%2F%2Foutlook.live.com%2Fowa%2F&username=" + Uri.EscapeDataString(address.Trim()) /* straight to the sign-in, not to the advertising page */ : "https://outlook.office.com/mail/?login_hint=" + Uri.EscapeDataString(address.Trim());
        public WebPane(Hub h, Account a)
        {
            Account = a; _start = Start(a.Address); _back = AeroProgram.Command("Back", "Back", () => { if (_web.CanGoBack) _web.GoBack(); }); _where.VerticalAlignment = VerticalAlignment.Center; var d = new DockPanel(); void Put(FrameworkElement e, Dock k) { SetDock(e, k); d.Children.Add(e); } Put(_back, Dock.Left); Put(AeroProgram.Command("Reload", "Load the page again", () => { if (_web.CoreWebView2 != null) _web.Reload(); }), Dock.Left); Put(AeroProgram.Command("Home", "Back to the inbox", () => _web.CoreWebView2?.Navigate(_start)), Dock.Left); Put(AeroProgram.Command("Open in the browser", "Open Outlook on the web in your browser", () => { if (!AeroApp.Quiet) ShellImage.Open(_start); }), Dock.Right); Put(_lock, Dock.Left); d.Children.Add(_where);
            var bar = AeroProgram.CommandBar(); bar.Child = d; d.Margin = new Thickness(6, 1, 6, 1); SetDock(bar, Dock.Top); Children.Add(bar); var g = new Grid { Background = Brushes.White }; _wait.HorizontalAlignment = HorizontalAlignment.Center; _wait.VerticalAlignment = VerticalAlignment.Center; _wait.TextWrapping = TextWrapping.Wrap; g.Children.Add(_wait); if (!Motion.Still) g.Children.Add(_web); Children.Add(g); if (!Motion.Still) { var _ = Open(h); }
        }
        async Task Open(Hub h)
        {
            try
            {
                var env = await CoreWebView2Environment.CreateAsync(null, h.Store.WebDir(Account), new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled = false, AllowSingleSignOnUsingOSPrimaryAccount = false /* never the account of Windows by itself: the user signs in here */ }); if (_gone) return; await _web.EnsureCoreWebView2Async(env); if (_gone) return; var c = _web.CoreWebView2; c.Settings.AreHostObjectsAllowed = c.Settings.IsWebMessageEnabled = c.Settings.AreDevToolsEnabled = false; c.Settings.IsPasswordAutosaveEnabled = false;
                c.SourceChanged += (s, e) => Where(c.Source); c.HistoryChanged += (s, e) => _back.IsEnabled = c.CanGoBack; c.NavigationStarting += (s, e) => { if (!e.Uri.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !e.Uri.StartsWith("about:", StringComparison.OrdinalIgnoreCase)) e.Cancel = true; };
                c.NewWindowRequested += (s, e) => { if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) && (Home.Contains(u.Host) || u.Scheme == "about")) return; e.Handled = true; if (Page.Link(e.Uri) is string l && !AeroApp.Quiet) { Native.PassFocusOn(); ShellImage.Open(l); } }; // links in messages open in the user's browser
                c.PermissionRequested += (s, e) => { if (e.PermissionKind != CoreWebView2PermissionKind.ClipboardRead) e.State = CoreWebView2PermissionState.Deny; }; c.Navigate(_start);
            }
            catch (Exception e) when (e is WebView2RuntimeNotFoundException || e is System.Runtime.InteropServices.COMException || e is UnauthorizedAccessException || e is InvalidOperationException || e is IOException || e is DllNotFoundException) { if (_gone) return; _web.Visibility = Visibility.Collapsed; _wait.Text = "Outlook on the web needs the WebView2 Runtime, which Windows 11 normally contains. You can still open it in your browser with the button above."; }
        }
        void Where(string u) { if (!Uri.TryCreate(u, UriKind.Absolute, out var x)) return; bool safe = x.Scheme == "https"; _where.Text = x.Host; AutomationProperties.SetName(_where, "Address: " + x.Host); _where.FontWeight = FontWeights.SemiBold; _lock.Source = Glyph.Get(safe ? "web" : "warn"); _where.ToolTip = x.GetLeftPart(UriPartial.Path); }
        public void Dispose() { _gone = true; _web.Dispose(); }
    }
}
