using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero.Ui;

namespace FrutigerAero.App
{
    /// <summary>
    /// The small window above the clock that says there is a new version. It asks once whether it may look every day, never takes the focus from
    /// what the user is doing, and fetches or installs nothing before a button was pressed for it.
    /// </summary>
    public sealed class OfferWindow : GlassWindow
    {
        public enum Step { Ask, Found, Fetching, Ready, Failed, Explorer, Shared }
        readonly ThemeEngine _e; readonly Updates _news; readonly Update _u; readonly StackPanel _words = new StackPanel(), _row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right }; readonly TextBlock _main = new TextBlock { FontSize = 16 };
        CancellationTokenSource _stop; string _file; public Step Now { get; private set; }
        /// <summary>For tests: what "Install now" and "Restart now" do.</summary>
        internal Action<string> Install; internal Func<bool> Restart; internal Func<int> Share; readonly List<string> _names;

        public OfferWindow(ThemeEngine e, Updates news, Step first, Update u = null, List<string> names = null)
        {
            _e = e; _news = news; _u = u; _names = names ?? new List<string>(); Share = () => SharedIcons.Run(_e.Paths, true); Title = "Frutiger Aero"; Width = 420; SizeToContent = SizeToContent.Height; ResizeMode = ResizeMode.NoResize; WindowStartupLocation = WindowStartupLocation.Manual; ShowActivated = false; Topmost = true; Icon = Art.Icon(e.Paths.Icons, "app", 32); SetLook(e.LoadSettings());
            Install = f => _news.Install(f, _u); Restart = () => ExplorerControl.Restart(_e); _main.Style = Parts.Style("H1"); _main.FontSize = 16; Access.Live(_main, true);
            var pic = new Image { Source = Art.Icon(e.Paths.Icons, "app", 64), Width = 40, Height = 40, Margin = new Thickness(0, 0, 14, 0), VerticalAlignment = VerticalAlignment.Top }; var top = new DockPanel { Margin = new Thickness(18, 14, 18, 16) }; DockPanel.SetDock(pic, Dock.Left); top.Children.Add(pic); top.Children.Add(_words);
            var foot = AeroProgram.StatusBar(_row); foot.Padding = new Thickness(12, 10, 14, 10); var all = new DockPanel(); DockPanel.SetDock(foot, Dock.Bottom); all.Children.Add(foot); var body = new Border { Child = top }; body.SetResourceReference(Border.BackgroundProperty, "Page"); all.Children.Add(body); Content = Access.Sized(all); if (Access.TextScale > 1) Width = Math.Min(Screens.Work.Width - 20, 420 * Access.TextScale);
            SizeChanged += (s, a) => Corner(); Loaded += (s, a) => Corner(); Closed += (s, a) => _stop?.Cancel(); PreviewKeyDown += (s, a) => { if (a.Key == System.Windows.Input.Key.Escape) { a.Handled = true; Close(); } }; Show(first);
        }
        /// <summary>For tests: presses the button with this text.</summary>
        internal bool Has(string main) => _main.Text == main;
        internal void Press(string text) { foreach (Button b in _row.Children) if ((string)b.Content == text) { b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); return; } throw new InvalidOperationException("There is no button " + text); }
        void Corner() { var a = Screens.Work; Left = a.Right - ActualWidth - 12; Top = Math.Max(a.Top, a.Bottom - ActualHeight - 12); }
        void Put(string main, string text, params Tuple<string, Action>[] buttons)
        {
            _words.Children.Clear(); _row.Children.Clear(); _main.Text = main; _words.Children.Add(_main); if (text.Length > 0) _words.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0) });
            for (int i = 0; i < buttons.Length; i++) { var x = buttons[i]; var b = Parts.Button(x.Item1, x.Item2, i == 0); b.MinWidth = 86; b.Margin = new Thickness(8, 0, 0, 0); _row.Children.Add(b); }
        }
        static Tuple<string, Action> B(string text, Action a) => Tuple.Create(text, a);
        void Show(Step s, string why = null)
        {
            Now = s; var v = _u?.Version.ToString();
            switch (s)
            {
                case Step.Ask:
                    Put("Would you like to hear about new versions?", "Frutiger Aero can ask GitHub once a day whether there is a newer version, and tell you here. GitHub sees your internet address, as with any web page. Nothing is downloaded or installed without your consent.",
                        B("Yes, once a day", () => { _news.Change(c => { c.Asked = true; c.Auto = true; }); Close(); }), B("No, thank you", () => { _news.Change(c => c.Asked = true); Close(); })); break;
                case Step.Found:
                    Put("Would you like to update to version " + v + "?", "You have version " + Updates.Own + "." + (_u.File == null ? " This one has to be fetched from the release page." : " The download has " + Parts.Bytes(_u.Size) + "."), B(_u.File == null ? "Open the release page" : "Update", () => { if (_u.File == null) { ShellImage.Open(_u.Page); Close(); } else Fetch(); }), B("Later", Close), B("Skip this version", () => { _news.Change(c => c.Skip = v); Close(); }));
                    if (_u.Notes.Length > 0) { var t = new TextBox { Text = _u.Notes, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 150, Margin = new Thickness(0, 10, 0, 0) }; AutomationProperties.SetName(t, "What is new"); _words.Children.Add(t); }
                    var off = Chrome.Link("Do not look for new versions any more", () => { _news.Change(c => c.Auto = false); Close(); }); off.Margin = new Thickness(0, 10, 0, 0); _words.Children.Add(off); break;
                case Step.Fetching:
                    Put("Fetching version " + v, "You can go on working meanwhile.", B("Cancel", () => _stop?.Cancel())); var bar = new ProgressBar { Height = 12, Maximum = 1, Margin = new Thickness(0, 12, 0, 0) }; AutomationProperties.SetName(bar, "Fetching the new version"); _bar = bar; _words.Children.Add(bar); break;
                case Step.Ready:
                    Put("Version " + v + " is ready", "All Aero programs close, and the taskbar of Windows appears for a moment. Unsaved text in Notepad and Paint is saved to Documents. Your look, settings and mail accounts stay as they are." + (Companion.IsRunning("Terminal") ? "\n\nAero Terminal is open. Commands that run in it will be ended." : ""),
                        B("Install now", () => { if (AeroApp.Quiet) { Close(); return; } try { Install(_file); Close(); } catch (Updates.Problem e) { Show(Step.Failed, e.Message); } }), B("Later", Close)); break;
                case Step.Failed: Put("The update was not installed", why, B("Try again", () => Fetch()), B("Close", Close)); break;
                case Step.Shared:
                    var few = string.Join(", ", _names.Take(6)) + (_names.Count > 6 ? " and " + (_names.Count - 6) + " more" : ""); Put(_names.Count == 1 ? "One program still has its old icon" : _names.Count + " programs still have their old icons", few + ".\n\nTheir shortcuts belong to all users of this PC, so Windows asks for the permission of an administrator. Ordinary folders get their glass picture as well. You can undo this at any time under Desktop in the Aero Control Panel.",
                        B("Change the icons", async () => { foreach (Button b in _row.Children) b.IsEnabled = false; int r = await Task.Run(() => Share()); if (r == SharedIcons.Done) Close(); else if (r == SharedIcons.Partly) Put("Some icons could not be changed", "Windows did not let these shortcuts be saved. The others have their new icon.", B("Close", Close)); else Put("Nothing was changed", "Windows did not get the permission. You can do this later under Desktop in the Aero Control Panel.", B("Close", Close)); }), B("No, thank you", Close)); break;
                case Step.Explorer:
                    Put("One step is left", "File Explorer still holds a part of the earlier version, so folders do not have their Aero pictures. Restarting it helps. The taskbar disappears for a moment and open folder windows close. Other programs are not affected.",
                        B("Restart File Explorer", async () => { foreach (Button b in _row.Children) b.IsEnabled = false; bool ok = await Task.Run(() => Restart()); if (ok) Close(); else Put("File Explorer could not be restarted", "Sign out and in again instead.", B("Close", Close)); }), B("Later", Close)); break;
            }
        }
        ProgressBar _bar;
        internal async void Fetch()
        {
            if (_stop != null) return; Show(Step.Fetching); Step next = Step.Found; string why = null; using (var stop = _stop = new CancellationTokenSource())
                try { _file = await _news.Fetch(_u, new Progress<double>(x => { if (_bar != null) _bar.Value = x; }), stop.Token); next = Step.Ready; }
                catch (Updates.Problem e) { _e.Log.Warn("Updates: " + e.Message + (e.InnerException == null ? "" : " " + e.InnerException.Message)); next = Step.Failed; why = e.Message; } catch (OperationCanceledException) { } finally { _stop = null; }
            Show(next, why);
        }

        // --- the program ---------------------------------------------------------------------------------------------------
        /// <summary>FrutigerAero.exe /offer version, /offer explorer or /offer shared. Ends without a window when there is nothing to say.</summary>
        public static int Run(ThemeEngine e, string what)
        {
            using (var m = new Mutex(true, Companion.Mutex("Offer"), out var first))
            {
                if (!first) return 0; var news = new Updates(e.Paths); Step step; Update u = null; List<string> names = null; var now = DateTime.UtcNow;
                if (what == "explorer") { if (!AgentControl.ExplorerHoldsOldPart) return 0; step = Step.Explorer; }
                else if (what == "shared")
                {
                    if (!e.LoadSettings().AppIcons || Json.Load<EngineState>(e.Paths.StateFile)?.Phase != EngineState.Applied) return 0; var all = SharedIcons.AllWaiting(e.Paths); var fresh = all.Where(x => !news.Choice.Offered(x.Item2)).ToList(); if (fresh.Count == 0) return 0;
                    news.Change(c => c.Shared = string.Join("|", (c.Shared ?? "").Split('|').Concat(all.Select(x => x.Item2)).Where(x => x.Length > 0).Distinct())); names = all.Select(x => x.Item1).ToList(); step = Step.Shared; // closing the window is an answer too
                }
                else if (!news.Choice.Auto) { if (news.Choice.Asked) return 0; news.Change(c => c.Asked = true); step = Step.Ask; } // closing the window is an answer too
                else { if (!news.Due(now)) return 0; try { u = Task.Run(() => news.Look()).GetAwaiter().GetResult(); } catch (Updates.Problem x) { e.Log.Warn("Updates: " + x.Message); return 1; } if (!news.Choice.Wants(u)) return 0; step = Step.Found; }
                var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; AeroApp.LoadTheme(app); Tokens.Apply(app.Resources, e.LoadSettings()); app.DispatcherUnhandledException += (s, x) => { e.Log.Error("Update window", x.Exception); x.Handled = true; app.Shutdown(1); };
                var w = new OfferWindow(e, news, step, u, names); using (var exit = new EventWaitHandle(false, EventResetMode.AutoReset, Companion.Exit("Offer"))) { exit.Reset(); ThreadPool.RegisterWaitForSingleObject(exit, (o, t) => app.Dispatcher.BeginInvoke(new Action(w.Close)), null, -1, true); return app.Run(w); }
            }
        }
    }
}
