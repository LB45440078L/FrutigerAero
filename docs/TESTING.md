# Testing

The live tests of version 1.0.0 ran on 23 December 2026 on one PC: Windows 11 Home 26H2, build 26300.10253, x64, 1920×1200, Intel graphics. No virtual machine was available, so live tests ran on the real desktop with the owner's consent and a separate registry copy.

## Results

| Area | Test | Result |
|---|---|---|
| Automated suite | 39 tests: exact restore for four looks, switching looks, failure after 0, 1, 17, 40 and 70 writes, interruption, damaged backup, protected values, contrast theme, recovery script, artwork, text contrast | 39 of 39 pass |
| Package | Windows Installer validation | One expected notice, ICE61, because same-version upgrades are allowed |
| Install | Silent, with a look and with "change nothing"; setup dialogs opened and cancelled | Pass, 3 to 6 seconds |
| Upgrade | Over an active theme | Pass. Look and original backup kept, one entry in Installed apps |
| Repair | A program file deleted first | Pass, file back, look kept |
| Failed install | Package built to fail after the theme was applied | Pass, original look back, nothing registered, next install works |
| Uninstall | With the theme active; about 20 registry areas, wallpaper, effects, colours and files compared with a snapshot | Pass. Only Windows' own wallpaper-cache stamps differ |
| Recovery script | All programs deleted, then the script run | Pass, slide show included |
| Settings | Glass, Mica, tint and stock frames, corners, excluded app, light and coloured taskbar, alignment, small buttons, slide show, animations off, repair of a changed value | Pass |
| Right-click menu | Windows 11 menu before, full menu after Classic Glass (then called Classic Aero) and an Explorer restart | Pass |
| Explorer restart | Agent keeps running, gloss returns | Pass |
| Full screen | Gloss hides and comes back | Pass |
| Agent failure | Ended abruptly several times | Pass. Switches itself off after repeated failures; Repair turns it on |
| Aero Start | Ctrl+Alt+Space opens and closes it | Pass, about 0.35 s |
| Screen saver | Preview, full screen, closes on a key | Pass |

## Version 1.12.0

| Check | How | Result |
|---|---|---|
| Automated suite | 631 tests. 5 need the mail server and were skipped in the last run | 626 pass |
| Folders | A window of Aero Explorer on a PC with the administrator step, before and after | Before: 23 folders with the look of Windows 11. After: none |
| Start at sign-in | A task made, run and removed on a real PC. On GitHub: agent ended, task run, all parts back, switch of Windows respected, task gone after removal | See the workflow |
| Terminal | One line changes ten times a second | 20 ms of CPU per second, before 100 |

## Version 1.10.1

| Check | How | Result |
|---|---|---|
| Automated suite | 621 tests. 5 need the mail server and were skipped in the last run | 616 pass |
| Shortcuts of real programs | Copies of the shortcuts of AutoCAD, Creo, Inventor, MATLAB, RustDesk and Steam: each gets its icon and keeps its target | Pass |

## Version 1.10.0

| Check | How | Result |
|---|---|---|
| Automated suite | 573 tests. 5 need the mail server and were skipped in the last run | 568 pass |
| New icons | Every design rule for all 280 icons in 9 sizes; looked at on white, glass and dark | Pass |
| Pointers | Windows loads all 17 at every scale. The moving ones were drawn picture by picture by Windows | Pass |
| Icons shared by all users | On a fresh machine in the GitHub workflow: the window names the program and does not ask twice, the shortcut gets its icon, and gets its old one back | Pass |

Not tested: the new icons beside the real programs. Few of the 150 were installed on the PC used for development. They are recognised by the names of their files.

## Version 1.9.1

Run on 27 December 2026.

