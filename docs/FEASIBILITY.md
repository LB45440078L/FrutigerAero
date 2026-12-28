# Technical feasibility

Written after the research and prototype work and finished after the live tests, on Windows 11 Home 26H2 build 26300.10253. It was not completed before coding began, as the brief asked.

## Short answer

Windows 11 can be given Aero colour, blurred title bars, a glossy tinted taskbar, icons, pointers, sounds, wallpapers, full right-click menus and a two-column launcher without touching a system file. Glossy buttons, scroll bars and folder icons need code inside the running programs. Version 1.3.0 offers that as an option that is off by default. Replacing system theme files stays ruled out.

## Classification

| Modification | Class | Decision |
|---|---|---|
| Wallpaper, fit, slide show | Official API (`IDesktopWallpaper`) | Built |
| Menu and window animation, shadows | Official API (`SystemParametersInfo`) | Built |
| Selection colours | Official API (`SetSysColors`) and Control Panel values | Built |
| Blurred title bars, borders, corners | Official API (`DwmSetWindowAttribute`), applied to other programs' windows. Microsoft documents the attributes, but does not promise this use | Built, optional, can exclude apps |
| Taskbar gloss | Official API: a click-through layered window above the taskbar | Built, optional |
| Pointers, sounds, screen saver | Documented configuration | Built |
| `.theme` file for Settings | Theme resource | Built |
| This PC, Recycle Bin, Network, drive and file type icons | Documented configuration (`DefaultIcon`) | Built |
| Light or dark mode, accent on taskbar, transparency | Per-user settings that Windows itself writes; the names are not formally documented | Built |
| Accent shades, taskbar alignment, labels, small buttons, compact view | Same | Built |
| Full right-click menus | Unsupported internal: an empty per-user COM override | Built, optional, on in Frutiger Aero, Classic Glass and Deep Glass |
| Glass taskbar | Own window. The Windows taskbar below is faded out with `SetLayeredWindowAttributes`, an official API that Microsoft does not promise for this use. A guard process brings it back if ours stops | Built, optional |
| Two-column Start menu | Own program. The Windows key is an ordinary registered hotkey; no keyboard hook | Built as Aero Start |
| Icons of other programs | Icon setting of each shortcut | Built, optional |
| Glass Terminal | Documented Terminal fragment | Built, optional |
| Fast file search | Own program and index. The search box in Explorer cannot be replaced without injection | Built as Aero Search |
| Desktop gadgets | Own program. The Windows gadget platform was withdrawn for security reasons, so no old `.gadget` file is loaded | Built as Aero Gadgets |
| Flip 3D | Own program with still pictures of windows. Live windows in 3D were a private part of Windows and are gone | Built as Aero Flip |
| File Explorer with glass and a breadcrumb bar | Official API: `IExplorerBrowser` in a window of our own. Default for folders through the same per-user entries that other file managers use | Built as Aero Explorer |
| Common Windows settings in an older look | Official APIs for display, sound, power, mouse and keyboard | Built as Aero Control Panel |
| Buttons, scroll bars, lists and icons in classic programs | Documented hook (`SetWindowsHookEx`), but redirecting functions inside another program is unsupported | Built, optional, off by default |
| Glass frames around Electron and similar apps | Own window behind the app, no contact with its code | Built, optional, off by default |
| Opening Aero programs instead of the Windows ones everywhere | Needs a debugger entry that hijacks program starts, as malware does | Rejected. Only our own menus are redirected |
| Changing the inside of Discord | Needs a modified client, which its terms forbid | Not done by this product. For people who already use Vencord there is an optional theme file, off by default |
| Restyling the Settings app of Windows | The app refuses outside code | Not possible |
| Faster folder opening in Explorer | Explorer decides this itself. No setting was found and verified | Not built |
| Ordinary folder icons | Not possible with per-user settings: build 26300 ignores `Folder`, `Directory` and `Shell Icons` values under HKCU | Replaced inside File Explorer in memory, optional. Administrator step for the whole PC. It works on build 26300 and moves ordinary folders to another place in the icon list of Windows, which the library in Explorer has to know |
| Documents, Downloads, Pictures icons | Windows ignores an icon in their `desktop.ini`. Replaced inside File Explorer in memory, as for all folders | Part of the optional icons in classic programs |
| Mail program with Gmail, iCloud, Yahoo and others | Open standards (IMAP, SMTP) and app passwords | Built as Aero Mail |
| Outlook in the own message list | Microsoft requires a program ID registered in the name of a person or company. The project has none, and borrowing the ID of another program would deceive the user and Microsoft | Outlook on the web in a window of Aero Mail; own ID can be entered |
| Windows 7 frames and buttons through `.msstyles` | Third-party extension that bypasses the theme signature check | Rejected |
| Real Aero blur or gloss inside the frame | Third-party extension injected into DWM | Rejected |
| Windows shortcuts that open own panels | The listener in the shell passes the message on. Not promised by Microsoft for this use | Built, optional |
| Browser with a current engine | Official API: WebView2, which Windows updates | Built as Aero Browser |
| Restyling the Windows taskbar itself, its Start menu, Quick Settings, notifications | Third-party extension injected into Explorer | Rejected |
| Sign-in screen, boot screen, UAC prompt | Too dangerous, or security-sensitive | Rejected |
| Lock screen picture | Documented interface for the picture of the signed-in user | Built, with the original picture put back afterwards |
| PIN field on the lock and sign-in screen | Drawn by `LogonUI.exe` on a separate, protected desktop. A [credential provider](https://learn.microsoft.com/en-us/windows/win32/secauthn/credential-providers-in-windows) needs an administrator, runs with system rights, and only describes its fields: Windows still draws them. Any other way means patching system files | Rejected: a fault could lock the user out, and a restyled PIN field teaches people to trust imitations |
| Panels of the notification area | Own windows with documented interfaces for sound, wireless networks, radios, power and notifications. The list of program icons is only sent to Explorer, so a listener has to sit there | Built |

## Can code be loaded into other programs?

Measured on this build, without administrator rights:

| Program | Accepts a documented hook |
|---|---|
| File Explorer, Terminal, Vivaldi, ordinary programs | Yes |
| Settings app of Windows | No. Its process blocks extension code, and this product does not try to get around that |
| Programs run as administrator, security prompts | No |

In a test program of our own the library arrived in 7 ms, used about 8 MB, and left in 1.3 s without a trace. **It has not been tried in the real File Explorer yet.**

If Windows turns on Smart App Control, unsigned programs such as these may be blocked. That is another reason to sign the product.

## Why third-party tools are not included

| Tool | Finding |
|---|---|
| [SecureUxTheme](https://github.com/namazso/SecureUxTheme) | Documents support up to 24H2, calls future versions untested, and has a help page for sign-in loops |
| [OpenGlass](https://github.com/ALTaleX531/OpenGlass) | States that it is not for Insider builds |
| [DWMBlurGlass](https://newreleases.io/project/github/Maplespe/DWMBlurGlass/release/2.3.2) | Only preliminary 25H2 support when checked |
| [Windhawk taskbar mods](https://github.com/ramensoftware/windhawk-mods/issues/3305) | Styles can stop working silently after a Windows update |
| [WiX 6 and later](https://docs.firegiant.com/wix/osmf/) | Maintenance fee, so the installer is built with WiX 5.0.2 |

Nothing stops you from using such tools alongside this product, but none of them is needed, downloaded or recommended.

## Main Microsoft references

[Window attributes](https://learn.microsoft.com/windows/win32/api/dwmapi/ne-dwmapi-dwmwindowattribute) ·
[Theme file format](https://learn.microsoft.com/windows/win32/controls/themesfileformat-overview) ·
[Materials](https://learn.microsoft.com/windows/apps/design/signature-experiences/materials) ·
[Geometry](https://learn.microsoft.com/windows/apps/design/signature-experiences/geometry)
