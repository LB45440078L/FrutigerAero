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
            C("Acrobat, After Effects, Animate, Audition, Bridge, Creative Cloud, Illustrator, InDesign, Lightroom, Media Encoder, Photoshop, Premiere, Substance 3D", "Adobe Inc.", "animate", "audition", "bridge", "mediaencoder", "substance", "acrobat", "aftereffects", "creativecloud", "illustrator", "indesign", "lightroom", "photoshop", "premiere"),
            C("Anki", "Ankitects Pty Ltd", "anki"), C("Arduino", "Arduino", "arduino"), C("Audacity", "Muse Group", "audacity"), C("3ds Max, AutoCAD, Autodesk Access, Fusion, Inventor, Maya, Revit", "Autodesk, Inc.", "max3ds", "fusion", "maya", "revit", "autocad", "autodesk", "inventor"),
            C("Blender", "Blender Foundation", "blender"), C("Brave", "Brave Software, Inc.", "brave"), C("ChatGPT", "OpenAI", "chatgpt"), C("Android Studio, Chrome, Google Drive", "Google LLC", "androidstudio", "chrome", "googledrive"), C("Claude", "Anthropic, PBC", "claude"), C("Creo", "PTC Inc.", "creo"),
            C("Discord", "Discord Inc.", "discord"), C("Docker", "Docker, Inc.", "docker"), C("Dropbox", "Dropbox, Inc.", "dropbox"), C("Epic Games, Unreal Engine", "Epic Games, Inc.", "epic", "unreal"), C("Firefox, Thunderbird", "Mozilla Foundation", "firefox", "thunderbird"), C("GIMP", "The GIMP team", "gimp"),
            C("Git", "Software Freedom Conservancy; logo by Jason Long, CC BY 3.0", "git"), C("GitHub", "GitHub, Inc.", "github"), C("HWiNFO", "REALiX s.r.o.", "hwinfo"), C("iCloud, iTunes", "Apple Inc.", "icloud", "itunes"), C("Inkscape", "The Inkscape project", "inkscape"), C("JetBrains, PyCharm", "JetBrains s.r.o.", "jetbrains", "pycharm"),
            C("MATLAB", "The MathWorks, Inc.", "matlab"), C("Messenger, WhatsApp", "Meta Platforms, Inc.", "messenger", "whatsapp"), C("Notion", "Notion Labs, Inc.", "notion"), C("OBS Studio", "OBS Project", "obs"), C("Obsidian", "Dynalist Inc.", "obsidian"), C("Opera", "Opera Norway AS", "opera"),
            C("Prism Launcher", "The Prism Launcher project", "prism"), C("Python", "Python Software Foundation", "python"), C("qBittorrent", "The qBittorrent project", "qbittorrent"), C("RustDesk", "RustDesk", "rustdesk"), C("7-Zip", "Igor Pavlov", "sevenzip"), C("Signal", "Signal Technology Foundation", "signal"),
            C("Slack", "Slack Technologies, LLC", "slack"), C("CATIA, SolidWorks", "Dassault Syst\u00E8mes", "catia", "solidworks"), C("Spotify", "Spotify AB", "spotify"), C("Steam", "Valve Corporation", "steam"), C("Telegram", "Telegram", "telegram"), C("Vivaldi", "Vivaldi Technologies AS", "vivaldi"),
            C("VLC media player", "VideoLAN", "vlc"), C("Zoom", "Zoom Communications, Inc.", "zoom"), C("Zotero", "Corporation for Digital Scholarship", "zotero"),
            C("Ableton Live", "Ableton AG", "ableton"), C("Affinity", "Serif (Europe) Ltd and Canva", "affinity"), C("Altium Designer", "Altium LLC", "altium"), C("Ansys", "ANSYS, Inc.", "ansys"), C("AnyDesk", "AnyDesk Software GmbH", "anydesk"),
            C("Bambu Studio", "Bambu Lab", "bambu"), C("Battle.net", "Blizzard Entertainment, Inc.", "battlenet"), C("calibre", "Kovid Goyal", "calibre"), C("CapCut", "ByteDance", "capcut"), C("Cinema 4D, ZBrush", "Maxon Computer GmbH", "cinema4d", "zbrush"),
            C("Clip Studio Paint", "CELSYS, Inc.", "clipstudio"), C("CorelDRAW", "Corel Corporation", "coreldraw"), C("Cura", "UltiMaker", "cura"), C("CurseForge", "Overwolf Ltd.", "curseforge"), C("Cursor", "Anysphere, Inc.", "cursor"),
            C("DaVinci Resolve", "Blackmagic Design", "davinci"), C("DBeaver", "DBeaver Corp", "dbeaver"), C("EA app", "Electronic Arts Inc.", "ea"), C("Eclipse", "Eclipse Foundation", "eclipse"), C("Evernote", "Evernote Corporation", "evernote"),
            C("Everything", "voidtools", "everything"), C("Figma", "Figma, Inc.", "figma"), C("FileZilla", "Tim Kosse", "filezilla"), C("FL Studio", "Image-Line", "flstudio"), C("Foxit PDF", "Foxit Software Inc.", "foxit"),
            C("FreeCAD", "The FreeCAD project", "freecad"), C("Godot", "Godot Engine; logo by Andrea Calabr\u00F3, CC BY 4.0", "godot"), C("GOG Galaxy", "GOG sp. z o.o.", "gog"), C("KiCad", "The KiCad project", "kicad"), C("Kindle", "Amazon.com, Inc.", "kindle"),
            C("Krita", "Krita Foundation", "krita"), C("LabVIEW", "National Instruments Corp.", "labview"), C("Logitech G HUB", "Logitech", "ghub"), C("Minecraft", "Mojang AB, a Microsoft company", "minecraft"), C("MSI Afterburner", "Micro-Star International", "afterburner"),
            C("Notepad++", "Don Ho", "notepadpp"), C("NVIDIA app", "NVIDIA Corporation", "nvidia"), C("NX", "Siemens AG", "nx"), C("Ollama", "Ollama Inc.", "ollama"), C("ONLYOFFICE", "Ascensio System SIA", "onlyoffice"),
            C("Paint.NET", "dotPDN LLC", "paintnet"), C("Playnite", "The Playnite project", "playnite"), C("Plex", "Plex, Inc.", "plex"), C("Postman", "Postman, Inc.", "postman"), C("PrusaSlicer", "Prusa Research a.s.", "prusaslicer"),
            C("PuTTY", "Simon Tatham", "putty"), C("QGIS", "QGIS.ORG", "qgis"), C("REAPER", "Cockos Incorporated", "reaper"), C("RetroArch", "The Libretro team", "retroarch"), C("Rhino", "Robert McNeel & Associates", "rhino"),
            C("Riot Client", "Riot Games, Inc.", "riot"), C("Roblox", "Roblox Corporation", "roblox"), C("ShareX", "The ShareX team", "sharex"), C("SketchUp", "Trimble Inc.", "sketchup"), C("Sublime Text", "Sublime HQ Pty Ltd", "sublime"),
            C("Sumatra PDF", "Krzysztof Kowalczyk", "sumatra"), C("TeamSpeak", "TeamSpeak Systems GmbH", "teamspeak"), C("TeamViewer", "TeamViewer SE", "teamviewer"), C("Todoist", "Doist Inc.", "todoist"), C("Tor Browser", "The Tor Project, Inc.", "tor"),
            C("Trello", "Atlassian", "trello"), C("Ubisoft Connect", "Ubisoft Entertainment", "ubisoft"), C("Unity", "Unity Technologies", "unity"), C("Viber", "Rakuten Viber", "viber"), C("Vim", "The Vim project", "vim"),
            C("VirtualBox", "Oracle", "virtualbox"), C("VMware", "Broadcom Inc.", "vmware"), C("Webex", "Cisco Systems, Inc.", "webex"), C("WinRAR", "win.rar GmbH", "winrar"), C("Wireshark", "Wireshark Foundation", "wireshark"),
        }.OrderBy(c => c.Program, System.StringComparer.OrdinalIgnoreCase).ToArray();
        /// <summary>These show the kind of program or thing (a globe, a sheet with cells) and follow no logo.</summary>
        public static readonly HashSet<string> Own = new HashSet<string>("access browser calculator calendar camera clock copilot edge excel feedback folder gamebar libreoffice mail mediaplayer mixedreality mixer notepad onedrive onenote paint phonelink photos powerbi powerpoint powertoys project publisher quickassist recorder settings skype snip start stickynotes store taskmanager teams terminal tips visio visualstudio vscode weather word xbox".Split(' '));
    }
}
