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
        [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDeviceEnumerator { void N1(); [PreserveSig] int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice d); }
        [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IMMDevice { [PreserveSig] int Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
        [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IAudioEndpointVolume { void N1(); void N2(); void N3(); void N4(); void N5(); void N6(); [PreserveSig] int GetMasterVolumeLevelScalar(out float v); void N8(); void N9(); void N10(); void N11(); void N12(); [PreserveSig] int GetMute(out bool m); }

        readonly TextBlock _net = Glyph(), _vol = Glyph(), _bat = Glyph(), _time = Line(), _date = Line(), _lang = Line(); readonly Button _battery, _language; string _netKind = "?"; bool _netAsk = true;
        static TextBlock Glyph() => new TextBlock { FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 16, Foreground = Brushes.White, Effect = Bar.TextShadow, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        static TextBlock Line() => new TextBlock { FontSize = 12, Foreground = Brushes.White, Effect = Bar.TextShadow, TextAlignment = TextAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };

        public Tray(AeroContext c, Bar bar)
        {
            Orientation = Orientation.Horizontal; var up = Glyph(); up.Text = "\uE70E"; up.FontSize = 11; Children.Add(Make(up, "Show hidden icons", 28, () => WindowsBar.Press(WindowsBar.Part.Hidden)));
            Children.Add(_language = Make(_lang, "Keyboard layout", 32, () => Task.Run(() => Keys.Send(0x5B, 0x20)))); _language.Visibility = System.Windows.Forms.InputLanguage.InstalledInputLanguages.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
            Children.Add(Make(_net, "Network", 30, () => WindowsBar.Press(WindowsBar.Part.Quick))); var v = Make(_vol, "Volume", 30, () => WindowsBar.Press(WindowsBar.Part.Quick)); v.MouseWheel += (s, e) => { byte k = e.Delta > 0 ? (byte)0xAF : (byte)0xAE; Task.Run(() => Keys.Send(k)).ContinueWith(t => Dispatcher.BeginInvoke(new Action(Update))); }; Children.Add(v); Children.Add(_battery = Make(_bat, "Battery", 34, () => WindowsBar.Press(WindowsBar.Part.Quick)));
            var clock = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0), Children = { _time, _date } }; Children.Add(Make(clock, "Clock", double.NaN, () => WindowsBar.Press(WindowsBar.Part.Clock)));
            var strip = new Border { Margin = new Thickness(5, 1, 0, 0), BorderThickness = new Thickness(1, 0, 0, 0), BorderBrush = new SolidColorBrush(Color.FromArgb(170, 0, 20, 34)), Child = new Border { BorderThickness = new Thickness(1, 1, 0, 0), BorderBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), Background = new LinearGradientBrush(Color.FromArgb(90, 255, 255, 255), Color.FromArgb(14, 255, 255, 255), 90) } }; var desk = Bar.Bare(); desk.Width = 17; desk.Content = strip; desk.ToolTip = "Show desktop"; AutomationProperties.SetName(desk, "Show desktop"); desk.MouseEnter += (s, e) => strip.Opacity = 1; desk.MouseLeave += (s, e) => strip.Opacity = .7; strip.Opacity = .7; desk.Click += (s, e) => Bar.ShowDesktop(); Children.Add(desk);
            NetworkChange.NetworkAddressChanged += (s, e) => _netAsk = true; NetworkChange.NetworkAvailabilityChanged += (s, e) => _netAsk = true;
        }
        static Button Make(FrameworkElement what, string name, double width, Action click)
        {
            var hot = new Border { CornerRadius = new CornerRadius(3), Margin = new Thickness(1, 5, 1, 5), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(150, 255, 255, 255)), Background = new LinearGradientBrush(Color.FromArgb(110, 255, 255, 255), Color.FromArgb(26, 255, 255, 255), 90), Visibility = Visibility.Hidden };
            var b = Bar.Bare(); b.Width = width; b.Content = new Grid { Background = Brushes.Transparent, Children = { hot, what } }; Say(b, name); b.MouseEnter += (s, e) => hot.Visibility = Visibility.Visible; b.MouseLeave += (s, e) => hot.Visibility = Visibility.Hidden; b.Click += (s, e) => click(); return b;
        }
        static void Say(FrameworkElement b, string t) { if (!Equals(b.ToolTip, t)) { b.ToolTip = t; AutomationProperties.SetName(b, t); } }
        static Button Host(FrameworkElement e) { DependencyObject p = e; while (p != null && !(p is Button)) p = LogicalTreeHelper.GetParent(p) ?? VisualTreeHelper.GetParent(p); return p as Button; }

        public void Update()
        {
            var now = DateTime.Now; _time.Text = now.ToString("t"); _date.Text = now.ToString("d"); var ch = Host(_time); if (ch != null) Say(ch, now.ToString("D"));
            if (_language.Visibility == Visibility.Visible) _lang.Text = InputLanguage().ToUpperInvariant();
            if (_netAsk) { _netAsk = false; Task.Run(() => Network()).ContinueWith(t => Dispatcher.BeginInvoke(new Action(() => { _netKind = t.Status == TaskStatus.RanToCompletion ? t.Result : ""; _net.Text = _netKind == "wifi" ? "\uE701" : _netKind == "wire" ? "\uE839" : "\uF384"; var b = Host(_net); if (b != null) Say(b, _netKind == "wifi" ? "Network: connected by Wi-Fi" : _netKind == "wire" ? "Network: connected by cable" : "Network: not connected"); }))); }
            var p = System.Windows.Forms.SystemInformation.PowerStatus; bool has = (p.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0 && p.BatteryLifePercent <= 1; _battery.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            if (has) { int pc = (int)Math.Round(p.BatteryLifePercent * 100), i = Math.Min(10, pc / 10); bool plug = p.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online; _bat.Text = plug ? i == 10 ? "\uEA93" : i == 9 ? "\uE83E" : ((char)(0xE85A + i)).ToString() : i == 10 ? "\uE83F" : ((char)(0xE850 + i)).ToString(); _bat.Foreground = !plug && pc <= 10 ? Brushes.Orange : Brushes.White; Say(_battery, "Battery: " + pc + "%" + (plug ? ", plugged in" : "")); }
            var vol = Volume(); _vol.Text = vol < 0 ? "\uE74F" : vol == 0 ? "\uE992" : vol < 34 ? "\uE993" : vol < 67 ? "\uE994" : "\uE995"; var vb = Host(_vol); if (vb != null) Say(vb, vol == -2 ? "Volume: no sound device" : vol < 0 ? "Volume: muted" : "Volume: " + vol + "%");
        }
        static string Network()
        {
            var up = NetworkInterface.GetAllNetworkInterfaces().Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback && n.GetIPProperties().GatewayAddresses.Any(g => g.Address != null && !g.Address.ToString().StartsWith("0.0.0.0"))).ToList(); return up.Count == 0 ? "" : up.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211) ? "wifi" : "wire";
        }
        /// <summary>0 to 100, -1 when muted, -2 without a sound device.</summary>
        static int Volume()
        {
            object e = null, o = null; IMMDevice d = null; try { e = Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))); if (((IMMDeviceEnumerator)e).GetDefaultAudioEndpoint(0, 1, out d) != 0) return -2; var g = typeof(IAudioEndpointVolume).GUID; if (d.Activate(ref g, 23, IntPtr.Zero, out o) != 0) return -2; var v = (IAudioEndpointVolume)o; v.GetMute(out var m); v.GetMasterVolumeLevelScalar(out var l); return m ? -1 : (int)Math.Round(l * 100); }
            catch (COMException) { return -2; } finally { foreach (var x in new[] { o, d, e }) if (x != null) Marshal.ReleaseComObject(x); }
        }
        [DllImport("user32.dll")] static extern IntPtr GetKeyboardLayout(uint thread);
        static string InputLanguage() { var t = Native.GetWindowThreadProcessId(Desk.GetForegroundWindow(), out _); try { return System.Globalization.CultureInfo.GetCultureInfo(GetKeyboardLayout(t).ToInt32() & 0xFFFF).ThreeLetterISOLanguageName; } catch (System.Globalization.CultureNotFoundException) { return ""; } }
    }
}
