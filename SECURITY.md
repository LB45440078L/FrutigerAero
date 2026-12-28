# Security

## Reporting a problem

Please do not open a public issue for a security problem. Use **Security > Report a vulnerability** in this repository on GitHub. Describe the version, the steps and what an attacker could gain. Remove passwords, addresses and message texts first.

This is a volunteer project without a promised response time. Only the newest version gets fixes.

## What the project promises

- It works without administrator rights. The one optional exception, icons for shared shortcuts, asks through Windows and says why.
- It does not switch off or weaken UAC, Defender, SmartScreen, Secure Boot or driver signing.
- Aero Browser uses the engine that Windows updates by itself. SmartScreen and the warnings about certificates stay on, and a page has to ask before it gets the camera, the location or a new window.
- Extensions of the browser are added only by the user, only from the Chrome Web Store or Edge Add-ons, and only when the signatures of the maker and of the store are valid. A new version that wants more rights waits for the user.
- Passwords and sign-ins of Aero Mail are kept in the Windows Credential Manager only.
- Messages are shown without scripts. Remote pictures stay blocked until the user asks for them.
- There is no usage data and no server of ours. The check for updates asks GitHub only when you press the button or have agreed to a daily look; you are asked about that once. Nothing is downloaded or installed without your consent. A package is used only when it matches the checksum GitHub states.

## Known limits

- The programs and the installer are not digitally signed. Compare the package with `SHA256SUMS.txt`, or verify its origin with `gh attestation verify`.
- "Aero buttons, scroll bars and icons" loads a drawing library into other programs of the same user. It is off by default. See [Architecture](docs/ARCHITECTURE.md#styling-other-programs).
- Copies of messages for reading offline are not encrypted by Aero Mail.
