# Release notes

## 1.3.0 (23 December 2026)

**New**

- **Aero Explorer.** A File Explorer in the style of Windows 7: glass, breadcrumb bar, command bar, tabs, search and a details pane. It opens for folders, drives, desktop places and Windows+E. The file list itself is the one of Windows, so copying, menus, cloud files and undo work as always.
- **Aero Control Panel.** Replaces the settings app of the theme, and adds display, sound, power, mouse, keyboard, network, programs and startup. Links lead to everything else, marked with an arrow when they open the Settings app of Windows.
- **Glass frames around apps** that paint their own title bar, such as Discord, Spotify and VS Code. Off by default.
- **Aero buttons, scroll bars and icons** in File Explorer, on the desktop, in classic Windows tools and in .NET Windows Forms programs. Off by default.
- **Older icons.** About 300 icons of Windows 11 are replaced by glossy ones that Windows still ships, or by new ones of this theme. This works in Aero Explorer, and in the programs of the previous point.

**Know before you upgrade**

- Aero Explorer becomes the default for folders when you upgrade, except in Modern Aero. Programs that start `explorer.exe` themselves still open the File Explorer of Windows.
- The Aero buttons run inside other programs. Windows allows it, their makers do not support it, and a program may misbehave. One that ends with an error is left alone afterwards.
- What is inside modern apps does not change, only the frame around them. The Settings app of Windows refuses outside code and keeps its look.
- 32-bit programs, programs run as administrator, security prompts, password managers and browsers are never styled.

## 1.2.0 (23 December 2026)

**New**

- **Aero taskbar.** Mostly transparent, with the Start orb, glass buttons lit in the colour of each icon, live previews and a Show desktop strip. Clock, network, sound, battery and hidden icons open the panels of Windows itself.
- **The Windows key opens Aero Start.** Combinations such as Windows+E are unchanged.
- **Program icons.** 29 glossy icons, applied automatically to your own shortcuts, the taskbar, Aero Start and Aero Search, and to programs you install later.
- **Icons shared by all users** (Office, Steam and others) and the picture of ordinary folders: a separate button on the Desktop page, because it needs an administrator.
- **Glass in File Explorer, Notepad** and other apps that use the Windows 11 material, and a **glass Terminal**.

**Know before you upgrade**

- These features turn on when you upgrade, except in Modern Aero. Each has its own switch.
- The Aero taskbar covers the main display only. It does not show badges, progress bars or the Widgets button. If Windows hides its taskbar automatically, that one is used instead.
- The program icons show logos of other companies. Get permission, or leave them out, before you publish this product.

## 1.1.0 (23 December 2026)

**New**

- **Aero Search** (Ctrl+Alt+F). Finds files and folders by name while you type, with filters for kind, date and size, a preview, and an option to look inside files. It keeps its own list of names and follows changes as they happen.
- **Aero Start** now finds files and folders as well as programs.
- **"Search here"** in the right-click menu of folders and drives.
- **Aero Gadgets.** Clock, Calendar, CPU Meter, Slide Show, Notes, Picture Puzzle, Drives, Weather, Feed Headlines and Currency, free on the desktop or in a Vista-style sidebar.
- **Aero Flip** (Ctrl+Windows+Tab). Your open windows in a 3D cascade.
- **Shake to minimise** can be switched on or off.

**More consistent**

- Every program now shares one set of windows, menus, tooltips, lists and search boxes, and follows colour changes at once.

**Know before you upgrade**

- Gadgets and "Search here" stay off when you upgrade. Choose a look again, or turn them on in the settings app.
- Weather comes from Open-Meteo, which is free for non-commercial use only.
- Notes are stored unencrypted, and stay on the PC after uninstalling.

## 1.0.0 (23 December 2026)

First release.

- Four ready-made looks and a custom one: Frutiger Aero, Classic Aero, Vista Glass, Modern Aero.
- Blurred glass title bars with luminous borders, a glossy tinted taskbar, and Aero Start (Ctrl+Alt+Space).
- 7 wallpapers, 34 icons, 15 pointers, 16 sounds and the Aero Bubbles screen saver, all original.
- Settings app, command-line tool, and a recovery script that works without either.
- Per-user installer that needs no administrator rights and restores your original look when removed.

### Know before you install

- Tested on one PC only: Windows 11 Home 26H2, build 26300.10253, x64. Windows 11 Pro has not been tested.
- The installer is not digitally signed, so SmartScreen may warn.
- Apps that draw their own title bar keep it. Folder icons, caption buttons, scroll bars and the Windows Start menu keep their Windows 11 look; see `docs/FEASIBILITY.md`.
- Classic Aero and Vista Glass need one Explorer restart, or signing out and in, for the full right-click menus.
