# Contributing

Thank you for helping. Bug reports, tests on other PCs, translations and code are all welcome.

## Before you write code

Open an issue for anything larger than a small fix, so that nobody works in vain.

## Set up

    .\build.ps1 -GetTools     # once: pinned .NET SDK and WiX, into .\.tools
    .\build.ps1               # compile, test, package

The drawing library also needs the C++ build tools of Visual Studio 2022.

To try a build beside an installed copy, give it a data folder of its own:

    $env:FRUTIGER_AERO_DATA = "$env:TEMP\aero-test"
    .\build\stage\AeroCalculator.exe

`FRUTIGER_AERO_QUIET=1` also keeps test windows in the background.

## Rules

1. **Everything can be undone.** Save the original value before the first change. Write only to the current user's settings.
2. **No security feature is weakened,** and no system file is replaced.
3. **A switch does what it says,** or it is not shown.
4. **Only original artwork.** Do not add files, icons, sounds, screenshots or code from Windows or other products, and do not trace them. Icons are drawn in `tools/AssetForge`.
5. **Usable by everyone:** keyboard, screen reader, contrast themes, large text and animations turned off. Every control has a name.
6. **No personal data** in pictures, tests or logs. Use invented names and `example.org`.
7. **Nothing goes online** unless the user has set it up.
8. A new library needs a fixed version, a licence that allows redistribution, and an entry in `licenses/Third-party notices.txt`.

## Pull requests

- Keep one topic per request, and add a test for every bug you fix.
- Run `.\build.ps1` and say what you tested by hand, and on which build of Windows.
- Add a line to `CHANGELOG.md` if users will notice the change.

By contributing you agree that your work is published under the [BSD 3-Clause licence](LICENSE), and you confirm that you may give it.

## Conduct

Be kind and stay on the subject. Harassment, insults and publishing private details of others are not accepted; such posts are removed, and their authors may be blocked.
