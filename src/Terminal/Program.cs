using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FrutigerAero.Ui;
using Microsoft.Win32;

namespace FrutigerAero.TerminalApp
{
    static class Program { [STAThread] static int Main(string[] a) { Environment.SetEnvironmentVariable("COLORTERM", "truecolor"); return AeroProgram.Run("Terminal", "Aero Terminal", @"Apps\terminal", a, (c, x) => new TerminalWindow(c, x), TerminalWindow.Pictures); } }

    /// <summary>Command lines on dark glass, one per tab.</summary>
    sealed class TerminalWindow : GlassWindow
    {
        sealed class Shell1 { public string Name, Command, Icon = "terminal"; }
        sealed class Tab { public Shell1 Shell; public Pty Pty; public TermView View; public DockPanel Body; public RadioButton Head; public TextBlock Name; public bool Ended; }
        readonly AeroContext _c; readonly List<Tab> _tabs = new List<Tab>(); Tab _now; readonly StackPanel _heads = new StackPanel { Orientation = Orientation.Horizontal }; readonly Grid _stage = new Grid(); readonly List<Shell1> _shells = Shells(); readonly string _folder; double _font = 14;
        string FontFile => Path.Combine(_c.Paths.Data, "terminal.txt");

        static List<Shell1> Shells()
        {
            var l = new List<Shell1>(); string Sys(string f) => Path.Combine(Environment.SystemDirectory, f); string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles); void Add(string n, string file, string args = "", string icon = "terminal") { if (File.Exists(file)) l.Add(new Shell1 { Name = n, Command = "\"" + file + "\"" + (args.Length > 0 ? " " + args : ""), Icon = icon }); }
            Add("PowerShell", Path.Combine(pf, @"PowerShell\7\pwsh.exe"), "-NoLogo"); Add("Windows PowerShell", Sys(@"WindowsPowerShell\v1.0\powershell.exe"), "-NoLogo"); Add("Command Prompt", Sys("cmd.exe")); Add("Git Bash", Path.Combine(pf, @"Git\bin\bash.exe"), "--login -i", "git");
            try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lxss")) if (k != null) foreach (var s in k.GetSubKeyNames()) using (var d = k.OpenSubKey(s)) if (d?.GetValue("DistributionName") is string n && !n.StartsWith("docker-desktop") && n.All(ch => char.IsLetterOrDigit(ch) || ".-_".IndexOf(ch) >= 0)) Add(n + " (Linux)", Sys("wsl.exe"), "-d " + n); } catch (System.Security.SecurityException) { } return l;
        }