| Area | Test | Result |
|---|---|---|
| Automated suite | 552 tests. 5 need the mail server and were skipped in the last run | 547 pass |
| Programs and links | After an update from 1.8.0: 16 programs, each with a link in the Start menu that Windows lists, and one link on the desktop to all | Pass |
| Folder pictures | A program of its own asks the library for the picture of a folder and looks who owns it | Pass. With the library of 1.8.0 the check fails, as it should |
| Hand-over of the glass library | On a fresh machine in the GitHub workflow, with Character Map in place of Explorer and an imitated leftover: the agent waits, then enters once, and leaves again | Pass |
| Small window for updates | Asks once, keeps the answer, stays away without a newer version. Fetching, a wrong package, skipping: with a sample package | Pass |
| Aero Browser | With its real engine and a web server on the same machine: pages, tabs, blocked pop-ups, location refused, download, favourites, end by force and restart, private window leaves nothing on disk | Pass, 26 checks. With real keys, full screen and menus 7 more, in the GitHub workflow |
| Speed of Aero Browser | The engine is there before the first address; back comes from memory and asks the site for nothing; InPrivate windows send the privacy signal | Pass, 5 checks |
| Tabs of Aero Browser with the real pointer | In the GitHub workflow: a click on every tab, dragging, the cross of a tab behind, the middle button | Pass |
| Glass frames of programs that come and go | `Test-Frames.ps1`: a program that shows itself again while it is asked for its icon, then is closed or ended by force | Pass, 14 checks. On Windows 11, 1.11.0 fails 12 of them; on the Windows Server of GitHub the double frame does not appear even with 1.11.0, so only a run on Windows 11 proves this |
| Settings and extensions of Aero Browser | The same way, with an extension made for the test: settings pages, cookies deleted by site and at the end, also after a crash, dark pages, darkened pages, cookies of other sites with the block on and off, the signal against selling data, a page that closes itself, panel, tab, options, off, on, removed, not in private windows | Pass, 33 checks |
| Extensions from the real stores | uBlock Origin Lite, uBlock Origin, Bitwarden, Dark Reader and iCloud Passwords, added through the settings window with a separate profile. Their panels were looked at | Pass on one PC. No account was signed in, and iCloud Passwords was not paired |
| Encrypted connections | `http://example.com` opens encrypted; `http://http.badssl.com` has no encryption: the browser says so and opens it after a click | Pass |
| Packages of extensions | Signed for the test, then changed in one bit, cut, signed by others, named after others, with files that point outside their folder | All refused |
| Design rules | Every icon in every size, and the source of all programs, against [DESIGN-SYSTEM](DESIGN-SYSTEM.md) | Pass |
| Update while a part of the theme is in use inside Explorer | On a fresh Windows Server 2025 in the GitHub workflow | Pass, Explorer is never closed. With the earlier way of setup the same test hung until the limit of 45 minutes |
| Taskbar panels | Over a real Explorer in the GitHub workflow: open, close, a program's icon appears, is renamed, is clicked and disappears, the listener leaves | Pass |
| Lock screen picture | Set and put back through Windows in the GitHub workflow | Pass |
| Panels under a contrast theme, in dark mode and with text at 150 % | Drawn and looked at | Pass |

Not tested: the small window with a real newer release, the offer to restart File Explorer after a real leftover, the update on a desktop edition of Windows 11, the battery, brightness, wireless and language panels with real devices, notifications of real programs, more than one display.

## Version 1.8.0

Run on 27 December 2026. The installation was tested by GitHub on a fresh Windows Server 2025, not on a desktop edition.

| Area | Test | Result |
|---|---|---|
| Automated suite | 448 tests, 5 of them need the mail server | 448 pass |
| Update from 1.7.0, theme on | One entry in Installed apps, look kept, original values still in the backup, agent running again | Pass |
| Update from 1.7.0, files | 219 files: 195 were the same and were not written again, 24 changed | Pass |
| Update from 1.7.0, theme off | Through the setup window, which names both versions | Pass, the theme stays off |
| Older package over a newer one | | Refused, nothing changed |
| Repair and removal | | Pass, nothing left |
| Check for updates | Answers of GitHub, wrong or shortened packages, detours to other addresses, no connection | Pass |

