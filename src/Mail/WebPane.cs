using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using FrutigerAero.Mail;
using FrutigerAero.Ui;

namespace FrutigerAero.MailApp
{
    /// <summary>Outlook or Gmail on the web inside Aero Mail, kept apart from the browser and from other accounts.</summary>
    sealed class WebPane : WebFrame
    {
        static readonly string[] Outlook = { "outlook.live.com", "outlook.office.com", "outlook.office365.com", "outlook.cloud.microsoft", "login.live.com", "login.microsoftonline.com", "account.live.com" }, Gmail = { "mail.google.com", "accounts.google.com", "contacts.google.com" };
        public readonly Account Account; readonly Border _no; bool Google => Account.Provider == "gmail"; protected override bool Stays(Uri u) => (Google ? Gmail : Outlook).Contains(u.Host);
        public WebPane(Hub h, Account a, Action<Account> password) : base(a.WebName, "Opening " + a.WebName + "...")
        {
            Account = a; var start = WebRules.Start(a); Add("Home", "Back to the inbox", () => Go(start)); void Outside() { if (!AeroApp.Quiet) { Native.PassFocusOn(); ShellImage.Open(start); } } Add("Open in the browser", "Open " + a.WebName + " in your browser", Outside, true);
            _no = Reader.Bar("warn", new TextBlock { Text = "Google does not accept the sign-in in this window. An app password works, and shows your mail in Aero Mail's own list." }, AeroProgram.Command("Use an app password...", "Set the account up with an app password", () => password(a))); SetDock(_no, Dock.Top); Children.Insert(1, _no); Went += u => { if (Google) _no.Visibility = WebRules.Refused(u) ? Visibility.Visible : u.StartsWith("https://mail.google.com/", StringComparison.OrdinalIgnoreCase) ? Visibility.Collapsed : _no.Visibility; }; var _ = Open(h.Store.WebDir(a), start, false, a.WindowsAccount);
        }
    }
}
