using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using FrutigerAero.Mail;
using FrutigerAero.Ui;

namespace FrutigerAero.MailApp
{
    /// <summary>
    /// The page of a mail service in a window of Aero Mail, so that nobody has to change to a browser and back: for signing in with Microsoft, and for creating an
    /// app password. Nothing of it is kept: the page runs "in private". Google allows its sign-in for programs only in a real browser, so that one is never shown here.
    /// </summary>
    sealed class SignInWindow : GlassWindow
    {
        sealed class Frame : WebFrame { public Frame(Hub h, string name, string address) : base(name, "Opening the page...") { var _ = Open(Path.Combine(h.C.Paths.Data, "mail", "signin"), address, true); } }
        readonly Frame _f; public string Password; bool _done;
        SignInWindow(Hub h, Window owner, string title, string address, string outside)
        {
            Title = title; Width = 560; Height = 720; MinWidth = 420; MinHeight = 420; ShowInTaskbar = false; GlassTop = 0; ForceSolid = true; Icon = Art.Icon(h.C.Paths.Icons, @"Apps\mail", 32); SetLook(h.C.Settings); Access.Grow(this); Height = Math.Min(Height, SystemParameters.WorkArea.Height - 20); if (owner?.IsVisible == true) { Owner = owner; WindowStartupLocation = WindowStartupLocation.CenterOwner; } else WindowStartupLocation = WindowStartupLocation.CenterScreen; _f = new Frame(h, title, address); Closed += (s, e) => _f.Dispose(); Access.Panes(this, () => _f, () => (Content as DockPanel)?.Children[0]);
        }
        /// <summary>Microsoft's sign-in. The answer reaches the program over the port that waits for it; then the caller closes the window.</summary>
        public static SignInWindow Start(Hub h, Window owner, string address, Action closed, Action<string> outside)
        {
            var w = new SignInWindow(h, owner, "Sign In", address, address); w.Content = new DockPanel { Children = { w._f } }; w._f.Failed += () => { w.Finish(); outside(address); }; w.Closed += (s, e) => { if (!w._done) closed(); }; w.Show(); return w;
        }
        public void Finish() { _done = true; Close(); }

        static string Steps(Provider p) => p.Id == "gmail" ? "1. Sign in above.   2. Type a name such as \"Aero Mail\" and choose Create.   3. Copy the 16 letters and paste them here:" : p.Id == "icloud" ? "1. Sign in above.   2. Open App-Specific Passwords and create one.   3. Copy it and paste it here:" : "1. Sign in above.   2. Create an app password.   3. Copy it and paste it here:";
        /// <summary>Shows the page where the service hands out app passwords. Null when the user closed the window.</summary>
        public static string Ask(Hub h, Window owner, Provider p)
        {
            var w = new SignInWindow(h, owner, "Create an App Password - " + p.Name, p.PasswordPage, p.PasswordPage); var box = new PasswordBox { MinWidth = 210, Padding = new Thickness(7, 5, 7, 5) }; AutomationProperties.SetName(box, "App password"); box.SetResourceReference(BackgroundProperty, "Field"); box.SetResourceReference(ForegroundProperty, "Text"); box.SetResourceReference(BorderBrushProperty, "BtnLine"); var ok = Parts.Button("Use this password", () => { w.Password = box.Password; w.Finish(); }, true); ok.IsDefault = true; ok.IsEnabled = false; ok.Margin = new Thickness(8, 0, 0, 0); box.PasswordChanged += (s, e) => ok.IsEnabled = box.Password.Trim().Length > 0;
            var paste = Parts.Button("Paste", () => { try { if (Clipboard.ContainsText()) box.Password = Clipboard.GetText().Trim(); } catch (System.Runtime.InteropServices.ExternalException) { } box.Focus(); }); paste.Margin = new Thickness(8, 0, 0, 0); var outside = Chrome.Link("Open this page in the browser instead", () => { if (!AeroApp.Quiet) { Native.PassFocusOn(); ShellImage.Open(p.PasswordPage); } }); outside.Margin = new Thickness(0, 8, 0, 0); var row = new WrapPanel { Margin = new Thickness(0, 8, 0, 0), Children = { box, paste, ok } };
            var words = new StackPanel { Children = { new TextBlock { Text = Steps(p), TextWrapping = TextWrapping.Wrap }, row, outside } }; var foot = AeroProgram.StatusBar(Access.Sized(words)); foot.Padding = new Thickness(14, 10, 14, 12); var root = new DockPanel(); DockPanel.SetDock(foot, Dock.Bottom); root.Children.Add(foot); root.Children.Add(w._f); w.Content = root; AeroProgram.Key(w, Key.Escape, ModifierKeys.None, w.Close); w.ShowDialog(); return w.Password;
        }
    }
}
