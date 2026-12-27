using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using FrutigerAero.Mail;
using FrutigerAero.Ui;

namespace FrutigerAero.MailApp
{
    /// <summary>One mailbox while the program runs.</summary>
    sealed class Box
    {
        public Account A; public Session S; /// <summary>What went wrong last, in plain words; null when all is well.</summary>
        public string Problem; public bool NeedsUser; public int Busy; public bool Ready; public DateTime Last; public readonly HashSet<string> Loaded = new HashSet<string>();
        public Folder Outbox = new Folder { Path = "*outbox", Name = "Outbox", Role = Role.Outbox };
        public IEnumerable<Folder> Folders { get { if (S == null) yield break; foreach (var f in S.Folders) { yield return f; if (f.Role == Role.Inbox) yield return Outbox; } } }
        public Folder Find(string path) => Folders.FirstOrDefault(f => f.Path == path); public Folder Inbox => S?.Find(Role.Inbox);
    }

    /// <summary>All mailboxes of the user: fetches and sends mail, whether a window is open or not. Lives on the thread of the windows; the work itself runs elsewhere.</summary>
    sealed class Hub
    {
        public readonly AeroContext C; public readonly Store Store; public readonly List<Box> Boxes = new List<Box>(); public MailSettings Set => Store.Settings;
        /// <summary>A list, a number or a problem of a mailbox changed.</summary>
        public event Action<Box> Changed; public event Action AccountsChanged; public event Action<Box, List<Head>> Arrived; readonly DispatcherTimer _timer = new DispatcherTimer(); public bool Offline;
        public Hub(AeroContext c, string data = null) { C = c; Store = new Store(data ?? c.Paths.Data); _timer.Tick += (s, e) => { foreach (var b in Boxes) { var _ = Check(b); } }; Retime(); System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += (s, e) => { if (e.IsAvailable) Application.Current?.Dispatcher.BeginInvoke(new Action(async () => { await Task.Delay(3000); CheckAll(); })); }; }
        public void Retime() { _timer.Stop(); if (Set.Minutes > 0) { _timer.Interval = TimeSpan.FromMinutes(Set.Minutes); _timer.Start(); } }
        public void Start() { foreach (var a in Set.Accounts) Open(a); }
        void Open(Account a) { var b = new Box { A = a }; Boxes.Add(b); if (a.Web) { b.Ready = true; return; } b.S = new Session(a, Store, Sign(a)); foreach (var f in b.S.Folders.Where(f => f.Role == Role.Inbox)) Load(b, f); Count(b); if (Offline) return; var _ = Check(b); Watch(b); }
        async void Watch(Box b) { var s = b.S; try { await Task.Run(() => s.Watch(() => Application.Current?.Dispatcher.BeginInvoke(new Action(() => { if (b.S == s) { var _ = Check(b, true); } })))); } catch (Exception e) when (Session.Ordinary(e)) { } }

        // --- signing in with the browser ---------------------------------------------------------------------------------------
        /// <summary>The number under which a program is known to Google or Microsoft. Aero Mail has none of its own: it belongs to whoever registers it, see the documentation.</summary>
        public string ProgramId(Provider p) => p.Id == "gmail" ? Set.GoogleId : p.Id == "outlook" ? Set.MicrosoftId : null; public const string GoogleSecret = "Mail/google-program";
        public OAuth Sign(Account a, string refresh = null) { var p = Provider.Of(a.Provider); var id = ProgramId(p); if (!a.Browser || p.Browser == null || string.IsNullOrWhiteSpace(id)) return null; var o = new OAuth(p.Browser, id.Trim(), p.Id == "gmail" ? Vault.Load(GoogleSecret) : null, refresh ?? Vault.Load(a.Secret)); o.Renewed += r => Vault.Save(a.Secret, a.User, r); return o; }

