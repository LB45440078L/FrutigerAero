# Changes

## 1.12.1 (28 December 2026)

**Fixed**

- **Aero Browser: Back is instant again.** After a few seconds on the start page the engine took memory for critically short, although it was not, and kept no page for going back, in any tab. Pages were loaded again instead.

## 1.12.0 (28 December 2026)

**Fixed**

- **The taskbar, Aero Start and the gadgets are there right after you sign in.** Windows starts the programs in its list one after the other and waits for each. The theme came last, on one PC 72 seconds after signing in. A task of your own account now starts it together with the desktop. It needs no administrator, and is removed with the theme. If you turn "Frutiger Aero" off under Settings, Apps, Startup, it stays off.
- If a part of the theme is missing after signing in, it is started again. The taskbar waits for the one of Windows instead of giving up.
- **All folders have the glass picture, in Explorer and on the desktop.** After "Change these too..." ordinary folders showed the picture of Windows 11 from medium size up, because Windows then keeps their picture in another place.

**New**

- **New folders**, drawn in the style of the late 2000s: pale yellow glass, two leaves with tabs, paper with blue labels. Contacts, Favourites, Links, Saved Games and Searches have their own.
- The Control Panel tells you when the folder picture shared by all programs is from an older version.

**Lighter**

- Taskbar, Aero Start and gadgets are drawn without the graphics card. The gadgets need about 65 MB instead of 120, an open Aero Start 78 instead of 109.
- The slide show gadget opened a large picture again every few seconds. It now keeps small copies.
- The taskbar asked for volume and Wi-Fi every five seconds. Windows now tells it about the volume, and Wi-Fi is asked every 30 seconds. Buttons are drawn only when something has changed.
- Aero Terminal draws only the lines that have changed: a fifth of the work while a program updates one line.

## 1.11.2 (28 December 2026)

Aero Browser is faster:

- **The first address opens at once.** The engine gets ready while you see the start page or a new tab. Before, it started only when you had typed an address: 0.6 seconds of waiting, now 0.15.
- **Back and forward come from memory** instead of loading the page again.
- **Pages with many files load faster.** Since 1.11.0 the privacy signal (Global Privacy Control) made the engine ask the program about every single file. The engine now adds it by itself. InPrivate windows still use the slower way, because the engine takes no rules there.
- The small picture for Quick Tabs is taken later, and only when there are several tabs. The toolbar no longer refreshes for every link under the pointer.

## 1.11.1 (28 December 2026)

- **Tabs of Aero Browser can be clicked.** A click on a tab did nothing: the code for dragging tabs took the mouse away before the click arrived. A tab now comes to the front as soon as the button goes down.
- **No glass pane stays behind when a program is closed.** Discord and other framed programs could get two frames at once when they started. The second one was forgotten, stayed on the screen, and could not be closed. A window now gets exactly one frame, and a frame whose program is gone removes itself within a second.

## 1.11.0 (28 December 2026)

Aero Browser grows up, and stays as simple as before.

**New**

