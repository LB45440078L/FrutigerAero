using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using FrutigerAero.Ui;

namespace FrutigerAero.App
{
    public sealed class MainWindow : GlassWindow
    {
        public const string WindowTitle = "Frutiger Aero";
        readonly ThemeEngine _e; readonly ProductPaths _p; Settings _s; string _page = "Home"; readonly StackPanel _nav = new StackPanel { Margin = new Thickness(2, 10, 12, 0) }; readonly ScrollViewer _view = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        readonly TextBlock _status = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis }; readonly ProgressBar _busy = new ProgressBar { Width = 240, Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center }; readonly Button _explorer = new Button { Content = "Restart File Explorer", Visibility = Visibility.Collapsed, Margin = new Thickness(10, 0, 0, 0) };
        readonly DispatcherTimer _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) }; bool _running, _again, _building; readonly bool _offline;
        static readonly string[][] Pages = { new[] { "Home", "app", "Home" }, new[] { "Appearance", "wallpaper", "Appearance" }, new[] { "Desktop", "computer", "Desktop" }, new[] { "Taskbar", "application", "Taskbar and Start" }, new[] { "Explorer", "folder", "File Explorer" }, new[] { "System", "settings", "Sounds and animation" }, new[] { "Performance", "file_library", "Performance" }, new[] { "Maintenance", "restore", "Maintenance" } };

        public MainWindow(ThemeEngine e, bool offline = false)
        {
            _e = e; _p = e.Paths; _offline = offline; _s = e.LoadSettings(); Title = WindowTitle; Width = 1020; Height = 720; MinWidth = 820; MinHeight = 540; WindowStartupLocation = WindowStartupLocation.CenterScreen; Icon = Art.Icon(_p.Icons, "app", 32); SetLook(_s);
            _debounce.Tick += (s, a) => { _debounce.Stop(); Run(x => _e.Apply(_s, x)); }; _explorer.Click += (s, a) => RestartExplorer();
            var root = new Grid(); root.SetResourceReference(BackgroundProperty, "Wash"); root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(208) }); root.ColumnDefinitions.Add(new ColumnDefinition()); root.RowDefinitions.Add(new RowDefinition()); root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            foreach (var p in Pages) { var key = p[0]; var row = new StackPanel { Orientation = Orientation.Horizontal }; row.Children.Add(Img(p[1], 24)); row.Children.Add(new TextBlock { Text = p[2], Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }); var r = new RadioButton { Style = St("Nav"), GroupName = "nav", Content = row, IsChecked = key == _page, Tag = key }; AutomationProperties.SetName(r, p[2]); r.Checked += (s, a) => Show(key); _nav.Children.Add(r); }
            var side = new Border { Padding = new Thickness(10, 2, 0, 10), Child = _nav }; root.Children.Add(side);
            var panel = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Margin = new Thickness(0, 4, 12, 0), Child = _view }; panel.SetResourceReference(Border.BackgroundProperty, "Panel"); panel.SetResourceReference(Border.BorderBrushProperty, "NavLine"); Grid.SetColumn(panel, 1); root.Children.Add(panel);
            var bar = new DockPanel { Margin = new Thickness(22, 8, 14, 9), MinHeight = 32 }; DockPanel.SetDock(_busy, Dock.Right); DockPanel.SetDock(_explorer, Dock.Right); bar.Children.Add(_explorer); bar.Children.Add(_busy); bar.Children.Add(_status); AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite); Grid.SetRow(bar, 1); Grid.SetColumnSpan(bar, 2); root.Children.Add(bar);
            Content = root; Show("Home"); Status();
        }

        bool On => _e.State.Phase == EngineState.Applied;
        Style St(string k) => (Style)Application.Current.FindResource(k);
        Image Img(string icon, double size) => new Image { Source = Art.Icon(_p.Icons, icon, (int)(size * 2)), Width = size, Height = size };
        void Status(string text = null) { var st = _e.State; _status.Text = text ?? (On ? st.Profile + " is active." + (st.Problems.Count > 0 ? "  " + st.Problems.Count + " item(s) could not be applied; see Maintenance." : "") : "The theme is off. Your own Windows settings are in use."); _explorer.Visibility = st.ExplorerRestartPending ? Visibility.Visible : Visibility.Collapsed; }

        // --- running engine work off the UI thread -------------------------------------------------------------
        void Changed(bool custom = true)
        {
            if (_building || _offline) return; if (custom) _s.Profile = Profiles.Custom; _e.SaveSettings(_s); SetLook(_s);
            if (!On && !_running) { Status("Saved. Turn the theme on to use it."); return; } _debounce.Stop(); _debounce.Start();
        }
        void Run(Func<Action<string>, EngineResult> work, Action<EngineResult> done = null)
        {
            if (_running) { _again = true; return; } _running = true; _busy.Visibility = Visibility.Visible; _busy.IsIndeterminate = true;
            var t = new Thread(() =>
            {
                EngineResult r; try { r = work(m => Dispatcher.BeginInvoke(new Action(() => _status.Text = m + "..."))); } catch (Exception x) { _e.Log.Error("Operation", x); r = new EngineResult { Message = x.Message, Problems = { x.Message } }; }
                Dispatcher.BeginInvoke(new Action(() => { _running = false; _busy.IsIndeterminate = false; _busy.Visibility = Visibility.Collapsed; if (_again) { _again = false; _debounce.Start(); } Status(r.Message); if (_page == "Home" || _page == "Maintenance") Show(_page); done?.Invoke(r); }));
            }) { IsBackground = false }; t.SetApartmentState(ApartmentState.STA); t.Start(); // a foreground thread: closing the window cannot cut a change in half
        }
        public void AskRestore() { if (MessageBox.Show(this, "Bring back the Windows appearance you had before Frutiger Aero?\n\nYour colours, wallpaper, icons, pointers, sounds and Explorer options go back to exactly what they were.", "Restore original appearance", MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK) Run(x => _e.Restore(x)); }
        void RestartExplorer() { if (MessageBox.Show(this, "The taskbar disappears for a moment and open File Explorer windows close. Other programs are not affected.", "Restart File Explorer", MessageBoxButton.OKCancel, MessageBoxImage.Information) != MessageBoxResult.OK) return; Run(x => { x("Restarting File Explorer"); var ok = ExplorerControl.Restart(_e); return new EngineResult { Success = ok, Message = ok ? "File Explorer restarted." : "File Explorer could not be restarted. Sign out and in instead." }; }); }

        // --- building blocks: each control reads and writes one real setting -------------------------------------
        StackPanel _c; void H1(string t, string sub) { _c.Children.Add(new TextBlock { Text = t, Style = St("H1") }); _c.Children.Add(new TextBlock { Text = sub, Style = St("Sub"), Margin = new Thickness(0, 0, 0, 6) }); } void H2(string t) => _c.Children.Add(new TextBlock { Text = t, Style = St("H2") }); void Note(string t) => _c.Children.Add(new TextBlock { Text = t, Style = St("Sub"), Margin = new Thickness(0, 6, 0, 2) });
        void Row(string title, string sub, FrameworkElement control)
        {
            var d = new DockPanel { Margin = new Thickness(0, 8, 0, 8), LastChildFill = true }; DockPanel.SetDock(control, Dock.Right); control.VerticalAlignment = VerticalAlignment.Center; control.Margin = new Thickness(18, 0, 0, 0); AutomationProperties.SetName(control, title); if (sub != null) AutomationProperties.SetHelpText(control, sub);
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; t.Children.Add(new TextBlock { Text = title }); if (sub != null) t.Children.Add(new TextBlock { Text = sub, Style = St("Sub") }); d.Children.Add(control); d.Children.Add(t); var b = new Border { Child = d, BorderThickness = new Thickness(0, 0, 0, 1) }; b.SetResourceReference(Border.BorderBrushProperty, "Line"); _c.Children.Add(b);
        }
        void Toggle(string title, string sub, Func<bool> get, Action<bool> set) { var t = new ToggleButton { Style = St("Switch"), IsChecked = get() }; t.Click += (s, e) => { set(t.IsChecked == true); Changed(); }; Row(title, sub, t); }
        void Pick(string title, string sub, string[][] items, Func<string> get, Action<string> set) { var c = new ComboBox(); foreach (var i in items) c.Items.Add(new ComboBoxItem { Content = i[1], Tag = i[0], IsSelected = i[0] == get() }); c.SelectionChanged += (s, e) => { if (c.SelectedItem is ComboBoxItem i) { set((string)i.Tag); Changed(); } }; Row(title, sub, c); }
        void Slide(string title, string sub, double min, double max, Func<int> get, Action<int> set, string unit) { var v = new TextBlock { Width = 58, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Text = get() + unit }; var s = new Slider { Minimum = min, Maximum = max, Value = get(), SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 10), IsSnapToTickEnabled = true, TickFrequency = 1 }; AutomationProperties.SetName(s, title); s.ValueChanged += (o, e) => { set((int)s.Value); v.Text = (int)s.Value + unit; Changed(); }; var p = new StackPanel { Orientation = Orientation.Horizontal }; p.Children.Add(s); p.Children.Add(v); Row(title, sub, p); }
        static readonly string[][] KeepOnOff = { new[] { Choice.Keep, "Leave as it is" }, new[] { Choice.On, "On" }, new[] { Choice.Off, "Off" } };
        Button Btn(string text, Action a, bool primary = false) { var b = new Button { Content = text, Margin = new Thickness(0, 0, 9, 8) }; if (primary) b.Style = St("PrimaryButton"); b.Click += (s, e) => a(); return b; }
        static void Open(string target, string args = null) { try { Process.Start(new ProcessStartInfo(target, args ?? "") { UseShellExecute = true })?.Dispose(); } catch (System.ComponentModel.Win32Exception) { } }

        void Show(string page)
        {
            _page = page; _building = true; double y = _view.VerticalOffset; bool same = _view.Tag as string == page; _c = new StackPanel { Margin = new Thickness(26, 20, 20, 26), MaxWidth = 780, HorizontalAlignment = HorizontalAlignment.Stretch };
            switch (page) { case "Home": Home(); break; case "Appearance": Appearance(); break; case "Desktop": DesktopPage(); break; case "Taskbar": Taskbar(); break; case "Explorer": ExplorerPage(); break; case "System": SystemPage(); break; case "Performance": Performance(); break; default: Maintenance(); break; }
            _view.Content = _c; _view.Tag = page; if (same) _view.ScrollToVerticalOffset(y); else _view.ScrollToTop(); _building = false;
        }

        void Home()
        {
            var st = _e.State; var hero = new Grid { Height = 176, Margin = new Thickness(0, 0, 0, 14) }; var pic = new ImageBrush(Art.Thumb(WallFile(_s.Wallpaper), 1100)) { Stretch = Stretch.UniformToFill, AlignmentY = AlignmentY.Center }; hero.Children.Add(new Border { CornerRadius = new CornerRadius(8), Background = pic });
            hero.Children.Add(new Border { CornerRadius = new CornerRadius(8), Background = new LinearGradientBrush(Color.FromArgb(205, 4, 40, 72), Color.FromArgb(20, 4, 60, 90), 0) }); hero.Children.Add(new Border { CornerRadius = new CornerRadius(8, 8, 60, 60), Height = 66, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(1), Background = new LinearGradientBrush(Color.FromArgb(110, 255, 255, 255), Color.FromArgb(14, 255, 255, 255), 90) });
            var hp = new DockPanel { Margin = new Thickness(24, 0, 24, 0), VerticalAlignment = VerticalAlignment.Center }; hp.Children.Add(Img("app", 92)); var ht = new StackPanel { Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center }; ht.Children.Add(new TextBlock { Text = On ? st.Profile : "Frutiger Aero is off", FontSize = 28, FontWeight = FontWeights.Light, Foreground = Brushes.White }); ht.Children.Add(new TextBlock { Text = On ? "Applied " + When(st.When) : "Pick a look below, then turn it on.", Foreground = Brushes.White, Margin = new Thickness(1, 0, 0, 10) });
            var hb = new WrapPanel(); hb.Children.Add(On ? Btn("Restore my original look", AskRestore) : Btn("Turn on " + _s.Profile, () => Run(x => _e.Apply(_s, x)), true)); if (On) hb.Children.Add(Btn("Apply again", () => Run(x => _e.Apply(_s, x)))); ht.Children.Add(hb); hp.Children.Add(ht); hero.Children.Add(hp); _c.Children.Add(hero);
            _c.Children.Add(new TextBlock { Text = "Looks", Style = St("H2"), Margin = new Thickness(0, 2, 0, 6) }); var wrap = new WrapPanel(); foreach (var n in Profiles.Names) wrap.Children.Add(ProfileCard(n)); _c.Children.Add(wrap);
            H2("Status"); var checks = Compatibility.Run(); var worst = checks.Max(c => c.Level == Level.Info ? Level.Ok : c.Level); var drift = _e.Drift();
            Fact("Windows", Compatibility.OsName + ", build " + Compatibility.FullBuild, worst == Level.Ok ? "Good" : worst == Level.Warn ? "Warn" : "Bad", worst == Level.Ok ? "Compatible" : worst == Level.Warn ? "Compatible, with notes" : "Not compatible");
            bool agent = AgentControl.IsRunning; Fact("Glass agent", st.AgentDisabledOnBuild.Length > 0 ? "Turned off after repeated failures on this build. Repair turns it on again." : "Draws window frames and the taskbar highlight.", st.AgentDisabledOnBuild.Length > 0 ? "Bad" : agent || !On ? "Good" : _s.NeedsAgent ? "Warn" : "Good", agent ? "Running" : On && !_s.NeedsAgent ? "Not needed" : "Not running");
            var b = _e.LoadBaseline(); Fact("Backup of your settings", b == null ? "Made before the first change." : b.Registry.Count + " values, " + string.Join(", ", b.Facets.Keys.Select(k => k == "SystemColors" ? "system colours" : k.ToLowerInvariant())) + ". Saved " + When(b.Created) + ".", b != null || !On ? "Good" : "Bad", b != null ? "Safe" : "Not needed yet"); if (On) Fact("Theme settings", drift.Count == 0 ? "Windows still has every value the theme set." : string.Join(", ", drift.Take(5)) + (drift.Count > 5 ? " and " + (drift.Count - 5) + " more" : ""), drift.Count == 0 ? "Good" : "Warn", drift.Count == 0 ? "Intact" : drift.Count + " changed since");
        }
        static string When(string s) => DateTime.TryParse(s, out var d) ? d.ToString("d MMMM yyyy, HH:mm") : "";
        void Fact(string title, string sub, string brush, string value) { var t = new TextBlock { Text = value, FontWeight = FontWeights.SemiBold }; t.SetResourceReference(TextBlock.ForegroundProperty, brush); Row(title, sub, t); }
        string WallFile(string w) => string.IsNullOrEmpty(w) ? "" : Path.IsPathRooted(w) ? w : Path.Combine(_p.Wallpapers, w);
        RadioButton ProfileCard(string n)
        {
            var preview = n == Profiles.Custom ? _s : Profiles.Create(n); var a = Tint.Parse(preview.AccentHex); var g = new StackPanel { Width = 122 }; var art = new Grid { Height = 78 }; art.Children.Add(new Border { CornerRadius = new CornerRadius(5), Background = new ImageBrush(Art.Thumb(WallFile(preview.Wallpaper), 280)) { Stretch = Stretch.UniformToFill } });
            byte op = (byte)(110 + preview.GlassIntensity); var win = new Border { Width = 66, Height = 40, CornerRadius = new CornerRadius(4), BorderBrush = Brushes.White, BorderThickness = new Thickness(1), Background = new LinearGradientBrush(Color.FromArgb(op, 255, 255, 255), Color.FromArgb(op, a.R, a.G, a.B), 90), Margin = new Thickness(0, 0, 0, 8), Child = new Border { Background = preview.DarkApps ? Brushes.DimGray : Brushes.White, Margin = new Thickness(3, 9, 3, 3), CornerRadius = new CornerRadius(2) } }; art.Children.Add(win);
            var bar = a.Mix(Tint.Black, preview.TaskbarTone == Choice.BarAccent ? .3 : .8); if (preview.TaskbarTone == Choice.BarLight) bar = new Tint(235, 244, 250); art.Children.Add(new Border { Height = 11, VerticalAlignment = VerticalAlignment.Bottom, CornerRadius = new CornerRadius(0, 0, 5, 5), Background = new LinearGradientBrush(new GradientStopCollection { new GradientStop(Color.FromArgb(235, bar.Mix(Tint.White, .45).R, bar.Mix(Tint.White, .45).G, bar.Mix(Tint.White, .45).B), 0), new GradientStop(Color.FromArgb(225, bar.R, bar.G, bar.B), .5) }, 90), BorderBrush = new SolidColorBrush(Color.FromArgb(160, 255, 255, 255)), BorderThickness = new Thickness(0, 1, 0, 0) });
            g.Children.Add(art); g.Children.Add(new TextBlock { Text = n, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 6, 4, 0) }); g.Children.Add(new TextBlock { Text = Profiles.Describe(n), Style = St("Sub"), FontSize = 11, Margin = new Thickness(4, 1, 4, 4) });
            var r = new RadioButton { Style = St("Card"), GroupName = "profile", Content = g, IsChecked = _s.Profile == n }; AutomationProperties.SetName(r, n); AutomationProperties.SetHelpText(r, Profiles.Describe(n));
            r.Click += (s, e) => { if (_s.Profile == n) return; if (n == Profiles.Custom) _s.Profile = n; else { var keep = _s.ExcludedApps; _s = Profiles.Create(n); _s.ExcludedApps = keep; } Changed(false); Show("Home"); }; return r;
        }

        void Appearance()
        {
            H1("Appearance", "Colours, glass and window frames."); H2("Colour"); var wrap = new WrapPanel(); foreach (var p in Tint.Palettes) { var t = Tint.Parse(p.Value); var r = new RadioButton { Style = St("Card"), GroupName = "pal", IsChecked = _s.AccentHex.Equals(p.Value, StringComparison.OrdinalIgnoreCase), ToolTip = p.Key, Content = new Grid { Width = 50, Height = 34, Children = { new Border { CornerRadius = new CornerRadius(5), Background = new SolidColorBrush(Color.FromRgb(t.R, t.G, t.B)) }, new Border { CornerRadius = new CornerRadius(4), Height = 16, Margin = new Thickness(1), VerticalAlignment = VerticalAlignment.Top, Background = new LinearGradientBrush(Color.FromArgb(190, 255, 255, 255), Color.FromArgb(40, 255, 255, 255), 90) } } } }; AutomationProperties.SetName(r, p.Key); r.Click += (s, e) => { _s.Palette = p.Key; _s.AccentHex = p.Value; Changed(); Show(_page); }; wrap.Children.Add(r); } _c.Children.Add(wrap);
            var hex = new TextBox { Width = 110, Text = _s.AccentHex, MaxLength = 7 }; hex.TextChanged += (s, e) => { if (Tint.TryParse(hex.Text.Trim(), out var t)) { _s.AccentHex = t.Hex; _s.Palette = Profiles.Custom; hex.SetResourceReference(ForegroundProperty, "Text"); Changed(); } else hex.SetResourceReference(ForegroundProperty, "Bad"); }; Row("Your own accent colour", "Six hexadecimal digits, for example #1E9BD7.", hex);
            Toggle("Dark apps", "Uses the dark variant in apps that support it.", () => _s.DarkApps, v => _s.DarkApps = v); H2("Window frames");
            Pick("Title bars", Compatibility.GlassSupported ? "Apps that draw their own title bar keep it." : "This build of Windows shows Glass and Mica as a tint.", new[] { new[] { Choice.FrameGlass, "Glass (blurred)" }, new[] { Choice.FrameMica, "Mica (soft wallpaper tint)" }, new[] { Choice.FrameTint, "Solid accent colour" }, new[] { Choice.FrameOff, "Windows default" } }, () => _s.FrameStyle, v => _s.FrameStyle = v); Slide("Glass intensity", "Tint of inactive title bars and strength of the taskbar highlight.", 0, 100, () => _s.GlassIntensity, v => _s.GlassIntensity = v, "%");
            Toggle("Transparency", "The Windows transparency switch, for the taskbar, Start and menus.", () => _s.Transparency, v => _s.Transparency = v); Toggle("Luminous borders", "A bright edge on the active window and a silver one on the others.", () => _s.BorderGlow, v => _s.BorderGlow = v); Pick("Window corners", null, new[] { new[] { Choice.CornerRound, "Round" }, new[] { Choice.CornerSmall, "Slightly round" }, new[] { Choice.CornerSquare, "Square" }, new[] { Choice.CornerDefault, "Windows default" } }, () => _s.Corners, v => _s.Corners = v);
            Toggle("Menu shadows", null, () => _s.Shadows, v => _s.Shadows = v); Toggle("Coloured selections", "Selected text and the desktop selection box use the accent colour.", () => _s.SelectionColors, v => _s.SelectionColors = v); Note("Windows does not let any program change the strength of its blur or of window shadows, so there are no controls for them here.");
        }
        void DesktopPage()
        {
            H1("Desktop", "Wallpaper, icons, pointers and screen saver."); H2("Wallpaper"); var wrap = new WrapPanel(); if (Directory.Exists(_p.Wallpapers)) foreach (var f in Directory.GetFiles(_p.Wallpapers, "*.jpg")) { var name = Path.GetFileName(f); wrap.Children.Add(Wall(Path.GetFileNameWithoutExtension(f), f, name)); }
            if (Path.IsPathRooted(_s.Wallpaper ?? "")) wrap.Children.Add(Wall("Your picture", _s.Wallpaper, _s.Wallpaper)); _c.Children.Add(wrap); var bs = new WrapPanel(); bs.Children.Add(Btn("Choose a picture...", () => { var d = new Microsoft.Win32.OpenFileDialog { Filter = "Pictures|*.jpg;*.jpeg;*.png;*.bmp;*.tif;*.tiff" }; if (d.ShowDialog(this) == true) { _s.Wallpaper = d.FileName; _s.Slideshow = false; Changed(); Show(_page); } })); bs.Children.Add(Btn("Keep my current wallpaper", () => { _s.Wallpaper = ""; _s.Slideshow = false; Changed(); Show(_page); })); bs.Children.Add(Btn("Lock screen picture...", () => { Open(_p.Wallpapers); Open("ms-settings:lockscreen"); })); _c.Children.Add(bs); if (string.IsNullOrEmpty(_s.Wallpaper) && !_s.Slideshow) Note("Your own wallpaper stays as it is.");
            Toggle("Slide show", "Rotates through the whole collection.", () => _s.Slideshow, v => { _s.Slideshow = v; }); Slide("Change picture every", null, 1, 240, () => _s.SlideshowMinutes, v => _s.SlideshowMinutes = v, " min"); Toggle("Shuffle", null, () => _s.SlideshowShuffle, v => _s.SlideshowShuffle = v);
            H2("Icons and pointers"); Toggle("System icons", "This PC, Network, Control Panel, your folder and the Recycle Bin.", () => _s.SystemIcons, v => _s.SystemIcons = v); Toggle("Show This PC, your folder and Recycle Bin on the desktop", null, () => _s.ShowDesktopIcons, v => _s.ShowDesktopIcons = v); Toggle("Glass pointers", null, () => _s.Cursors, v => _s.Cursors = v);
            H2("Screen saver"); Toggle("Aero Bubbles", null, () => _s.Screensaver, v => _s.Screensaver = v); Slide("Start after", null, 1, 60, () => _s.ScreensaverMinutes, v => _s.ScreensaverMinutes = v, " min"); _c.Children.Add(new WrapPanel { Margin = new Thickness(0, 10, 0, 0), Children = { Btn("Preview", () => Open(_p.Screensaver, "/s")) } });
        }
        RadioButton Wall(string label, string file, string value) { var g = new StackPanel { Width = 164 }; g.Children.Add(new Border { Height = 100, CornerRadius = new CornerRadius(5), Background = new ImageBrush(Art.Thumb(file, 340)) { Stretch = Stretch.UniformToFill } }); g.Children.Add(new TextBlock { Text = label, Margin = new Thickness(4, 4, 4, 2), TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.NoWrap }); var r = new RadioButton { Style = St("Card"), GroupName = "wall", Content = g, IsChecked = !_s.Slideshow && _s.Wallpaper == value }; AutomationProperties.SetName(r, label); r.Click += (s, e) => { _s.Wallpaper = value; _s.Slideshow = false; Changed(); Show(_page); }; return r; }
        void Taskbar()
        {
            H1("Taskbar and Start", "Windows still draws the taskbar, so every feature it has keeps working."); H2("Taskbar"); Pick("Colour", "Accent glass also tints Start and the notification centre.", new[] { new[] { Choice.BarAccent, "Accent glass" }, new[] { Choice.BarLight, "Light" }, new[] { Choice.BarDark, "Dark" }, new[] { Choice.Keep, "Leave as it is" } }, () => _s.TaskbarTone, v => _s.TaskbarTone = v); Toggle("Glass highlight", "The Windows 7 sheen. Clicks pass straight through it.", () => _s.TaskbarSheen, v => _s.TaskbarSheen = v);
            Pick("Alignment", null, new[] { new[] { Choice.Keep, "Leave as it is" }, new[] { Choice.Left, "Left" }, new[] { Choice.Center, "Centre" } }, () => _s.TaskbarAlign, v => _s.TaskbarAlign = v); Pick("Combine buttons and hide labels", null, new[] { new[] { Choice.Keep, "Leave as it is" }, new[] { Choice.Always, "Always" }, new[] { Choice.WhenFull, "When the taskbar is full" }, new[] { Choice.Never, "Never" } }, () => _s.TaskbarCombine, v => _s.TaskbarCombine = v);
            Pick("Smaller buttons", "Needs a recent build of Windows 11.", new[] { new[] { Choice.Keep, "Leave as it is" }, new[] { Choice.Always, "Always" }, new[] { Choice.WhenFull, "When the taskbar is full" }, new[] { Choice.Never, "Never" } }, () => _s.TaskbarSmallIcons, v => _s.TaskbarSmallIcons = v); Pick("Task view button", null, KeepOnOff, () => _s.TaskViewButton, v => _s.TaskViewButton = v);
            H2("Start"); Toggle("Aero Start", "A two-column glass Start menu that opens with Ctrl+Alt+Space. The Windows Start menu stays on its own button and key.", () => _s.AeroStart, v => _s.AeroStart = v); _c.Children.Add(new WrapPanel { Margin = new Thickness(0, 10, 0, 0), Children = { Btn("Open Aero Start", () => Open(_p.StartExe)) } }); Note("To keep it one click away, open the Windows Start menu, find Aero Start, and choose Pin to taskbar. Windows does not allow programs to replace its own Start menu.");
        }
        void ExplorerPage()
        {
            H1("File Explorer", "Icons, menus and layout."); H2("Icons"); Toggle("Drive icons", null, () => _s.DriveIcons, v => _s.DriveIcons = v); Toggle("File type icons", "Text, settings, script, library and archive files, unless another app has claimed them.", () => _s.FileTypeIcons, v => _s.FileTypeIcons = v); H2("Menus and layout"); Toggle("Full right-click menus", "Shows every command at once, as in Windows 7. Needs a File Explorer restart.", () => _s.ClassicContextMenu, v => _s.ClassicContextMenu = v); Pick("Compact spacing", null, KeepOnOff, () => _s.CompactView, v => _s.CompactView = v); Pick("Show all folders in the navigation pane", null, KeepOnOff, () => _s.ShowAllFolders, v => _s.ShowAllFolders = v); Pick("Open File Explorer to This PC", null, KeepOnOff, () => _s.OpenToThisPC, v => _s.OpenToThisPC = v);
        }
        void SystemPage()
        {
            H1("Sounds and animation", "How Windows sounds and moves."); H2("Sounds"); Toggle("Aero sounds", "Glass, water and marimba. The User Account Control sound is never changed.", () => _s.Sounds, v => _s.Sounds = v); var w = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; foreach (var x in new[] { new[] { "Notification", "notify" }, new[] { "Information", "info" }, new[] { "Warning", "exclamation" }, new[] { "Error", "critical" }, new[] { "Mail", "mail" }, new[] { "Device connected", "connect" }, new[] { "Recycle Bin", "recycle" } }) w.Children.Add(Btn(x[0], () => { using (var p = new System.Media.SoundPlayer(Path.Combine(_p.Sounds, x[1] + ".wav"))) p.Play(); })); _c.Children.Add(w);
            H2("Animation"); Pick("Animation quality", null, new[] { new[] { Choice.AnimFull, "Full" }, new[] { Choice.AnimReduced, "Reduced" }, new[] { Choice.AnimOff, "Off" }, new[] { Choice.Keep, "Leave as it is" } }, () => _s.Animations, v => _s.Animations = v);
        }
        void Performance()
        {
            H1("Performance", "Glass is drawn by Windows itself. The agent only wakes when a window opens or changes focus."); Toggle("Save power on battery", "Uses tinted title bars instead of live blur while unplugged.", () => _s.BatteryFriendly, v => _s.BatteryFriendly = v); int tier = RenderCapability.Tier >> 16; Row("Graphics", tier == 2 ? "Hardware acceleration is available for all effects." : "Limited hardware acceleration. Lighter effects are recommended.", new TextBlock { Text = tier == 2 ? "Full" : "Limited", FontWeight = FontWeights.SemiBold });
            H2("Presets"); var w = new WrapPanel(); w.Children.Add(Btn("Best appearance", () => { _s.Transparency = _s.Shadows = _s.TaskbarSheen = _s.BorderGlow = true; _s.FrameStyle = Choice.FrameGlass; _s.Animations = Choice.AnimFull; Changed(); Show(_page); })); w.Children.Add(Btn("Balanced", () => { _s.Transparency = _s.Shadows = _s.TaskbarSheen = _s.BorderGlow = true; _s.FrameStyle = Choice.FrameMica; _s.Animations = Choice.AnimReduced; Changed(); Show(_page); })); w.Children.Add(Btn("Lightest", () => { _s.Transparency = _s.Shadows = _s.TaskbarSheen = _s.AeroStart = _s.BorderGlow = false; _s.Corners = Choice.CornerDefault; _s.FrameStyle = Choice.FrameOff; _s.Animations = Choice.AnimOff; Changed(); Show(_page); })); _c.Children.Add(w); Note("Lightest needs no background process at all.");
            H2("Leave these apps alone"); Note("One program name per line, for example game.exe. Their windows keep the standard frame."); var t = new TextBox { AcceptsReturn = true, Height = 96, Text = string.Join("\r\n", _s.ExcludedApps), VerticalScrollBarVisibility = ScrollBarVisibility.Auto }; AutomationProperties.SetName(t, "Leave these apps alone"); t.LostFocus += (s, e) => { var l = t.Text.Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList(); if (!l.SequenceEqual(_s.ExcludedApps)) { _s.ExcludedApps = l; Changed(); } }; _c.Children.Add(t);
        }
        void Maintenance()
        {
            H1("Maintenance", "Repair, restore and diagnose."); var w = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) }; var rs = Btn("Restore my original look", AskRestore, true); rs.IsEnabled = File.Exists(_p.BaselineFile); w.Children.Add(rs); var rp = Btn("Repair", () => Run(x => _e.Repair(x))); rp.IsEnabled = On; rp.ToolTip = "Applies every setting again and restarts the glass agent"; w.Children.Add(rp); w.Children.Add(Btn("Open logs and reports", () => { Directory.CreateDirectory(_p.LogDir); Open(_p.LogDir); })); w.Children.Add(Btn("Uninstall...", () => Open("ms-settings:appsfeatures"))); _c.Children.Add(w); Note("If the desktop ever looks wrong and this window will not open, run \"Restore Windows look\" from the Start menu. It works without this app.");
            var pr = _e.State.Problems; if (On && pr.Count > 0) { H2("Could not be applied"); foreach (var x in pr) Note(x); } H2("Compatibility"); foreach (var c in Compatibility.Run()) Fact(c.Title, c.Detail, c.Level == Level.Ok || c.Level == Level.Info ? "Good" : c.Level == Level.Warn ? "Warn" : "Bad", c.Level == Level.Ok ? "OK" : c.Level == Level.Info ? "Note" : c.Level == Level.Warn ? "Check" : "Blocked");
            H2("Recent activity"); string log = "Nothing yet."; try { if (File.Exists(_p.MainLog)) log = string.Join("\r\n", File.ReadAllLines(_p.MainLog).Reverse().Take(14)); } catch (IOException) { } var tb = new TextBox { Text = log, IsReadOnly = true, FontFamily = new FontFamily("Consolas"), FontSize = 11.5, Height = 170, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, TextWrapping = TextWrapping.Wrap }; AutomationProperties.SetName(tb, "Recent activity"); _c.Children.Add(tb);
        }

        /// <summary>Renders each page to PNG without showing a window or changing any setting.</summary>
        public static int RenderAll(ThemeEngine e, string dir)
        {
            Directory.CreateDirectory(dir); foreach (var dark in new[] { false, true }) foreach (var p in Pages)
            {
                if (dark && p[0] != "Home" && p[0] != "Appearance") continue; var w = new MainWindow(e, true) { ForceSolid = true }; w._s.DarkApps = dark; w.SetLook(w._s); foreach (RadioButton r in w._nav.Children) r.IsChecked = (string)r.Tag == p[0]; w.Show(p[0]);
                var c = (FrameworkElement)w.Content; w.Content = null; c.Resources.MergedDictionaries.Add(Application.Current.Resources); var host = new Border { Child = c, Width = 1020, Height = 720, Background = (Brush)Application.Current.Resources["Solid"] }; System.Windows.Documents.TextElement.SetFontFamily(host, w.FontFamily); System.Windows.Documents.TextElement.SetFontSize(host, 13); System.Windows.Documents.TextElement.SetForeground(host, (Brush)Application.Current.Resources["Text"]); host.Measure(new Size(1020, 720)); host.Arrange(new Rect(0, 0, 1020, 720)); host.UpdateLayout(); w.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
                var b = new RenderTargetBitmap(1530, 1080, 144, 144, PixelFormats.Pbgra32); b.Render(host); var en = new PngBitmapEncoder(); en.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(Path.Combine(dir, p[0] + (dark ? "-dark" : "") + ".png"))) en.Save(f); w.Close();
            }
            return 0;
        }
    }
}