        // --- accounts ------------------------------------------------------------------------------------------------------------
        public void Add(Account a) { Set.Accounts.Add(a); Store.Save(); Open(a); AccountsChanged?.Invoke(); }
        /// <summary>Connects again after a password or a server changed.</summary>
        public void Again(Account a) { Store.Save(); int i = Boxes.FindIndex(b => b.A.Id == a.Id); if (i >= 0) { Boxes[i].S?.Dispose(); Boxes.RemoveAt(i); } Open(a); var n = Boxes[Boxes.Count - 1]; Boxes.RemoveAt(Boxes.Count - 1); Boxes.Insert(i < 0 ? Boxes.Count : i, n); AccountsChanged?.Invoke(); }
        public async Task Remove(Account a) { var b = Boxes.FirstOrDefault(x => x.A.Id == a.Id); var o = a.Browser ? Sign(a) : null; if (b != null) { b.S?.Dispose(); Boxes.Remove(b); } AccountsChanged?.Invoke(); if (o != null) await Task.WhenAny(o.Forget(), Task.Delay(4000)); Store.Remove(a); }
        /// <summary>Something about how things are shown changed.</summary>
        public void Renamed() => AccountsChanged?.Invoke();
        public void Stop() { _timer.Stop(); foreach (var b in Boxes) b.S?.Dispose(); Store.SavePeople(); }

        // --- fetching ------------------------------------------------------------------------------------------------------------
        public void Load(Box b, Folder f) { if (f.Role == Role.Outbox || !b.Loaded.Add(f.Path)) return; int unread = f.Unread, total = f.Total; Store.LoadList(b.A, f); f.Unread = unread; f.Total = total; }
        public void CheckAll() { foreach (var b in Boxes) { var _ = Check(b); } }
        public Task<bool> Do(Box b, Func<Session, Task> work, bool quiet = false) => Do(b, async s => { await work(s); return true; }, quiet);
        /// <summary>Runs something with a mailbox and remembers what went wrong.</summary>
        public async Task<bool> Do(Box b, Func<Session, Task<bool>> work, bool quiet = false)
        {
            var s = b.S; if (s == null) return false; b.Busy++; Changed?.Invoke(b); bool ok = false; try { ok = await Task.Run(() => work(s)); if (b.S == s) { b.Problem = null; b.NeedsUser = false; } } catch (Exception e) when (Session.Ordinary(e)) { if (!s.End.IsCancellationRequested && !quiet) { b.Problem = Session.Explain(e, b.A); b.NeedsUser = Session.NeedsUser(e); C.Engine.Log.Info("Mail: " + e.GetType().Name + " (" + b.A.Provider + ")"); } }
            b.Busy--; Count(b); Changed?.Invoke(b); return ok;
        }
        public async Task Check(Box b, bool inboxOnly = false)
        {
            if (b.S == null || Offline || b.Busy > 0 && !b.Ready) return; List<Head> fresh = null; bool first = !b.Ready;
            await Do(b, async s => { await s.Flush(); if (!inboxOnly || s.Folders.Count == 0) await s.ReadFolders(); });
            var inbox = b.Inbox; if (inbox == null) return; Load(b, inbox); bool never = inbox.Validity == 0; if (await Do(b, async s => { fresh = await s.Sync(inbox); })) { b.Ready = true; b.Last = DateTime.Now; }
            Changed?.Invoke(b); var news = fresh?.Where(h => !h.Seen && (!first || h.Date > DateTime.Now.AddDays(-2))).ToList(); if (!never && news?.Count > 0) Arrived?.Invoke(b, news);
        }
        public Task<bool> Sync(Box b, Folder f) { Load(b, f); return Offline || f.Role == Role.Outbox || !f.Holds ? Task.FromResult(true) : Do(b, s => s.Sync(f)); }
        public void Count(Box b) { if (b.S == null) return; var w = Store.Waiting(b.A); b.Outbox.Total = b.Outbox.Unread = w.Length; }
        /// <summary>The outbox is a folder on this computer; its messages are numbered in their order.</summary>
        public List<Head> Waiting(Box b) { var r = new List<Head>(); uint n = 0; foreach (var f in Store.Waiting(b.A)) { n++; try { var m = MimeKit.MimeMessage.Load(f); r.Add(new Head { Uid = n, From = b.A.Shown, Address = b.A.Address, To = string.Join("; ", m.To.Mailboxes.Select(x => string.IsNullOrWhiteSpace(x.Name) ? x.Address : x.Name)), Subject = Session.Clean(m.Subject), Ticks = m.Date.UtcTicks, Seen = true, Preview = "Waiting to be sent" }); } catch (Exception e) when (e is IOException || e is FormatException) { } } return r; }

