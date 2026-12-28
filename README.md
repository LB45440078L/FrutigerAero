<p align="center"><img src="docs/images/theme.png" alt="The theme page of the Aero Control Panel with its five looks" width="760"></p>

<h1 align="center">Frutiger Aero for Windows 11</h1>

<p align="center">Glass, water and light for the Windows 11 desktop, and a way back at any time.</p>

<p align="center">
<a href="LICENSE"><img alt="License: BSD 3-Clause" src="https://img.shields.io/badge/license-BSD_3--Clause-1E9BD7"></a>
<a href="CHANGELOG.md"><img alt="Newest version" src="https://img.shields.io/github/v/release/LB45440078L/FrutigerAero?label=version&color=1D9A5B"></a>
<a href="docs/COMPATIBILITY.md"><img alt="Windows 11, x64" src="https://img.shields.io/badge/Windows_11-x64-1667B0"></a>
<img alt=".NET Framework 4.8" src="https://img.shields.io/badge/.NET_Framework-4.8-7F78C8">
<a href="docs/TESTING.md"><img alt="621 automated tests" src="https://img.shields.io/badge/automated_tests-621-5FA022"></a>
<img alt="No administrator rights needed" src="https://img.shields.io/badge/administrator_rights-not_needed-0E8C97">
<a href="https://github.com/LB45440078L/FrutigerAero/actions/workflows/build.yml"><img alt="Build" src="https://github.com/LB45440078L/FrutigerAero/actions/workflows/build.yml/badge.svg?branch=main"></a>
</p>

Frutiger Aero gives Windows 11 a bright, glassy look in the spirit of the late 2000s: glass windows and taskbar, a two-column Start menu, desktop gadgets, new icons, sounds and wallpapers, and a set of matching programs.

