using System.Runtime.InteropServices;

// Compiled into every program (Directory.Build.targets). Libraries of Windows are taken from the folder of Windows only, so that a file of the same name that somebody
// has put somewhere else is never loaded. AeroSkin.dll, the one library of this project, says so where it is imported.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
