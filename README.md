# Frutiger Aero for Windows 11

Turns the Windows 11 desktop into a bright, glassy environment in the spirit of Windows Vista, Windows 7 and Frutiger Aero, and puts everything back when you are done with it.

- Per user. No administrator rights, no patched system files, no background service. Nothing is loaded into other programs unless you turn on "Aero buttons, scroll bars and icons" yourself.
- Offline by default. The Weather, Feed Headlines and Currency gadgets use the internet after you set them up, the Store does through winget while you use it, and Mail talks to the mailboxes you set up.
- Your original settings are saved to disk before the first change. Uninstalling restores them.
- Opens folders in Aero Explorer, and brings the common settings of Windows together in a Windows 7 style Control Panel.
- Has its own Mail, Calculator, Notepad, Paint, Photo Viewer, Snipping Tool, Task Manager, Terminal and Store in the style of Windows Vista. The Windows versions stay installed.
- Includes an optional theme for people who already use Vencord, a modified Discord.
- Finds files by name while you type (Aero Search), and brings back desktop gadgets, a sidebar and a 3D window switcher.
- All wallpapers, icons, pointers and sounds are original work made for this project. Aero Mail contains open-source libraries, listed in `licenses`.

**Install:** run `release\FrutigerAero-Setup.msi`. See [Installation](docs/INSTALLATION.md).
**Something wrong?** See [Recovery](docs/RECOVERY.md).

| Document | What it answers |
|---|---|
| [Feasibility](docs/FEASIBILITY.md) | What Windows 11 allows, what it does not, and which tools were rejected |
| [Components](docs/COMPONENTS.md) | Status, method, limits and test result for every surface |
| [Aero Mail](docs/MAIL.md) | Which mailboxes work, how to sign in, privacy |
| [Compatibility](docs/COMPATIBILITY.md) | Which Windows versions were tested, and which were not |
| [Testing](docs/TESTING.md) | Test plan, results, before and after pictures |
| [Design system](docs/DESIGN-SYSTEM.md) | Colours, materials, shapes, type, icons |
| [Architecture](docs/ARCHITECTURE.md) | Parts, data files, safety rules, how to build |
| [Development log](docs/DEVELOPMENT-LOG.md) | What was done, what went wrong, what is still open |

Build: `.\build.ps1 -GetTools` the first time, then `.\build.ps1`. Finished packages go to `release`, which is not kept in git.
