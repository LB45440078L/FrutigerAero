using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using FrutigerAero.Ui;

namespace FrutigerAero.App
{
    /// <summary>The Control Panel half of the window: categories, search, and pages for ordinary Windows settings.</summary>
    public sealed partial class MainWindow
    {
        sealed class Link { public string Text, Target, Words; public Link(string text, string target, string words = "") { Text = text; Target = target; Words = words; } public bool Modern => Target.StartsWith("ms-settings:"); }
        sealed class Category { public string Title, Icon; public Link[] Links; }
        const string Cpl = "control:";
        static readonly Category[] Categories =
        {
            new Category { Title = "System and Security", Icon = "security", Links = new[] { new Link("View the details of this PC", "SystemInfo", "about name processor memory ram version build"), new Link("Power and battery", "Power", "sleep plan energy screen off lid"), new Link("Security and Maintenance", Cpl + "Microsoft.ActionCenter", "problems messages"), new Link("Windows Defender Firewall", Cpl + "Microsoft.WindowsFirewall", "protection network"), new Link("Windows Update", "ms-settings:windowsupdate", "updates"), new Link("Windows Security", "windowsdefender:", "virus antivirus"), new Link("Notifications", "Notifications", "messages toast banner quiet"), new Link("File History", Cpl + "Microsoft.FileHistory", "backup"), new Link("Windows Tools", Cpl + "Microsoft.AdministrativeTools", "administrative services events tasks"), new Link("System protection", "SystemPropertiesProtection.exe", "restore point"), new Link("Advanced system settings", "SystemPropertiesAdvanced.exe", "environment variables performance") } },
            new Category { Title = "User Accounts", Icon = "users", Links = new[] { new Link("Change your account", Cpl + "Microsoft.UserAccounts", "user picture type"), new Link("Sign-in options", "ms-settings:signinoptions", "password pin fingerprint hello"), new Link("Manage saved passwords", Cpl + "Microsoft.CredentialManager", "credentials") } },
            new Category { Title = "Network and Internet", Icon = "network", Links = new[] { new Link("View network status", "Network", "ip address wifi ethernet connection"), new Link("Choose a wireless network", "ms-availablenetworks:", "wi-fi wifi wlan"), new Link("Network and Sharing Centre", Cpl + "Microsoft.NetworkAndSharingCenter", "sharing"), new Link("Change adapter settings", "ncpa.cpl", "network connections"), new Link("Internet options", Cpl + "Microsoft.InternetOptions", "proxy") } },
            new Category { Title = "Appearance and Personalisation", Icon = "wallpaper", Links = new[] { new Link("Change the theme", "Home", "look frutiger aero vista classic modern profile restore"), new Link("Change glass and colours", "Appearance", "accent transparency frames dark"), new Link("Change the desktop background", "Desktop", "wallpaper icons pointers screen saver"), new Link("Taskbar and Start", "Taskbar", "orb windows key"), new Link("File Explorer", "Explorer", "folders icons menus"), new Link("Aero programs", "AeroApps", "calculator notepad paint photo viewer snipping tool task manager terminal store"), new Link("Other programs", "OtherApps", "discord electron frames classic .net style"), new Link("Search", "Search", "find files index"), new Link("Gadgets and Flip", "Gadgets", "sidebar clock weather"), new Link("Sounds and animation", "System", "scheme"), new Link("Performance", "Performance", "speed battery exclude"), new Link("Repair and restore", "Maintenance", "backup original log uninstall"), new Link("Updates and about", "Updates", "new version release github licence credits trademarks"), new Link("Fonts", Cpl + "Microsoft.Fonts", "font") } },
            new Category { Title = "Hardware and Sound", Icon = "hardware", Links = new[] { new Link("Adjust volume and sound", "Sound", "mute speakers microphone audio"), new Link("Adjust the display", "Display", "resolution brightness refresh screen monitor"), new Link("Mouse and keyboard", "Input", "pointer speed double-click repeat wheel left-handed"), new Link("Devices and Printers", Cpl + "Microsoft.DevicesAndPrinters", "printer scanner"), new Link("Device Manager", "devmgmt.msc", "drivers hardware"), new Link("Bluetooth devices", "Bluetooth", "headphones mouse pair wireless"), new Link("AutoPlay", Cpl + "Microsoft.AutoPlay", "usb cd") } },
            new Category { Title = "Clock and Region", Icon = "region", Links = new[] { new Link("Set the time and date", "timedate.cpl", "clock time zone"), new Link("Change date, time or number formats", "intl.cpl", "region currency"), new Link("Languages and keyboards", "Language", "keyboard layout input") } },
            new Category { Title = "Programs", Icon = "programs", Links = new[] { new Link("Uninstall a program", "Programs", "remove apps installed"), new Link("Programs that start with Windows", "Startup", "startup autostart boot"), new Link("Default programs", "ms-settings:defaultapps", "browser open with"), new Link("Turn Windows features on or off", "optionalfeatures.exe", "components") } },
            new Category { Title = "Ease of Access", Icon = "access", Links = new[] { new Link("Make the computer easier to use", Cpl + "Microsoft.EaseOfAccessCenter", "accessibility contrast narrator keyboard"), new Link("Magnifier", "magnify.exe", "zoom"), new Link("On-Screen Keyboard", "osk.exe", "touch"), new Link("Text size", "ms-settings:easeofaccess-display", "bigger font") } },
        };
        static readonly Dictionary<string, string> Titles = new Dictionary<string, string> { ["Control"] = "Control Panel", ["All"] = "All Control Panel Items", ["Find"] = "Search results", ["SystemInfo"] = "System", ["Power"] = "Power and battery", ["Network"] = "Network status", ["Sound"] = "Sound", ["Display"] = "Display", ["Input"] = "Mouse and keyboard", ["Notifications"] = "Notifications", ["Language"] = "Languages and keyboards", ["Bluetooth"] = "Bluetooth devices", ["Programs"] = "Uninstall a program", ["Startup"] = "Startup programs", ["Home"] = "Theme", ["Appearance"] = "Glass and colours", ["Desktop"] = "Desktop", ["Taskbar"] = "Taskbar and Start", ["Explorer"] = "File Explorer", ["AeroApps"] = "Aero programs", ["OtherApps"] = "Other programs", ["Search"] = "Search", ["Gadgets"] = "Gadgets and Flip", ["System"] = "Sounds and animation", ["Performance"] = "Performance", ["Maintenance"] = "Repair and restore", ["Updates"] = "Updates and about" };
        static Category CategoryOf(string page) => Categories.FirstOrDefault(c => c.Links.Any(l => l.Target == page));

