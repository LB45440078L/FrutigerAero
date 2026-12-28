# Architecture

| Part | Folder | Job |
|---|---|---|
| Engine | `src/Core` | Plans every value, backs up, applies, repairs, restores |
| Agent | `src/Agent` | Styles window frames, draws the taskbar gloss, owns the keyboard shortcuts, starts the taskbar and gadgets, gives new shortcuts their icon |
| Aero taskbar | `src/Taskbar` | Glass taskbar over the Windows one, with a guard process |
| Aero Control Panel | `src/App` | Theme settings, common Windows settings, and the commands the installer runs |
| Aero Explorer | `src/Explorer` | Window, tabs, address bar and search around the folder view of Windows (`IExplorerBrowser`) |
| Aero programs | `src/Calculator`, `Notepad`, `Paint`, `Photos`, `Snip`, `Tasks`, `Terminal`, `Store` | One small program each. Their logic is in `src/Core`, where it is tested without a window |
| Aero Frames | `src/Frames` | Glass frames around apps with a title bar of their own |
| Drawing library | `src/Skin` | `AeroSkin.dll`, C++: draws classic controls and exchanges icons inside one process |
| Shared interface | `src/Ui` | Theme, glass window, menus, icons, accessibility, and the common life cycle of the programs below |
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
3. No system file, service, driver, policy or security setting is touched, and no code is loaded into another process, except by "Style other programs", which the user has to turn on.
4. The agent resets every window it styled when it stops.
5. One failing gadget is stopped and logged; the others go on.
6. A setting that Windows ignores is removed from the product, not shown.

## Styling other programs

1. The agent sees a new window and checks the program against fixed rules (`StyleRules` in `src/Core/Programs.cs`). A list of programs that are never entered wins over every setting.
2. It asks Windows to load `AeroSkin.dll` with a message hook (`SetWindowsHookEx`) for one thread of that program. The library refuses a request without a thread, because Windows would take that to mean every program.
3. Inside, the library redirects `DrawThemeBackground`, `DrawThemeBackgroundEx` and `LoadImageW` in memory, and replaces pictures in the icon list of that process only. The icon cache shared by all programs is not touched.
4. The library waits for the agent to end or to call it back. Then it undoes everything and unloads. If the agent is killed, the same happens.
5. A program that ends with an error code while styled is written to `unstyled.json` and not entered again on this Windows build. **Repair** clears the list.

`assets/Icons/icons.map` lists which icon of Windows is replaced by which icon of this theme.

## Panels at the taskbar

- `src/Taskbar/Flyout.cs` is the glass frame, `Panels.cs` holds the seven panels. Sound, networks, radios, notifications and brightness are reached through `Sound.cs`, `Wireless.cs` and `Modern.cs` in `src/Core`, and `src/App/Power.cs`.
- Programs announce their icons to the taskbar window of Explorer only. `AeroTray.dll` (`src/TrayHook`) is loaded there with `SetWindowsHookEx` for that one thread, copies these messages to the Aero taskbar and changes nothing. At the start, the Aero taskbar asks all programs to announce their icons again.
- When the Aero taskbar ends or is killed, the listener notices and leaves Explorer. `TrayIcons.cs` checks every message before using it.

## Lock screen

`LockScreen.cs` draws the picture from the wallpaper and sets it through the interface of Windows. The earlier picture and the Spotlight switches are saved first. If the user chooses another picture later, that choice stays.

## Artwork

`tools/AssetForge` describes an icon as a list of shapes with a material (`Kit.cs`, `Icons.cs`, `AppArt.cs`). `Relief.cs` turns each shape into a rounded body by its distance to the edge, computes the direction of every point of its surface, and lights it with one window from above. The rules are in [DESIGN-SYSTEM](DESIGN-SYSTEM.md).

## Aero programs in place of the Windows ones

- `src/Core/StandIns.cs` lists which program stands in for which app. Only Aero Start, the Aero taskbar and Aero Explorer ask it. No file, association or registry redirection of Windows is changed.
- `AeroProgram.Run` hosts them: all windows of a program share one process, which waits two minutes after the last window closes.
- Turning the theme off leaves them open. An update signals them to end; Notepad and Paint first save unsaved work to Documents.
- The installer registers Notepad, Photo Viewer and Mail as candidates under Default apps. Only the user can make them the default.
- Terminal runs shells through ConPTY, the documented pseudo console. `VtScreen` interprets their output.
- Store starts `winget.exe` with the source fixed to `winget`. Package names are checked against a strict pattern, and the hash check of winget is never turned off.

## Aero Mail