The following ran on a Windows 11 PC, with a mail server on the same machine.

| Area | Test | Result |
|---|---|---|
| Aero Mail, interface | Three scripts with 64 checks: accounts, reading, writing, search, folders, sign-in pages | Pass. Up to two checks that look up mail servers on the internet failed in 2 of 4 runs, while single requests on that connection took 6 to 8 seconds |
| First message | Opened in a new process, 9 times after the correction | Shown every time. Before, it stayed blank in about half the runs |
| Page viewer alone | Started hidden, hidden during the start, hidden later | Blank in 10 of 10 only when started hidden, in none of the other 60 |

Not tested: an update from inside the program with a published release, a real update on a desktop edition of Windows 11 with version 1.8.0, an update while the connection breaks off.

`tests/install/Test-Update.ps1` repeats the installation test. It changes the desktop it runs on, so it refuses to start outside the GitHub workflow.

## Version 1.7.0

Run on 27 December 2026 from the build folder with separate data and invented mailboxes.

| Area | Test | Result |
|---|---|---|
| Automated suite | 416 tests: 411 run on their own, 5 need the mail server | 416 pass |
| Progress bar | Drawn at widths of 60, 110, 220 and 552 pixels, nothing outside its edges; moves while seen, rests when hidden | Pass |
| Finding the mail service | Real look-ups for `microsoft.com` and `google.com`, and made-up answers, also false ones | Pass |
| Setting up mail | Address first, wrong password, servers kept, account works | Pass |
| Sign-in pages | Those of Microsoft and Google open inside Aero Mail and show their address | Pass. Signing in not tried |
| Accessibility | Names, headings, announcements, contrast colours, larger text | Pass, checked by program. Not listened to |
| All programs | Interface tests of the earlier versions repeated | Pass |
| Package | Windows Installer validation | One expected notice, ICE61 |

One fault was seen once and not again in seven repeats: after an account had been set up, its folders did not appear. Its cause is not known.

Not tested: a real mailbox of Gmail, Outlook, iCloud or Yahoo; a sign-in with an ID of one's own; **Sign in with the account I use for Windows**; the F6 key by hand; the GitHub workflow, which had not run at that time; the 1.7.0 package installed on a desktop.

## Version 1.6.0

Run on 27 December 2026 from the build folder with separate data. The mail server was GreenMail on the same PC, with invented mailboxes.

| Area | Test | Result |
|---|---|---|
| Automated suite | 363 tests: 358 run on their own, 5 need the mail server | 363 pass |
| Aero Mail | Set-up, wrong password, list, folders, reply with original, attachments, delete, search, new mail, no password on disk | Pass, 209 MB |
| Aero Mail, safety | Remote pictures blocked and nothing fetched until asked; false sender; risky attachments | Pass |
| Aero Mail, trouble | Server gone and back, message waiting to be sent, unsaved message when the program is told to end, account removed | Pass |
| Outlook on the web | Microsoft's sign-in page opens and shows its address | Pass. Signing in not tried |
| Folder icons | Medium and large, ordinary and special folders, icons back after leaving | Pass in test windows |
| Glass frame | Dragging and sizing by the frame around a test window that is busy or behind | Pass. Real Discord not tried |
| Other programs | Interface tests of 1.4 and 1.5 repeated | Pass |

Not tested: a real mailbox of Gmail, Outlook, iCloud or Yahoo; browser sign-in with a real ID (only against an imitation); the notice for new mail on the real desktop; several displays.

Tests that open menus close each other's menus when they run at the same time. They run one after the other.

## Version 1.5.1

Run on 27 December 2026.

| Area | Test | Result |
|---|---|---|
| Automated suite | 238 tests, 6 of them new for the environment | 238 pass |
| Aero Terminal | Started with a PATH that lacks the folders of the user, as after the update to 1.5.0; looks for `claude` | Found in the first and in a second tab |

