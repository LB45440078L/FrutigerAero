using System;
using System.Collections.Generic;
using System.IO;

namespace FrutigerAero
{
    /// <summary>One registry value the theme wants. Value == null means "this value must not exist".</summary>
    public sealed class RegChange
    {
        public string Component, Path, Name; public RegValue Value; public bool NeedsExplorerRestart;
        public string Key => Path + "\u0001" + Name;
    }

    /// <summary>Turns settings into the complete list of registry values. Pure: it reads nothing and writes nothing.</summary>
    public static class Planner
    {
        public const string Personalize = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        public const string Dwm = @"Software\Microsoft\Windows\DWM";
        public const string Accent = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Accent";
        public const string Advanced = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        public const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public const string RunValue = "FrutigerAeroAgent";
        public const string ShellClsid = @"Software\Microsoft\Windows\CurrentVersion\Explorer\CLSID\";
        public const string ClassicMenu = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32";
        public const string OpenVerb = "FrutigerAero.Open";
        public const string SchemeName = "FrutigerAero";

        public static readonly Dictionary<string, string> CursorFiles = new Dictionary<string, string>
        {
            ["Arrow"] = "aero_arrow.cur", ["Help"] = "aero_help.cur", ["AppStarting"] = "aero_working.ani", ["Wait"] = "aero_busy.ani",
            ["Crosshair"] = "aero_cross.cur", ["IBeam"] = "aero_text.cur", ["No"] = "aero_no.cur", ["SizeNS"] = "aero_ns.cur",
            ["SizeWE"] = "aero_we.cur", ["SizeNWSE"] = "aero_nwse.cur", ["SizeNESW"] = "aero_nesw.cur", ["SizeAll"] = "aero_move.cur",
            ["UpArrow"] = "aero_up.cur", ["Hand"] = "aero_link.cur", ["NWPen"] = "aero_pen.cur", ["Pin"] = "aero_pin.cur", ["Person"] = "aero_person.cur",
        };

        /// <summary>Event name, or App\Event. The User Account Control sound is left alone on purpose.</summary>
        public static readonly Dictionary<string, string> SoundFiles = new Dictionary<string, string>
        {
            [@".Default\.Default"] = "ding.wav", [@".Default\SystemAsterisk"] = "info.wav", [@".Default\SystemExclamation"] = "exclamation.wav",
            [@".Default\SystemHand"] = "critical.wav", [@".Default\SystemNotification"] = "balloon.wav", [@".Default\Notification.Default"] = "notify.wav",
            [@".Default\Notification.IM"] = "message.wav", [@".Default\Notification.Mail"] = "mail.wav", [@".Default\Notification.SMS"] = "message.wav",
            [@".Default\Notification.Reminder"] = "reminder.wav", [@".Default\MailBeep"] = "mail.wav", [@".Default\DeviceConnect"] = "connect.wav",
            [@".Default\DeviceDisconnect"] = "disconnect.wav", [@".Default\DeviceFail"] = "device_fail.wav", [@".Default\LowBatteryAlarm"] = "battery_low.wav",
            [@".Default\CriticalBatteryAlarm"] = "battery_critical.wav", [@"Explorer\EmptyRecycleBin"] = "recycle.wav",
        };

        static readonly Dictionary<string, string> FileTypes = new Dictionary<string, string>
        {
            ["txtfile"] = "file_text.ico", ["inifile"] = "file_config.ico", ["inffile"] = "file_config.ico", ["batfile"] = "file_script.ico",
            ["cmdfile"] = "file_script.ico", ["dllfile"] = "file_library.ico", ["sysfile"] = "file_library.ico", ["regfile"] = "file_config.ico",
            ["CompressedFolder"] = "file_archive.ico", ["ArchiveFolder"] = "file_archive.ico",
            ["jpegfile"] = "file_image.ico", ["pjpegfile"] = "file_image.ico", ["pngfile"] = "file_image.ico", ["giffile"] = "file_image.ico", ["TIFImage.Document"] = "file_image.ico", ["PhotoViewer.FileAssoc.Tiff"] = "file_image.ico",
            ["dbfile"] = "file_config.ico", ["pnffile"] = "file_config.ico", ["CSSfile"] = "file_config.ico", ["xmlfile"] = "file_config.ico", ["comfile"] = "application.ico", ["Windows.VhdFile"] = "drive.ico", ["Windows.IsoFile"] = "drive_disc.ico",
            ["LibraryFolder"] = "documents.ico", ["SearchFolder"] = "search.ico", ["accountpicturefile"] = "user.ico", ["Unknown"] = "file.ico",
        };

