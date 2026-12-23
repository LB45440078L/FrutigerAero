# Components

Tested on build 26300.10253 (Home, x64, one 1920×1200 display). "Pass" means it was seen working on the real desktop, not only in automated tests. Every row can be switched off in the settings app.

| Surface | Status | Method | Known limits | Result |
|---|---|---|---|---|
| Wallpapers (7) and slide show | Done | `IDesktopWallpaper` | Lock screen is not changed | Pass, original slide show restored exactly |
| Accent and light/dark | Done | Personalize, DWM and Accent values | Some apps keep their own colours | Pass |
| Selection colours | Done | `SetSysColors` | Modern apps ignore them | Pass, readable in all 10 palettes |
| Glass title bars | Done | DWM acrylic backdrop | Apps that draw their own title bar (browsers, Office, Terminal) keep it. Windows turns blur off for inactive windows, so those get a pale tint | Pass |
| Mica, tint or stock title bars | Done | Same | Mica is nearly white over light wallpapers | Pass |
| Borders and corners | Done | DWM attributes | Windows offers three corner sizes only | Pass |
| Caption buttons | Not possible | | Shape and glow need a system theme file | |
| Taskbar colour | Done | Accent on dark system mode | Quick Settings and notifications follow the dark mode | Pass, changes without restarting Explorer |
| Taskbar gloss | Done | Click-through overlay | Hidden for full-screen windows and auto-hidden taskbars | Pass |
| Taskbar position, labels, small buttons | Done | Explorer values | The taskbar stays at the bottom | Pass, left, labels and small buttons seen |
| Start menu | Alternative | Aero Start, Ctrl+Alt+Space | The Windows Start button still opens the Windows menu | Pass for display and file search. Power commands not tested |
| Aero Search | Done | Own index of names, Ctrl+Alt+F | Covers your own folder and other built-in drives by default. The Windows search box is unchanged | Pass as a normal window. "Search here" was tested in the registry only, not clicked in Explorer |
| Gadgets (10) and sidebar | Done | Own windows behind all others | The sidebar does not reserve space: maximised windows cover it | Pass: placing, saving, sidebar, live data in the three online ones. Dragging and Show desktop not tested |
| Window switcher | Alternative | Aero Flip, Ctrl+Windows+Tab | Shows still pictures, not live windows. Minimised windows appear as a card | Pass with 5 windows |
| Shake to minimise | Done | Explorer value | May need signing out and in | Registry only |
| System, drive and file type icons | Done | `DefaultIcon` | File types that belong to a modern app keep that app's icon. Here that is .txt and .ini, which belong to Notepad | Pass for This PC, Recycle Bin, Network, drive C, .bat and .zip. No change for .txt and .ini |
| Folder icons | Not possible | | Windows ignores per-user values | Tested and removed |
| Full right-click menus | Done | Per-user COM override | Needs one Explorer restart | Pass, compared with the modern menu |
| Explorer ribbon, tabs, details pane | Not possible | | Needs injection | |
| Buttons, scroll bars, progress bars | Not possible | | Needs a system theme file. The product's own windows use an Aero style | |
| Notifications, Quick Settings, widgets | Colour only | Accent and mode | Layout needs injection | Not inspected |
| Pointers (15) | Done | Control Panel cursors | | Every size loads in automated tests. Not photographed |
| Sounds (16) | Done | Sound scheme | UAC sound is never changed | Values and files checked. Not listened to |
| Screen saver | Done | Aero Bubbles `.scr` | No options of its own | Pass: preview, full screen, closes on a key |
| Animation levels | Done | `SystemParametersInfo` | | Pass |
| Sign-in, boot, UAC | Left alone | | On purpose | |
| Settings app | Done | WPF, .NET Framework 4.8 | English only | Pass in light and dark. Not every button was clicked by hand |
