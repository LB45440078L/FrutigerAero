using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using FrutigerAero.Ui;

namespace FrutigerAero.StoreApp
{
    /// <summary>
    /// The package manager of Windows does all the work: it finds, checks (SHA-256) and installs. This class only starts it. The checks are never switched off,
    /// and nothing is installed, updated or removed unless the user has just confirmed exactly that.
    /// </summary>
    static class Winget
    {
        static readonly Regex Sound = new Regex(@"^[A-Za-z0-9][A-Za-z0-9._+\-]{1,127}$"); public static bool ValidId(string id) => id != null && Sound.IsMatch(id);
        static string Exe { get { var t = AeroApp.Quiet ? Environment.GetEnvironmentVariable("FRUTIGER_AERO_WINGET") : null; return !string.IsNullOrEmpty(t) ? t : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe"); } } // interface tests use a stand-in that installs nothing
        public sealed class Result { public int Code; public string Text; }
        static string Quote(string s) { var c = new string(s.Where(x => x != '"' && x != '\\' && !char.IsControl(x)).ToArray()).Trim().TrimStart('-'); return "\"" + c + "\""; }

        static Task<Result> Run(string args, Action<string> line = null) => Task.Run(() =>
        {
            var b = new StringBuilder(); try
            {
                using (var p = Process.Start(new ProcessStartInfo(Exe, args + " --disable-interactivity") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = new UTF8Encoding(false) })) { var c = new char[2048]; var now = new StringBuilder(); int n; while ((n = p.StandardOutput.Read(c, 0, c.Length)) > 0) { b.Append(c, 0, n); if (line == null) continue; for (int i = 0; i < n; i++) if (c[i] == '\r' || c[i] == '\n') { if (now.Length > 0) line(now.ToString()); now.Clear(); } else now.Append(c[i]); } p.WaitForExit(); return new Result { Code = p.ExitCode, Text = b.ToString() }; }
            }
            catch (Win32Exception e) { return new Result { Code = -1, Text = "The package manager of Windows (winget) could not be started: " + e.Message + " It is part of the app “App Installer”." }; }
        });
        public static async Task<List<WingetTable.Row>> Search(string what) => WingetTable.Parse((await Run("search --source winget --count 60 --query " + Quote(what))).Text).Where(r => ValidId(r.Id)).ToList();
        public static async Task<List<WingetTable.Row>> Installed() => WingetTable.Parse((await Run("list")).Text);
        public static async Task<List<WingetTable.Row>> Updates() => WingetTable.Parse((await Run("upgrade --source winget")).Text, true).Where(r => ValidId(r.Id)).ToList();
        public static async Task<List<KeyValuePair<string, string>>> Show(string id) => ValidId(id) ? WingetTable.Details((await Run("show --exact --source winget --id " + id)).Text) : new List<KeyValuePair<string, string>>();
        static readonly Regex Percent = new Regex(@"(\d{1,3})\s?%"), Amount = new Regex(@"([\d.,]+)\s*([KMG]?B)\s*/\s*([\d.,]+)\s*([KMG]?B)");
        /// <summary>What a progress line says, from 0 to 1, or null.</summary>
        public static double? Progress(string l) { var m = Percent.Match(l); if (m.Success) return Math.Min(1, int.Parse(m.Groups[1].Value) / 100.0); m = Amount.Match(l); if (!m.Success) return null; double V(int i) { double.TryParse(m.Groups[i].Value.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v); var u = m.Groups[i + 1].Value; return v * (u == "GB" ? 1 << 30 : u == "MB" ? 1 << 20 : u == "KB" ? 1024 : 1); } double all = V(3); return all > 0 ? Math.Min(1, V(1) / all) : (double?)null; }
        /// <param name="verb">install, upgrade or uninstall; the user has agreed to this one package.</param>
        public static Task<Result> Change(string verb, string id, Action<double?, string> progress) { if (!ValidId(id)) throw new ArgumentException("Not a package name.", nameof(id)); return Run(verb + " --exact --id " + id + (verb == "uninstall" ? "" : " --source winget --accept-package-agreements"), l => { var p = Progress(l); var t = l.Trim(); progress(p, p == null && t.Length > 3 && t.Any(char.IsLetter) ? t : null); }); }
        /// <summary>The last sentence winget wrote is the one that explains what went wrong.</summary>
        public static string Reason(Result r) { var l = r.Text.Replace('\r', '\n').Split('\n').Select(x => x.Trim()).LastOrDefault(x => x.Length > 12 && x.Count(char.IsLetter) > x.Length / 2); return (l ?? "Windows gave no reason.") + " (0x" + r.Code.ToString("X8") + ")"; }
    }

