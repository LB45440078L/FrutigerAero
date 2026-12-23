# Compatibility

| System | State |
|---|---|
| Windows 11 Home 26H2, build 26300.10253, x64 | **Tested** |
| Windows 11 Pro | Not tested. The project targets Pro; no edition-specific feature is used, so it is expected to behave the same |
| Windows 11 22H2 to 25H2 (22621 to 26200) | Not tested. All required features exist there |
| Windows 11 21H2 (22000) | Not tested. No backdrop material, so title bars get a flat tint |
| Windows 10 | Blocked by the installer |
| ARM64 | Not tested. Programs are architecture-neutral; the installer package is x64 |
| Several displays, mixed scaling | Not tested. Code handles one overlay per taskbar |
| Contrast themes | The product refuses to apply while one is active. Covered by an automated test |
| Managed PCs | Values locked by policy are skipped and listed. Covered by an automated test |

The installer needs .NET Framework 4.8, which is part of Windows 11.

**After a Windows update** the agent notices the new build and applies the theme once more. If the agent stops unexpectedly three times in 15 minutes it switches itself off for that build, and the desktop keeps working without it. The build change and this shut-off have not been exercised on a real update.

**Other customisation programs** (ExplorerPatcher, StartAllBack, Windhawk and similar) can change the same settings. The Maintenance page and `aeroctl check` report the ones it recognises.
