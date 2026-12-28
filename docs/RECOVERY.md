# Recovery

Try these in order. Each one puts back the settings saved before the first change.

1. **Aero Control Panel:** Change the theme, or Repair and restore > **Restore my original look**.
2. **Start menu:** Frutiger Aero > **Restore Windows look**. This script does not use any of our programs, so it works even if they are damaged.
3. **No Start menu or taskbar:** press Ctrl+Shift+Esc, choose *Run new task*, and enter

       powershell -ExecutionPolicy Bypass -File "%LOCALAPPDATA%\Programs\FrutigerAero\Restore-WindowsLook.ps1"

4. **Uninstall** from Settings > Apps.

In Safe Mode the theme's background program does not start, neither from the list of programs nor from its task, and steps 2 and 3 can be used. Safe Mode itself was not tested.

If only one program looks or behaves wrong, turn off **Other programs** > **Aero buttons, scroll bars and icons**. If folders do not open, press Windows+R, enter `explorer`, and turn off **File Explorer** > **Open folders in Aero Explorer**.

## What protects you

- Originals are written to `backup\baseline.json`, with a second copy, before anything changes. A value that did not exist is recorded as missing and is deleted again, never replaced by a guessed default.
- If applying fails part way, everything is rolled back. If the PC loses power, the next start of the app finishes the rollback.
- Restoring never deletes the backup until it has succeeded.
- Every restore writes a report to `%LOCALAPPDATA%\FrutigerAero\logs`.

## What is not restored

- Settings you changed yourself while the theme was active go back to their value from before the theme. The report marks them.
- Windows keeps its own cache of the current wallpaper picture. The picture is right; the cache's time stamps differ.
