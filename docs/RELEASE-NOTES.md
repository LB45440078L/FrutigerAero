# Release notes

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
