using System;
using System.Runtime.InteropServices;

namespace FrutigerAero.Ui
{
    /// <summary>Loads AeroSkin.dll into this program, so that the Windows controls and stock icons inside it take the Aero look too.</summary>
    public static class Skin
    {
        [DllImport("AeroSkin.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.AssemblyDirectory)] static extern int SkinHere();
        public static bool Load() { try { return SkinHere() != 0; } catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is BadImageFormatException) { return false; } }
    }
}
