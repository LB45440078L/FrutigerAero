# Components

Tested on build 26300.10253 (Home, x64, one 1920×1200 display). "Pass" means it was seen working on the real desktop, not only in automated tests. Every row can be switched off in the settings app.

| Surface | Status | Method | Known limits | Result |
|---|---|---|---|---|
| Wallpapers (7) and slide show | Done | `IDesktopWallpaper` | | Pass, original slide show restored exactly |
| Lock screen picture | Done | `Windows.System.UserProfile.LockScreen` | The PIN field and the clock stay as Windows draws them. Pauses Windows Spotlight | Pass in automated tests and in the GitHub workflow. Not seen on a desktop edition |
| Panels at the taskbar | Alternative | Own windows. Icons of programs and the shortcuts come through `AeroTray.dll`, a listener in Explorer and the shell host | Main display only. Windows+P and Windows+K open the panels of Windows | Pass in the GitHub workflow over a real Explorer. Battery, brightness, Wi-Fi and languages could not be tried there |
| Accent and light/dark | Done | Personalize, DWM and Accent values | Some apps keep their own colours | Pass |
| Selection colours | Done | `SetSysColors` | Modern apps ignore them | Pass, readable in all 10 palettes |
| Glass title bars | Done | DWM acrylic backdrop | Apps that draw their own title bar (browsers, Office, Terminal) keep it. Windows turns blur off for inactive windows, so those get a pale tint | Pass |
| Mica, tint or stock title bars | Done | Same | Mica is nearly white over light wallpapers | Pass |
| Borders and corners | Done | DWM attributes | Windows offers three corner sizes only | Pass |
| Caption buttons | Own windows only | Drawn by the theme | In other programs, shape and glow need a system theme file | Pass |
| Taskbar colour | Done | Accent on dark system mode | Quick Settings and notifications follow the dark mode | Pass, changes without restarting Explorer |
| Aero taskbar | Alternative | Own window over the Windows taskbar, which is made transparent and keeps running | Main display only. No badges or progress bars. Windows+T shows the Windows taskbar | Pass live: buttons, previews, menus, jump list, system panels, forced crash |
| Taskbar gloss | Done | Click-through overlay | Only while the Aero taskbar is off, and on other displays | Pass |
| Taskbar position, labels, small buttons | Done | Explorer values | The taskbar stays at the bottom | Pass, left, labels and small buttons seen |
| Start menu | Alternative | Aero Start: orb, Windows key or Ctrl+Alt+Space | Shift+click on the orb or Ctrl+Esc opens the Windows menu | Pass for display and file search. Power commands not tested |
| Aero Search | Done | Own index of names, Ctrl+Alt+F | Covers your own folder and other built-in drives by default. The Windows search box is unchanged | Pass as a normal window. "Search here" was tested in the registry only, not clicked in Explorer |
| Gadgets (10) and sidebar | Done | Own windows behind all others | The sidebar does not reserve space: maximised windows cover it | Pass: placing, saving, sidebar, live data in the three online ones. Dragging and Show desktop not tested |
| Window switcher | Alternative | Aero Flip, Ctrl+Windows+Tab | Shows still pictures, not live windows. Minimised windows appear as a card | Pass with 5 windows |
| Shake to minimise | Done | Explorer value | May need signing out and in | Registry only |
| System, drive and file type icons | Done | `DefaultIcon` | File types that belong to a modern app keep that app's icon. Here that is .txt and .ini, which belong to Notepad | Pass for This PC, Recycle Bin, Network, drive C, .bat and .zip. No change for .txt and .ini |
| Program icons (96) | Done | Icon of the shortcut; the original file is kept | Store apps keep their own icon in the Windows menus | Pass on copies of 44 real shortcuts: 14 changed, all restored exactly |
| Shared shortcuts and ordinary folders | Optional | Needs an administrator: shared `.lnk` files and `Shell Icons` for the whole PC | Whether this Windows build uses the folder value is not verified | Refusal without rights tested. The step itself has not been run |
| File Explorer and Notepad toolbars | Done | DWM acrylic backdrop | The file list and text area stay solid: glass there makes text unreadable | Pass, seen in both |
| Terminal and consoles | Done | Terminal fragment file, one settings line, console values | Colours chosen in Terminal win | File tests pass. Not seen live |
| Full right-click menus | Done | Per-user COM override | Needs one Explorer restart | Pass, compared with the modern menu |
| Aero Explorer | Alternative | `IExplorerBrowser` in an own window | The File Explorer of Windows still opens from programs that start it directly. Folders with a preview picture keep the Windows 11 folder | Pass as a normal window: open, search, back, breadcrumb, select, several windows. Not yet used as the default for folders |
| Calculator, Notepad, Paint, Photo Viewer, Snipping Tool, Task Manager, Terminal, Store | Alternative | Own programs, opened by Aero Start and the Aero taskbar | The Windows versions still open from Ctrl+Shift+Esc, Windows+number and other programs. Paint has no layers. Store shows no ratings or pictures. Terminal has no split panes | Pass in interface tests of each program, in background windows. The Store was tested with a stand-in for winget that installs nothing. Opening the Store from the real taskbar works |
| Aero Browser | Alternative | Own program around WebView2, the Chromium engine of Windows | Extensions from two stores, without badges and side panels. No synchronisation or translation. Default only if the user chooses it | Pass with a local web server: pages, tabs, pop-ups, permissions, downloads, crash, private window. Not tried on sites of the internet |
| Aero Mail | Alternative | Own program with MailKit (IMAP, SMTP) and WebView2 (display) | Outlook opens on the web unless you add your own Microsoft ID. Gmail needs an app password or opens on the web. No calendar, POP3 or encryption of messages | Pass against a mail server on the test PC. The sign-in pages of Microsoft and Google open inside Aero Mail. Not tried with a real mailbox of any provider |
| Buttons, scroll bars, lists, progress bars, folder icons in classic programs | Optional | `AeroSkin.dll` inside the program | Off by default. 64-bit programs only. Dark programs keep their look. Folders show no preview of their contents | Pass in Aero Explorer and in test programs of our own. Not tried in the real File Explorer |
| Frames of Discord, Spotify, VS Code and similar | Optional | Glass window behind the app | Off by default. Hidden when maximised or at the top edge. The inside is unchanged. Programs run as administrator cannot be moved by it | Pass around a test window: 0 pixels off while moving, up to 16 for a moment while resizing, 0 afterwards. Around the real Discord at rest on one display: 7 pixels at the sides and below, 30 above |
| Inside of Discord, with Vencord | Optional | One style sheet in the themes folder of Vencord | Off by default. Only where the user has installed Vencord, a modified app that the terms of Discord do not allow. Has to be switched on in Discord | File, checksum and contrast tests pass. Seen in a mock-up with the public style sheets of Discord, not in the real app |
| Pop-up notifications, Quick Settings, widgets of Windows | Colour only | Accent and mode | The Aero panels stand in for them at the taskbar buttons | Not inspected |
| Pointers (15) | Done | Control Panel cursors | | Every size loads in automated tests. Not photographed |
| Sounds (16) | Done | Sound scheme | UAC sound is never changed | Values and files checked. Not listened to |
| Screen saver | Optional | Aero Bubbles `.scr` | Off by default. No options of its own | Pass: preview, full screen, closes on a key |
| Animation levels | Done | `SystemParametersInfo` | | Pass |
| Sign-in, boot, UAC | Left alone | | On purpose | |
| Updates | Done | Release page on GitHub, checksum, Windows Installer, a small window that tells about new versions | Packages are not signed. An update closes the Aero programs | Pass: 34 automated tests, and an update from the version before on a fresh machine in the GitHub workflow |
| Aero Control Panel | Done | WPF, documented Windows calls | English only. Rarely used settings open in Windows itself | Pass: navigation, search, program list. Windows accepts every setting when its current value is written back; real changes were not made |
