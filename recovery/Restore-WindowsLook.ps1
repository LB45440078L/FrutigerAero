<#
  Emergency restore for Frutiger Aero. Reads the backup directly and puts every original setting back,
  without using any Frutiger Aero program. Safe to run more than once. Needs no administrator rights.
  -DataFolder and -RegistryRoot exist for the automated tests.
#>
param([string]$DataFolder = (Join-Path $env:LOCALAPPDATA 'FrutigerAero'), [string]$RegistryRoot = '', [switch]$RegistryOnly)
$ErrorActionPreference = 'Stop'
# First of all the Windows taskbar, so that there is always one to work with. This needs no backup.
if (-not $RegistryOnly) {
    $e = $null; if ([Threading.EventWaitHandle]::TryOpenExisting('Local\FrutigerAero.Agent.Stop', [ref]$e)) { [void]$e.Set(); $e.Dispose(); Start-Sleep -Milliseconds 600 }
    $e = $null; if ([Threading.EventWaitHandle]::TryOpenExisting('Local\FrutigerAero.Taskbar.Exit', [ref]$e)) { [void]$e.Set(); $e.Dispose(); Start-Sleep -Milliseconds 600 }
    Get-Process AeroTaskbar -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
    Add-Type -Namespace FA -Name Bar -MemberDefinition @'
[DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindowExW(IntPtr p, IntPtr a, string c, string t);
[DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr GetPropW(IntPtr h, string n);
[DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr RemovePropW(IntPtr h, string n);
[DllImport("user32.dll")] static extern int GetWindowLongW(IntPtr h, int i);
[DllImport("user32.dll")] static extern int SetWindowLongW(IntPtr h, int i, int v);
[DllImport("user32.dll")] static extern bool SetLayeredWindowAttributes(IntPtr h, uint k, byte a, uint f);
public static void Show()
{
    for (IntPtr h = FindWindowExW(IntPtr.Zero, IntPtr.Zero, "Shell_TrayWnd", null); h != IntPtr.Zero; h = FindWindowExW(IntPtr.Zero, h, "Shell_TrayWnd", null))
    {
        int m = GetPropW(h, "FrutigerAero.Taskbar").ToInt32(); if (m == 0) continue; SetLayeredWindowAttributes(h, 0, 255, 2);
        int x = GetWindowLongW(h, -20) & ~0x20; SetWindowLongW(h, -20, m == 1 ? x & ~0x80000 : x); RemovePropW(h, "FrutigerAero.Taskbar");
    }
}
'@
    [FA.Bar]::Show()
    # The task that starts the theme when you sign in. It is your own, so no administrator is needed.
    try { $t = New-Object -ComObject Schedule.Service; $t.Connect(); $t.GetFolder('\').DeleteTask('Frutiger Aero ' + [Security.Principal.WindowsIdentity]::GetCurrent().User.Value, 0) } catch { } # there is none
}
$file = Join-Path $DataFolder 'backup\baseline.json'
$b = $null
foreach ($f in @($file, "$file.bak")) {
    if ($null -eq $b -and (Test-Path -LiteralPath $f)) { try { $b = [IO.File]::ReadAllText($f) | ConvertFrom-Json } catch { Write-Host "Damaged: $f" } }
}
if ($null -eq $b) { Write-Host "No usable backup was found in $DataFolder. Nothing was changed."; exit 1 }

if (-not $RegistryOnly) {
    foreach ($n in 'Local\FrutigerAero.Agent.Stop', 'Local\FrutigerAero.Start.Exit', 'Local\FrutigerAero.Search.Exit', 'Local\FrutigerAero.Gadgets.Exit', 'Local\FrutigerAero.Flip.Exit', 'Local\FrutigerAero.Frames.Exit', 'Local\FrutigerAero.Explorer.Exit') { $e = $null; if ([Threading.EventWaitHandle]::TryOpenExisting($n, [ref]$e)) { [void]$e.Set(); $e.Dispose() } }
    Start-Sleep -Seconds 1
}
$hkcu = [Microsoft.Win32.Registry]::CurrentUser
$root = if ($RegistryRoot) { $RegistryRoot.TrimEnd('\') + '\' } else { '' }
$failed = 0
$list = @($b.Registry); [array]::Reverse($list)
foreach ($r in $list) {
    try {
        $path = $root + $r.Path
        if ($r.Existed) {
            $kind = [Microsoft.Win32.RegistryValueKind]$r.Original.Kind; $d = $r.Original.Data
            switch ($r.Original.Kind) {
                'DWord'        { $v = [BitConverter]::ToInt32([BitConverter]::GetBytes([uint32]$d), 0) }
                'QWord'        { $v = [BitConverter]::ToInt64([BitConverter]::GetBytes([uint64]$d), 0) }
                'String'       { $v = [string]$d }
                'ExpandString' { $v = [string]$d }
                'MultiString'  { $t = [Text.Encoding]::Unicode.GetString([Convert]::FromBase64String($d)); $v = if ($t.Length) { [string[]]$t.Split([char]0) } else { [string[]]@() } }
                default        { $v = [Convert]::FromBase64String([string]$d) }
            }
            $k = $hkcu.CreateSubKey($path); $k.SetValue($r.Name, $v, $kind); $k.Close()
        } else {
            $k = $hkcu.OpenSubKey($path, $true); if ($k) { $k.DeleteValue($r.Name, $false); $k.Close() }
        }
        if ($r.CreatedFrom) {
            $p = $r.Path
            while ($p.Length -ge $r.CreatedFrom.Length) {
                $k = $hkcu.OpenSubKey($root + $p)
                if ($k) { $busy = $k.ValueCount -gt 0 -or $k.SubKeyCount -gt 0; $k.Close(); if ($busy) { break }; $hkcu.DeleteSubKey($root + $p, $false) }
                $i = $p.LastIndexOf('\'); if ($i -lt 0) { break }; $p = $p.Substring(0, $i)
            }
        }
    } catch { $failed++; Write-Host "Could not restore HKCU\$($r.Path) [$($r.Name)]: $($_.Exception.Message)" }
}
Write-Host "$($list.Count - $failed) of $($list.Count) registry values restored."
if ($RegistryOnly) { exit [int]($failed -gt 0) }

Add-Type -Namespace FA -Name N -MemberDefinition @'
[DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern bool SystemParametersInfoW(uint a, uint p, string v, uint f);
[DllImport("user32.dll", EntryPoint="SystemParametersInfoW")] public static extern bool SpiPtr(uint a, uint p, IntPtr v, uint f);
[DllImport("user32.dll", EntryPoint="SystemParametersInfoW")] public static extern bool SpiAnim(uint a, uint p, int[] v, uint f);
[DllImport("user32.dll")] public static extern bool SetSysColors(int n, int[] i, uint[] c);
[DllImport("user32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, string l, uint f, uint t, out IntPtr r);
[DllImport("shell32.dll")] public static extern void SHChangeNotify(int e, uint f, IntPtr a, IntPtr b);
[DllImport("shell32.dll", CharSet=CharSet.Unicode)] static extern IntPtr ILCreateFromPathW(string path);
[DllImport("shell32.dll")] static extern void ILFree(IntPtr id);
[DllImport("shell32.dll", PreserveSig=false)] static extern void SHCreateShellItemArrayFromIDLists(uint n, IntPtr[] ids, out IntPtr items);
[ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IWall { void a(); void b(); void c(); void d(); void e(); void f(); void g(); void h(); void i(); void SetSlideshow(IntPtr items); void j(); void SetSlideshowOptions(int options, uint tick); }
public static void Slideshow(string[] files, int options, uint tick)
{
    var ids = Array.ConvertAll(files, ILCreateFromPathW); IntPtr items; SHCreateShellItemArrayFromIDLists((uint)ids.Length, ids, out items);
    try { var w = (IWall)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD"))); w.SetSlideshow(items); w.SetSlideshowOptions(options, tick); }
    finally { Marshal.Release(items); foreach (var x in ids) ILFree(x); }
}
'@
$w = $b.Facets.Wallpaper
if ($w) {
    $src = $w.'mon0.file'; $copy = $w.'mon0.copy'
    if ($src -and ($src -match 'Transcoded|CachedFiles' -or -not (Test-Path -LiteralPath $src)) -and $copy -and (Test-Path -LiteralPath $copy)) {
        $src = Join-Path $env:APPDATA ('Microsoft\Windows\Themes\RestoredWallpaper0' + [IO.Path]::GetExtension($copy)); Copy-Item -LiteralPath $copy $src -Force
    }
    $style = @{ '0' = '0'; '1' = '0'; '2' = '2'; '3' = '6'; '4' = '10'; '5' = '22' }[[string]$w.position]
    if ($style) { $k = $hkcu.CreateSubKey('Control Panel\Desktop'); $k.SetValue('WallpaperStyle', $style); $k.SetValue('TileWallpaper', $(if ($w.position -eq '1') { '1' } else { '0' })); $k.Close() }
    $show = @(); if ($w.slideshow) { $show = @($w.slideshow.Split('|') | Where-Object { Test-Path -LiteralPath $_ }) }
    $running = $false
    if ($show.Count) { try { [FA.N]::Slideshow([string[]]$show, [int]$w.slideOptions, [uint32]$w.slideTick); $running = $true } catch { Write-Host 'Your wallpaper slide show has to be switched on again in Settings > Personalization > Background.' } }
    if (-not $running) { [void][FA.N]::SystemParametersInfoW(0x14, 0, [string]$src, 3) }
    Start-Sleep -Milliseconds 700
    $k = $hkcu.CreateSubKey('Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers')
    0..4 | ForEach-Object { if ($w."history$_") { $k.SetValue("BackgroundHistoryPath$_", [string]$w."history$_") } else { $k.DeleteValue("BackgroundHistoryPath$_", $false) } }; $k.Close()
    if ($w.type) { $k = $hkcu.CreateSubKey('Software\Microsoft\Windows\CurrentVersion\Explorer\Wallpapers'); $k.SetValue('BackgroundType', [int]$w.type, 'DWord'); $k.Close() }
}
$fx = $b.Facets.Effects
if ($fx) {
    $spi = @{ menuAnimation = 0x1002; comboAnimation = 0x1004; listSmoothScroll = 0x1006; menuFade = 0x1012; selectionFade = 0x1014; tooltipAnimation = 0x1016; cursorShadow = 0x101A; dropShadow = 0x1024; clientAnimation = 0x1042 }
    foreach ($n in $spi.Keys) { if ($null -ne $fx.$n) { [void][FA.N]::SpiPtr($spi[$n] + 1, 0, [IntPtr][int]$fx.$n, 3) } }
    if ($null -ne $fx.minMax) { [void][FA.N]::SpiAnim(0x49, 8, [int[]]@(8, [int]$fx.minMax), 3) }
}
$sc = $b.Facets.SystemColors
if ($sc) { [void][FA.N]::SetSysColors(3, [int[]]@(13, 14, 26), [uint32[]]@([uint32]$sc.'13', [uint32]$sc.'14', [uint32]$sc.'26')) }
# Shortcuts go back to their exact original files, but only those that still show an icon of this theme.
$links = Join-Path $DataFolder 'backup\shortcuts.json'
if (Test-Path -LiteralPath $links) {
    $shell = New-Object -ComObject WScript.Shell; $left = 0
    foreach ($l in @([IO.File]::ReadAllText($links) | ConvertFrom-Json | ForEach-Object { $_ })) {
        try {
            if (-not (Test-Path -LiteralPath $l.Path)) { continue }
            if ($shell.CreateShortcut($l.Path).IconLocation -notmatch '\\FrutigerAero\\.*\\Apps\\') { continue }
            [IO.File]::WriteAllBytes($l.Path, [Convert]::FromBase64String($l.Original))
        } catch { $left++; Write-Host "Shortcut not restored: $($l.Path)" }
    }
    if (-not $left) { Remove-Item -LiteralPath $links }
}
# The glass colours of Windows Terminal live in a file of their own; one line was added to its settings.
$fragment = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows Terminal\Fragments\FrutigerAero\aero.json'; if (Test-Path -LiteralPath $fragment) { Remove-Item -LiteralPath $fragment }
if ($b.Facets.Terminal) {
    foreach ($t in $b.Facets.Terminal.PSObject.Properties) {
        if ($t.Value -ne 'none' -or -not (Test-Path -LiteralPath $t.Name)) { continue }
        $was = [IO.File]::ReadAllText($t.Name); $now = [regex]::Replace($was, '\r?\n[ \t]*"useAcrylicInTabRow"\s*:\s*true[ \t]*,', ''); $now = [regex]::Replace($now, ',\s*"useAcrylicInTabRow"\s*:\s*true(?=\s*\})', '')
        if ($now -ne $was) { [IO.File]::WriteAllText($t.Name, $now) }
    }
}
# The theme for Vencord is removed only while its checksum still matches; a file you edited is yours.
$vencord = Join-Path $env:APPDATA 'Vencord\themes\FrutigerAero.theme.css'
if (Test-Path -LiteralPath $vencord) {
    $css = [IO.File]::ReadAllText($vencord); $m = [regex]::Match($css, '(?s)^(.*)/\* Written by Frutiger Aero\. [^\n]*? ([0-9a-f]{64}) \*/\s*$')
    if ($m.Success) {
        $h = [Security.Cryptography.SHA256]::Create(); $sum = [BitConverter]::ToString($h.ComputeHash([Text.Encoding]::UTF8.GetBytes($m.Groups[1].Value))).Replace('-', '').ToLowerInvariant(); $h.Dispose()
        if ($sum -eq $m.Groups[2].Value) { Remove-Item -LiteralPath $vencord }
    }
}
$theme = Join-Path $env:LOCALAPPDATA 'Microsoft\Windows\Themes\FrutigerAero.theme'; if (Test-Path -LiteralPath $theme) { Remove-Item -LiteralPath $theme }
[void][FA.N]::SpiPtr(0x57, 0, [IntPtr]::Zero, 0)
$r = [IntPtr]::Zero
foreach ($a in 'ImmersiveColorSet', 'WindowsThemeElement', 'TraySettings') { [void][FA.N]::SendMessageTimeoutW([IntPtr]0xFFFF, 0x1A, [IntPtr]::Zero, $a, 2, 300, [ref]$r) }
[FA.N]::SHChangeNotify(0x08000000, 0x1000, [IntPtr]::Zero, [IntPtr]::Zero)
if ($failed) { Write-Host 'Some values could not be restored. The backup was kept; you can run this again.'; exit 1 }
Remove-Item -LiteralPath $file; if (Test-Path -LiteralPath "$file.bak") { Remove-Item -LiteralPath "$file.bak" }
$state = Join-Path $DataFolder 'state.json'; foreach ($f in @($state, "$state.bak")) { if (Test-Path -LiteralPath $f) { Remove-Item -LiteralPath $f } }
Write-Host 'Done. Sign out and in again to finish.'
