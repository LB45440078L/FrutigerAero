# Architecture

| Part | Folder | Job |
|---|---|---|
| Engine | `src/Core` | Plans every value, backs up, applies, repairs, restores |
| Agent | `src/Agent` | Styles window frames, draws the taskbar gloss, opens Aero Start |
| Settings app | `src/App` | The user interface, and the commands the installer runs |
| Aero Start | `src/AeroStart` | Two-column launcher |
| Screen saver | `src/Screensaver` | Aero Bubbles |
| Command line | `src/Ctl` | `aeroctl.exe` |
| Recovery | `recovery` | Standalone script |
| Asset maker | `tools/AssetForge` | Draws all artwork and sounds |
| Installer | `installer` | WiX 5 definition |
| Tests | `tests` | Engine, model, artwork, recovery script |

## How a change is made

`Settings` → `Planner` (complete list of values) → save originals → write → notify Windows → start the agent. Values an earlier look needed and the new one does not go back to the original. The state file records *Applying* and *Restoring*, so an interruption is noticed.

## Rules

1. Only the current user's settings are written (HKCU and the user's own data folder).
2. Nothing is written before its original is on disk.
3. No system file, service, driver, policy or security setting is touched, and no code is loaded into another process.
4. The agent resets every window it styled when it stops.
5. A setting that Windows ignores is removed from the product, not shown.

## Three findings worth keeping

- **Taskbar colour:** Explorer re-reads the colour only when `AccentColorMenu` changes while the accent taskbar is already on. The engine therefore moves the value by one unit and back after applying.
- **Button size:** Explorer does not notice when `IconSizePreference` is deleted. The engine shows it the Windows default for a moment before removing the value.
- **Installer rollback:** a per-user package without administrator rights cannot undo its own registration. The theme is therefore applied before the product is registered; otherwise a failure at that point leaves an entry that blocks later installs and only an administrator can remove.

## Building

`.\build.ps1 -GetTools` downloads the pinned .NET SDK 10.0.405 (SHA-512 checked) and WiX 5.0.2 into `.tools`. `.\build.ps1` compiles, tests, packages, validates and writes checksums. `-Assets` redraws the artwork.
