# Testing

All live tests ran on 23 December 2026 on one PC: Windows 11 Home 26H2, build 26300.10253, x64, 1920×1200, Intel graphics. No virtual machine was available, so live tests ran on the real desktop with the owner's consent and a separate registry copy.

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
| Right-click menu | Windows 11 menu before, full menu after Classic Aero and an Explorer restart | Pass |
| Explorer restart | Agent keeps running, gloss returns | Pass |
| Full screen | Gloss hides and comes back | Pass |
| Agent failure | Ended abruptly several times | Pass. Switches itself off after repeated failures; Repair turns it on |
| Aero Start | Ctrl+Alt+Space opens and closes it | Pass, about 0.35 s |
| Screen saver | Preview, full screen, closes on a key | Pass |

## Performance

| Item | Measured |
|---|---|
| Agent, idle | No measurable CPU in 15 s, 25 MB private memory |
| Screen saver, full screen | 1.6 s CPU in 5 s, 128 MB |
| Installer size | 11.5 MB |

## Not tested

Windows 11 Pro · other Windows builds · ARM64 · several displays or mixed scaling · battery mode · a real Windows update · a real sign-out and sign-in or restart · Safe Mode · screen readers · Aero Start search and power commands · sounds by ear · pointers by eye on the live desktop · every button of the settings app by hand.

## Repeating the tests

`.\build.ps1` runs the automated suite; it works in a temporary registry key and does not change the desktop. For another PC: run `aeroctl check`, install with each look, compare with the pictures below, then uninstall and confirm that the desktop is back.

## Pictures

Window pictures were taken over a wallpaper-filled test window, so no private content is shown. The user name in Aero Start is covered.

**Windows**
![Windows before and after](images/windows.png)

**Taskbar**
![Taskbar before and after](images/taskbar.png)

**Icons.** .txt and .ini files belong to Notepad here and keep its icon.
![Icons before and after](images/icons.png)

**Frame styles:** glass, Mica with square corners, tint with small corners, off, and an excluded app
![Frame styles](images/frame-styles.png)

**Aero Start**
![Aero Start](images/aero-start.png)

**Settings app, light and dark**
![Settings app](images/settings-app.png)
![Settings app, dark](images/settings-app-dark.png)

**Setup**
![Setup](images/setup.png)

**Screen saver**
![Screen saver](images/screen-saver.png)
