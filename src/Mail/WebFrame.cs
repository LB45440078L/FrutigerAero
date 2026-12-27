using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using FrutigerAero.Ui;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

namespace FrutigerAero.MailApp
{
    /// <summary>
    /// A page of a mail service inside Aero Mail: the page itself, unchanged, with the user's own sign-in. The address is always shown above it, so that the user
    /// can see to whom they give a password. Aero Mail reads nothing from the page.
    /// </summary>
    class WebFrame : DockPanel, IDisposable
    {
        protected readonly WebView2 Web = new WebView2(); readonly TextBlock _where = Parts.Text("", null, 12.5), _wait; readonly Image _lock = new Image { Width = 16, Height = 16, Margin = new Thickness(6, 0, 6, 0) }; readonly Button _back; readonly DockPanel _bar = new DockPanel { Margin = new Thickness(6, 1, 6, 1) }; readonly string _name; bool _gone; string _next; int _left, _right;
        /// <summary>The full address after every step.</summary>
        public event Action<string> Went; /// <summary>The viewer of Windows is missing or broken.</summary>
        public event Action Failed; public bool Ready => Web.CoreWebView2 != null; protected virtual bool Stays(Uri u) => false;
        public WebFrame(string name, string waiting)
        {
            _name = name; _wait = Access.Live(Parts.Text(waiting, "TextSoft")); _wait.HorizontalAlignment = HorizontalAlignment.Center; _wait.VerticalAlignment = VerticalAlignment.Center; _wait.TextWrapping = TextWrapping.Wrap; _wait.Margin = new Thickness(30); _where.VerticalAlignment = VerticalAlignment.Center; _back = Add("Back", "Back", () => { if (Web.CoreWebView2?.CanGoBack == true) Web.GoBack(); }); _back.IsEnabled = false; Add("Reload", "Load the page again", () => Web.CoreWebView2?.Reload()); SetDock(_lock, Dock.Left); _bar.Children.Add(_lock); _bar.Children.Add(_where);
            var bar = AeroProgram.CommandBar(); bar.Child = Access.Sized(_bar); SetDock(bar, Dock.Top); Children.Add(bar); AutomationProperties.SetName(Web, name); var g = new Grid(); g.SetResourceReference(Panel.BackgroundProperty, "Page"); g.Children.Add(_wait); if (!Motion.Still) g.Children.Add(Web); Children.Add(g);
        }
        protected Button Add(string text, string tip, Action a, bool right = false) { var b = AeroProgram.Command(text, tip, a); SetDock(b, right ? Dock.Right : Dock.Left); _bar.Children.Insert(right ? _left + _right++ : _left++, b); return b; }
        protected void Go(string address) { _next = address; Web.CoreWebView2?.Navigate(address); }
        /// <param name="folder">Where the page keeps its sign-in.</param> <param name="secret">True keeps nothing at all.</param> <param name="windows">The user asked to sign in with the account of Windows.</param>
        protected async Task Open(string folder, string address, bool secret, bool windows = false)
        {
            _next = address; if (Motion.Still) return;
            try
            {
                var env = await CoreWebView2Environment.CreateAsync(null, folder, new CoreWebView2EnvironmentOptions { AreBrowserExtensionsEnabled = false, AllowSingleSignOnUsingOSPrimaryAccount = windows /* never by itself */ }); if (_gone) return; if (secret) { var o = env.CreateCoreWebView2ControllerOptions(); o.IsInPrivateModeEnabled = true; await Web.EnsureCoreWebView2Async(env, o); } else await Web.EnsureCoreWebView2Async(env); if (_gone) return;
                var c = Web.CoreWebView2; c.Settings.AreHostObjectsAllowed = c.Settings.IsWebMessageEnabled = c.Settings.AreDevToolsEnabled = c.Settings.IsPasswordAutosaveEnabled = c.Settings.IsGeneralAutofillEnabled = false; if (Access.TextScale > 1) Web.ZoomFactor = Access.TextScale;
                c.SourceChanged += (s, e) => Where(c.Source); c.HistoryChanged += (s, e) => _back.IsEnabled = c.CanGoBack; c.NavigationStarting += (s, e) => { if (!Mail.WebRules.Allowed(e.Uri)) e.Cancel = true; }; c.NavigationCompleted += (s, e) => { if (e.IsSuccess && _wait.Text.Length > 0) { _wait.Text = ""; Window.GetWindow(this)?.Dispatcher.BeginInvoke(new Action(() => { if (Window.GetWindow(this)?.IsActive == true && IsVisible) Web.Focus(); })); } };
                c.NewWindowRequested += (s, e) => { if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var u) && (Stays(u) || u.Scheme == "about")) return; e.Handled = true; if (Mail.Page.Link(e.Uri) is string l && !AeroApp.Quiet) { Native.PassFocusOn(); ShellImage.Open(l); } }; // links in messages open in the user's browser
                c.PermissionRequested += (s, e) => { if (e.PermissionKind != CoreWebView2PermissionKind.ClipboardRead) e.State = CoreWebView2PermissionState.Deny; }; c.ProcessFailed += (s, e) => { if (!_gone && e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) Dispatcher.BeginInvoke(new Action(() => Bad("The page has stopped. Close this window or choose another folder, then try again."))); }; c.Navigate(_next);
            }
            catch (Exception e) when (e is WebView2RuntimeNotFoundException || e is System.Runtime.InteropServices.COMException || e is UnauthorizedAccessException || e is InvalidOperationException || e is IOException || e is DllNotFoundException) { if (!_gone) Bad(_name + " needs the WebView2 Runtime, which Windows 11 normally contains."); }
        }
        void Bad(string text) { Web.Visibility = Visibility.Collapsed; _wait.Text = text; Failed?.Invoke(); }
        void Where(string u) { if (!Uri.TryCreate(u, UriKind.Absolute, out var x)) return; _where.Text = x.Host; AutomationProperties.SetName(_where, "Address: " + x.Host); _where.FontWeight = FontWeights.SemiBold; _lock.Source = Glyph.Get(x.Scheme == "https" ? "web" : "warn"); _where.ToolTip = x.GetLeftPart(UriPartial.Path); Went?.Invoke(u); }
        public void FocusPage() => Web.Focus(); public void Dispose() { _gone = true; Web.Dispose(); }
    }
}
