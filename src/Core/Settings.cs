using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;

namespace FrutigerAero
{
    public static class Choice
    {
        // Frame styles
        public const string FrameOff = "Off", FrameTint = "Tint", FrameGlass = "Glass", FrameMica = "Mica";
        // Taskbar tone
        public const string BarAccent = "AccentGlass", BarLight = "Light", BarDark = "Dark";
        // "Keep" always means: leave the user's own Windows setting alone
        public const string Keep = "Keep";
        public const string Left = "Left", Center = "Center";
        public const string Always = "Always", WhenFull = "WhenFull", Never = "Never";
        public const string CornerDefault = "Default", CornerRound = "Round", CornerSmall = "Small", CornerSquare = "Square";
        public const string AnimFull = "Full", AnimReduced = "Reduced", AnimOff = "Off";
        public const string On = "On", Off = "Off";
    }

    [DataContract]
    public sealed class Settings
    {
        [DataMember] public string Profile = "Frutiger Aero";
        // Appearance
        [DataMember] public bool DarkApps = false;
        [DataMember] public string Palette = "Aqua";
        [DataMember] public string AccentHex = "#1E9BD7";
        [DataMember] public bool Transparency = true;
        [DataMember] public string FrameStyle = Choice.FrameGlass;
        [DataMember] public int GlassIntensity = 60;
        [DataMember] public bool BorderGlow = true;
        [DataMember] public string Corners = Choice.CornerRound;
        [DataMember] public bool Shadows = true;
        [DataMember] public bool SelectionColors = true;
        /// <summary>Glass behind the tabs and toolbars of File Explorer, Notepad and other apps that use Mica.</summary>
        [DataMember] public bool AppGlass = true;
        [DataMember] public bool GlassTerminal = true;
        // Desktop
        [DataMember] public string Wallpaper = "Tropical Lagoon.jpg";
        [DataMember] public bool Slideshow = false;
        [DataMember] public int SlideshowMinutes = 30;
        [DataMember] public bool SlideshowShuffle = true;
        [DataMember] public bool Cursors = true;
        [DataMember] public bool SystemIcons = true;
        [DataMember] public bool AppIcons = true;
        /// <summary>One link on the desktop to the folder with all Aero programs.</summary>
        [DataMember] public bool DesktopLink = true;
        [DataMember] public bool ShowDesktopIcons = true;
        /// <summary>The picture behind the clock and the sign-in. The sign-in itself belongs to Windows.</summary>
        [DataMember] public bool LockScreen = true;
        [DataMember] public bool Screensaver = false;
        [DataMember] public int ScreensaverMinutes = 10;
        // Taskbar and Start
        [DataMember] public string TaskbarTone = Choice.BarAccent;
        [DataMember] public bool TaskbarSheen = true;
        /// <summary>The glass taskbar of this product, shown in place of the Windows one on the main display.</summary>
        [DataMember] public bool AeroTaskbar = true;
        /// <summary>Hidden icons, notifications, network, volume, battery, clock and language open in our own panels instead of those of Windows.</summary>
        [DataMember] public bool AeroPanels = true;
        /// <summary>Windows+A, N, X, I, S, W, E and the volume keys open what the Aero taskbar has for them, instead of the panels of Windows.</summary>
        [DataMember] public bool AeroKeys = true;
        /// <summary>The Windows key opens Aero Start instead of the Windows Start menu.</summary>
        [DataMember] public bool WindowsKey = true;
        [DataMember] public string TaskbarAlign = Choice.Keep;
        [DataMember] public string TaskbarCombine = Choice.Keep;
        [DataMember] public string TaskbarSmallIcons = Choice.Keep;
        [DataMember] public string TaskViewButton = Choice.Keep;
        [DataMember] public bool AeroStart = true;
        // Explorer
        /// <summary>Folders open in Aero Explorer instead of the File Explorer of Windows.</summary>
        [DataMember] public bool AeroExplorer = true;
        [DataMember] public bool DriveIcons = true;
        [DataMember] public bool FileTypeIcons = true;
        [DataMember] public bool ClassicContextMenu = false;
        /// <summary>"Personalise" and "Display settings" in the menu of the desktop open the Aero Control Panel instead of the Settings app.</summary>
        [DataMember] public bool DesktopMenu = true;
        [DataMember] public string CompactView = Choice.Keep;
        [DataMember] public string ShowAllFolders = Choice.Keep;
        [DataMember] public string OpenToThisPC = Choice.Keep;
        [DataMember] public string AeroShake = Choice.Keep;
        // Search
        [DataMember] public bool AeroSearch = true;
        [DataMember] public bool SearchInExplorer = false;
        [DataMember] public bool SearchFilesInStart = true;
        /// <summary>Empty means: the user's own folder and every other fixed drive.</summary>
        [DataMember] public List<string> SearchFolders = new List<string>();
        [DataMember] public List<string> SearchSkip = new List<string> { "AppData", "$Recycle.Bin", "System Volume Information", "node_modules", ".git" };
        // Gadgets and Flip 3D
        [DataMember] public bool Gadgets = false;
        [DataMember] public bool Sidebar = false;
        [DataMember] public bool AeroFlip = true;
        /// <summary>Aero Start and the Aero taskbar open the programs of the theme in place of Calculator, Notepad, Task Manager and other apps of Windows.</summary>
        [DataMember] public bool AeroPrograms = true;
        /// <summary>Names of programs (see StandIns) that shall open in their Windows version all the same.</summary>
        [DataMember] public List<string> WindowsPrograms = new List<string>();
        // Other programs
        /// <summary>Loads the Aero controls and icons into File Explorer and classic programs. Off until the user asks for it, because it runs inside those programs.</summary>
        [DataMember] public bool StylePrograms = false;
        /// <summary>Classic programs the user added to the built-in list.</summary>
        [DataMember] public List<string> StyledApps = new List<string>();
        /// <summary>Glass window frames drawn around apps that bring their own flat title bar, such as Discord.</summary>
        [DataMember] public bool AppFrames = false;
        /// <summary>Puts the Frutiger Aero theme in the folder of Vencord, for people who already use that modified Discord.</summary>
        [DataMember] public bool VencordTheme = false;
        [DataMember] public List<string> FramedApps = new List<string> { "Discord", "Slack", "Teams", "ms-teams", "Spotify", "WhatsApp", "Signal", "Telegram", "Obsidian", "Notion", "Code", "GitHubDesktop", "Claude", "ChatGPT", "steamwebhelper" };
        // System
        [DataMember] public bool Sounds = true;
        [DataMember] public string Animations = Choice.AnimFull;
        // Performance
        [DataMember] public bool BatteryFriendly = true;
        [DataMember] public List<string> ExcludedApps = new List<string>();

