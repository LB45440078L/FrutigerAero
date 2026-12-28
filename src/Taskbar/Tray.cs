using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using FrutigerAero;
using FrutigerAero.Ui;

namespace AeroTaskbar
{
    /// <summary>The right end of the taskbar: hidden icons, network, sound, battery, clock and the Show desktop strip.</summary>
    sealed class Tray : StackPanel
    {
        readonly Image _up = Art(TrayArt.Chevron(), 18), _flag = Art(TrayArt.Flag(0)), _net = Art(TrayArt.Wired(false)), _vol = Art(TrayArt.Speaker(0)), _bat = Art(TrayArt.Battery(100, false), 24); readonly TextBlock _time = Line(), _date = Line(), _lang = Line(); readonly Button _battery, _language, _notices, _network, _volume, _clock; bool _netAsk = true, _noticeAsk; string _netShown = "", _volShown = "", _batShown = ""; readonly AeroContext _c; DateTime _noticesAt;
        public readonly Flyout Panel; public readonly TrayLink Icons; bool Own => _c.Settings.AeroPanels;
        static Image Art(ImageSource s, double size = 20) => new Image { Source = s, Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        static TextBlock Line() => new TextBlock { FontSize = 12, Foreground = Brushes.White, Effect = Bar.TextShadow, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        void Open(Func<Panel1> what, Button from, WindowsBar.Part otherwise) { if (Own) Panel.Toggle(what(), from); else WindowsBar.Press(otherwise); }

        public Tray(AeroContext c, Bar bar)
        {
            _c = c; Panel = new Flyout(c, bar); Icons = new TrayLink(c); Orientation = Orientation.Horizontal; Button up = null; Children.Add(up = Make(_up, "Show hidden icons", 26, () => { if (Icons.Active) Open(() => new HiddenPanel(Icons.Icons), up, WindowsBar.Part.Hidden); else WindowsBar.Press(WindowsBar.Part.Hidden); }));
            Children.Add(_language = Make(_lang, "Keyboard layout", 32, () => { if (Own) Panel.Toggle(new LanguagePanel(Desk.GetForegroundWindow(), Layout()), _language); else Task.Run(() => Keys.Send(0x5B, 0x20)); })); _language.Visibility = System.Windows.Forms.InputLanguage.InstalledInputLanguages.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            Children.Add(_notices = Make(_flag, "Action centre", 30, () => Open(() => new NoticePanel { Counted = Waiting }, _notices, WindowsBar.Part.Clock)));
            Children.Add(_network = Make(_net, "Network", 30, () => Open(() => new NetworkPanel(), _network, WindowsBar.Part.Quick))); Children.Add(_volume = Make(_vol, "Volume", 30, () => Open(() => new SoundPanel(), _volume, WindowsBar.Part.Quick)));
            _volume.MouseWheel += (s, e) => { e.Handled = true; int v = Sound.Volume; if (v < 0) return; Sound.Volume = v + (e.Delta > 0 ? 2 : -2); Update(); }; _volume.MouseDown += (s, e) => { if (e.ChangedButton == MouseButton.Middle) { Sound.Mute = !Sound.Mute; Update(); } }; Children.Add(_battery = Make(_bat, "Battery", 34, () => Open(() => new BatteryPanel(), _battery, WindowsBar.Part.Quick)));
            var clock = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0), Children = { _time, _date } }; Children.Add(_clock = Make(clock, "Clock", double.NaN, () => Open(() => new ClockPanel(), _clock, WindowsBar.Part.Clock)));
            var strip = new Border { Margin = new Thickness(5, 1, 0, 0), BorderThickness = new Thickness(1, 0, 0, 0), BorderBrush = new SolidColorBrush(Color.FromArgb(170, 0, 20, 34)), Child = new Border { BorderThickness = new Thickness(1, 1, 0, 0), BorderBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), Background = new LinearGradientBrush(Color.FromArgb(90, 255, 255, 255), Color.FromArgb(14, 255, 255, 255), 90) } }; var desk = Bar.Bare(); desk.Width = 17; desk.Content = strip; desk.ToolTip = "Show desktop"; AutomationProperties.SetName(desk, "Show desktop"); desk.MouseEnter += (s, e) => strip.Opacity = 1; desk.MouseLeave += (s, e) => strip.Opacity = .7; strip.Opacity = .7; desk.Click += (s, e) => Bar.ShowDesktop(); Children.Add(desk);
            NetworkChange.NetworkAddressChanged += (s, e) => _netAsk = true; NetworkChange.NetworkAvailabilityChanged += (s, e) => _netAsk = true;
        }
        static Button Make(FrameworkElement what, string name, double width, Action click)
        {
            var hot = new Border { CornerRadius = new CornerRadius(3), Margin = new Thickness(1, 5, 1, 5), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), Background = new LinearGradientBrush(Color.FromArgb(110, 255, 255, 255), Color.FromArgb(26, 255, 255, 255), 90), Visibility = Visibility.Hidden };
            var b = Bar.Bare(); b.Width = width; b.Content = new Grid { Background = Brushes.Transparent, Children = { hot, what } }; Say(b, name); b.MouseEnter += (s, e) => hot.Visibility = Visibility.Visible; b.MouseLeave += (s, e) => hot.Visibility = Visibility.Hidden; b.Click += (s, e) => click(); return b;
        }
        static void Say(FrameworkElement b, string t) { if (!Equals(b.ToolTip, t)) { b.ToolTip = t; AutomationProperties.SetName(b, t); } }
        static void Put(Image at, ref string shown, string now, Func<ImageSource> draw) { if (shown == now) return; shown = now; at.Source = draw(); } // drawn again only when something has changed
        volatile bool _volAsk; bool _wifi; public void Leave() { _sound?.Dispose(); Panel.Leave(); Panel.Close(); Icons.Dispose(); }
        string _netName = ""; /// <summary>Opens the panel for a shortcut of Windows. False when there is none for it.</summary>
        public bool Shortcut(char key)
        {
            var before = Desk.GetForegroundWindow(); if (key == 'A') Panel.Toggle(new QuickPanel(() => _netName.Length > 0 ? _netName : "Not connected", Panel.Go, before, Layout(), Waiting), _network); else if (key == 'N') Panel.Toggle(new NoticePanel { Counted = Waiting }, _notices); else if (key == 'P') Panel.Toggle(new ProjectPanel(), _network); else return false; return true;
        }

        DateTime _netAt, _volAt; Sound.Listener _sound; bool _tells;
        /// <summary>Every five seconds: the clock and the battery. Sound and network are asked only when Windows has said that something is new, and now and then to be safe.</summary>
        public void Beat() { var now = DateTime.UtcNow; if (now - _netAt > TimeSpan.FromSeconds(30)) _netAsk |= _wifi; Show(!_tells || now - _volAt > TimeSpan.FromSeconds(30)); }
        public void Update() => Show(true);
        void Show(bool sound)
        {
            var now = DateTime.Now; _time.Text = now.ToString("t"); _date.Text = now.ToString("d"); Say(_clock, now.ToString("D")); if (_language.Visibility == Visibility.Visible) _lang.Text = InputLanguage().ToUpperInvariant();
            if (_netAsk) { _netAsk = false; _netAt = DateTime.UtcNow; Task.Run(() => Network()).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() => { var n = t.Status == TaskStatus.RanToCompletion ? t.Result : Tuple.Create("", 0, ""); _wifi = n.Item1 == "wifi"; /* the strength changes all the time */ Put(_net, ref _netShown, n.Item1 + n.Item2, () => n.Item1 == "wifi" ? TrayArt.Wireless(n.Item2) : TrayArt.Wired(n.Item1 == "wire")); _netName = n.Item3; Say(_network, n.Item1 == "wifi" ? "Network: connected by Wi-Fi, signal " + n.Item2 + " of 5" : n.Item1 == "wire" ? "Network: connected by cable" : "Network: not connected"); }))); }
            var p = System.Windows.Forms.SystemInformation.PowerStatus; bool has = (p.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0 && p.BatteryLifePercent <= 1; _battery.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            if (has) { int pc = (int)Math.Round(p.BatteryLifePercent * 100); bool plug = p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online; Put(_bat, ref _batShown, pc + "/" + plug, () => TrayArt.Battery(pc, plug)); Say(_battery, "Battery: " + pc + "%" + (plug ? ", plugged in" : "")); }
            Notices(); if (sound) Loud();
        }
        void Loud()
        {
            _volAt = DateTime.UtcNow; if (!AeroApp.Quiet) { if (_sound == null) _sound = new Sound.Listener(() => { if (!_volAsk) { _volAsk = true; Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() => { _volAsk = false; Loud(); })); } }); _tells = _sound.Follow(); }
            int vol = Sound.Volume; bool off = vol >= 0 && Sound.Mute; int waves = vol < 0 || off ? -1 : vol == 0 ? 0 : vol < 34 ? 1 : vol < 67 ? 2 : 3; Put(_vol, ref _volShown, "v" + waves, () => TrayArt.Speaker(waves)); Say(_volume, vol < 0 ? "Volume: no sound device" : off ? "Volume: muted" : "Volume: " + vol + "%");
        }
        /// <summary>How many notifications wait. Asked four times a minute at most, and only when the user has allowed it.</summary>
        void Notices()
        {
            _notices.Visibility = Own ? Visibility.Visible : Visibility.Collapsed; if (!Own || AeroApp.Quiet || _noticeAsk || DateTime.UtcNow - _noticesAt < TimeSpan.FromSeconds(15)) return; _noticeAsk = true; _noticesAt = DateTime.UtcNow;
            Task.Run(async () => Modern.MayRead() == Modern.Permission.Allowed ? (await Modern.Notices().ConfigureAwait(false)).Count : 0).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() => { _noticeAsk = false; if (t.Status == TaskStatus.RanToCompletion) Waiting(t.Result); })));
        }
        int _waiting; void Waiting(int n) { if (n == _waiting) return; _waiting = n; _flag.Source = TrayArt.Flag(n); Say(_notices, n == 0 ? "Action centre: no new notifications" : n == 1 ? "Action centre: 1 notification" : "Action centre: " + n + " notifications"); }
        /// <summary>Values for the documentation picture, so that it does not show this PC.</summary>
        public void Sample() { _time.Text = "10:09"; _date.Text = "21/06/2026"; _lang.Text = "ENG"; _notices.Visibility = _language.Visibility = _battery.Visibility = Visibility.Visible; _flag.Source = TrayArt.Flag(3); _net.Source = TrayArt.Wireless(4); _vol.Source = TrayArt.Speaker(2); _bat.Source = TrayArt.Battery(82, false); }
        /// <summary>wifi, wire or nothing, the bars of the signal, and a name.</summary>
        static Tuple<string, int, string> Network()
        {
            var up = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.GetIPProperties().GatewayAddresses.Any(g => g.Address != null && !g.Address.ToString().StartsWith("0.0.0.0"))).ToList(); if (up.Count == 0) return Tuple.Create("", 0, ""); if (!up.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211)) return Tuple.Create("wire", 0, "Connected by cable");
            try { var now = Wireless.List().FirstOrDefault(n => n.Connected); return Tuple.Create("wifi", now?.Bars ?? 5, now?.Name ?? "Wi-Fi"); } catch (System.ComponentModel.Win32Exception) { } catch (Wireless.NotAllowed) { } return Tuple.Create("wifi", 5, "Wi-Fi");
        }
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
        static int Layout() => unchecked((int)GetKeyboardLayout(Native.GetWindowThreadProcessId(Desk.GetForegroundWindow(), out _)).ToInt64()) & 0xFFFF;
        static string InputLanguage() { try { return System.Globalization.CultureInfo.GetCultureInfo(Layout()).ThreeLetterISOLanguageName; } catch (System.Globalization.CultureNotFoundException) { return ""; } }
    }
}