        public TerminalWindow(AeroContext c, string[] args, bool sample = false)
        {
            _c = c; Title = "Terminal"; Width = 860; Height = 520; MinWidth = 360; MinHeight = 200; WindowStartupLocation = WindowStartupLocation.CenterScreen; int want = Array.IndexOf(args, "/shell"); var first = want >= 0 && want + 1 < args.Length ? _shells.FirstOrDefault(x => x.Command.IndexOf("\\" + args[want + 1] + ".exe\"", StringComparison.OrdinalIgnoreCase) >= 0) : null; var dir = args.Where((a, i) => want < 0 || i != want + 1).FirstOrDefault(a => !a.StartsWith("/") && Directory.Exists(a)); _folder = dir ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); try { if (File.Exists(FontFile) && double.TryParse(File.ReadAllText(FontFile), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var f)) _font = f; } catch (IOException) { }
            Resources.MergedDictionaries.Add(Chrome.Art); var root = new DockPanel(); var strip = new DockPanel { Margin = new Thickness(8, 1, 8, 0), Height = 30 }; DockPanel.SetDock(strip, Dock.Top); root.Children.Add(strip); var add = Chrome.Small("M7,0 L9,0 L9,7 L16,7 L16,9 L9,9 L9,16 L7,16 L7,9 L0,9 L0,7 L7,7 Z", "New tab (Ctrl+Shift+T)", () => Open(_shells[0])); var more = Chrome.Small(Chrome.Down, "Choose a command line", null); more.Click += (s, e) => { var m = MenuOf(); m.PlacementTarget = more; m.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom; m.IsOpen = true; };
            var end = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) }; end.Children.Add(add); end.Children.Add(more); DockPanel.SetDock(end, Dock.Right); strip.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { _heads, Detach(strip, end) } }); AutomationProperties.SetName(_heads, "Tabs");
            var glass = new Border { Child = _stage, CornerRadius = new CornerRadius(4), Margin = new Thickness(7, 0, 7, 7), BorderThickness = new Thickness(1), BorderBrush = Chrome.Solid("#A0D8ECF6") }; void Paint() { var a = Tint.Parse(_c.Settings.AccentHex); var d = new Tint(5, 24, 36).Mix(a, .12); byte o = (byte)(_c.Settings.Transparency ? 255 - (int)(_c.Settings.GlassIntensity * .75) : 255); glass.Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(o, (byte)(d.R + 26), (byte)(d.G + 34), (byte)(d.B + 40)), 0), new GradientStop(Color.FromArgb(o, (byte)(d.R + 8), (byte)(d.G + 12), (byte)(d.B + 14)), .16), new GradientStop(Color.FromArgb(o, d.R, d.G, d.B), 1) }, 90); } Paint(); _c.SettingsChanged += Paint; Closed += (s, e) => _c.SettingsChanged -= Paint; root.Children.Add(glass); Content = root;
            void K(Key k, ModifierKeys m, Action a) => AeroProgram.Key(this, k, m, a); var cs = ModifierKeys.Control | ModifierKeys.Shift; K(Key.T, cs, () => Open(_shells[0])); K(Key.W, cs, () => Close(_now)); K(Key.Tab, ModifierKeys.Control, () => Step(1)); K(Key.Tab, cs, () => Step(-1)); K(Key.C, cs, () => _now?.View.Copy()); K(Key.V, cs, () => _now?.View.Paste()); K(Key.A, cs, () => _now?.View.SelectAll()); K(Key.OemPlus, ModifierKeys.Control, () => Size1(1)); K(Key.OemMinus, ModifierKeys.Control, () => Size1(-1)); K(Key.Add, ModifierKeys.Control, () => Size1(1)); K(Key.Subtract, ModifierKeys.Control, () => Size1(-1)); K(Key.D0, ModifierKeys.Control, () => Size1(0));
            PreviewKeyDown += (s, e) => { if (_now == null || Keyboard.Modifiers != ModifierKeys.Control) return; if (e.Key == Key.C && _now.View.Copy()) e.Handled = true; else if (e.Key == Key.V) { _now.View.Paste(); e.Handled = true; } };
            Closing += (s, e) => { int live = _tabs.Count(t => !t.Ended); if (!sample && live > 1 && AeroProgram.Ask(this, "Terminal", "Do you want to close all " + live + " tabs?", "The programs in them will be ended.", @"Apps\terminal", _c, "Close all tabs", "Cancel") != 0) e.Cancel = true; }; Closed += (s, e) => { foreach (var t in _tabs) t.Pty?.Dispose(); };
            if (!sample) Loaded += (s, e) => { if (_tabs.Count == 0) Open(first ?? _shells[0]); };
        }
        static UIElement Detach(Panel p, UIElement e) { p.Children.Remove(e); return e; }
        ContextMenu MenuOf()
        {
            var m = new ContextMenu(); foreach (var s in _shells) { var x = s; Parts.Item(m, s.Name, () => Open(x)); } m.Items.Add(new Separator()); Parts.Item(m, "Copy", () => _now?.View.Copy(), null, "Ctrl+Shift+C"); Parts.Item(m, "Paste", () => _now?.View.Paste(), null, "Ctrl+Shift+V"); Parts.Item(m, "Select all", () => _now?.View.SelectAll(), null, "Ctrl+Shift+A"); m.Items.Add(new Separator()); Parts.Item(m, "Larger text", () => Size1(1), null, "Ctrl++"); Parts.Item(m, "Smaller text", () => Size1(-1), null, "Ctrl+-"); Parts.Item(m, "Normal text", () => Size1(0), null, "Ctrl+0");
            m.Items.Add(new Separator()); Parts.Item(m, "Open Windows Terminal", () => ShellImage.Open("explorer.exe", "shell:AppsFolder\\Microsoft.WindowsTerminal_8wekyb3d8bbwe!App")); return m;
        }
        void Size1(int d) { _font = d == 0 ? 14 : Math.Max(8, Math.Min(40, _font + d)); foreach (var t in _tabs) t.View.FontSize = _font; try { Directory.CreateDirectory(_c.Paths.Data); File.WriteAllText(FontFile, _font.ToString(System.Globalization.CultureInfo.InvariantCulture)); } catch (IOException) { } }
        void Step(int d) { if (_tabs.Count > 1) Show1(_tabs[(_tabs.IndexOf(_now) + d + _tabs.Count) % _tabs.Count]); }

        void Open(Shell1 s) { UserEnvironment.Refresh(); var t = Make(s); Show1(t); Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, new Action(() => Start(t))); }
        Tab Make(Shell1 s)
        {
            var t = new Tab { Shell = s, View = new TermView { FontSize = _font, Margin = new Thickness(2, 3, 0, 3) }, Name = new TextBlock { Text = s.Name, TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap, MaxWidth = 150, VerticalAlignment = VerticalAlignment.Center } }; t.Body = new DockPanel { Visibility = Visibility.Collapsed }; DockPanel.SetDock(t.View.Bar, Dock.Right); t.Body.Children.Add(t.View.Bar); t.Body.Children.Add(t.View); _stage.Children.Add(t.Body);
            var close = new Button { Style = Chrome.Style("Crumb"), Padding = new Thickness(4, 0, 4, 0), Height = 18, MinHeight = 0, Margin = new Thickness(6, 0, 0, 0), Content = new System.Windows.Shapes.Path { Data = Geometry.Parse("M0,0 L7,7 M7,0 L0,7"), Stroke = Chrome.Ink, StrokeThickness = 1.4 }, ToolTip = "Close tab", IsTabStop = false }; AutomationProperties.SetName(close, "Close tab"); close.Click += (a, b) => Close(t);
            t.Head = new RadioButton { Style = Chrome.Style("FolderTab"), GroupName = "tabs" + GetHashCode(), Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { new Image { Source = Art.Icon(_c.Paths.Icons, "Apps\\" + s.Icon, 32), Width = 16, Height = 16, Margin = new Thickness(0, 0, 6, 0) }, t.Name, close } } }; AutomationProperties.SetName(t.Head, s.Name); t.Head.Checked += (a, b) => Show1(t); t.Head.MouseDown += (a, b) => { if (b.ChangedButton == MouseButton.Middle) Close(t); };
            t.View.Screen.TitleChanged += () => { var n = new string(t.View.Screen.Title.Where(ch => !char.IsControl(ch)).Take(120).ToArray()); if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && n.IndexOf('\\') >= 0) n = s.Name; t.Name.Text = n.Length == 0 ? s.Name : n; t.Head.ToolTip = t.Name.Text; AutomationProperties.SetName(t.Head, t.Name.Text); if (t == _now) Title = t.Name.Text + " - Terminal"; };
            t.View.MayPaste = x => AeroProgram.Ask(this, "Terminal", "Paste several lines?", "Each line runs as soon as it arrives:\n\n" + string.Join("\n", x.Split('\r').Take(6)) + (x.Split('\r').Length > 6 ? "\n…" : ""), @"Apps\terminal", _c, "Paste", "Cancel") == 0; _tabs.Add(t); _heads.Children.Add(t.Head); Motion.Enter(t.Head, -10, 0); return t;
        }
        void Start(Tab t)
        {
            try
            {
                t.View.Fit(); t.Pty = new Pty(t.Shell.Command, _folder, t.View.Screen.Columns, t.View.Screen.Rows); t.View.Send = t.Pty.Write; t.View.Resized = t.Pty.Resize; t.Pty.Output += t.View.Feed;
                t.Pty.Exited += code => Dispatcher.BeginInvoke(new Action(() => { t.Ended = true; if (!_tabs.Contains(t)) return; if (code == 0) { Close(t); return; } t.View.Feed("\r\n\x1b[90m[The program ended with code " + code + ". Press Enter to start it again.]\x1b[0m"); t.View.Send = x => { if (x == "\r") { t.Ended = false; t.View.Feed("\r\n"); Start(t); } }; })); t.Pty.Start();
            }
            catch (Win32Exception e) { t.Ended = true; t.View.Feed("\x1b[91m" + t.Shell.Name + " could not be started: " + e.Message + "\x1b[0m\r\n"); }
        }
        void Show1(Tab t) { if (_now == t || t == null) return; if (_now != null) _now.Body.Visibility = Visibility.Collapsed; _now = t; t.Body.Visibility = Visibility.Visible; t.Head.IsChecked = true; Title = t.Name.Text + " - Terminal"; Motion.Fade(t.Body, 1, Motion.Fast); t.View.Focus(); Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, new Action(() => t.View.Focus())); }
        void Close(Tab t) { if (t == null || !_tabs.Contains(t)) return; int i = _tabs.IndexOf(t); _tabs.Remove(t); _heads.Children.Remove(t.Head); _stage.Children.Remove(t.Body); t.Pty?.Dispose(); if (_tabs.Count == 0) { Close(); return; } if (_now == t) { _now = null; Show1(_tabs[Math.Min(i, _tabs.Count - 1)]); } }

        const string Sample = "\x1b[96mPS\x1b[0m C:\\Users\\Public> \x1b[93mGet-ChildItem\x1b[0m\r\n\r\n    Directory: C:\\Users\\Public\r\n\r\n\x1b[92mMode   LastWriteTime         Length Name\x1b[0m\r\n\x1b[92m----   -------------         ------ ----\x1b[0m\r\nd-r--  14/03/2026    10:12        \x1b[44;97m Documents \x1b[0m\r\nd-r--  14/03/2026    10:12        \x1b[44;97m Music \x1b[0m\r\nd-r--  02/06/2026    18:40        \x1b[44;97m Pictures \x1b[0m\r\n-a---  21/06/2026    09:05   48120 \x1b[95mholiday.jpg\x1b[0m\r\n-a---  21/06/2026    09:07    1204 notes.txt\r\n\r\n\x1b[90m# colours, bold and box drawing\x1b[0m\r\n\x1b[31m██\x1b[32m██\x1b[33m██\x1b[34m██\x1b[35m██\x1b[36m██\x1b[37m██ \x1b[0;1mbold\x1b[0m \x1b[4munderlined\x1b[0m \x1b[7m inverse \x1b[0m ┌──┬──┐ │ok│日本│\r\n\r\n\x1b[96mPS\x1b[0m C:\\Users\\Public> ";
        public static void Pictures(AeroContext c, string folder) { var w = new TerminalWindow(c, new string[0], true); var a = w.Make(w._shells[0]); w.Make(w._shells.Last()); w.Show1(a); a.View.Screen.Resize(100, 26); a.View.Screen.Write(Sample); AeroProgram.Shot(w, c, @"Apps\terminal", Path.Combine(folder, "Terminal.png")); }
    }
}