- **You can undo it.** Your settings are saved before the first change, and uninstalling brings them back.
- **It stays out of the system.** No administrator rights, no patched system files, no security feature turned off.
- **It is private.** No usage data. Only Mail, the Store, three gadgets and the check for updates go online, and only when you use them or have agreed.
- **It is original.** Every wallpaper, icon, pointer and sound was made for this project. Icons that follow the idea of a known logo [credit its owner](TRADEMARKS.md#icons-for-programs-of-others).

> [!NOTE]
> This is an independent project. It is not made, sponsored or approved by Microsoft. See [names and marks of others](TRADEMARKS.md).

## Pictures

| Aero Browser | Aero Mail |
|---|---|
| ![Aero Browser with tabs on glass, favourites and the start page](docs/images/browser.png) | ![Aero Mail with a list of messages and an open message](docs/images/mail.png) |
| **Gadgets** | **Start** |
| ![Clocks, calendar, meters, notes, weather and other gadgets on a wallpaper](docs/images/gadgets.png) | ![Aero Start with programs on the left and places on the right](docs/images/start.png) |
| **Control Panel** | **Store** |
| ![Aero Control Panel with eight groups of settings](docs/images/control-panel.png) | ![Aero Store with suggested programs](docs/images/store.png) |
| **Paint** | **Photo Viewer** |
| ![Aero Paint with a drawing of a house](docs/images/paint.png) | ![Aero Photo Viewer with a wallpaper](docs/images/photo-viewer.png) |
| **Task Manager** | **Terminal** |
| ![Aero Task Manager with graphs of processor and memory](docs/images/task-manager.png) | ![Aero Terminal with a list of files](docs/images/terminal.png) |

**Taskbar**

![Aero taskbar on a wallpaper](docs/images/taskbar.png)

**Flip**

![Windows in a 3D row](docs/images/flip.png)

**Panels at the taskbar**

![Glass panels for quick settings, recent files, displays, hidden icons, notifications, network, sound, battery, clock and language](docs/images/taskbar-panels.png)

**Icons**

![Sixty icons of the theme on a light background](docs/images/icons.png)

The theme has icons for [150 programs that people often use](docs/PROGRAMS.md). Each was drawn for this project.

![Ninety icons for programs, from games to CAD](docs/images/icons-new.png)

All names, messages and values in the pictures are made up.

## What is in it

| | |
|---|---|
| **Desktop** | Five looks, 8 wallpapers (one for dark mode), 10 colours, glass title bars, 280 icons, 17 pointers, sounds, a glass lock screen picture, a screen saver that is off by default |
| **Taskbar and Start** | Glass taskbar with labels and previews, panels for quick settings, network, sound, battery, clock, language, displays, notifications and hidden icons, lists of recent files, Windows shortcuts that open them, Aero Start with the Windows key |
| **Files** | Aero Explorer for folders, Aero Search for finding files while you type |
| **Web** | Aero Browser with the Chromium engine of Windows. Extensions from the Chrome and Edge stores, dark mode, glass edges, cookies by site, InPrivate windows, tracking protection. [Guide](docs/BROWSER.md) |
| **Mail** | Gmail, Outlook, iCloud, Yahoo and other mailboxes. You type your address and sign in inside the program. [Guide](docs/MAIL.md) |
| **Programs** | Calculator, Notepad, Paint, Photo Viewer, Snipping Tool, Task Manager, Terminal, Store. The Windows versions stay installed |
| **Gadgets** | Clock, Calendar, CPU Meter, Slide Show, Notes, Picture Puzzle, Drives, Weather, Feed Headlines, Currency |
| **Extras, off by default** | Glass frames around apps such as Discord, glossy buttons in classic programs, a theme for Vencord |

It can be used with the keyboard and a screen reader, and it follows the text size, contrast themes and animation setting of Windows.

## Install

1. Download `FrutigerAero-Setup.msi` from the [newest release](https://github.com/LB45440078L/FrutigerAero/releases/latest), or [build it](#build-it-yourself).
2. Run it and choose a look, or **Install only** to change nothing yet.

The package is not digitally signed, so Windows may warn about an unknown publisher. To make sure that the file is the right one, compare its checksum with `SHA256SUMS.txt`:

```powershell
Get-FileHash .\FrutigerAero-Setup.msi -Algorithm SHA256
```

Packages are built by GitHub from the source in this repository. With the GitHub command line you can verify that:

```powershell
gh attestation verify .\FrutigerAero-Setup.msi --repo LB45440078L/FrutigerAero
```

**Updating:** a small window above the clock tells you about a new version, if you have agreed to that. You can also open **Aero Control Panel > Updates and about** and press **Check for updates**, or run a newer package. Your look and settings are kept, and only changed files are replaced.

To remove it, open **Settings > Apps > Installed apps**. If something goes wrong, see [Recovery](docs/RECOVERY.md).

Tested on one PC with Windows 11 Home 26H2. [Other versions](docs/COMPATIBILITY.md) should work but have not been tried.

## Examples

Install without questions, with a look:

```powershell
msiexec /i FrutigerAero-Setup.msi /qn AEROPROFILE="Classic Glass"
```

Use the command line, `aeroctl.exe` in `%LOCALAPPDATA%\Programs\FrutigerAero`:

```powershell
aeroctl check                  # is this PC suitable?
aeroctl profiles               # the looks
aeroctl apply "Deep Glass"     # use one
aeroctl status                 # what is active, and has anything changed it?
aeroctl updates                # is there a newer version?
aeroctl restore                # your original appearance
```

Find files in Aero Search (Ctrl+Alt+F):

```text
report 2025 -draft
kind:picture date:month
size:>10mb in:holiday
```

| Keys | Opens |
|---|---|
| Windows key, or Ctrl+Alt+Space | Aero Start |
| Ctrl+Alt+F | Aero Search |
| Ctrl+Windows+Tab | Aero Flip |

## Build it yourself

You need Windows 11 and the C++ build tools of Visual Studio 2022. Everything else is downloaded into the project folder, in fixed versions.

```powershell
.\build.ps1 -GetTools    # the first time
.\build.ps1              # compile, test, package, validate
```

The package appears in `release`.

## Documents

| | |
|---|---|
| [Installation](docs/INSTALLATION.md) | Looks, shortcuts, search words, unattended set-up |
| [Aero Browser](docs/BROWSER.md) | What it can do, settings, extensions, privacy, keys |
| [Aero Mail](docs/MAIL.md) | Mailboxes, signing in, keys, privacy |
| [Recovery](docs/RECOVERY.md) | When something is wrong |
| [Compatibility](docs/COMPATIBILITY.md) and [Testing](docs/TESTING.md) | What was tested, and what was not |
| [Components](docs/COMPONENTS.md) and [Feasibility](docs/FEASIBILITY.md) | How each part works, what Windows allows, what was rejected |
| [Architecture](docs/ARCHITECTURE.md), [Design system](docs/DESIGN-SYSTEM.md) [How the icons are made](docs/ICONS.md) and [The 150 programs](docs/PROGRAMS.md) | For people who want to change it |
| [Changes](CHANGELOG.md) and [Development log](docs/DEVELOPMENT-LOG.md) | What is new, what went wrong |

## Taking part

See [Contributing](CONTRIBUTING.md). Please report security problems [privately](SECURITY.md).

## Licence

Code and artwork are under the [BSD 3-Clause License](LICENSE). Marks of other companies are [not covered](TRADEMARKS.md). Aero Mail and Aero Browser contain [open-source libraries](licenses/Third-party%20notices.txt) with their own licences.