- `src/MailCore` is the engine without any window: accounts, IMAP and SMTP through MailKit, sign-in with Microsoft and Google (RFC 8252 with PKCE), finding the service of an address through DNS (`Discover`), cleaning of HTML, drafts, attachments. `src/Mail` is the program.
- `Vault` keeps passwords and sign-ins in the Windows Credential Manager. Settings and copies of messages are in the `mail` folder of the data directory.
- A message is shown by WebView2 in private mode, with scripts off and a strict content policy. It is handed over from memory under an address that does not exist on the internet. Every other request is refused, except pictures after consent.
- `WebFrame` shows the web pages of a mail service, with their address on top. `WebRules` decides which addresses may open in it. Outlook and Gmail on the web have a WebView2 profile of their own for each account. Signing in with the Windows account is off unless the user ticks the box.
- Google does not allow its sign-in for programs in an embedded page, so that one opens in the browser. Aero Mail does not pretend to be another browser.
- `StandIns` offers Aero Mail for the Outlook app only when `MailTraces.Used` finds an account. `MailTraces.Remove` clears passwords and copies on uninstall and saves unsent messages first.
- The libraries and their licences are listed in `licenses/Third-party notices.txt`, which is installed with the program.

## Aero Browser

- `src/Browser` is the program, `src/Core/Browsing.cs` everything that needs no window: what is an address and what is a search, suggestions, history, favourites, bookmarks of other browsers.
- One `CoreWebView2Environment` with a profile in the `browser` folder of the data directory. Private windows use the private mode of the engine and write neither history nor session. Signing in with the Windows account is off.
- Extensions: `src/Core/Extensions.cs` asks the store for a package (CRX3), checks the signature of the maker, from whose key the name of the extension is made, and the signature of the store against its known key, unpacks it below `browser\extensions` and writes the maker's key into the manifest, so that it keeps its name. `src/Browser/Addons.cs` hands the folders to the engine (`AddBrowserExtensionAsync`) and shows their panels. A new version lies beside the old one until the next start, before the engine runs.
- Each page and each panel is a window of its own for the engine, so a panel that asks for "the active tab" would get itself. A small script in the panel, and only there, answers with the page that the user sees.
- The WPF control of WebView2 closes its window when a page asks to be closed. `PageTab.KeepWindow` removes that handler by reflection; a live test notices if an update of the control changes it.
- Blocking cookies of other sites uses a switch of the engine at its start, so it waits for the next start. Everything in the settings window that needs the engine goes through `Hub.Normal`.
- Nothing from the command line reaches the engine unless `Address.FromOutside` accepts it: `http`, `https`, or a file that exists.
- A page asks through the yellow bar in `PageTab`. Closing the bar or the page means no. A certificate that Windows does not accept shows the warning of the engine, and the address turns red.
- It is registered under `StartMenuInternet` for this user. Only the user can make it the default. The registration, history and cookies go with the uninstall; favourites are ordinary files and stay.

## Shortcuts of the taskbar

While the bar runs, `AeroTray.dll` sees the message by which Windows tells its own shell that a shortcut was pressed, and passes it to the bar instead. There is no keyboard hook, and no key press of the user is read. When the bar ends or stops answering, Windows gets its shortcuts back.

## The file index

- Names, sizes and dates sit in flat arrays, about 60 bytes for each item. A parent always comes before its children, so folder questions need one pass.
- Folders are listed by several threads with large directory reads. Links are never followed, and cloud files are never downloaded.
- The saved copy opens at once; the disk is then read again in the background, and `FileSystemWatcher` reports later changes. If too many arrive at once, the index is rebuilt.
- `AppData`, `.git`, `node_modules` and system folders are skipped unless the user removes them from the list.
- Text inside files is searched through the index Windows keeps, not by reading files.

## Network

Four parts use the network themselves: Aero Browser, which opens the pages the user asks for, and asks the store of an extension for new versions if the user has added one; the gadgets, through one function in `src/Gadgets/Online.cs`; Aero Mail, which talks to the servers of the mailboxes the user has set up; and the check for updates in `src/Core/Updates.cs`. The Store has winget do it. Nothing is requested before the user has set the gadget up. Weather sends a town name once, then coordinates rounded to about 10 km. Currency sends two currency codes. Headlines asks only for the feed address the user typed. No cookies or identifiers are sent.

## Findings worth keeping

