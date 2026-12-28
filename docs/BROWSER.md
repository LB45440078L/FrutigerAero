# Aero Browser

A browser laid out as browsers were in the glass era: address and search on glass, tabs below them, one row with favourites and three menus, and a status bar at the foot. Pages are shown by Microsoft Edge WebView2, the engine built on Chromium that is part of Windows 11. Windows keeps it up to date by itself, so security fixes do not wait for a new version of this theme.

Start it from Aero Start. It becomes your default browser only if you choose it under **Settings > General > Choose the default browser**.

![The settings of Aero Browser, page Extensions](images/browser-settings.png)

## What it can do

| | |
|---|---|
| **Address** | Type an address or words to search for. The name of the site is dark and the rest is pale, so that you see where you are. Suggestions come from your own favourites and history only; nothing is sent while you type |
| **Tabs** | Move them by dragging. **Quick Tabs** (Ctrl+Q) shows all of them as pictures. Tabs in the background are put to sleep after a while |
| **Favourites** | Kept as ordinary files in the Favorites folder of Windows. Bring them from Edge, Chrome, Brave, Vivaldi or a bookmark file under **Settings > General** |
| **Page** | Save, print, send the link by e-mail, zoom, find words, view the source |
| **Safety** | InPrivate windows, delete the history, what the present site may do, cookies, privacy settings |
| **Tools** | Downloads, history, reopen closed tabs or the last session, full screen, extensions, settings |

A yellow bar below the menus tells you when a page wants something: open a window, know where you are, use the camera, show notifications. A page gets nothing before you answer.

## Settings

**Tools > Settings**, or Ctrl+comma. Everything works at once; the few choices that wait for the next start say so.

| Page | |
|---|---|
| **General** | What is shown at the start, home page, size of pages, bars, folder for downloads, favourites of another browser, default browser |
| **Appearance** | Light, dark, or the same as Windows. Darken pages that have no dark version. **Glass edges** make the frame and all bars transparent |
| **Search** | One service for words and one for pictures: DuckDuckGo (at first), Bing, Ecosia, Startpage, Google, Brave Search, Qwant, Wikipedia, or one that you add yourself |
| **Privacy and safety** | Encrypted connections, tracking protection, cookies of other sites, Global Privacy Control, passwords and forms, history, and what is deleted when the browser closes |
| **Cookies and sites** | Every site that has left cookies, with a button to delete them and a mark for those to be kept; what sites may ask for; what you have decided for single sites |
| **Extensions** | Add, turn off, set up and remove extensions |

To search for pictures, type into the search field, press its arrow and choose **Search pictures**, or select words on a page and click with the right button.

![Dark mode with glass edges](images/browser-dark.png)

## Extensions

Extensions from the Chrome Web Store and from Edge Add-ons work. Open the page of an extension in either store, and a yellow bar offers **Add to Aero Browser**. The button of the store itself stays grey, because it only works in the browser of its owner. A few that are used often can be added directly under **Settings > Extensions**. The puzzle piece in the toolbar opens their panels.

- Before anything runs you see in plain words what the extension may do, and decide.
- A package is accepted only with two valid signatures: that of its maker and that of the store.
- New versions come from the same store once a day and are used from the next start. A version that wants to do more than before waits until you agree. You can turn this off.
- Extensions do not run in InPrivate windows.

| Tried | Result |
|---|---|
| uBlock Origin Lite, uBlock Origin, Bitwarden, Dark Reader | Added from the store, panel opens and works on the page in front. Not signed in to Bitwarden |
| iCloud Passwords | Added from the store, its panel opens and asks for the code of iCloud for Windows. Pairing and filling in passwords have not been tried. It needs iCloud for Windows with Passwords turned on |

**uBlock Origin** (the full version) is built in an older way that Microsoft [is phasing out](https://www.malwarebytes.com/blog/news/2026/08/edge-is-dropping-older-extensions-affecting-popular-privacy-tools). It may stop working after an update of the engine. **uBlock Origin Lite** will go on.

Not everything of an extension can work here: numbers on its button and side panels are not shown. Its keyboard shortcuts have not been tried.

## Privacy

- The browser itself sends nothing to anybody. The search service is DuckDuckGo until you choose another one. If you have extensions, it asks their store once a day for new versions.
- It does not sign in with your Windows account, and it does not synchronise anything.
- SmartScreen, the protection of Microsoft against dangerous pages and downloads, is part of the engine and stays on. It may send addresses to Microsoft for checking.
- Pages are opened with encryption. When a site has none, the browser says so and asks before it goes on. Addresses in your own network are left alone.
- Cookies of other sites inside a page are blocked, and sites are told not to sell or share your data. Both can be turned off.
- Cookies and history can be deleted whenever the browser closes. If the computer was turned off first, it is done at the next start, before any page opens.
- Passwords are remembered only if you turn that on. The engine keeps them, encrypted for your Windows account.
- History, cookies and copies of pages are in `%LOCALAPPDATA%\FrutigerAero\browser`. Removing Frutiger Aero deletes them. Your favourites stay.
- In an InPrivate window nothing of this is kept. Your employer, school or internet provider can still see which sites you visit.

## Keys

| Keys | |
|---|---|
| Ctrl+L | Address |
| Ctrl+T, Ctrl+W, Ctrl+Shift+T | New tab, close tab, reopen it |
| Ctrl+Tab, Ctrl+1 to Ctrl+9 | Change the tab |
| Ctrl+Q | Quick Tabs |
| Alt+Left, Alt+Right | Back, forward |
| F5, Esc | Load again, stop |
| Ctrl+F, F3 | Find on this page |
| Ctrl+D, Ctrl+I | Add to favourites, show favourites |
| Ctrl+H, Ctrl+J | History, downloads |
| Ctrl+comma | Settings |
| Ctrl+N, Ctrl+Shift+P | New window, InPrivate window |
| Ctrl+Plus, Ctrl+Minus, Ctrl+0 | Zoom |
| Ctrl+P, Ctrl+S, Ctrl+U | Print, save, source |
| F11, F12 | Full screen, developer tools |

## What it cannot do

- There is no synchronisation and no translation.
- Protected films of paid services have not been tried and may not play.
- Google does not allow signing in to a Google account inside programs of this kind, so its sign-in page may refuse. It has not been tried.
- Open pages take as much memory as in Edge.
