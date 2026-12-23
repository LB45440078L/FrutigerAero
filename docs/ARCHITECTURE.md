# Architecture

| Part | Folder | Job |
|---|---|---|
| Engine | `src/Core` | Plans every value, backs up, applies, repairs, restores |
| Agent | `src/Agent` | Styles window frames, draws the taskbar gloss, owns the keyboard shortcuts, starts the taskbar and gadgets, gives new shortcuts their icon |
| Aero taskbar | `src/Taskbar` | Glass taskbar over the Windows one, with a guard process |
| Settings app | `src/App` | The user interface, and the commands the installer runs |
| Shared interface | `src/Ui` | Theme, glass window, menus, icons, and the common life cycle of the four programs below |
| Aero Start | `src/AeroStart` | Two-column launcher with file results |
| Aero Search | `src/Search` | Search window. The index itself is in `src/Core/Search` |
| Aero Gadgets | `src/Gadgets` | Gadgets, sidebar and gallery |
| Aero Flip | `src/Flip` | 3D window switcher |
| Screen saver | `src/Screensaver` | Aero Bubbles |
| Command line | `src/Ctl` | `aeroctl.exe` |
| Recovery | `recovery` | Standalone script |
| Asset maker | `tools/AssetForge` | Draws all artwork and sounds |
| Installer | `installer` | WiX 5 definition |
| Tests | `tests` | Engine, search, gadgets, model, artwork, recovery script |

## How a change is made

`Settings` → `Planner` (complete list of values) → save originals → write → notify Windows → start the agent. Values an earlier look needed and the new one does not go back to the original. The state file records *Applying* and *Restoring*, so an interruption is noticed.

## Rules

1. Only the current user's settings are written (HKCU and the user's own data folder).
2. Nothing is written before its original is on disk.
3. No system file, service, driver, policy or security setting is touched, and no code is loaded into another process.
4. The agent resets every window it styled when it stops.
5. One failing gadget is stopped and logged; the others go on.
6. A setting that Windows ignores is removed from the product, not shown.

## The file index

- Names, sizes and dates sit in flat arrays, about 60 bytes for each item. A parent always comes before its children, so folder questions need one pass.
- Folders are listed by several threads with large directory reads. Links are never followed, and cloud files are never downloaded.
- The saved copy opens at once; the disk is then read again in the background, and `FileSystemWatcher` reports later changes. If too many arrive at once, the index is rebuilt.
- `AppData`, `.git`, `node_modules` and system folders are skipped unless the user removes them from the list.
- Text inside files is searched through the index Windows keeps, not by reading files.

## Network

Only `src/Gadgets/Online.cs` uses the network, through one function. Nothing is requested before the user has set the gadget up. Weather sends a town name once, then coordinates rounded to about 10 km. Currency sends two currency codes. Headlines asks only for the feed address the user typed. No cookies or identifiers are sent.

## Three findings worth keeping

- **Aero taskbar:** the Windows taskbar gets alpha 0 and lets clicks through, and a window property records its earlier style. A second `AeroTaskbar.exe /guard` waits for the first to end, or to hang for about 20 seconds, and undoes both. The recovery script does the same without any product file. Program order comes from the Windows taskbar through UI Automation, so Windows+1 to 9 match.
- **Shortcuts:** `backup/shortcuts.json` holds each complete original file. A shortcut that its program or the user has changed since is not overwritten.
- **Shared icons:** the elevated step keeps icons and originals in `ProgramData\FrutigerAero`, writable by administrators only, and refuses a folder of that name made by anyone else.
- **Taskbar colour:** Explorer re-reads the colour only when `AccentColorMenu` changes while the accent taskbar is already on. The engine therefore moves the value by one unit and back after applying.
- **Button size:** Explorer does not notice when `IconSizePreference` is deleted. The engine shows it the Windows default for a moment before removing the value.
- **Installer rollback:** a per-user package without administrator rights cannot undo its own registration. The theme is therefore applied before the product is registered; otherwise a failure at that point leaves an entry that blocks later installs and only an administrator can remove.

## Building

`.\build.ps1 -GetTools` downloads the pinned .NET SDK 10.0.405 (SHA-512 checked) and WiX 5.0.2 into `.tools`. `.\build.ps1` compiles, tests, packages, validates and writes checksums. `-Assets` redraws the artwork.

To try a build beside a real installation, set the environment variable `FRUTIGER_AERO_DATA` to an empty folder. The programs then keep their data there.