        [OnDeserializing]
        void Defaults(StreamingContext c)
        {
            // DataContract skips field initialisers, so members missing from an older file would become 0/null.
            var d = new Settings();
            foreach (var f in typeof(Settings).GetFields()) f.SetValue(this, f.GetValue(d)); Revision = 0;
        }
        /// <summary>4: up to version 1.3 every look turned the screen saver on. It is off now, and stays on only for those who turn it on from here.
        /// 5: the main look has the full classic menus, like the two older ones; until version 1.8 it left the short menus of Windows 11 in place.</summary>
        [DataMember] public int Revision = Now; const int Now = 5;
        [OnDeserialized]
        void Upgrade(StreamingContext c) { if (Revision < 4) Screensaver = false; if (Revision < 5 && Profile == Profiles.Frutiger) ClassicContextMenu = true; Revision = Now; }

        public Settings Clone() => Json.Read<Settings>(Json.Write(this));

        /// <summary>Clamps out-of-range or unknown values, so a hand-edited file cannot produce a broken configuration.</summary>
        public Settings Normalize()
        {
            GlassIntensity = Math.Max(0, Math.Min(100, GlassIntensity));
            SlideshowMinutes = Math.Max(1, Math.Min(1440, SlideshowMinutes));
            ScreensaverMinutes = Math.Max(1, Math.Min(240, ScreensaverMinutes));
            Profile = Profiles.Canonical(Profile);
            if (!Tint.TryParse(AccentHex, out _)) AccentHex = Tint.Palettes["Aqua"];
            FrameStyle = OneOf(FrameStyle, Choice.FrameGlass, Choice.FrameOff, Choice.FrameTint, Choice.FrameMica);
            TaskbarTone = OneOf(TaskbarTone, Choice.BarAccent, Choice.BarLight, Choice.BarDark, Choice.Keep);
            TaskbarAlign = OneOf(TaskbarAlign, Choice.Keep, Choice.Left, Choice.Center);
            TaskbarCombine = OneOf(TaskbarCombine, Choice.Keep, Choice.Always, Choice.WhenFull, Choice.Never);
            TaskbarSmallIcons = OneOf(TaskbarSmallIcons, Choice.Keep, Choice.Always, Choice.WhenFull, Choice.Never);
            Corners = OneOf(Corners, Choice.CornerDefault, Choice.CornerRound, Choice.CornerSmall, Choice.CornerSquare);
            Animations = OneOf(Animations, Choice.AnimFull, Choice.AnimReduced, Choice.AnimOff, Choice.Keep);
            TaskViewButton = OneOf(TaskViewButton, Choice.Keep, Choice.On, Choice.Off);
            CompactView = OneOf(CompactView, Choice.Keep, Choice.On, Choice.Off);
            ShowAllFolders = OneOf(ShowAllFolders, Choice.Keep, Choice.On, Choice.Off);
            OpenToThisPC = OneOf(OpenToThisPC, Choice.Keep, Choice.On, Choice.Off);
            AeroShake = OneOf(AeroShake, Choice.Keep, Choice.On, Choice.Off);
            if (ExcludedApps == null) ExcludedApps = new List<string>();
            if (WindowsPrograms == null) WindowsPrograms = new List<string>();
            if (StyledApps == null) StyledApps = new List<string>();
            if (FramedApps == null) FramedApps = new Settings().FramedApps;
            if (SearchFolders == null) SearchFolders = new List<string>();
            if (SearchSkip == null) SearchSkip = new Settings().SearchSkip;
            return this;
        }
        static string OneOf(string v, params string[] allowed) => allowed.Contains(v) ? v : allowed[0];

