# Installation

1. Run `FrutigerAero-Setup.msi`. No administrator prompt appears.
2. Choose a look, or **Install only** to change nothing yet.
3. If you chose Classic Glass or Deep Glass, sign out and in once, or press **Restart File Explorer** in the app, to get the full right-click menus.

The package is **not digitally signed**, so Windows SmartScreen may warn about an unknown publisher. Compare the file with `SHA256SUMS.txt`:

    Get-FileHash .\FrutigerAero-Setup.msi -Algorithm SHA256

**Files:** programs in `%LOCALAPPDATA%\Programs\FrutigerAero`; backup, settings, logs and reports in `%LOCALAPPDATA%\FrutigerAero`.

## Looks

| Look | Character |
|---|---|
| Frutiger Aero | Aqua glass, lagoon wallpaper. Keeps your taskbar layout and menus |
| Classic Glass | Sky-blue glass, left-aligned taskbar with labels, full right-click menus, Explorer opens to This PC |
| Deep Glass | Teal glass, strong gloss, aurora, full right-click menus |
| Modern Aero | Light taskbar, soft glass, Windows 11 layout untouched |
| Custom | Your own combination |

Every look puts a few gadgets on the desktop. Deep Glass docks them in a sidebar. The switch is under **Gadgets and Flip**.

Classic Glass and Deep Glass were called Classic Aero and Vista Glass before version 1.7. The old names still work in commands.

## Shortcuts

| Keys | Opens |
|---|---|
| Ctrl+Alt+Space | Aero Start |
| Ctrl+Alt+F | Aero Search |
| Ctrl+Windows+Tab | Aero Flip |

## Default programs

To open text files, pictures and e-mail links in Aero Notepad, Aero Photo Viewer and Aero Mail, go to **Aero programs** in the Aero Control Panel and press **Choose default programs**. Windows lets only you make that choice.

## Searching

| Type | To find |
|---|---|
| `report 2025` | Both words, in any order. One may be part of a folder name |
| `"annual report"` | Exactly these words together |
| `report -draft` | Without a word |
| `*.pdf` or `ext:pdf,docx` | By file type |
| `kind:picture` | folder, document, picture, music, video, program, archive |
| `size:>10mb`, `size:1mb..5mb` | By size |
| `date:today`, `week`, `month`, `year`, `2025`, `2025-06` | By date changed |
| `in:holiday` | Inside folders of that name |

Enter opens, Ctrl+Enter shows the folder, Ctrl+Shift+C copies the path, F5 reads the disk again.

## Unattended

    msiexec /i FrutigerAero-Setup.msi /qn AEROPROFILE="Classic Glass"
    msiexec /i FrutigerAero-Setup.msi /qn AEROPROFILE=None
    msiexec /fa FrutigerAero-Setup.msi /qn
    msiexec /x FrutigerAero-Setup.msi /qn

`aeroctl.exe` in the program folder offers `status`, `check`, `profiles`, `apply "<look>"`, `repair` and `restore`.

## Updating

- **By itself:** a few minutes after the start a small window asks once whether it may look for new versions every day. If you agree, it appears above the clock when there is one. **Update** fetches the package, and **Install now** starts it. **Skip this version** keeps quiet until the next one. It works while the theme is on, and waits while something fills the screen.
- **In the program:** Aero Control Panel > **Updates and about** > **Check for updates**. The package is fetched from GitHub, compared with the checksum published there, and installed after you agree.
- **By hand:** run the newer package. Setup shows the installed version and offers **Update**.

Only files that differ are replaced. Your look, settings, mail accounts and original backup are kept, and a theme you turned off stays off. All Aero programs close for the update, also Aero Terminal with the commands running in it. An older package is refused.

**Programs that still have their old icon** have a shortcut that belongs to all users of the PC. A small window offers to change those as well, once, and the Aero Control Panel shows the same offer at the top of **Theme** and **Desktop**. Windows then asks for the permission of an administrator.

![Icons shared by all users](images/shared-icons.png)

![A new version is announced](images/update-offer.png)

![Updates and about](images/updates.png)

## Removing

Uninstall from Settings > Apps: your original appearance is restored first, then the programs are removed. Logs and reports stay in `%LOCALAPPDATA%\FrutigerAero\logs`; delete that folder if you do not want them. If you wrote notes in the Notes gadget, `gadgets.json` stays there too. The accounts, passwords and copies of Aero Mail are removed; mail on the server stays, and messages that were never sent are saved to **Documents > Rescued by Frutiger Aero**.
