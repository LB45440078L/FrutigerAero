<#
.SYNOPSIS  Asks AeroSkin.dll for the picture of a folder, in a process of its own, and checks that the picture belongs to Windows and not to the library.
.NOTES     File lists keep such pictures for hours. While one of ours was out there the library could not leave Explorer, and after an update folders had the look of Windows. Changes nothing, runs anywhere.
#>
param([string]$App = "$env:LOCALAPPDATA\Programs\FrutigerAero"); $ErrorActionPreference = 'Stop'; $dll = (Resolve-Path "$App\AeroSkin.dll").Path; $dir = Join-Path ([IO.Path]::GetTempPath()) ('fa-folder-' + [guid]::NewGuid().ToString('N')); New-Item -ItemType Directory $dir | Out-Null
try {
    Add-Type -TypeDefinition (@'
using System; using System.IO; using System.Runtime.InteropServices; using System.Text; using System.Threading;
public static class Folders
{
    [DllImport(@"LIBRARY")] static extern int SkinHere(); [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHCreateItemFromParsingName(string p, IntPtr c, ref Guid i, out IntPtr o);
    [DllImport("kernel32.dll")] static extern bool GetModuleHandleExW(uint f, IntPtr a, out IntPtr m); [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetModuleFileNameW(IntPtr m, StringBuilder s, int n); [DllImport("gdi32.dll")] static extern int GetBitmapBits(IntPtr b, int n, byte[] d);
    delegate int Get(IntPtr t, IntPtr item, uint size, uint flags, out IntPtr b, IntPtr o, IntPtr id); delegate int Bits(IntPtr t, out IntPtr b); static IntPtr Slot(IntPtr o, int i) { return Marshal.ReadIntPtr(Marshal.ReadIntPtr(o), i * IntPtr.Size); }
    static string Owner(IntPtr f) { IntPtr m; if (!GetModuleHandleExW(6, f, out m)) return "?"; var s = new StringBuilder(1024); GetModuleFileNameW(m, s, 1024); return Path.GetFileName(s.ToString()).ToLowerInvariant(); }
    public static string Look(string folder)
    {
        string r = null; var t = new Thread(() =>
        {
            try
            {
                int on = SkinHere(); if ((on & 2) == 0) { r = "no icons"; return; } var cache = Marshal.GetIUnknownForObject(Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("50ef4544-ac9f-4a8e-b21b-8a26180db13f")))); var iid = new Guid("f676c15d-596a-4ce2-8234-33996f445db1"); IntPtr c; Marshal.ThrowExceptionForHR(Marshal.QueryInterface(cache, ref iid, out c));
                var id = new Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe"); IntPtr item, b, bits; SHCreateItemFromParsingName(folder, IntPtr.Zero, ref id, out item); var asks = Owner(Slot(c, 3)); var get = (Get)Marshal.GetDelegateForFunctionPointer(Slot(c, 3), typeof(Get)); int hr = 0; b = IntPtr.Zero; for (int i = 0; i < 60; i++) { hr = get(c, item, 96, 0, out b, IntPtr.Zero, IntPtr.Zero); if (hr == 0) break; Thread.Sleep(200); } // the library reads its pictures in the background
                if (hr != 0) { r = "asked=" + asks + ", no picture, 0x" + hr.ToString("X8"); return; }
                ((Bits)Marshal.GetDelegateForFunctionPointer(Slot(b, 3), typeof(Bits)))(b, out bits); var px = new byte[96 * 96 * 4]; int n = GetBitmapBits(bits, px.Length, px), seen = 0; for (int i = 3; i < n; i += 4) if (px[i] > 0) seen++; r = "asked=" + asks + " owner=" + Owner(Slot(b, 2)) + " points=" + seen;
            }
            catch (Exception e) { r = e.GetType().Name + ": " + e.Message; }
        }); t.SetApartmentState(ApartmentState.STA); t.Start(); if (!t.Join(20000)) return "no answer"; return r;
    }
}
'@).Replace('LIBRARY', $dll)
    $r = [Folders]::Look($dir); $r; if ($r -notmatch 'asked=aeroskin\.dll owner=thumbcache\.dll points=(\d+)' -or [int]$Matches[1] -lt 2000) { "FAIL  pictures of folders belong to Windows"; exit 1 }; "ok    pictures of folders belong to Windows"
} finally { Remove-Item -LiteralPath $dir -Recurse -Force }
