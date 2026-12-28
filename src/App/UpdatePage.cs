using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using FrutigerAero.Ui;

namespace FrutigerAero.App
{
    /// <summary>Looking for a new version, and who made what.</summary>
    public sealed partial class MainWindow
    {
        Updates _updates; Update _found; string _said; CancellationTokenSource _fetch; double _part; bool _asking; Button _newer;
        Updates News => _updates ?? (_updates = new Updates(_p));

        void UpdatePage()
        {
            H1("Updates and about", "Frutiger Aero " + Updates.Own + (_offline || Updates.Build.Length == 0 ? "" : ", build " + Updates.Build)); OldIcons(); bool busy = _asking || _fetch != null; var state = new TextBlock { Text = _said ?? (_found != null ? "Version " + _found.Version + " is available." : "Press the button to see whether there is a new version."), TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 8) }; Access.Live(state); _c.Children.Add(state);
            if (busy) { var bar = new ProgressBar { Height = 12, Maximum = 1, IsIndeterminate = _asking, Value = _part, Margin = new Thickness(0, 0, 0, 10) }; AutomationProperties.SetName(bar, _asking ? "Looking for a new version" : "Fetching the new version"); _c.Children.Add(bar); _bar = bar; }
            var w = new WrapPanel(); if (_fetch != null) w.Children.Add(Btn("Cancel", () => _fetch?.Cancel()));
            else { if (_found?.File != null) w.Children.Add(Btn("Download and install...", () => Fetch(), true)); var look = Btn("Check for updates", () => AskGitHub(false), _found == null); look.IsEnabled = !_asking; w.Children.Add(look); w.Children.Add(Btn("Open the release page", () => Open(_found?.Page ?? Updates.Home + "/releases"))); } _c.Children.Add(w);
            if (_found != null && _found.Notes.Length > 0) { H2("What is new in " + _found.Version); var notes = new TextBox { Text = _found.Notes, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 230 }; AutomationProperties.SetName(notes, "What is new"); _c.Children.Add(notes); }
            var auto = new AeroCheck { Content = "Look for new versions once a day and tell me", IsChecked = !_offline && News.Choice.Auto, Margin = new Thickness(0, 12, 0, 0) }; AutomationProperties.SetName(auto, "Look for new versions once a day and tell me"); auto.Click += (s, e) => { bool on = auto.IsChecked == true; News.Change(c => { c.Auto = on; c.Asked = true; c.Skip = ""; }); }; _c.Children.Add(auto);
            _c.Children.Add(new TextBlock { Text = "A small window above the clock tells you about a new version. GitHub is asked for the newest version and sees your internet address, as with any web page. Nothing is downloaded or installed without your consent.", Style = St("Sub"), Margin = new Thickness(25, 1, 0, 7) });
            H2("About"); Note("Copyright (c) 2026, The Frutiger Aero Project contributors. Free to use, change and share under the BSD 3-Clause licence, without any warranty. This is an independent project. It is not made, sponsored or approved by Microsoft.");
            var l = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) }; l.Children.Add(Btn("Licence", () => Paper("License.txt"))); l.Children.Add(Btn("Third-party notices", () => Paper("Third-party notices.txt"))); l.Children.Add(Btn("Project page", () => Open(Updates.Home))); _c.Children.Add(l);
            H2("Ideas behind the icons"); Note("All icons were drawn for this project. Those of the programs below follow the idea of the original logo, so that you can find them. The marks belong to their owners, who have no part in this project:"); var table = new Grid { Margin = new Thickness(0, 6, 0, 0) }; table.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.2, GridUnitType.Star) }); table.ColumnDefinitions.Add(new ColumnDefinition());
            foreach (var c in Credit.All) { int row = table.RowDefinitions.Count; table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); var a = new TextBlock { Text = c.Program, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 14, 3) }; var b = new TextBlock { Text = c.Owner, Style = St("Sub"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 3) }; Grid.SetRow(a, row); Grid.SetRow(b, row); Grid.SetColumn(b, 1); table.Children.Add(a); table.Children.Add(b); } _c.Children.Add(table);
        }
        ProgressBar _bar;
        void Paper(string name) { var f = Path.Combine(_p.Install, name); if (File.Exists(f)) Open(f); else Status("The file is missing: " + name); }
        void Again() { if (_page == "Updates") Show("Updates"); }

        /// <param name="quiet">The daily look: it says something only when there is a new version.</param>
        async void AskGitHub(bool quiet)
        {
            if (_asking || _fetch != null) return; _asking = true; if (!quiet) { _said = "Looking for a new version..."; Again(); }
            try { _found = await News.Look(); _said = _found == null ? "You have the newest version." : _found.File == null ? "Version " + _found.Version + " is available on the release page." : null; if (_found == null) News.Clean(); }
            catch (Updates.Problem e) { _e.Log.Warn("Updates: " + e.Message + (e.InnerException == null ? "" : " " + e.InnerException.Message)); if (!quiet) _said = e.Message; }
            finally { _asking = false; }
            if (_newer != null) { _newer.Visibility = _found != null ? Visibility.Visible : Visibility.Collapsed; if (_found != null) { _newer.Content = "Version " + _found.Version + " is available"; Access.Tell(_newer, (string)_newer.Content); } } if (_found != null) _foot.Visibility = Visibility.Visible; Again();
        }
        async void Fetch()
        {
            if (_fetch != null || _asking || _found?.File == null) return; var u = _found; string file = null; _part = 0; _said = "Fetching version " + u.Version + " (" + (u.Size / 1048576.0).ToString("0.0") + " MB)..."; using (var stop = _fetch = new CancellationTokenSource())
            {
                Again(); try { file = await News.Fetch(u, new Progress<double>(v => { _part = v; if (_bar != null) _bar.Value = v; }), stop.Token); _said = null; }
                catch (Updates.Problem e) { _e.Log.Warn("Updates: " + e.Message + (e.InnerException == null ? "" : " " + e.InnerException.Message)); _said = e.Message; } catch (OperationCanceledException) { _said = "Cancelled."; } finally { _fetch = null; }
            }
            Again(); if (file == null || !IsLoaded) return;
            var text = "Version " + u.Version + " has been fetched and checked. Install it now?\n\nYour look, settings, mail accounts and the backup of your original Windows appearance stay as they are.\n\nAll Aero programs close, and the taskbar of Windows appears for a moment. Unsaved text in Notepad and Paint is saved to Documents." + (Companion.IsRunning("Terminal") ? "\n\nAero Terminal is open. Commands that run in it will be ended." : "");
            if (MessageBox.Show(this, text, "Install the update", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK) return;
            if (AeroApp.Quiet) { Status("Test build: nothing was installed."); return; } try { News.Install(file, u); Close(); } catch (Updates.Problem e) { _said = e.Message; Again(); }
        }
    }
}