    static class Catalogue
    {
        public sealed class App { public string Id, Name, Text, Icon; } public sealed class Shelf { public string Name, Icon, Text; public App[] Apps; }
        static App A(string id, string name, string text, string icon = null) => new App { Id = id, Name = name, Text = text, Icon = icon };
        public static readonly Shelf[] Shelves =
        {
            new Shelf { Name = "Internet", Icon = "network", Text = "Browsers, mail and messages", Apps = new[] { A("Mozilla.Firefox", "Firefox", "An independent browser with strong protection against tracking", "firefox"), A("Vivaldi.Vivaldi", "Vivaldi", "A browser with countless settings", "vivaldi"), A("Google.Chrome", "Google Chrome", "The browser by Google", "chrome"), A("Brave.Brave", "Brave", "A browser that blocks advertisements", "brave"), A("Opera.Opera", "Opera", "A browser with a sidebar for messengers", "opera"), A("Mozilla.Thunderbird", "Thunderbird", "Mail, calendar and contacts"), A("Telegram.TelegramDesktop", "Telegram", "Messages on every device", "telegram"), A("OpenWhisperSystems.Signal", "Signal", "Private messages and calls", "signal"), A("Discord.Discord", "Discord", "Voice, video and text for groups", "discord"), A("SlackTechnologies.Slack", "Slack", "Messages for teams", "slack"), A("Zoom.Zoom", "Zoom", "Video meetings", "zoom"), A("qBittorrent.qBittorrent", "qBittorrent", "A free BitTorrent client", "qbittorrent"), A("Dropbox.Dropbox", "Dropbox", "Your files on every computer", "dropbox") } },
            new Shelf { Name = "Music and video", Icon = "music", Text = "Play, record and edit", Apps = new[] { A("VideoLAN.VLC", "VLC media player", "Plays nearly everything", "vlc"), A("Spotify.Spotify", "Spotify", "Music from the internet", "spotify"), A("clsid2.mpc-hc", "Media Player Classic", "The small player of the period, still cared for"), A("PeterPawlowski.foobar2000", "foobar2000", "A light player for music collections"), A("AIMP.AIMP", "AIMP", "A music player with skins"), A("OBSProject.OBSStudio", "OBS Studio", "Records and broadcasts the screen", "obs"), A("Audacity.Audacity", "Audacity", "Records and edits sound", "audacity"), A("HandBrake.HandBrake", "HandBrake", "Converts video files") } },
            new Shelf { Name = "Pictures and design", Icon = "pictures", Text = "Photos, drawings and models", Apps = new[] { A("dotPDN.PaintDotNet", "Paint.NET", "A friendly picture editor with layers"), A("GIMP.GIMP.3", "GIMP", "A complete picture editor", "gimp"), A("Inkscape.Inkscape", "Inkscape", "Vector drawings", "inkscape"), A("KDE.Krita", "Krita", "Painting for artists"), A("BlenderFoundation.Blender", "Blender", "3D models, films and effects", "blender"), A("darktable.darktable", "darktable", "Develops raw photos"), A("IrfanSkiljan.IrfanView", "IrfanView", "A tiny and very quick picture viewer") } },
            new Shelf { Name = "Office and study", Icon = "documents", Text = "Write, calculate, read and learn", Apps = new[] { A("TheDocumentFoundation.LibreOffice", "LibreOffice", "Text, tables and presentations, free of charge", "libreoffice"), A("Notion.Notion", "Notion", "Notes and plans for teams", "notion"), A("Obsidian.Obsidian", "Obsidian", "Notes in plain files, linked with each other", "obsidian"), A("DigitalScholar.Zotero", "Zotero", "Collects and cites sources", "zotero"), A("Anki.Anki", "Anki", "Flash cards that you remember", "anki"), A("Adobe.Acrobat.Reader.64-bit", "Adobe Acrobat Reader", "Reads PDF documents", "acrobat"), A("SumatraPDF.SumatraPDF", "Sumatra PDF", "A small and quick reader for PDF and e-books") } },
            new Shelf { Name = "Tools", Icon = "control_panel", Text = "Helpers for the computer", Apps = new[] { A("7zip.7zip", "7-Zip", "Packs and unpacks archives", "sevenzip"), A("voidtools.Everything", "Everything", "Finds files by name at once"), A("Microsoft.PowerToys", "PowerToys", "Extras for Windows by Microsoft"), A("REALiX.HWiNFO", "HWiNFO", "Everything about your hardware", "hwinfo"), A("CrystalDewWorld.CrystalDiskInfo", "CrystalDiskInfo", "The health of your drives"), A("WinDirStat.WinDirStat", "WinDirStat", "Shows what fills the disk") } },
            new Shelf { Name = "Programming", Icon = "file_script", Text = "Editors, languages and tools", Apps = new[] { A("Microsoft.VisualStudioCode", "Visual Studio Code", "A code editor with many extensions", "vscode"), A("Notepad++.Notepad++", "Notepad++", "A classic editor for text and code"), A("Git.Git", "Git", "Keeps every version of your work", "git"), A("GitHub.GitHubDesktop", "GitHub Desktop", "GitHub without a command line", "github"), A("Python.Python.3.14", "Python 3.14", "A language that is easy to begin with", "python"), A("OpenJS.NodeJS.LTS", "Node.js", "JavaScript outside the browser"), A("JetBrains.PyCharm.Community", "PyCharm Community", "A workshop for Python", "jetbrains"), A("Docker.DockerDesktop", "Docker Desktop", "Programs in containers", "docker"), A("ArduinoSA.IDE.stable", "Arduino IDE", "Programs for small boards", "arduino") } },
            new Shelf { Name = "Games", Icon = @"Apps\gamebar", Text = "Shops and launchers", Apps = new[] { A("Valve.Steam", "Steam", "The large shop for games", "steam"), A("EpicGames.EpicGamesLauncher", "Epic Games", "A shop with a free game every week", "epic"), A("GOG.Galaxy", "GOG Galaxy", "Classic and new games without copy protection"), A("PrismLauncher.PrismLauncher", "Prism Launcher", "Several Minecraft worlds side by side", "prism") } },
        };
        public static readonly string[] Spotlight = { "VideoLAN.VLC", "Mozilla.Firefox", "dotPDN.PaintDotNet", "7zip.7zip", "TheDocumentFoundation.LibreOffice", "BlenderFoundation.Blender" };
        public static App Find(string id) => Shelves.SelectMany(s => s.Apps).FirstOrDefault(a => a.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
    }
}
