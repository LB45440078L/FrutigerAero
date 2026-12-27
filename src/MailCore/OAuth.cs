using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace FrutigerAero.Mail
{
    /// <summary>The addresses of a sign-in service. They are fixed here; only tests use others.</summary>
    public sealed class OAuthService
    {
        public string Name, Authorize, Token, Revoke, Scope, Extra, Redirect; public bool ScopeAgain;
        public static readonly OAuthService Google = new OAuthService { Name = "Google", Authorize = "https://accounts.google.com/o/oauth2/v2/auth", Token = "https://oauth2.googleapis.com/token", Revoke = "https://oauth2.googleapis.com/revoke", Scope = "https://mail.google.com/", Extra = "&access_type=offline&prompt=consent", Redirect = "http://127.0.0.1:{0}/" };
        public static readonly OAuthService Microsoft = new OAuthService { Name = "Microsoft", Authorize = "https://login.microsoftonline.com/common/oauth2/v2.0/authorize", Token = "https://login.microsoftonline.com/common/oauth2/v2.0/token", Scope = "https://outlook.office.com/IMAP.AccessAsUser.All https://outlook.office.com/SMTP.Send offline_access", Extra = "&prompt=select_account", Redirect = "http://localhost:{0}/", ScopeAgain = true };
    }
    public sealed class SignInException : Exception { public readonly bool Again; public SignInException(string m, bool again = false) : base(m) { Again = again; } }

    /// <summary>
    /// Signing in with the user's own browser (RFC 8252 with PKCE): the password is typed at Google or Microsoft and never seen here. The answer comes back to a
    /// port that is open on this computer only, for as long as the sign-in lasts.
    /// </summary>
    public sealed class OAuth
    {
        [DataContract] sealed class Answer { [DataMember] public string access_token = null, refresh_token = null, error = null, error_description = null; [DataMember] public int expires_in = 0; }
        readonly OAuthService _s; readonly string _id, _secret; readonly HttpClient _http; string _access; DateTime _until; readonly SemaphoreSlim _one = new SemaphoreSlim(1, 1);
        public string Refresh { get; private set; }
        /// <summary>Raised when the service hands out a new long-lived token, which replaces the old one.</summary>
        public event Action<string> Renewed;
        public OAuth(OAuthService s, string id, string secret, string refresh = null) { _s = s; _id = id; _secret = secret; Refresh = refresh; _http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) }; }

        static string Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        static string Random() { var b = new byte[32]; using (var r = RandomNumberGenerator.Create()) r.GetBytes(b); return Url(b); }

        /// <param name="open">Opens an address in the browser of the user.</param>
        public async Task SignIn(string address, Action<string> open, CancellationToken stop)
        {
            string state = Random(), verifier = Random(), challenge; using (var h = SHA256.Create()) challenge = Url(h.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            var four = new TcpListener(IPAddress.Loopback, 0); four.Start(); int port = ((IPEndPoint)four.LocalEndpoint).Port; TcpListener six = null; try { six = new TcpListener(IPAddress.IPv6Loopback, port); six.Start(); } catch (SocketException) { six = null; } // a browser may take "localhost" for either
            try
            {
                var back = string.Format(_s.Redirect, port); var e = (Func<string, string>)Uri.EscapeDataString;
                open(_s.Authorize + "?response_type=code&client_id=" + e(_id) + "&redirect_uri=" + e(back) + "&scope=" + e(_s.Scope) + "&state=" + state + "&code_challenge=" + challenge + "&code_challenge_method=S256" + (string.IsNullOrEmpty(address) ? "" : "&login_hint=" + e(address)) + _s.Extra);
                var q = await Wait(four, six, state, stop).ConfigureAwait(false); if (q.TryGetValue("error", out var no)) throw new SignInException(no == "access_denied" ? "The sign-in was cancelled in the browser." : _s.Name + " declined the sign-in: " + (q.TryGetValue("error_description", out var why) ? why : no));
                await Ask(new Dictionary<string, string> { ["grant_type"] = "authorization_code", ["code"] = q["code"], ["redirect_uri"] = back, ["code_verifier"] = verifier }, stop).ConfigureAwait(false); if (Refresh == null) throw new SignInException(_s.Name + " gave access only for a moment. Please sign in again.");
            }
            finally { four.Stop(); six?.Stop(); }
        }

        static async Task<Dictionary<string, string>> Wait(TcpListener four, TcpListener six, string state, CancellationToken stop)
        {
            using (var end = CancellationTokenSource.CreateLinkedTokenSource(stop))
            {
                end.CancelAfter(TimeSpan.FromMinutes(5)); using (end.Token.Register(() => { four.Stop(); six?.Stop(); }))
                {
                    Task<TcpClient> a = four.AcceptTcpClientAsync(), b = six?.AcceptTcpClientAsync();
                    while (true)
                    {
                        TcpClient c; try { var t = b == null ? a : await Task.WhenAny(a, b).ConfigureAwait(false); if (t == a) a = four.AcceptTcpClientAsync(); else b = six.AcceptTcpClientAsync(); try { c = await t.ConfigureAwait(false); } catch (SocketException) when (!end.IsCancellationRequested) { continue; } } // one connection that breaks off early does not end the waiting
                        catch (Exception x) when (x is ObjectDisposedException || x is SocketException || x is InvalidOperationException) { stop.ThrowIfCancellationRequested(); throw new SignInException("Nobody signed in within five minutes."); }
                        Dictionary<string, string> answer = null; using (c) try
                        {
                            c.ReceiveTimeout = c.SendTimeout = 5000; var s = c.GetStream(); var line = await First(s, end.Token).ConfigureAwait(false); var q = Query(line); bool mine = q.TryGetValue("state", out var st) && st == state && (q.ContainsKey("code") || q.ContainsKey("error")); if (mine) answer = q; // anything else that knocks on this port is not the answer
                            var body = Encoding.UTF8.GetBytes(mine ? Page(q.ContainsKey("code")) : ""); var head = Encoding.ASCII.GetBytes((mine ? "HTTP/1.1 200 OK" : "HTTP/1.1 404 Not Found") + "\r\nContent-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'none'; style-src 'unsafe-inline'\r\nConnection: close\r\nContent-Length: " + body.Length + "\r\n\r\n");
                            await s.WriteAsync(head, 0, head.Length).ConfigureAwait(false); await s.WriteAsync(body, 0, body.Length).ConfigureAwait(false); await s.FlushAsync().ConfigureAwait(false); 
                        }
                        catch (IOException) { }
                        if (answer != null) return answer; // also when the browser did not wait for the page
                    }
                }
            }
        }
        static async Task<string> First(NetworkStream s, CancellationToken stop)
        {
            var b = new byte[16384]; int n = 0; while (n < b.Length) { var read = s.ReadAsync(b, n, b.Length - n); if (await Task.WhenAny(read, Task.Delay(5000, stop)).ConfigureAwait(false) != read) { _ = read.ContinueWith(t => t.Exception, TaskContinuationOptions.OnlyOnFaulted); break; } int k = await read.ConfigureAwait(false); if (k == 0) break; n += k; if (Encoding.ASCII.GetString(b, 0, n).Contains("\r\n\r\n")) break; }
            var t1 = Encoding.ASCII.GetString(b, 0, n); int i = t1.IndexOf('\n'); return i < 0 ? t1 : t1.Substring(0, i).Trim();
        }
        public static Dictionary<string, string> Query(string request)
        {
            var r = new Dictionary<string, string>(); var p = (request ?? "").Split(' '); int i = p.Length > 1 && p[0] == "GET" ? p[1].IndexOf('?') : -1; if (i < 0) return r;
            foreach (var x in p[1].Substring(i + 1).Split('&')) { int k = x.IndexOf('='); if (k > 0) r[Uri.UnescapeDataString(x.Substring(0, k))] = Uri.UnescapeDataString(x.Substring(k + 1).Replace('+', ' ')); } return r;
        }
        static string Page(bool ok) => "<!doctype html><title>Aero Mail</title><style>body{margin:0;height:100vh;display:grid;place-items:center;font:17px 'Segoe UI',sans-serif;color:#14304a;background:linear-gradient(#dff3fd,#8fd0ec 45%,#4fa9d6)}main{padding:34px 46px;border:1px solid #fff;border-radius:12px;background:linear-gradient(rgba(255,255,255,.9),rgba(255,255,255,.62) 49%,rgba(232,246,253,.72) 50%,rgba(255,255,255,.85));box-shadow:0 8px 34px rgba(10,60,100,.35);text-align:center}h1{font-size:24px;font-weight:400;color:#003399;margin:0 0 8px}</style><main><h1>" + (ok ? "You are signed in" : "Not signed in") + "</h1>You can close this page and go back to Aero Mail.</main>";

        /// <summary>A token that is valid for the next minutes. Asks the service for a new one when needed.</summary>
        public async Task<string> Access(CancellationToken stop, bool fresh = false)
        {
            await _one.WaitAsync(stop).ConfigureAwait(false); try { if (!fresh && _access != null && DateTime.UtcNow < _until) return _access; if (Refresh == null) throw new SignInException("Please sign in again.", true); await Ask(new Dictionary<string, string> { ["grant_type"] = "refresh_token", ["refresh_token"] = Refresh }, stop).ConfigureAwait(false); return _access; } finally { _one.Release(); }
        }
        async Task Ask(Dictionary<string, string> form, CancellationToken stop)
        {
            form["client_id"] = _id; if (!string.IsNullOrEmpty(_secret)) form["client_secret"] = _secret; if (_s.ScopeAgain && form["grant_type"] == "refresh_token") form["scope"] = _s.Scope;
            using (var r = await _http.PostAsync(_s.Token, new FormUrlEncodedContent(form), stop).ConfigureAwait(false))
            {
                var text = await r.Content.ReadAsStringAsync().ConfigureAwait(false); Answer a = null; try { a = Json.Read<Answer>(text); } catch (SerializationException) { }
                if (!r.IsSuccessStatusCode || a?.access_token == null) { if ((int)r.StatusCode >= 500) throw new HttpRequestException(_s.Name + " is not available at the moment (" + (int)r.StatusCode + ")."); throw new SignInException(a?.error == "invalid_grant" ? _s.Name + " no longer accepts the earlier sign-in. Please sign in again." : _s.Name + " declined: " + ((a?.error_description ?? a?.error ?? "error " + (int)r.StatusCode).Split('\r', '\n')[0]), true); }
                _access = a.access_token; _until = DateTime.UtcNow.AddSeconds(Math.Max(60, a.expires_in) - 60); if (!string.IsNullOrEmpty(a.refresh_token) && a.refresh_token != Refresh) { Refresh = a.refresh_token; Renewed?.Invoke(Refresh); }
            }
        }
        /// <summary>Tells the service that access is no longer wanted. Microsoft offers no such address; there the user removes it on the account page.</summary>
        public async Task Forget() { if (_s.Revoke == null || Refresh == null) return; try { using (await _http.PostAsync(_s.Revoke, new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = Refresh })).ConfigureAwait(false)) { } } catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException) { } }
    }
}
