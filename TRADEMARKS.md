# Names and marks of others

Frutiger Aero is an independent project. It is **not made, sponsored or approved by Microsoft** or by any other company named here.

## Microsoft

- The project contains no program files, icons, sounds, pointers, wallpapers, fonts or pictures of Windows. Everything in `assets` is drawn or synthesised by `tools/AssetForge`, whose source is in this repository. That includes the pointers, even though some of their files have names like those of Windows (`aero_arrow.cur`).
- Icons for Microsoft programs show the kind of program (a globe, an envelope, a sheet with cells), not Microsoft's logos.
- Where the theme needs an icon or a font of Windows, such as Segoe UI, it uses the copy already on the PC. None is included here.
- Microsoft, Windows, Outlook, Microsoft 365, Edge, WebView2 and other names are trademarks of the Microsoft group of companies. They appear only to say what the software runs on or works with.
- The libraries by Microsoft that Aero Mail uses come under their own open licences. See `licenses/Third-party notices.txt`.

## Other companies

`tools/AssetForge/AppArt.cs` draws simple glass icons for these programs, so that a user can find them: Chrome, Firefox, Vivaldi, Discord, Telegram, Spotify, Steam, VLC, OBS, Photoshop, 7-Zip, Blender, MATLAB, AutoCAD, Inventor, Creo and SolidWorks. The drawings were made for this project, but they resemble marks that belong to the owners of those programs.

**The BSD licence of this project does not cover those marks, and gives no permission to use them.** Check the rules of their owners before you use them in another way. To leave the icons out, delete them from `AppArt.cs` and run `build.ps1 -Assets`; the programs then keep their own icons.

Gmail, Google, iCloud, Apple, Yahoo, Discord and Vencord are named only to describe what works with this software.

## The name

"Frutiger Aero" is the name internet communities gave to a design style of about 2004 to 2013. "Frutiger" is also the name of a typeface, and "Aero" was used by Microsoft for the look of its earlier systems. This project claims no rights in either word.

## Something wrong?

If you own a right that you think is affected, please open an issue. Say which file it is about, and it will be reviewed.
