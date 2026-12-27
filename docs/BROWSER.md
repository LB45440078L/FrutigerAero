# Aero Browser

A browser laid out as browsers were in the glass era: address and search on glass, tabs below them, one row with favourites and three menus, and a status bar at the foot. Pages are shown by Microsoft Edge WebView2, the engine built on Chromium that is part of Windows 11. Windows keeps it up to date by itself, so security fixes do not wait for a new version of this theme.

Start it from Aero Start. It becomes your default browser only if you choose it under **Tools > Make this the default browser**.

## What it can do

| | |
|---|---|
| **Address** | Type an address or words to search for. The name of the site is dark and the rest is pale, so that you see where you are. Suggestions come from your own favourites and history only; nothing is sent while you type |
| **Tabs** | Move them by dragging. **Quick Tabs** (Ctrl+Q) shows all of them as pictures. Tabs in the background are put to sleep after a while |
| **Favourites** | Kept as ordinary files in the Favorites folder of Windows. Bring them from Edge, Chrome, Brave, Vivaldi or a bookmark file with **Tools > Bring favourites from another browser** |
| **Page** | Save, print, send the link by e-mail, zoom, find words, view the source |
| **Safety** | InPrivate windows, tracking protection in three steps, delete the history, see and change what a site may do |
| **Tools** | Downloads, history, reopen closed tabs or the last session, full screen, home page, search service |

A yellow bar below the menus tells you when a page wants something: open a window, know where you are, use the camera, show notifications. A page gets nothing before you answer.

## Privacy

- The browser itself sends nothing to anybody. The search service is DuckDuckGo until you choose another one with the arrow beside the search field.
- It does not sign in with your Windows account, and it does not synchronise anything.
- SmartScreen, the protection of Microsoft against dangerous pages and downloads, is part of the engine and stays on. It may send addresses to Microsoft for checking.
- Passwords are remembered only if you turn that on in **Safety**. The engine keeps them, encrypted for your Windows account.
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
| Ctrl+N, Ctrl+Shift+P | New window, InPrivate window |
| Ctrl+Plus, Ctrl+Minus, Ctrl+0 | Zoom |
| Ctrl+P, Ctrl+S, Ctrl+U | Print, save, source |
| F11, F12 | Full screen, developer tools |

## What it cannot do

- There are no extensions, no synchronisation and no translation.
- Protected films of paid services have not been tried and may not play.
- Google does not allow signing in to a Google account inside programs of this kind, so its sign-in page may refuse. It has not been tried.
- Open pages take as much memory as in Edge.