        public bool NeedsAgent => FrameStyle != Choice.FrameOff || BorderGlow || Corners != Choice.CornerDefault || TaskbarSheen || AeroTaskbar || AppIcons || AeroStart || AeroSearch || Gadgets || AeroFlip || StylePrograms || AppFrames;
    }

    public static class Profiles
    {
        public const string Classic = "Classic Glass", Deep = "Deep Glass", Frutiger = "Frutiger Aero", Modern = "Modern Aero", Custom = "Custom";
        public static readonly string[] Names = { Classic, Deep, Frutiger, Modern, Custom };

        /// <summary>Two looks had other names up to version 1.6. Saved settings, commands and installer options with those names keep working.</summary>
        public static string Canonical(string name) => "Classic Aero".Equals(name, StringComparison.OrdinalIgnoreCase) ? Classic : "Vista Glass".Equals(name, StringComparison.OrdinalIgnoreCase) ? Deep : name;

        public static string Describe(string name)
        {
            switch (name)
            {
                case Classic: return "The look of a desktop around 2009: sky-blue glass, left-aligned labelled taskbar, full classic menus.";
                case Deep: return "Deeper teal glass, stronger sheen and brighter highlights, under an aurora.";
                case Frutiger: return "The full blue-green, glossy, nature-inspired look. The primary design.";
                case Modern: return "A lighter touch: soft glass and new artwork, with the Windows 11 taskbar and layout untouched.";
                default: return "Your own combination of settings.";
            }
        }

        public static Settings Create(string name)
        {
            name = Canonical(name); var s = new Settings { Profile = name, SearchInExplorer = true, Gadgets = true };
            switch (name)
            {
                case Classic:
                    s.AeroShake = Choice.On; s.Palette = "Sky"; s.Wallpaper = "Clear Skies.jpg"; s.GlassIntensity = 65;
                    s.TaskbarAlign = Choice.Left; s.TaskbarCombine = Choice.WhenFull; s.TaskViewButton = Choice.Off;
                    s.ClassicContextMenu = true; s.CompactView = Choice.On; s.ShowAllFolders = Choice.Off; s.OpenToThisPC = Choice.On;
                    break;
                case Deep:
                    s.Palette = "Lagoon"; s.Sidebar = true; s.Wallpaper = "Aurora Bay.jpg"; s.GlassIntensity = 95;
                    s.TaskbarAlign = Choice.Left; s.TaskbarCombine = Choice.Never; s.TaskViewButton = Choice.Off;
                    s.ClassicContextMenu = true; s.CompactView = Choice.On; s.OpenToThisPC = Choice.On;
                    break;
                case Modern:
                    s.Palette = "Ocean"; s.Wallpaper = "Glass Garden.jpg"; s.GlassIntensity = 30;
                    s.TaskbarTone = Choice.BarLight; s.AeroExplorer = false; s.AeroPrograms = false; s.AeroStart = false; s.AeroTaskbar = false; s.WindowsKey = false; s.Gadgets = false; s.ShowDesktopIcons = false;
                    break;
                case Frutiger: s.ClassicContextMenu = true; break;
                case Custom: break;
                default: throw new ArgumentException("Unknown profile: " + name);
            }
            s.AccentHex = Tint.Palettes[s.Palette];
            return s;
        }
    }