        public const string Computer = "{20D04FE0-3AEA-1069-A2D8-08002B30309D}", UserFiles = "{59031A47-3F72-44A7-89C5-5595FE6B30EE}",
            Network = "{F02C1A0D-BE21-4350-88B0-7367FC96EF3C}", Recycle = "{645FF040-5081-101B-9F08-00AA002F954E}",
            ControlPanel = "{5399E694-6CE5-4D6C-8FCE-1D8870FDCBA0}";

        public static List<RegChange> Build(Settings s, ProductPaths p, IEnumerable<DriveSlot> drives)
        {
            var list = new List<RegChange>();
            void Add(string comp, string path, string name, RegValue v, bool restart = false) =>
                list.Add(new RegChange { Component = comp, Path = path, Name = name, Value = v, NeedsExplorerRestart = restart });
            RegValue D(uint v) => RegValue.Dword(v);
            RegValue OnOff(string c) => D(c == Choice.On ? 1u : 0u);

            // --- Colours -------------------------------------------------------------------------------------------
            const string C = "Colors";
            var accent = Tint.Parse(s.AccentHex);
            Add(C, Personalize, "AppsUseLightTheme", D(s.DarkApps ? 0u : 1u));
            Add(C, Personalize, "EnableTransparency", D(s.Transparency ? 1u : 0u));
            if (s.TaskbarTone != Choice.Keep)
            {
                // Windows only paints the accent on the taskbar when the *system* mode is dark. Dark system + light apps
                // is what the Settings app calls "Custom", and gives the coloured glass taskbar with white text.
                Add(C, Personalize, "SystemUsesLightTheme", D(s.TaskbarTone == Choice.BarLight ? 1u : 0u));
                Add(C, Personalize, "ColorPrevalence", D(s.TaskbarTone == Choice.BarAccent ? 1u : 0u));
            }
            Add(C, Dwm, "AccentColor", D(accent.Abgr()));
            Add(C, Dwm, "ColorizationColor", D(accent.Argb(0xC4)));
            Add(C, Dwm, "ColorizationAfterglow", D(accent.Argb(0xC4)));
            Add(C, Dwm, "ColorPrevalence", D(s.FrameStyle == Choice.FrameTint ? 1u : 0u));
            Add(C, Accent, "AccentColorMenu", D(accent.Abgr()));
            Add(C, Accent, "StartColorMenu", D(accent.Mix(Tint.Black, .22).Abgr()));
            Add(C, Accent, "AccentPalette", RegValue.Binary(accent.WindowsPalette()));
            Add(C, @"Control Panel\Desktop", "AutoColorization", D(0));
            if (s.SelectionColors)
            {
                var hi = accent.DarkenForWhiteText(4.5);
                Add(C, @"Control Panel\Colors", "Hilight", RegValue.Sz(hi.RgbText));
                Add(C, @"Control Panel\Colors", "HotTrackingColor", RegValue.Sz(hi.RgbText));
                Add(C, @"Control Panel\Colors", "HilightText", RegValue.Sz("255 255 255"));
                Add(C, Advanced, "ListviewAlphaSelect", D(1));
                Add(C, Advanced, "ListviewShadow", D(1));
            }

            // --- Cursors -------------------------------------------------------------------------------------------
            if (s.Cursors)
            {
                foreach (var c in CursorFiles)
                    Add("Cursors", @"Control Panel\Cursors", c.Key, RegValue.ExpandSz(System.IO.Path.Combine(p.Cursors, c.Value)));
                Add("Cursors", @"Control Panel\Cursors", "", RegValue.Sz("Frutiger Aero"));
                Add("Cursors", @"Control Panel\Cursors", "Scheme Source", D(1));
            }

            // --- Sounds --------------------------------------------------------------------------------------------
            if (s.Sounds)
            {
                foreach (var e in SoundFiles)
                    Add("Sounds", @"AppEvents\Schemes\Apps\" + e.Key + @"\.Current", "", RegValue.ExpandSz(System.IO.Path.Combine(p.Sounds, e.Value)));
                foreach (var e in SoundFiles)
                    Add("Sounds", @"AppEvents\Schemes\Apps\" + e.Key + "\\" + SchemeName, "", RegValue.ExpandSz(System.IO.Path.Combine(p.Sounds, e.Value)));
                Add("Sounds", @"AppEvents\Schemes\Names\" + SchemeName, "", RegValue.Sz("Frutiger Aero"));
                Add("Sounds", @"AppEvents\Schemes", "", RegValue.Sz(SchemeName));
            }

            // --- Icons ---------------------------------------------------------------------------------------------
            string Ico(string f) => System.IO.Path.Combine(p.Icons, f) + ",0";
            if (s.SystemIcons)
            {
                Add("Icons", ShellClsid + Computer + @"\DefaultIcon", "", RegValue.ExpandSz(Ico("computer.ico")));
                Add("Icons", ShellClsid + UserFiles + @"\DefaultIcon", "", RegValue.ExpandSz(Ico("user_folder.ico")));
                Add("Icons", ShellClsid + Network + @"\DefaultIcon", "", RegValue.ExpandSz(Ico("network.ico")));
                Add("Icons", ShellClsid + ControlPanel + @"\DefaultIcon", "", RegValue.ExpandSz(Ico("control_panel.ico")));
                // Windows copies "full" or "empty" into the default value as the bin changes, so that value is backed up as well.
                Add("Icons", ShellClsid + Recycle + @"\DefaultIcon", "", RegValue.ExpandSz(Ico("recycle_empty.ico")));
                Add("Icons", ShellClsid + Recycle + @"\DefaultIcon", "full", RegValue.ExpandSz(Ico("recycle_full.ico")));
                Add("Icons", ShellClsid + Recycle + @"\DefaultIcon", "empty", RegValue.ExpandSz(Ico("recycle_empty.ico")));
            }
            // Ordinary folders keep the Windows icon: build 26300 ignores Folder\DefaultIcon, Directory\DefaultIcon and
            // Explorer\Shell Icons under HKCU, so there is no per-user way to change it and no switch that pretends to.
            // Documents, Downloads and the like also ignore an icon set in their desktop.ini, so they are left alone too.
            if (s.DriveIcons)
                foreach (var d in drives)
                    Add("Icons", @"Software\Classes\Applications\Explorer.exe\Drives\" + d.Letter + @"\DefaultIcon", "", RegValue.ExpandSz(Ico(d.IconFile)));
            if (s.FileTypeIcons)
                foreach (var t in FileTypes)
                    Add("Icons", @"Software\Classes\" + t.Key + @"\DefaultIcon", "", RegValue.ExpandSz(Ico(t.Value)));
            if (s.ShowDesktopIcons)
                foreach (var id in new[] { Computer, UserFiles, Recycle })
                    Add("Icons", @"Software\Microsoft\Windows\CurrentVersion\Explorer\HideDesktopIcons\NewStartPanel", id, D(0));

            // --- Taskbar -------------------------------------------------------------------------------------------
            uint Glom(string v) => v == Choice.Always ? 0u : v == Choice.WhenFull ? 1u : 2u;
            if (s.TaskbarAlign != Choice.Keep) Add("Taskbar", Advanced, "TaskbarAl", D(s.TaskbarAlign == Choice.Left ? 0u : 1u));
            if (s.TaskbarCombine != Choice.Keep)
            {
                Add("Taskbar", Advanced, "TaskbarGlomLevel", D(Glom(s.TaskbarCombine)));
                Add("Taskbar", Advanced, "MMTaskbarGlomLevel", D(Glom(s.TaskbarCombine)));
            }
            if (s.TaskbarSmallIcons != Choice.Keep)
                Add("Taskbar", Advanced, "IconSizePreference", D(s.TaskbarSmallIcons == Choice.Always ? 0u : s.TaskbarSmallIcons == Choice.Never ? 1u : 2u));
            if (s.TaskViewButton != Choice.Keep) Add("Taskbar", Advanced, "ShowTaskViewButton", OnOff(s.TaskViewButton));

            // --- File Explorer -------------------------------------------------------------------------------------
            if (s.ClassicContextMenu) Add("Explorer", ClassicMenu, "", RegValue.Sz(""), restart: true);
            if (s.DesktopMenu)
            {
                // The two entries of Windows are hidden for this user with the value that Windows has for it, and two plain commands take their place.
                const string desk = @"Software\Classes\DesktopBackground\Shell\"; foreach (var own in new[] { "Personalize", "Display" }) Add("Explorer", desk + own, "LegacyDisable", RegValue.Sz(""));
                void Entry(string verb, string text, string icon, string page) { Add("Explorer", desk + verb, "", RegValue.Sz(text)); Add("Explorer", desk + verb, "Icon", RegValue.Sz(System.IO.Path.Combine(p.Icons, icon))); Add("Explorer", desk + verb, "Position", RegValue.Sz("Bottom")); Add("Explorer", desk + verb + @"\command", "", RegValue.Sz("\"" + p.AppExe + "\" /page " + page)); }
                Entry("FrutigerAero.1Display", "Display settings", "desktop.ico", "Display"); Entry("FrutigerAero.2Personalise", "Personalise", "personalise.ico", "Home");
            }
            if (s.CompactView != Choice.Keep) Add("Explorer", Advanced, "UseCompactMode", OnOff(s.CompactView));
            if (s.ShowAllFolders != Choice.Keep) Add("Explorer", Advanced, "NavPaneShowAllFolders", OnOff(s.ShowAllFolders));
            if (s.OpenToThisPC != Choice.Keep) Add("Explorer", Advanced, "LaunchTo", D(s.OpenToThisPC == Choice.On ? 1u : 2u));

            if (s.AeroShake != Choice.Keep) Add("Explorer", Advanced, "DisallowShaking", D(s.AeroShake == Choice.On ? 0u : 1u));
            if (s.AeroExplorer)
            {
                // The same per-user entries other file managers use: a verb of our own becomes the default one for folders. "Open" of Windows stays in place.
                var exe = "\"" + System.IO.Path.Combine(p.Install, "AeroExplorer.exe") + "\"";
                void Folders(string cls, string arg)
                {
                    var shell = @"Software\Classes\" + cls + @"\shell"; Add("Explorer", shell, "", RegValue.Sz(OpenVerb)); Add("Explorer", shell + "\\" + OpenVerb, "", RegValue.Sz("Open in Aero Explorer"));
                    Add("Explorer", shell + "\\" + OpenVerb, "Icon", RegValue.Sz(System.IO.Path.Combine(p.Icons, "folder.ico"))); Add("Explorer", shell + "\\" + OpenVerb + @"\command", "", RegValue.Sz(exe + " \"" + arg + "\""));
                }
                Folders("Directory", "%V."); Folders("Drive", "%V."); foreach (var id in new[] { Computer, UserFiles, Network, Recycle }) Folders(@"CLSID\" + id, "::" + id);
                const string winE = @"Software\Classes\CLSID\{52205fd8-5dfb-447d-801a-d0b52f2e83e1}\shell\opennewwindow\command"; Add("Explorer", winE, "", RegValue.Sz(exe)); Add("Explorer", winE, "DelegateExecute", RegValue.Sz(""));
            }
            if (s.SearchInExplorer)
            {
                var exe = System.IO.Path.Combine(p.Install, "AeroSearch.exe");
                foreach (var where in new[] { @"Directory\shell", @"Directory\Background\shell", @"Drive\shell" })
                {
                    var key = @"Software\Classes\" + where + @"\FrutigerAero.Search";
                    Add("Explorer", key, "", RegValue.Sz("Search here with Aero Search"));
                    Add("Explorer", key, "Icon", RegValue.Sz(System.IO.Path.Combine(p.Icons, "search.ico")));
                    Add("Explorer", key + @"\command", "", RegValue.Sz("\"" + exe + "\" /in \"%V.\"")); // the dot keeps "C:\" from escaping the closing quote
                }
            }

            // --- Classic console windows ---------------------------------------------------------------------------
            if (s.GlassTerminal)
            {
                Add("Console", "Console", "WindowAlpha", D(s.Transparency ? (uint)Math.Round(242 - s.GlassIntensity * .4) : 255u));
                Add("Console", "Console", "ColorTable00", D(new Tint(4, 22, 34).Mix(accent, .10).ColorRef)); // the background most programs use
            }

            // --- Screen saver --------------------------------------------------------------------------------------
            if (s.Screensaver)
            {
                Add("Screensaver", @"Control Panel\Desktop", "SCRNSAVE.EXE", RegValue.Sz(p.Screensaver));
                Add("Screensaver", @"Control Panel\Desktop", "ScreenSaveActive", RegValue.Sz("1"));
                Add("Screensaver", @"Control Panel\Desktop", "ScreenSaveTimeOut", RegValue.Sz((s.ScreensaverMinutes * 60).ToString()));
            }

            // --- Persistence ---------------------------------------------------------------------------------------
            if (s.NeedsAgent) Add("Agent", Run, RunValue, RegValue.Sz("\"" + p.AgentExe + "\""));
            return list;
        }
    }

    public sealed class DriveSlot
    {
        public string Letter, IconFile;
        public static List<DriveSlot> Detect()
        {
            var sys = (Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "C")[0];
            var r = new List<DriveSlot>();
            foreach (var d in DriveInfo.GetDrives())
            {
                string f;
                switch (d.DriveType)
                {
                    case DriveType.Fixed: f = d.Name[0] == sys ? "drive_system.ico" : "drive.ico"; break;
                    case DriveType.Removable: f = "drive_usb.ico"; break;
                    case DriveType.CDRom: f = "drive_disc.ico"; break;
                    case DriveType.Network: f = "drive_network.ico"; break;
                    default: continue;
                }
                r.Add(new DriveSlot { Letter = d.Name.Substring(0, 1), IconFile = f });
            }
            return r;
        }
    }
}