        // --- actions: seen at once, undone when the server refuses ------------------------------------------------------------------
        public Task<bool> Seen(Box b, Folder f, IList<Head> l, bool on) { l = l.Where(h => h.Seen != on).ToList(); if (l.Count == 0 || f.Role == Role.Outbox) return Task.FromResult(true); foreach (var h in l) h.Seen = on; f.Unread = Math.Max(0, f.Unread + (on ? -l.Count : l.Count)); Changed?.Invoke(b); return Back(b, f, s => s.Mark(f, l, MailKit.MessageFlags.Seen, on), () => { foreach (var h in l) h.Seen = !on; f.Unread = Math.Max(0, f.Unread + (on ? l.Count : -l.Count)); }); }
        public Task<bool> Flag(Box b, Folder f, IList<Head> l, bool on) { l = l.Where(h => h.Flagged != on).ToList(); if (l.Count == 0 || f.Role == Role.Outbox) return Task.FromResult(true); foreach (var h in l) h.Flagged = on; Changed?.Invoke(b); return Back(b, f, s => s.Mark(f, l, MailKit.MessageFlags.Flagged, on), () => { foreach (var h in l) h.Flagged = !on; }); }
        async Task<bool> Back(Box b, Folder f, Func<Session, Task> work, Action undo) { if (await Do(b, work)) return true; undo(); Changed?.Invoke(b); return false; }
        /// <summary>Moves messages; without a target they are gone for good.</summary>
        public Task<bool> Move(Box b, Folder f, IList<Head> l, Folder to)
        {
            if (l.Count == 0) return Task.FromResult(true); if (f.Role == Role.Outbox) { var w = Store.Waiting(b.A); foreach (var h in l) if (h.Uid - 1 < w.Length) try { File.Delete(w[h.Uid - 1]); } catch (IOException) { } Count(b); Changed?.Invoke(b); return Task.FromResult(true); }
            lock (f) foreach (var h in l) f.Heads.Remove(h); int unread = l.Count(h => !h.Seen); f.Unread = Math.Max(0, f.Unread - unread); f.Total = Math.Max(0, f.Total - l.Count); if (to != null) { to.Unread += unread; to.Total += l.Count; } Changed?.Invoke(b);
            return Back(b, f, s => s.Move(f, l, to), () => { lock (f) foreach (var h in l) if (f.Heads.All(x => x.Uid != h.Uid)) f.Heads.Add(h); f.Unread += unread; f.Total += l.Count; if (to != null) { to.Unread = Math.Max(0, to.Unread - unread); to.Total = Math.Max(0, to.Total - l.Count); } });
        }
        public Task<bool> Send(Box b, MimeKit.MimeMessage m) { b.S.Queue(m); Count(b); Changed?.Invoke(b); return Offline ? Task.FromResult(false) : Do(b, s => s.Flush()); }

        // --- telling the user --------------------------------------------------------------------------------------------------------
        [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int s); [DllImport("winmm.dll", CharSet = CharSet.Unicode)] static extern bool PlaySoundW(string n, IntPtr m, int f);
        /// <summary>False while something fills the screen, a presentation runs, or Windows is told to be quiet.</summary>
        public static bool MayDisturb => !AeroApp.Quiet && (SHQueryUserNotificationState(out var s) != 0 || s == 5);
        /// <summary>The "new mail" sound of Windows, which the user can change like every other.</summary>
        public static void Ring() => PlaySoundW("MailBeep", IntPtr.Zero, 0x10000 | 0x1 | 0x2);
    }
}