- **Display scale:** a manifest that depends on `OutputType` in `Directory.Build.props` is silently left out, because that property is not known yet. It now sits in `Directory.Build.targets`, and a test reads the finished programs.
- **Aero taskbar:** the Windows taskbar gets alpha 0 and lets clicks through, and a window property records its earlier style. A second `AeroTaskbar.exe /guard` waits for the first to end, or to hang for about 20 seconds, and undoes both. The recovery script does the same without any product file. Program order comes from the Windows taskbar through UI Automation, so Windows+1 to 9 match.
- **Shortcuts:** `backup/shortcuts.json` holds each complete original file. A shortcut that its program or the user has changed since is not overwritten.
- **Shared icons:** the elevated step keeps icons and originals in `ProgramData\FrutigerAero`, writable by administrators only, and refuses a folder of that name made by anyone else.
- **Taskbar colour:** Explorer re-reads the colour only when `AccentColorMenu` changes while the accent taskbar is already on. The engine therefore moves the value by one unit and back after applying.
- **Button size:** Explorer does not notice when `IconSizePreference` is deleted. The engine shows it the Windows default for a moment before removing the value.
- **Installer rollback:** a per-user package without administrator rights cannot undo its own registration. The theme is therefore applied before the product is registered; otherwise a failure at that point leaves an entry that blocks later installs and only an administrator can remove.

## Signing in

- `SignInFacet` (`src/Core/SignIn.cs`) registers a task "Frutiger Aero <SID>" for the user, with ordinary rights and priority. It runs `FrutigerAero.Agent.exe /signin`.
- That process ends at once in safe mode, when the theme is off, or when the user has turned the entry off in the settings of Windows. Otherwise it waits for `Progman` and `Shell_TrayWnd`, and lets Explorer start the agent. So the agent, and every program opened from Aero Start, does not belong to the job of the task.
- The value in the `Run` key stays. Where Windows allows no task, it is the way in; otherwise the second agent sees the mutex and ends.
- The agent looks after 15 and after 60 seconds whether all parts run. Restoring, removing and `Restore-WindowsLook.ps1` delete the task.

## Resources

- Taskbar, Start and gadgets use `RenderMode.SoftwareOnly` (`AeroApp.Run`). They are small and stand still most of the time; the graphics driver alone costs 50 MB for each process.
- Nothing asks Windows again and again when Windows can tell: `Sound.Listener` for the volume, network events, window events. `Bar.Refresh` compares before it touches a button.
- A timer wakes when something is due (`Gadget.Wait`). What does not move is drawn once and kept.
- `TermView` has one `DrawingVisual` for each line and one for the cursor. A line is drawn again when its number changes.

## Updates and releases

- The version is written in one place, `Directory.Build.props`. `build.ps1` passes it to the installer.
- **The installer lays an update over the old version** (`MajorUpgrade` after `InstallFinalize`). Windows Installer then skips files that are the same, and removes what the new version no longer has. This needs stable component IDs, which WiX derives from the place of each file: do not rename the install folder.
- **Setup never closes Explorer.** `AeroSkin.dll` and `AeroTray.dll` can be in use inside it. Restart Manager is off (`MSIRESTARTMANAGERCONTROL=DisableShutdown`), and the setup helper (`src/Setup`) renames files in use so that new ones fit in; Windows removes the old ones later. A second helper watches Explorer during the update and starts it if it is missing.
- The old version is removed last and stops the agent once more while it goes. The look is therefore refreshed after that, with `installer-apply keep`.
- **The library in Explorer must be able to leave.** `AeroSkin.dll` answers requests for folder pictures. Lists keep the answer for hours, so it has to be an object of Windows (`CLSID_SharedBitmap`), never one of ours. `tests/install/Test-Folders.ps1` checks who owns it. When an earlier library is still there, the agent tries again every second, and after a minute raises `Local\FrutigerAero.Skin.Leftover`.
- **The small window** is `FrutigerAero.exe /offer`. The agent only decides when there is a reason (`UpdateChoice.Wake`) and never goes online itself. The window ends without showing anything when there is nothing newer.
- **One list of programs:** `src/Core/OwnPrograms.cs`. A test compares it with the projects, the build script and the shortcuts of the installer, so that no program can be shipped without a link.
- `Updates` asks `api.github.com` for the newest release. It accepts a package only from the release page of this project, with the length and SHA-256 that GitHub states, and compares it again right before Windows Installer starts. This proves that the package is the published one. It does not replace a digital signature: whoever controls the GitHub account controls the updates.
- `.github/workflows/build.yml` builds every change, then installs the version before on a fresh machine, updates it and removes it (`tests/install/Test-Update.ps1`). A tag `v1.2.3` also publishes a release, with the notes from `CHANGELOG.md`.

To publish a version: change `Directory.Build.props`, write its section in `CHANGELOG.md`, push to `main`, wait for the green build, then push the tag.

## Building

`.\build.ps1 -GetTools` downloads the pinned .NET SDK 10.0.405 (SHA-512 checked) and WiX 5.0.2 into `.tools`. `.\build.ps1` compiles, tests, packages, validates and writes checksums. `-Assets` redraws the artwork. The drawing library needs the C++ build tools of Visual Studio 2022, which `-GetTools` does not download.

To try a build beside a real installation, set the environment variable `FRUTIGER_AERO_DATA` to an empty folder. The programs then keep their data there.