        void Follow(string target)
        {
            if (Titles.ContainsKey(target)) { Navigate(target); return; } if (_offline) return;
            try
            {
                if (target.StartsWith(Cpl)) Process.Start(new ProcessStartInfo("control.exe", "/name " + target.Substring(Cpl.Length)) { UseShellExecute = true })?.Dispose();
                else if (target.EndsWith(".cpl")) Process.Start(new ProcessStartInfo("control.exe", target) { UseShellExecute = true })?.Dispose(); else Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is FileNotFoundException) { Status("This could not be opened: " + e.Message); }
        }
        Button To(Link l) => Ui.Chrome.Link(l.Text + (l.Modern ? "  \u2197" : ""), () => Follow(l.Target), l.Modern ? "Opens the Settings app of Windows" : null);

        // ---- start page, list of everything, search ----
        void ControlHome()
        {
            _c.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 14), Children = { Right(Ui.Chrome.Link("View all items", () => Navigate("All"))), new TextBlock { Text = "Adjust your computer's settings", Style = St("H1") } } });
            var g = new System.Windows.Controls.Primitives.UniformGrid { Columns = 2 }; foreach (var c in Categories)
            {
                var cat = c; var p = new DockPanel { Margin = new Thickness(0, 0, 18, 22) }; var i = new Image { Source = Art.Icon(_p.Icons, c.Icon, 96), Width = 48, Height = 48, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 0, 14, 0) }; p.Children.Add(i);
                var s = new StackPanel(); s.Children.Add(Ui.Chrome.Link(c.Title, () => { _category = cat; Navigate("Category"); }, null, true)); foreach (var l in c.Links.Take(3)) s.Children.Add(To(l)); p.Children.Add(s); g.Children.Add(p);
            }
            _c.Children.Add(g);
        }
        static UIElement Right(FrameworkElement e) { DockPanel.SetDock(e, Dock.Right); e.VerticalAlignment = VerticalAlignment.Center; return e; }
        Category _category; void CategoryPage() { H1(_category.Title, "Choose what you want to change."); foreach (var l in _category.Links) { var b = To(l); b.FontSize = 13.5; b.Margin = new Thickness(0, 5, 0, 5); _c.Children.Add(b); } }
        void AllItems()
        {
            H1("All Control Panel items", "Everything Windows and your programs have put there. A click opens the original page."); var w = new WrapPanel(); _c.Children.Add(w); var ui = Dispatcher; bool draw = _offline;
            void Fill() { dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application")); dynamic items = shell.NameSpace("shell:::{21EC2020-3AEA-1069-A2DD-08002B30309D}").Items(); var l = new List<string[]>(); foreach (dynamic i in items) l.Add(new[] { (string)i.Name, (string)i.Path }); l = l.OrderBy(x => x[0], StringComparer.CurrentCultureIgnoreCase).ToList(); ui.BeginInvoke(new Action(() => { foreach (var x in l.Where(i => !_offline || i[1].EndsWith("}"))) w.Children.Add(Item(x[0], x[1])); })); }
            var t = new Thread(() => { try { Fill(); } catch (Exception e) when (e is System.Runtime.InteropServices.COMException || e is Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { _e.Log.Error("Control Panel items", e); } }) { IsBackground = true }; t.SetApartmentState(ApartmentState.STA); t.Start(); if (draw) t.Join(5000);
        }
        /// <summary>The items of Windows and the icon of the theme for each. What other programs add keeps its own icon.</summary>
        static readonly Dictionary<string, string> Own = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["{025A5937-A6BE-4686-A844-36FE4BEC8B6D}"] = "battery", ["{0DF44EAA-FF21-4412-828E-260A8728E7F1}"] = "settings", ["{1206F5F1-0569-412C-8FEC-3204630DFB70}"] = "key", ["{17CD9488-1228-4B2F-88CE-4298E93E0966}"] = "application",
            ["{241D7C96-F8BF-4F85-B01F-E2B043341A4B}"] = "computer", ["{4026492F-2F69-46B8-B9BF-5654FC07E423}"] = "firewall", ["{40419485-C444-4567-851A-2DD7BFA1684D}"] = "phone", ["{5EA4F148-308C-46D7-98A9-49041B1DD468}"] = "desktop",
            ["{60632754-C523-4B62-B45C-4172DA012619}"] = "users", ["{62D8ED13-C9D0-4CE8-A914-47DD628FB1B0}"] = "region", ["{6C8EEC18-8D75-41B2-A177-8831D59D2D50}"] = "mouse", ["{6DFD7C5C-2451-11D3-A299-00C04F8EF6AF}"] = "folder",
            ["{725BE8F7-668E-4C7B-8F90-46BDB0936430}"] = "keyboard", ["{74246BFC-4C96-11D0-ABEF-0020AF6B0B7A}"] = "hardware", ["{7B81BE6A-CE2B-4676-A29E-EB907A5126C5}"] = "programs", ["{87D66A43-7B11-4A28-9811-C86EE395ACF7}"] = "index",
            ["{8E908FC9-BECC-40F6-915B-F4CA0E70D03D}"] = "network", ["{9C60DE1E-E5FC-40F4-A487-460851A8D915}"] = "autoplay", ["{9C73F5E5-7AE7-4E32-A8E8-8D23B85255BF}"] = "sync", ["{9FE63AFD-59CF-4419-9775-ABCC3849F861}"] = "restore",
            ["{A3DD4F92-658A-410F-84FD-6FBBBEF2FFFE}"] = "globe", ["{A8A91A66-3A7D-4424-8D24-04E180695C7A}"] = "printer", ["{B2C761C6-29BC-4F19-9251-E6195265BAF1}"] = "palette", ["{B98A2BEA-7D42-4558-8BD1-832F41BAC6FD}"] = "backup",
            ["{BB06C0E4-D293-4F75-8A90-CB05B6477EEE}"] = "computer", ["{BB64F8A7-BEE7-4E1A-AB8D-7D8273F7FDB6}"] = "security", ["{C58C4893-3BE0-4B45-ABB5-A63E4B8C8651}"] = "repair", ["{D20EA4E1-3957-11D2-A40B-0C5020524153}"] = "control_panel",
            ["{D555645E-D4F8-4C29-A827-D93C859C4F2A}"] = "access", ["{D9EF8727-CAC2-4E60-809E-86F80A666C91}"] = "shield", ["{E2E7934B-DCE5-43C4-9576-7FE4F75E7480}"] = "date", ["{ECDB0924-4208-451E-8EE0-373C0956DE16}"] = "folder_network",
            ["{F2DDFC82-8F12-4CDD-B7DC-D4FE1425AA4D}"] = "sound", ["{F6B6E965-E9B2-444B-9286-10C9152EDBC5}"] = "folder_history", ["{F942C606-0914-47AB-BE56-1321B8035096}"] = "storage", ["Fonts"] = "fonts",
        };
        Button Item(string name, string path)
        {
            var i = new Image { Width = 32, Height = 32, Margin = new Thickness(0, 0, 10, 0) }; if (Own.TryGetValue(path.Substring(path.LastIndexOfAny(new[] { ':', '\\' }) + 1), out var own)) i.Source = Art.Icon(_p.Icons, own, 48); else ShellImage.Load(path, 48, false, s => i.Source = s); var b = new Button { Style = Ui.Chrome.Style("Crumb"), Width = 236, Height = 46, Margin = new Thickness(0, 0, 6, 4), Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { i, new TextBlock { Text = name, Width = 176, VerticalAlignment = VerticalAlignment.Center } } } }; b.SetResourceReference(ForegroundProperty, "LinkText"); AutomationProperties.SetName(b, name); b.Click += (s, e) => { if (!_offline) ShellImage.Open(path); }; return b;
        }
        string _query = ""; void FindPage()
        {
            H1("Search results", "for \u201c" + _query + "\u201d"); var words = _query.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); bool any = false;
            foreach (var c in Categories) { var hits = c.Links.Where(l => words.All(w => (l.Text + " " + l.Words + " " + c.Title).IndexOf(w, StringComparison.CurrentCultureIgnoreCase) >= 0)).ToList(); if (hits.Count == 0) continue; any = true; H2(c.Title); foreach (var l in hits) _c.Children.Add(To(l)); }
            if (!any) Note("Nothing here matches. \u201cView all items\u201d on the start page also lists what your programs have added."); H2("Elsewhere"); _c.Children.Add(Ui.Chrome.Link("View all items", () => Navigate("All"))); _c.Children.Add(Ui.Chrome.Link("Search the Settings app of Windows  \u2197", () => Follow("ms-settings:")));
        }

        // ---- rows for settings of Windows itself: they act at once and are not part of a look ----
        void Check(string title, string sub, bool now, Action<bool> set) { var b = new AeroCheck { Content = title, IsChecked = now, Margin = new Thickness(0, 8, 0, sub == null ? 8 : 0) }; AutomationProperties.SetName(b, title); b.Click += (s, e) => { if (!_offline) set(b.IsChecked == true); }; _c.Children.Add(b); if (sub != null) { AutomationProperties.SetHelpText(b, sub); _c.Children.Add(new TextBlock { Text = sub, Style = St("Sub"), Margin = new Thickness(25, 1, 0, 8) }); } }
        Slider Range(string title, string sub, double min, double max, double now, Action<int> set, Func<int, string> show = null)
        {
            var v = new TextBlock { Width = 74, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Text = show?.Invoke((int)now) ?? "" }; var s = new Slider { Minimum = min, Maximum = max, Value = now, SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 10), IsSnapToTickEnabled = true, TickFrequency = 1, Width = 230 }; var calm = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(60) }; calm.Tick += (o, e) => { calm.Stop(); if (!_offline) set((int)s.Value); };
            s.ValueChanged += (o, e) => { v.Text = show?.Invoke((int)s.Value) ?? ""; calm.Stop(); calm.Start(); }; Row(title, sub, new StackPanel { Orientation = Orientation.Horizontal, Children = { s, v } }); AutomationProperties.SetName(s, title); return s;
        }
        void Choose<T>(string title, string sub, IEnumerable<KeyValuePair<T, string>> items, T now, Action<T> set) { var c = new ComboBox(); foreach (var i in items) c.Items.Add(new ComboBoxItem { Content = i.Value, Tag = i.Key, IsSelected = Equals(i.Key, now) }); c.SelectionChanged += (s, e) => { if (!_offline && c.SelectedItem is ComboBoxItem i) set((T)i.Tag); }; Row(title, sub, c); }
        /// <summary>Tells the user when Windows refuses a change, for example because an administrator has fixed it.</summary>
        void Done(bool ok) { if (ok) return; Status("Windows did not accept this change. It may be set by an administrator."); _foot.Visibility = Visibility.Visible; }
        void Say(string title, string value) => Row(title, null, new TextBlock { Text = value, TextAlignment = TextAlignment.Right, MaxWidth = 460 });

        void SystemInfo()
        {
            H1("View basic information about your computer", Compatibility.OsName + ", build " + Compatibility.FullBuild); H2("Computer"); Say("Name", _offline ? "MY-PC" : Environment.MachineName); if (_offline) { Say("Model", "Example Notebook 16"); Say("Processor", "Example processor, 8 cores"); Say("Memory", "16 GB (9 GB free)"); Say("Graphics", "Example graphics"); } else { if (Computer.Model.Length > 0) Say("Model", Computer.Model); Say("Processor", Computer.Processor); Say("Memory", Computer.Memory); Say("Graphics", Computer.Graphics); } Say("Running for", Computer.Uptime); H2("Drives");
            foreach (var d in DriveInfo.GetDrives()) try { if (!d.IsReady) continue; double used = 1 - (double)d.AvailableFreeSpace / d.TotalSize; var b = new ProgressBar { Width = 230, Height = 16, Maximum = 1, Value = used }; AutomationProperties.SetName(b, "Space used on " + d.Name); Row((d.VolumeLabel.Length > 0 ? d.VolumeLabel : "Local Disk") + " (" + d.Name.TrimEnd('\\') + ")", Parts.Bytes(d.AvailableFreeSpace) + " free of " + Parts.Bytes(d.TotalSize), b); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
        void DisplayPage()
        {
            H1("Adjust the display", "For the main display."); int br = Backlight.Get(); if (br >= 0) Range("Brightness", null, 0, 100, br, Backlight.Set, v => v + "%"); var now = Display.Now(); var modes = Display.Modes(); var sizes = modes.Select(m => m.ToString()).Distinct().ToList(); var pick = now;
            var hz = new ComboBox(); var size = new ComboBox(); var apply = Btn("Apply", null); apply.IsEnabled = false; void Rates() { hz.Items.Clear(); foreach (var m in modes.Where(x => x.W == pick.W && x.H == pick.H)) hz.Items.Add(new ComboBoxItem { Content = m.Hz + " Hz", Tag = m, IsSelected = m.Hz == pick.Hz }); if (hz.SelectedIndex < 0 && hz.Items.Count > 0) hz.SelectedIndex = 0; }
            foreach (var s in sizes) size.Items.Add(new ComboBoxItem { Content = s + (s == sizes[0] ? " (recommended)" : ""), Tag = modes.First(m => m.ToString() == s), IsSelected = s == now.ToString() }); Rates(); size.SelectionChanged += (s, e) => { if (size.SelectedItem is ComboBoxItem i) { var m = (Display.Mode)i.Tag; pick = new Display.Mode { W = m.W, H = m.H, Hz = pick.Hz }; Rates(); apply.IsEnabled = true; } }; hz.SelectionChanged += (s, e) => { if (hz.SelectedItem is ComboBoxItem i) { pick = (Display.Mode)i.Tag; apply.IsEnabled = !pick.Equals(now); } };
            Row("Resolution", null, size); Row("Refresh rate", null, hz); apply.Click += (s, e) => { if (_offline) return; if (!Display.Try(pick)) { Status("The display did not accept this mode."); return; } if (Confirm()) Display.Keep(pick); else Display.Keep(now); Navigate("Display", true); }; _c.Children.Add(new WrapPanel { Margin = new Thickness(0, 12, 0, 0), Children = { apply } });
            H2("More"); _c.Children.Add(To(new Link("Size of text and apps", "ms-settings:display"))); _c.Children.Add(To(new Link("Night light", "ms-settings:nightlight"))); _c.Children.Add(To(new Link("Colour management", "colorcpl.exe")));
        }
        /// <summary>Goes back by itself after 15 seconds, in case nothing can be seen any more.</summary>
        bool Confirm()
        {
            var w = new GlassWindow { Title = "Display settings", SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen, Topmost = true, Owner = this, ShowInTaskbar = false }; w.SetLook(_s); int left = 15; var t = new TextBlock { FontSize = 14, Margin = new Thickness(0, 0, 0, 16) }; void Count() => t.Text = "Keep these display settings?\nGoing back in " + left + " seconds."; Count(); bool keep = false;
            var clock = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; clock.Tick += (s, e) => { if (--left <= 0) w.Close(); else Count(); }; var yes = Btn("Keep changes", () => { keep = true; w.Close(); }); var no = Btn("Go back", () => w.Close()); no.IsDefault = true; no.IsCancel = true; w.Content = Parts.Panel(new StackPanel { Margin = new Thickness(24, 20, 18, 14), Children = { t, new WrapPanel { Children = { yes, no } } } }, new Thickness(10)); clock.Start(); w.ShowDialog(); clock.Stop(); return keep;
        }
        void SoundPage()
        {
            H1("Adjust volume and sound", "For the device in use."); int v = -1; bool mute = false; List<string> play = new List<string>(), rec = new List<string>(); if (_offline) { v = 70; play.Add("Speakers"); rec.Add("Microphone"); } else try { v = Audio.Volume; mute = Audio.Mute; play = Audio.Devices(0); rec = Audio.Devices(1); } catch (Exception e) when (e is System.Runtime.InteropServices.COMException || e is InvalidCastException) { }
            if (v >= 0) { var s = Range("Volume", play.FirstOrDefault(), 0, 100, v, x => Audio.Volume = x, x => x + "%"); s.PreviewMouseLeftButtonUp += (o, e) => { if (!_offline) System.Media.SystemSounds.Beep.Play(); }; Check("Mute", null, mute, x => Audio.Mute = x); } else Note("No sound device is connected.");
            if (play.Count > 1) { H2("Also available for playback"); foreach (var x in play.Skip(1)) Note(x); } if (rec.Count > 0) { H2("Microphones"); foreach (var x in rec) Note(x + (x == rec[0] ? " (in use)" : "")); }
            H2("More"); _c.Children.Add(To(new Link("Choose devices and their options", "mmsys.cpl"))); _c.Children.Add(To(new Link("Volume of each program", "sndvol.exe"))); _c.Children.Add(To(new Link("Sound scheme of this theme", "System")));
        }
        static readonly KeyValuePair<uint, string>[] After = new uint[] { 60, 120, 180, 300, 600, 900, 1200, 1500, 1800, 2700, 3600, 7200, 10800, 18000, 0 }.Select(s => new KeyValuePair<uint, string>(s, s == 0 ? "Never" : s < 3600 ? s / 60 + (s == 60 ? " minute" : " minutes") : s / 3600 + (s == 3600 ? " hour" : " hours"))).ToArray(), Doing = new[] { "Do nothing", "Sleep", "Hibernate", "Shut down" }.Select((x, i) => new KeyValuePair<uint, string>((uint)i, x)).ToArray();
        void PowerPage()
        {
            H1("Power and battery", "Save energy or get the most speed."); var b = System.Windows.Forms.SystemInformation.PowerStatus; bool battery = (b.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0;
            if (battery) { var bar = new ProgressBar { Width = 230, Height = 16, Maximum = 1, Value = b.BatteryLifePercent }; AutomationProperties.SetName(bar, "Battery charge"); Row("Battery " + Math.Round(b.BatteryLifePercent * 100) + "%", b.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? "Plugged in" : b.BatteryLifeRemaining > 0 ? TimeSpan.FromSeconds(b.BatteryLifeRemaining).ToString(@"h\:mm") + " h left" : "On battery", bar); }
            var plans = Power.Plans(); if (_offline) plans = new List<KeyValuePair<Guid, string>> { new KeyValuePair<Guid, string>(Power.Active(), "Balanced"), new KeyValuePair<Guid, string>(Guid.Empty, "High performance") }; if (plans.Count > 0) { H2("Power plan"); var active = Power.Active(); foreach (var p in plans) { var g = p.Key; var r = new RadioButton { Style = St("Card"), GroupName = "plan", Content = new TextBlock { Text = p.Value, Margin = new Thickness(8, 4, 8, 4) }, IsChecked = p.Key == active, HorizontalAlignment = HorizontalAlignment.Left }; AutomationProperties.SetName(r, p.Value); r.Click += (s, e) => { if (!_offline) { Done(Power.Activate(g)); Navigate("Power", true); } }; _c.Children.Add(r); } }
            foreach (var plugged in battery ? new[] { false, true } : new[] { true })
            {
                H2(plugged ? "Plugged in" : "On battery"); void Time(string t, Guid sub, Guid set) { var v = Power.Get(sub, set, plugged); if (v == null) return; var l = After.ToList(); if (l.All(x => x.Key != v.Value)) l.Insert(0, new KeyValuePair<uint, string>(v.Value, v.Value / 60 + " minutes")); Choose(t, null, l, v.Value, x => Done(Power.Set(sub, set, plugged, x))); } Time("Turn off the display after", Power.Video, Power.ScreenOff); Time("Put the computer to sleep after", Power.Sleeping, Power.SleepAfter);
                void Act(string t, Guid set) { var v = Power.Get(Power.Buttons, set, plugged); if (v != null && v < 4) Choose(t, null, Doing, v.Value, x => Done(Power.Set(Power.Buttons, set, plugged, x))); } if (battery) Act("When I close the lid", Power.Lid); Act("When I press the power button", Power.PowerButton);
            }
            H2("More"); _c.Children.Add(To(new Link("All power options", Cpl + "Microsoft.PowerOptions"))); _c.Children.Add(To(new Link("Power mode and battery use", "ms-settings:powersleep")));
        }
        void InputPage()
        {
            H1("Mouse and keyboard", "Changes work at once."); H2("Mouse"); Range("Pointer speed", null, 1, 20, Input.PointerSpeed, v => { Input.PointerSpeed = v; Done(Input.PointerSpeed == v); }, v => v == 10 ? "Normal" : v < 10 ? "Slower" : "Faster"); Range("Double-click speed", "Time allowed between two clicks.", 200, 900, Input.DoubleClick, v => { Input.DoubleClick = v; Done(Input.DoubleClick == v); }, v => v + " ms"); int wheel = Input.WheelLines; Range("Wheel", "Lines that one notch scrolls.", 1, 20, wheel < 1 || wheel > 20 ? 3 : wheel, v => { Input.WheelLines = v; Done(Input.WheelLines == v); }, v => v + (v == 1 ? " line" : " lines"));
            Check("Swap the left and right buttons", null, Input.LeftHanded, v => { Input.LeftHanded = v; Done(Input.LeftHanded == v); }); Check("Move the pointer to the default button of a dialog", null, Input.SnapTo, v => { Input.SnapTo = v; Done(Input.SnapTo == v); }); H2("Keyboard"); Range("Wait before a key repeats", null, 0, 3, Input.RepeatDelay, v => { Input.RepeatDelay = v; Done(Input.RepeatDelay == v); }, v => new[] { "Short", "Medium", "Long", "Longest" }[v]); Range("Repeat speed", null, 0, 31, Input.RepeatSpeed, v => { Input.RepeatSpeed = v; Done(Input.RepeatSpeed == v); }, v => v < 10 ? "Slow" : v < 24 ? "Medium" : "Fast");
            H2("More"); _c.Children.Add(To(new Link("All mouse options", "main.cpl"))); _c.Children.Add(To(new Link("Pointers of this theme", "Desktop"))); _c.Children.Add(To(new Link("Touchpad", "ms-settings:devices-touchpad")));
        }
        void NetworkPage()
        {
            H1("View network status", "Connections of this PC."); bool up = NetworkInterface.GetIsNetworkAvailable(); Fact("Internet and network", null, up ? "Good" : "Warn", up ? "Connected" : "Not connected");
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces().Where(x => x.NetworkInterfaceType != NetworkInterfaceType.Loopback && x.NetworkInterfaceType != NetworkInterfaceType.Tunnel && x.OperationalStatus == OperationalStatus.Up))
            {
                var ip = n.GetIPProperties(); H2(_offline ? "Wi-Fi" : n.Name); Say("Adapter", _offline ? "Example wireless adapter" : n.Description); if (n.Speed > 0) Say("Speed", n.Speed >= 1000000000 ? (n.Speed / 1e9).ToString("0.#") + " Gbit/s" : (n.Speed / 1000000) + " Mbit/s"); var a = ip.UnicastAddresses.Where(x => x.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork).Select(x => x.Address.ToString()).ToList(); if (a.Count > 0) Say("Address", _offline ? "192.168.1.20" : string.Join(", ", a)); var gw = ip.GatewayAddresses.Select(x => x.Address.ToString()).FirstOrDefault(x => x.Contains(".")); if (gw != null) Say("Router", _offline ? "192.168.1.1" : gw);
                try { var st = n.GetIPStatistics(); Say("Sent and received", Parts.Bytes(st.BytesSent) + " / " + Parts.Bytes(st.BytesReceived)); } catch (NetworkInformationException) { }
            }
        }
        void ProgramsPage()
        {
            H1("Uninstall or change a program", "Apps from the Microsoft Store are removed in the Settings app of Windows."); var box = new TextBox { Width = 280, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 8) }; AutomationProperties.SetName(box, "Filter programs"); box.ToolTip = "Type a part of the name"; _c.Children.Add(box); var list = new StackPanel(); _c.Children.Add(list); var outer = _c; var all = _offline ? new List<InstalledProgram> { new InstalledProgram { Name = "Example program", Publisher = "Example company", Version = "2.0", Size = 52428800, Date = new DateTime(2026, 12, 1), Uninstall = "x" }, new InstalledProgram { Name = "Photo tool", Publisher = "Another company", Version = "11.4", Size = 734003200, Date = new DateTime(2026, 11, 12), Uninstall = "x" } } : InstalledProgram.All();
            void Fill()
            {
                list.Children.Clear(); _c = list; foreach (var p in all.Where(x => box.Text.Length == 0 || x.Name.IndexOf(box.Text, StringComparison.CurrentCultureIgnoreCase) >= 0 || (x.Publisher ?? "").IndexOf(box.Text, StringComparison.CurrentCultureIgnoreCase) >= 0))
                { var x = p; var b = Btn("Uninstall...", () => { if (_offline) return; if (MessageBox.Show(this, "Start the uninstaller of \"" + x.Name + "\"?", "Uninstall a program", MessageBoxButton.OKCancel, MessageBoxImage.Question) != MessageBoxResult.OK) return; try { x.Remove(); } catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is FileNotFoundException) { Status("The uninstaller could not be started: " + e.Message); } }); Row(p.Name, string.Join("  \u00b7  ", new[] { p.Publisher, p.Version, p.Size > 0 ? Parts.Bytes(p.Size) : null, p.Date?.ToString("d") }.Where(s => !string.IsNullOrEmpty(s))), b); AutomationProperties.SetName(b, "Uninstall " + p.Name); } _c = outer;
            }
            Fill(); box.TextChanged += (s, e) => Fill();
        }
        void StartupPage()
        {
            H1("Programs that start with Windows", "For your account. A program that is switched off here can still be started by hand."); var l = _offline ? new List<StartupItem> { new StartupItem { Name = "Example", Command = "C:\\Example\\example.exe" } } : StartupItem.Mine(); foreach (var i in l) { var x = i; Check(i.Name, i.Command, i.On, v => x.On = v); } if (l.Count == 0) Note("None."); H2("More"); _c.Children.Add(To(new Link("Programs that start for all users", "ms-settings:startupapps")));
        }
    }
}