## Version 1.5.0

Run on 26 December 2026.

| Area | Test | Result |
|---|---|---|
| Automated suite | 232 tests, 9 of them new for the Vencord theme | 232 pass |
| Vencord theme, names | Every class name and variable it uses exists in the style sheets of Discord of that day | Pass |
| Vencord theme, look | Mock-up of a Discord window with those style sheets, light and dark, drawn by Edge | Pass, picture below. The real window was not photographed, because it shows private messages |
| Vencord theme, contrast | Eight kinds of text on ten surfaces and on three panes over the darkest and lightest background | At least 4.5 to 1 |
| Vencord theme, removal | By the settings and by the recovery script; an edited file | Removed; the edited file stays |
| Frame around the real Discord | Position on one display, not moving | 7 pixels at the sides and below, 30 above |

![Mock-up of Discord with the theme, light and dark](images/vencord.png)

## Version 1.4.0

Run on 26 December 2026 from the build folder with separate data, in windows that stay behind all others, operated through the accessibility interface. The package was then installed over 1.3.0 on the real desktop: 17 to 20 seconds, settings kept, screen saver removed, and the pinned Microsoft Store button opened Aero Store and grouped its window. Frames around the real Discord were not checked, because Discord was not open.

| Area | Test | Result |
|---|---|---|
| Automated suite | 223 tests | 223 pass |
| Calculator | Sums, root, second window in the same process | Pass, 125 MB |
| Notepad | Line ends, saving, question before losing text, rescue when told to end | Pass, 133 MB |
| Paint | Open, rotate, save, undo, question before losing a picture. Drawing with the mouse was not tested | Pass, 136 MB |
| Photo Viewer | Next, wrap around, damaged file, file stays free for others | Pass, 138 MB |
| Snipping Tool | Selection sheet over all displays, cancel. The test used a drawn stand-in for the screen | Pass, 185 MB |
| Task Manager | Lists, ends one test process after asking | Pass, 172 MB, 1.5 to 4 % of one core |
| Terminal | Command, accents, 20,000 lines in 2 to 4 s, tabs, no shell left behind | Pass, 160 MB |
| Store | Search, asks before installing, cancel, failed hash check. With a stand-in for winget that installs nothing | Pass, 185 MB |
| Aero Start | Ready in the background; opens in 26 to 39 ms, 257 ms the first time; closes in 16 to 23 ms | Pass, 114 MB |
| Gadgets | 25 s beside the installed 1.3 | 1.9 % of one core, 1.3 used 3.9 % |
| Frames | Around a test window: moving 0 pixels off, resizing 16 at worst, 0 afterwards | Pass. Real Discord not tried |
| Aero Explorer, Control Panel | Tests of 1.3 repeated | Pass |

Explorer and Control Panel tests can fail when several programs are tested at once and compete for the processor. They pass alone.

## Version 1.3.0

The programs were started from the build folder with separate data, while the PC was locked. They were operated through the accessibility interface, not with mouse and keyboard. The owner installed the package later the same day.

| Area | Test | Result |
|---|---|---|
| Automated suite | 134 tests, 31 of them new: folder entries, command lines, rules for styling, icon list | 134 of 134 pass |
| Aero Explorer | Open, select, open a subfolder in place, back, forward, breadcrumb, search, `/select`, three folders at once | Pass, 168 MB with 5 windows |
| Aero Control Panel | Start at a page, links, back, search, program list, second start moves the open window | Pass, 107 ms to change page from outside |
| Windows settings | Current value of 19 settings written back | All accepted, nothing changed |
| Aero Frames | Position, order, moving, maximise, minimise, end of the app, exit | Pass, follows within about 50 ms |
| Styling a program | Enter, leave, program goes on, crash remembered, no other program touched | Pass in a test program: in after 0.6 s, out after 1.6 s |

## Version 1.1.0

