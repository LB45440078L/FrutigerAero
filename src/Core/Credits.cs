using System.Collections.Generic;
using System.Linq;

namespace FrutigerAero
{
    /// <summary>
    /// Whose mark gave the idea for an icon. Every icon was drawn for this project by tools/AssetForge; none is a copy. The marks belong to the owners named here.
    /// TRADEMARKS.md holds the same list, and a test keeps both complete.
    /// </summary>
    public sealed class Credit
    {
        public string Program, Owner; public string[] Icons;
        static Credit C(string program, string owner, params string[] icons) => new Credit { Program = program, Owner = owner, Icons = icons };
        public static readonly Credit[] All = new[]
        {
            C("Acrobat, After Effects, Creative Cloud, Illustrator, InDesign, Lightroom, Photoshop, Premiere", "Adobe Inc.", "acrobat", "aftereffects", "creativecloud", "illustrator", "indesign", "lightroom", "photoshop", "premiere"),
            C("Anki", "Ankitects Pty Ltd", "anki"), C("Arduino", "Arduino", "arduino"), C("Audacity", "Muse Group", "audacity"), C("AutoCAD, Autodesk Access, Inventor", "Autodesk, Inc.", "autocad", "autodesk", "inventor"),
            C("Blender", "Blender Foundation", "blender"), C("Brave", "Brave Software, Inc.", "brave"), C("ChatGPT", "OpenAI", "chatgpt"), C("Chrome", "Google LLC", "chrome"), C("Claude", "Anthropic, PBC", "claude"), C("Creo", "PTC Inc.", "creo"),
            C("Discord", "Discord Inc.", "discord"), C("Docker", "Docker, Inc.", "docker"), C("Dropbox", "Dropbox, Inc.", "dropbox"), C("Epic Games", "Epic Games, Inc.", "epic"), C("Firefox", "Mozilla Foundation", "firefox"), C("GIMP", "The GIMP team", "gimp"),
            C("Git", "Software Freedom Conservancy; logo by Jason Long, CC BY 3.0", "git"), C("GitHub", "GitHub, Inc.", "github"), C("HWiNFO", "REALiX s.r.o.", "hwinfo"), C("iCloud", "Apple Inc.", "icloud"), C("Inkscape", "The Inkscape project", "inkscape"), C("JetBrains", "JetBrains s.r.o.", "jetbrains"),
            C("MATLAB", "The MathWorks, Inc.", "matlab"), C("Messenger, WhatsApp", "Meta Platforms, Inc.", "messenger", "whatsapp"), C("Notion", "Notion Labs, Inc.", "notion"), C("OBS Studio", "OBS Project", "obs"), C("Obsidian", "Dynalist Inc.", "obsidian"), C("Opera", "Opera Norway AS", "opera"),
            C("Prism Launcher", "The Prism Launcher project", "prism"), C("Python", "Python Software Foundation", "python"), C("qBittorrent", "The qBittorrent project", "qbittorrent"), C("RustDesk", "RustDesk", "rustdesk"), C("7-Zip", "Igor Pavlov", "sevenzip"), C("Signal", "Signal Technology Foundation", "signal"),
            C("Slack", "Slack Technologies, LLC", "slack"), C("SolidWorks", "Dassault Syst\u00E8mes", "solidworks"), C("Spotify", "Spotify AB", "spotify"), C("Steam", "Valve Corporation", "steam"), C("Telegram", "Telegram", "telegram"), C("Vivaldi", "Vivaldi Technologies AS", "vivaldi"),
            C("VLC media player", "VideoLAN", "vlc"), C("Zoom", "Zoom Communications, Inc.", "zoom"), C("Zotero", "Corporation for Digital Scholarship", "zotero"),
        }.OrderBy(c => c.Program, System.StringComparer.OrdinalIgnoreCase).ToArray();
        /// <summary>These show the kind of program or thing (a globe, a sheet with cells) and follow no logo.</summary>
        public static readonly HashSet<string> Own = new HashSet<string>("access browser calculator calendar camera clock copilot edge excel feedback folder gamebar libreoffice mail mediaplayer mixedreality mixer notepad onedrive onenote paint phonelink photos powerpoint publisher quickassist recorder settings skype snip start stickynotes store taskmanager teams terminal tips visio visualstudio vscode weather word xbox".Split(' '));
    }
}
