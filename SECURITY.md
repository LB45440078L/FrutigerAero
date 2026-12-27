# Security

## Reporting a problem

Please do not open a public issue for a security problem. Use **Security > Report a vulnerability** in this repository on GitHub. Describe the version, the steps and what an attacker could gain. Remove passwords, addresses and message texts first.

This is a volunteer project without a promised response time. Only the newest version gets fixes.

## What the project promises

- It works without administrator rights. The one optional exception, icons for shared shortcuts, asks through Windows and says why.
- It does not switch off or weaken UAC, Defender, SmartScreen, Secure Boot or driver signing.
- Passwords and sign-ins of Aero Mail are kept in the Windows Credential Manager only.
- Messages are shown without scripts. Remote pictures stay blocked until the user asks for them.
- There is no usage data, no server of ours, and no automatic update.

## Known limits

- The programs and the installer are not digitally signed. Compare the package with `SHA256SUMS.txt`.
- "Aero buttons, scroll bars and icons" loads a drawing library into other programs of the same user. It is off by default. See [Architecture](docs/ARCHITECTURE.md#styling-other-programs).
- Copies of messages for reading offline are not encrypted by Aero Mail.
