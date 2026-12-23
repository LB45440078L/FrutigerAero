@echo off
title Restore Windows look
echo This brings back the Windows appearance you had before Frutiger Aero.
echo It does not need the Frutiger Aero app to work.
echo.
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Restore-WindowsLook.ps1"
echo.
pause