The new programs were run as ordinary windows with a separate data folder. **The 1.1.0 package has not been installed yet**, so its look on the real desktop and the upgrade from 1.0.0 are untested. The installation results above are for 1.0.0.

| Area | Test | Result |
|---|---|---|
| Automated suite | 71 tests: the 39 from 1.0.0 and 32 for search, gadget data, the new registry entries and uninstalling | 71 of 71 pass |
| Aero Search | Words, filters, a file that appears and disappears, search in one folder, second start, names of all controls | Pass |
| Aero Start | File results, link to all results | Pass |
| Gadgets | 8 gadgets placed and saved, one saved off screen comes back, sidebar on and off, add and remove, focus not taken, real weather, news and exchange rate | Pass |
| Aero Flip | 5 windows, one minimised: next, choose with Enter, close with Esc | Pass |
| Agent | Both new shortcuts, starts and stops gadgets, stops every program on request | Pass |

| Item | Measured on this PC |
|---|---|
| Index of the user's folder, 391,000 items | 3.7 s the first time, 0.7 s when Windows has the folders in memory, 21 ms from the saved copy |
| One search in it | 3 to 6 ms |
| One search in 1,000,000 made-up names | 15 to 38 ms |
| Clock gadget, CPU Meter gadget | About 1.4% and 0.2% of one processor core |
| Gadgets, private memory | 128 MB with 8 gadgets |

## Performance

| Item | Measured |
|---|---|
| Agent, idle | No measurable CPU in 15 s, 25 MB private memory |
| Screen saver, full screen | 1.6 s CPU in 5 s, 128 MB |
| Installer size | 11.5 MB |

## Not tested

Windows 11 Pro · other Windows builds · ARM64 · several displays or mixed scaling · battery mode · a real Windows update · a real sign-out and sign-in or restart · Safe Mode · screen readers · Aero Start power commands · dragging gadgets by mouse · gadgets after Show desktop · the "Also look inside files" switch in the window (the query behind it works) · sounds by ear · pointers by eye on the live desktop · every button of the settings app by hand.

## Repeating the tests

`.\build.ps1` runs the automated suite. The interface tests were run with scripts of the developer that are not part of the repository. The suite works in a temporary registry key and does not change the desktop. For another PC: run `aeroctl check`, install with each look, then uninstall and confirm that the desktop is back.

## Version 1.2

- Automated: 103 of 103 pass.
- Aero taskbar, live on the desktop: takeover in under a second once Windows has checked the new file, focus untouched, all system panels, previews, right-click menu, Esc, jump list, Windows+T, polite exit. After a forced crash the Windows taskbar was back in 56 ms.
- Windows key, with a small test program: opens on a tap of 15 to 200 ms; not after a long press or in a combination. A combination of about 6 ms in all, faster than a hand, also opened the menu.
- Shortcuts: dry run on copies of 44 real ones.
- **Not tested:** the installed 1.2.0 package, the upgrade, the administrator step, glass in Terminal, a hung taskbar, several displays, full-screen games.

## Pictures

All pictures are drawn by the programs themselves with made-up names and data (`<program>.exe /render <place>`). No screen was photographed.

| | |
|---|---|
| ![Theme page, light](images/theme.png) | ![Theme page, dark](images/theme-dark.png) |
| ![Taskbar page](images/settings-taskbar.png) | ![Other programs](images/other-programs.png) |
| ![Welcome page of Aero Mail](images/mail-welcome.png) | ![Writing a message](images/mail-compose.png) |
| ![Setting up Gmail](images/mail-gmail.png) | ![Setting up Outlook](images/mail-outlook.png) |
| ![Calculator](images/calculator.png) | ![Notepad](images/notepad.png) |
| ![Snipping Tool](images/snipping-tool.png) | ![Frame around an app](images/app-frame.png) |
| ![Gallery of gadgets](images/gallery.png) | ![Screen saver](images/screen-saver.png) |

More pictures are in the [README](../README.md#pictures).
