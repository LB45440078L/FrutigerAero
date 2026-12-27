using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using FrutigerAero;
using FrutigerAero.Ui;

namespace FrutigerAero.App
{
    /// <summary>Notifications, languages and Bluetooth: pages of the Settings app that the taskbar panels lead to.</summary>
    public sealed partial class MainWindow
    {
        static Dictionary<string, string> ProgramNames()
        {
            var r = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); try { dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); foreach (dynamic i in shell.NameSpace("shell:AppsFolder").Items()) r[(string)i.Path] = (string)i.Name; } catch (COMException) { } return r;
        }
        TextBlock _told; void Told(bool ok) => Dispatcher.BeginInvoke(new Action(() => _told.Text = ok ? "The change is in effect." : "The change is saved. It takes effect when you sign in to Windows again."));
        void NoticesPage()
        {
            H1("Notifications", "Messages of programs at the edge of the screen."); Check("Show notifications", "Off means that no program shows any. They are then not collected in the action centre either.", _offline || NoticeRules.All, v => { NoticeRules.All = v; NoticeRules.RefreshSoon(Told); Show(_page); }); _told = Access.Live(new TextBlock { Style = St("Sub"), Margin = new Thickness(0, 6, 0, 0) }); _c.Children.Add(_told); if (!_offline && !NoticeRules.All) return;
            H2("Programs"); var l = _offline ? new[] { "Aero Mail", "Calendar", "Security and maintenance", "Web browser" }.Select(n => new NoticeRules.Rule { Name = n, On = n != "Web browser" }).ToList() : NoticeRules.List(ProgramNames()); foreach (var x in l) { var on = Parts.Text(x.On ? "On" : "Off", "TextSoft"); Row(x.Name, null, on); }
            if (l.Count == 0) Note("No program has shown a notification yet."); Note("A program appears here after its first notification. Windows lets only its own Settings app switch a single program on again, so that is where you change one."); H2("More"); _c.Children.Add(To(new Link("Change one program, do not disturb, sounds and lock screen", "ms-settings:notifications")));
        }
        void LanguagePage()
        {
            H1("Languages and keyboards", "Switch between them with Windows+Space, Left Alt+Shift, or the letters beside the clock."); H2("Your keyboards"); var l = _offline ? new List<Languages.Keyboard> { new Languages.Keyboard { LanguageName = "English (United Kingdom)", Name = "United Kingdom" }, new Languages.Keyboard { LanguageName = "Italian (Italy)", Name = "Italian" } } : Languages.Installed();
            foreach (var x in l) { var k = x; var b = Btn("Remove", () => { if (_offline) return; if (MessageBox.Show(this, "Remove the keyboard \u201c" + k.LanguageName + ", " + k.Name + "\u201d? You can add it again at any time.", "Languages and keyboards", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK) return; Done(Languages.Remove(k)); Show(_page); }); b.IsEnabled = l.Count > 1; b.Margin = new Thickness(0); Row(k.LanguageName, k.Name, b); AutomationProperties.SetName(b, "Remove " + k.LanguageName + ", " + k.Name); }
            H2("Add a keyboard"); var c = new ComboBox { Width = 330, MaxDropDownHeight = 340 }; foreach (var k in _offline ? l : Languages.Available().Where(a => l.All(i => i.Code != a.Code)).ToList()) c.Items.Add(new ComboBoxItem { Content = k.Name.StartsWith(k.LanguageName.Split(' ')[0], StringComparison.CurrentCultureIgnoreCase) ? k.Name : k.LanguageName + ", " + k.Name, Tag = k }); AutomationProperties.SetName(c, "Keyboard to add");
            var add = Btn("Add", null); add.Margin = new Thickness(9, 0, 0, 0); add.IsEnabled = false; c.SelectionChanged += (s, e) => add.IsEnabled = c.SelectedItem != null; add.Click += (s, e) => { if (_offline || !(c.SelectedItem is ComboBoxItem i)) return; Done(Languages.Add((Languages.Keyboard)i.Tag)); Show(_page); }; _c.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 4), Children = { c, add } });
            H2("More"); _c.Children.Add(To(new Link("Change date, time or number formats", "intl.cpl"))); _c.Children.Add(To(new Link("Display language, and input methods for Chinese, Japanese and Korean", "ms-settings:regionlanguage")));
        }
        async void BluetoothPage()
        {
            var on = _c; H1("Bluetooth devices", "Headphones, keyboards, mice and phones without a cable."); var body = new StackPanel(); _c.Children.Add(body); void Say1(string t) { body.Children.Clear(); body.Children.Add(new TextBlock { Text = t, Style = St("Sub"), Margin = new Thickness(0, 8, 0, 8) }); }
            var tools = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) }; var pair = Btn("Add a device...", () => { if (!_offline) Open(Path.Combine(Environment.SystemDirectory, "DevicePairingWizard.exe")); }); tools.Children.Add(pair); tools.Children.Add(Btn("Look again", () => Show(_page))); _c.Children.Add(tools); H2("More"); _c.Children.Add(To(new Link("Printers, scanners and other devices", "ms-settings:connecteddevices"))); _c.Children.Add(To(new Link("Device Manager", "devmgmt.msc")));
            Modern.Radio radio = null; List<Modern.Device> l; if (_offline) l = new List<Modern.Device> { new Modern.Device { Name = "Headphones", Connected = true }, new Modern.Device { Name = "Wireless mouse" } }; else { Say1("Looking..."); radio = (await Modern.Radios()).FirstOrDefault(r => r.Kind == "Bluetooth"); l = await Modern.Devices(); if (_c != on) return; }
            if (!_offline && radio == null) { pair.IsEnabled = false; Say1("This PC has no Bluetooth, or it is turned off in the firmware."); return; }
            body.Children.Clear(); var page = _c; _c = body; try
            {
                Check("Bluetooth", null, _offline || radio.On, async v => { if (!await Modern.Switch(radio, v)) Done(false); await Task.Delay(700); if (_page == "Bluetooth") Show(_page); }); H2("Paired devices"); if (l.Count == 0) Note(_offline || radio.On ? "None yet." : "Turn Bluetooth on to see them.");
                foreach (var x in l)
                {
                    var d = x; var b = Btn("Remove", async () => { if (_offline || MessageBox.Show(this, "Remove \u201c" + d.Name + "\u201d? To use it again you have to pair it again.", "Bluetooth devices", MessageBoxButton.OKCancel, MessageBoxImage.Question, MessageBoxResult.Cancel) != MessageBoxResult.OK) return; Done(await Modern.Unpair(d)); if (_page == "Bluetooth") Show(_page); }); b.Margin = new Thickness(0); Row(d.Name, d.Connected ? "Connected" : "Not connected", b); AutomationProperties.SetName(b, "Remove " + d.Name);
                }
            }
            finally { _c = page; }
        }
    }
}