- **A window with all settings** of the browser: Tools, Settings, or Ctrl+comma.
- **Extensions** from the Chrome Web Store and Edge Add-ons, such as uBlock Origin Lite, uBlock Origin, Bitwarden, Dark Reader and iCloud Passwords. Open their page in the store and the browser offers to add them. You see what they may do first, the signatures of maker and store are checked, and new versions come by themselves. [What works and what does not](docs/BROWSER.md#extensions)
- **Search services for words and for pictures**, chosen apart: DuckDuckGo at first, or Bing, Ecosia, Startpage, Google, Brave Search, Qwant, Wikipedia, or your own.
- **Dark mode for the browser alone**, if you like, with the strip at the top dark as well. Pages without a dark version can be darkened.
- **Glass edges:** the frame around the page and all bars become transparent.
- **Safer by itself:** pages are opened with encryption, and the browser asks before it goes on without. Cookies of other sites are blocked. Sites are told not to sell or share your data.
- **Cookies** are listed by site. Delete those of one site or of all, or let them go whenever the browser closes, except for sites you want to keep.
- What sites may never ask for, the folder for downloads, the size of pages, and what is shown at the start can be chosen.

**Fixed**

- A page that closes itself, as sign-in windows do, closed the whole browser window with all its tabs. Now only its tab goes.
- Open pages and the history were saved only after three quiet seconds. A page that never rested could put that off for ever, and then they were missing after a crash.
- In dark mode, pages that name no background showed black words on dark grey. They are on white again, as in other browsers.
- Check boxes in all programs of the theme did nothing when a screen reader switched them.

## 1.10.1 (28 December 2026)

**Fixed**

- **Programs kept their old icon after the update, and nothing said why.** Shortcuts such as those of AutoCAD, Creo, Inventor, MATLAB, RustDesk and Steam often belong to all users of the PC, and changing them needs an administrator. The small window that offers this could be put off for half an hour when the Aero Control Panel was open, as it is after every update. It now comes within minutes.
- **The offer can also be seen in the Aero Control Panel**, at the top of Theme, Desktop, and Updates and about, for as long as programs still have their old icon.
- Programs on the desktop are named first.
- One damaged or read-only shortcut no longer stops the others from getting their icon, and a shortcut that Windows does not let us save is reported instead of being called done.

## 1.10.0 (28 December 2026)

**New**

- **90 new icons for programs**, 187 in all. They cover [150 programs that people often use](docs/PROGRAMS.md): games, office, development, drawing and 3D, Adobe, CAD and engineering, reading, music, and everyday helpers.
- **Programs that kept their old icon.** RustDesk, Steam, AutoCAD and others put their shortcut on a desktop that belongs to all users of the PC, which only an administrator may change. A small window now names these programs and offers to do it, once. You can undo it under **Desktop** in the Aero Control Panel.
- **Pointers drawn anew.** They have the material and the light of the icons, a cleaner hand, and a glass ring in which light runs round smoothly while you wait. There are two more, for choosing a place and a person.
- **Midnight Lagoon**, a wallpaper for dark mode: the bay by moonlight, with glowing water. When you turn on **Dark apps**, a link offers it.

**Changed**

- Thunderbird and PyCharm have icons of their own.
- A shortcut that starts a certain game through a launcher keeps the picture of that game.

## 1.9.1 (28 December 2026)

Version 1.9.0 was not published. This one holds everything that was planned for it.

**New**

- **Every icon is drawn anew.** 97 icons for programs and 91 for folders, drives, files, settings and signs. They are now modelled from materials such as glass, lacquer, paper and chrome, and lit by one lamp, instead of being painted with a shine on top. Programs have an outline of their own where their mark allows it, and small sizes have simpler drawings.
- **No more icons of Windows between ours.** The Aero Control Panel, Aero Explorer and the programs with Aero icons now show icons of this theme where they used older ones of Windows.
- **Aero panels at the taskbar.** Hidden icons, language, network, sound, battery, clock and notifications open in glass panels of the theme. You can choose a wireless network, turn Wi-Fi and Bluetooth on or off, set the volume of each program, change the power plan and the brightness, and read or clear notifications. Switch it off under **Taskbar and Start**.
- **Aero Browser.** The web in the look of the glass era, with the Chromium engine of Windows: tabs on glass, Quick Tabs, favourites, InPrivate windows, tracking protection and downloads. It becomes your default browser only if you choose it. [Guide](docs/BROWSER.md)
- **A small window tells you about new versions.** It asks once whether it may look every day. Then it appears above the clock when there is a newer version, with **Update**, **Later** and **Skip this version**. Nothing is downloaded or installed before you press a button.
- **Every Aero program is easier to find.** A link on the desktop, **Aero programs**, opens a folder with all of them. Aero Search now lists programs too, and both searches know other words: "internet" finds Aero Browser, "widgets" finds Aero Gadgets.
- **How the icons are made** is written down in a [guide](docs/ICONS.md), so that new ones fit in.
- **Windows shortcuts open Aero panels.** Windows+A, N, S, Q, W, I, X and Windows+1 to 0 open the panels, search, gadgets and settings of the theme while the Aero taskbar runs. The volume keys show an Aero display.
- **Quick settings, displays, and a menu for the Start button** as Aero panels.
- **Lists of recent files at the taskbar buttons.** Right-click a button. You can pin, unpin and drag buttons to another place.
- **Bluetooth, Language and Notifications** are now pages of the Aero Control Panel, so fewer links lead to the Settings app.
- **Menus.** Right-click menus have the icon column of the glass era in Aero programs, and the full menu without "Show more options" is now part of the look Frutiger Aero. The menu of the desktop opens the Aero pages for display and personalisation.
- **Glass lock screen picture.** Your wallpaper with a pane of glass behind the clock. Windows Spotlight pauses meanwhile and returns when you turn this off.
- **Written design rules.** [Design system](docs/DESIGN-SYSTEM.md) says what the style is and what it is not. Automated tests check colours, corners, typefaces, movement and every icon against it.

**Fixed**

- **The screen turned black during an update**, and Windows had to be restarted. Setup closed Explorer because a part of the theme was in use inside it, and could not start it again. Setup now moves files in use aside, never closes Explorer, and starts it if it is ever missing.
- **Folders on the desktop went back to the look of Windows after an update.** Windows still held pictures of the earlier version, so the earlier library could not leave Explorer and the new one did not enter. Such pictures now belong to Windows. If an earlier version is still held, the theme waits for it, and after a minute offers to restart File Explorer. This happens once with the update to this version.
- Folders in the preview of Aero Search stood upside down.
- "Aero Notepad" found nothing in Aero Start while it opens in place of the Windows program.
- Pale icons of programs could not be seen among the hidden icons.

**Know before you use it**

- The PIN field and the sign-in screen stay as Windows draws them. Changing them would need administrator rights and weaken the protection of your PC.
- Pop-up messages, Windows+K, Windows+P, window layouts, the brightness display and the security screen are still drawn by Windows. **Privacy** and a few rare settings still open in the Settings app.
- To show the icons of running programs and to take over the shortcuts, the taskbar loads a small listener, `AeroTray.dll`, into Explorer and the shell host of Windows through a documented hook. It changes no file of Windows and leaves when the Aero taskbar ends. Then the shortcuts work as before. You can turn the shortcuts off under **Taskbar and Start**.
- Notifications are read from Windows on your PC and are neither stored nor sent.

## 1.8.0 (27 December 2026)

The first version published on GitHub.

**New**

- **Check for updates.** Aero Control Panel > **Updates and about** looks for a new version on GitHub, shows what is new, fetches the package, checks it and installs it when you agree. It can also look once a day when the window opens; that is off at first.
- **Setup recognises an installed version** and offers to update it. Only files that have changed are replaced. Your look, settings, mail accounts and the backup of your original Windows appearance stay as they are.
- **Credits for the icons.** Every icon that follows the idea of another company's logo now names that company, in the program and in [TRADEMARKS](TRADEMARKS.md).
- `aeroctl updates` asks for a new version from the command line.

**Fixed**

- An update turned the theme on again for people who had turned it off.
- The Aero Control Panel stayed open during an update and kept its file in use.
- Aero Mail could ask for a password again when Windows was only slow to hand it over, and could leave parts of a long sign-in behind when it was removed.
- The first message opened in Aero Mail could stay blank.
- A sign-in was lost when the browser closed the connection before the last page had been sent.

**Know before you use it**

- An update closes all Aero programs, also Aero Terminal with the commands running in it.
- When you update from 1.7.0 or older, use the new package once by hand. From then on the program can do it.

## 1.7.0 (27 December 2026)

**New**

- **Setting up mail starts with your address.** Aero Mail finds out whether Gmail, Outlook, iCloud, Yahoo or another service keeps your mail, also behind the address of a school or company.
- **You sign in inside Aero Mail.** Microsoft's sign-in opens in a window of its own. For Gmail, Google's page for app passwords opens next to a field to paste the password in.
- **Gmail on the web** inside Aero Mail, for accounts without app passwords.
- **Accessibility.** F6 moves between the parts of the window, F1 shows all keys, screen readers hear results, errors and progress, and every program follows the text size and contrast themes of Windows.
- **Open source** under the BSD 3-Clause licence.

**Changed**

- **New icons.** Icons for Microsoft programs are now drawings of our own that show the kind of program, not a logo. Folders are new as well.
- **Two looks have new names.** Classic Aero is now Classic Glass, and Vista Glass is Deep Glass. Your choice is kept.

**Fixed**

- **Progress bars ran over their right edge** in the Store and other programs. The light now stays inside at every size.
- The Store bar flickered when it reached the end.
- Pressing Cancel when asked whether to delete a message still closed its window.
- Libraries of Windows are now loaded from its system folder only.

**Know before you use it**

- Google does not allow its program sign-in inside other programs. That one way, with a Google ID of your own, still uses the browser.
- Signing in was not tested with real accounts.

## 1.6.0 (27 December 2026)

**New**

- **Aero Mail,** a mail program for several mailboxes at once: Gmail, Outlook, iCloud, Yahoo and any other mailbox with IMAP. Folders, search, offline reading, drafts, attachments, new-mail notices and undo. See the [guide](docs/MAIL.md).

**Fixed**

- **Windows could not always be dragged by the glass frame** of Discord and similar apps. The frame asked the app to move itself, which failed while the app was busy or in the background. It now moves and sizes the window itself, and snaps to the edges of the screen.
- **Some folders kept the Windows 11 icon,** among them folders on the desktop and those whose name starts with a dot. With "Aero buttons, scroll bars and icons" turned on, File Explorer and the desktop now show the Aero folder at every size.

**Know before you use it**

- Outlook opens as Outlook on the web inside Aero Mail. To have it in the normal message list, you need your own program ID from Microsoft.
- Gmail, iCloud and Yahoo need an app password.
- Aero Mail opens in place of the Outlook app only after you have set up an account in it.
- Folders no longer show a preview of what is inside while the Aero icons are on.
- The frame cannot move programs that run as administrator.

## 1.5.1 (27 December 2026)

**Fixed**

- **Aero Terminal did not find commands such as `claude`, `code` or `npm`** after some updates. The programs of the theme used the list of command folders (PATH) of whatever had started the installer. They now read it from Windows when they start, before they open something, and for each new terminal tab.

## 1.5.0 (26 December 2026)

**New**

- **A Frutiger Aero theme for Vencord,** for people who already use this modified Discord: glass panes over a blue and green sky, glossy buttons, glass window buttons and scroll bars, in light and dark. It uses your accent colour. Off by default, under **Other programs** in the settings.

**Know before you use it**

- The switch puts the file `FrutigerAero.theme.css` in the themes folder of Vencord. You then turn the theme on in Discord under **Settings > Vencord > Themes**.
- The terms of Discord do not allow modified apps. Frutiger Aero does not install, change or update Discord or Vencord.
- Turning the switch off, or removing Frutiger Aero, deletes the file. A file you edited stays.
- Updates of Discord can rename parts of its window. Those parts then look as before until the theme is adapted.

## 1.4.0 (26 December 2026)

**New**

- **Eight Aero programs:** Calculator, Notepad, Paint, Photo Viewer, Snipping Tool, Task Manager, Terminal and Store. Aero Start and the Aero taskbar open them in place of the Windows versions. Right-click an entry to open the Windows version once, or choose for each program on the page **Aero programs**.
- **Glass title bars** with glass buttons on every window of the theme, and glossy scroll bars, tabs, tables and menus.
- **Settings, Media Player, Command Prompt and PowerShell** open the Aero Control Panel, the classic Windows Media Player (which Windows still contains) and Aero Terminal.
- **66 more program icons,** 96 in all.
- **Terminal from a folder:** type `cmd` or `powershell` in the address bar of Aero Explorer, or press Ctrl+Shift+T.

**Fixed**

- **Frames around Discord and other apps were out of place** on a display with another scale than the one the PC started with. The programs of the theme did not know the scale of each display. This also affected the taskbar, gadgets and Start.
- The frame now joins the app without a gap and moves with it.
- The background agent ended with an error each time it was closed. Three of those within 15 minutes, for example after several updates, turned the glass effects off.
- New Aero Explorer windows no longer open exactly on top of each other.

**Changed**

- **No screen saver by default.** This update turns Aero Bubbles off and brings back what you had before. You can turn it on again on the Desktop page.

**Smoother**

- Aero Start waits in the background and opens in about 0.03 seconds. It uses 114 MB after use, where 1.3 used up to 362 MB.
- Gadgets need about half the processor time, and nearly rest while other windows cover them.
- One set of rules for all movement. Turning off animations in Windows turns off all of it.

**Know before you upgrade**

- The programs of Windows stay installed and unchanged. Ctrl+Shift+Esc, Windows+number and links in other programs still open them.
- The Store installs programs from the package list of Windows (winget), after you confirm each one. It does not replace your Microsoft account, purchases or games.
- An update closes open Aero programs. Unsaved text and pictures are put in **Documents\Rescued by Frutiger Aero**. Programs running in Aero Terminal end.
- What is inside Discord and other modern apps does not change, only the frame around them.

## 1.3.0 (23 December 2026)

**New**

- **Aero Explorer.** A file manager with glass, breadcrumb bar, command bar, tabs, search and a details pane. It opens for folders, drives, desktop places and Windows+E. The file list itself is the one of Windows, so copying, menus, cloud files and undo work as always.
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
- **Aero Gadgets.** Clock, Calendar, CPU Meter, Slide Show, Notes, Picture Puzzle, Drives, Weather, Feed Headlines and Currency, free on the desktop or in a sidebar.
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
