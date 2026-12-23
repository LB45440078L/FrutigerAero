@echo off
rem Builds AeroSkin.dll (x64) with the Microsoft C++ build tools. Usage: build.cmd <output folder>
setlocal
for /f "usebackq delims=" %%i in (`"%ProgramFiles(x86)%\Microsoft Visual Studio\Installer\vswhere.exe" -latest -products * -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath`) do set VS=%%i
if not defined VS echo The Microsoft C++ build tools are missing& exit /b 1
call "%VS%\VC\Auxiliary\Build\vcvars64.bat" >nul || exit /b 1
cd /d "%~dp0"
if not exist obj mkdir obj
cl /nologo /W4 /WX /O2 /MT /EHsc /GS /guard:cf /std:c++17 /DUNICODE /D_UNICODE /DNOMINMAX_OFF /Fo"obj\\" /LD Skin.cpp Hook.cpp Paint.cpp /link /OUT:"%~1\AeroSkin.dll" /IMPLIB:obj\AeroSkin.lib /DYNAMICBASE /NXCOMPAT /GUARD:CF /CETCOMPAT /Brepro user32.lib gdi32.lib gdiplus.lib uxtheme.lib shell32.lib shlwapi.lib ole32.lib
