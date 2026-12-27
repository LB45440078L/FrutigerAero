using System;

namespace FrutigerAero.Mail
{
    /// <summary>What a web page inside Aero Mail may do.</summary>
    public static class WebRules
    {
        /// <summary>Protected pages only. The one exception is the answer of a sign-in, which goes to this computer itself.</summary>
        public static bool Allowed(string address) => address != null && (address.StartsWith("about:", StringComparison.OrdinalIgnoreCase) || Uri.TryCreate(address, UriKind.Absolute, out var u) && (u.Scheme == "https" || u.Scheme == "http" && u.IsLoopback));
        /// <summary>Google sometimes refuses a sign-in outside its own browsers. It says so in the address.</summary>
        public static bool Refused(string address) => Uri.TryCreate(address, UriKind.Absolute, out var u) && u.Host.StartsWith("accounts.google.", StringComparison.OrdinalIgnoreCase) && (u.AbsolutePath.IndexOf("/rejected", StringComparison.OrdinalIgnoreCase) >= 0 || u.Query.IndexOf("disallowed_useragent", StringComparison.OrdinalIgnoreCase) >= 0);
        /// <summary>Where Outlook or Gmail on the web begins: with the sign-in, and the address already filled in.</summary>
        public static string Start(Account a)
        {
            var x = Uri.EscapeDataString(a.Address.Trim()); if (a.Provider == "gmail") return "https://accounts.google.com/ServiceLogin?service=mail&passive=true&continue=https%3A%2F%2Fmail.google.com%2Fmail%2F&Email=" + x;
            return Provider.ForAddress(a.Address)?.Id == "outlook" ? "https://login.live.com/login.srf?wa=wsignin1.0&id=292841&wreply=https%3A%2F%2Foutlook.live.com%2Fowa%2F&username=" + x /* straight to the sign-in, not to the advertising page */ : "https://outlook.office.com/mail/?login_hint=" + x;
        }
    }
}