    /// <summary>Colour tokens. The same palette feeds Windows, the agent and the settings application.</summary>
    public struct Tint
    {
        public byte R, G, B;
        public Tint(int r, int g, int b) { R = C(r); G = C(g); B = C(b); }
        static byte C(int v) => (byte)Math.Max(0, Math.Min(255, v));

        public static readonly Dictionary<string, string> Palettes = new Dictionary<string, string>
        {
            ["Sky"] = "#3A8EDB", ["Ocean"] = "#1667B0", ["Aqua"] = "#1E9BD7", ["Lagoon"] = "#0E8C97", ["Turquoise"] = "#12A5A0",
            ["Emerald"] = "#1D9A5B", ["Meadow"] = "#5FA022", ["Lavender"] = "#7F78C8", ["Sunlight"] = "#C98A10", ["Graphite"] = "#4C6070",
        };

        public static bool TryParse(string hex, out Tint t)
        {
            t = default;
            if (hex == null || hex.Length != 7 || hex[0] != '#') return false;
            if (!int.TryParse(hex.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out var v)) return false;
            t = new Tint(v >> 16 & 255, v >> 8 & 255, v & 255); return true;
        }
        public static Tint Parse(string hex) => TryParse(hex, out var t) ? t : throw new FormatException("Bad colour " + hex);
        public Tint Mix(Tint o, double k) => new Tint((int)Math.Round(R + (o.R - R) * k), (int)Math.Round(G + (o.G - G) * k), (int)Math.Round(B + (o.B - B) * k));
        public static readonly Tint White = new Tint(255, 255, 255), Black = new Tint(0, 0, 0);
        public uint Abgr(byte a = 255) => (uint)a << 24 | (uint)B << 16 | (uint)G << 8 | R;
        public uint Argb(byte a = 255) => (uint)a << 24 | (uint)R << 16 | (uint)G << 8 | B;
        public uint ColorRef => (uint)B << 16 | (uint)G << 8 | R;
        public string Hex => $"#{R:X2}{G:X2}{B:X2}";
        public string RgbText => $"{R} {G} {B}";

        static double Lin(byte c) { var s = c / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
        public double Luminance => 0.2126 * Lin(R) + 0.7152 * Lin(G) + 0.0722 * Lin(B);
        /// <summary>WCAG contrast ratio.</summary>
        public static double Contrast(Tint a, Tint b)
        {
            double x = a.Luminance, y = b.Luminance;
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }
        /// <summary>Darkens the colour just enough for white text to reach the requested contrast.</summary>
        public Tint DarkenForWhiteText(double ratio)
        {
            for (int i = 0; i <= 100; i += 2) { var c = Mix(Black, i / 100.0); if (Contrast(c, White) >= ratio) return c; }
            return Black;
        }

        /// <summary>Explorer\Accent\AccentPalette: light3, light2, light1, base, dark1, dark2, dark3, spare (RGBA each).</summary>
        public byte[] WindowsPalette()
        {
            var steps = new[] { Mix(White, .72), Mix(White, .48), Mix(White, .24), this, Mix(Black, .22), Mix(Black, .42), Mix(Black, .62), Mix(White, .5) };
            var b = new byte[32];
            for (int i = 0; i < 8; i++) { b[i * 4] = steps[i].R; b[i * 4 + 1] = steps[i].G; b[i * 4 + 2] = steps[i].B; b[i * 4 + 3] = (byte)(i == 7 ? 0 : 255); }
            return b;
        }
    }
}
