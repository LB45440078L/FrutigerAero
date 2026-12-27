<#
.SYNOPSIS  Installs an old package, updates it, checks what was kept, and removes everything. FOR THROW-AWAY MACHINES ONLY: it changes the desktop it runs on.
.NOTES     Runs in the GitHub workflow. It refuses to start anywhere else, unless -ThisMachineIsDisposable is given.
#>
param([Parameter(Mandatory)][string]$Old, [Parameter(Mandatory)][string]$New, [string]$Out = "$PWD\install-test", [switch]$ThisMachineIsDisposable)
$ErrorActionPreference = 'Stop'; if ($env:GITHUB_ACTIONS -ne 'true' -and -not $ThisMachineIsDisposable) { throw 'This test installs and removes the theme. Run it only on a machine that can be thrown away.' }
$Old = (Resolve-Path $Old).Path; $New = (Resolve-Path $New).Path; New-Item -ItemType Directory -Force $Out | Out-Null; $app = "$env:LOCALAPPDATA\Programs\FrutigerAero"; $data = "$env:LOCALAPPDATA\FrutigerAero"; $script:bad = 0
function Test-That([string]$what, $ok) { if ($ok) { "ok    $what" } else { $script:bad++; "FAIL  $what" } }
function Invoke-Msi([string]$name, [string]$arguments) { $p = Start-Process msiexec.exe "$arguments /norestart /l*v `"$Out\$name.log`"" -PassThru; if (-not $p.WaitForExit(240000)) { $p.Kill(); throw "$name did not end" }; $p.ExitCode }
function Get-Entry { Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*', 'HKCU:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\*' -ErrorAction SilentlyContinue | Where-Object { $_.PSObject.Properties['DisplayName'] -and $_.DisplayName -eq 'Frutiger Aero' } | Sort-Object PSChildName -Unique }
function Get-Ids { $h = @{}; Get-ChildItem $app -Recurse -File | ForEach-Object { $h[$_.FullName.Substring($app.Length + 1)] = @(((& fsutil file queryFileID $_.FullName) -replace '.*(0x\w+).*', '$1'), (Get-FileHash $_.FullName).Hash) }; $h }
function Get-Version([string]$msi) { $i = New-Object -ComObject WindowsInstaller.Installer; $db = $i.GetType().InvokeMember('OpenDatabase', 'InvokeMethod', $null, $i, @($msi, 0)); $v = $db.GetType().InvokeMember('OpenView', 'InvokeMethod', $null, $db, @("SELECT ``Value`` FROM ``Property`` WHERE ``Property``='ProductVersion'")); [void]$v.GetType().InvokeMember('Execute', 'InvokeMethod', $null, $v, $null); $r = $v.GetType().InvokeMember('Fetch', 'InvokeMethod', $null, $v, $null); $r.GetType().InvokeMember('StringData', 'GetProperty', $null, $r, 1); [void]$v.GetType().InvokeMember('Close', 'InvokeMethod', $null, $v, $null); foreach ($o in $r, $v, $db, $i) { [void][Runtime.InteropServices.Marshal]::ReleaseComObject($o) } }
function Get-Originals { $b = Get-Content "$data\backup\baseline.json" -Raw -Encoding UTF8 | ConvertFrom-Json; $h = @{}; foreach ($e in $b.Registry) { $h["$($e.Path)|$($e.Name)"] = "$($e.Existed) $($e.Original | ConvertTo-Json -Compress -Depth 5)" }; $h['(created)'] = $b.Created; foreach ($f in $b.Facets.PSObject.Properties) { $h["(part) $($f.Name)"] = $f.Value | ConvertTo-Json -Compress -Depth 9 }; $h } # what the theme wrote is also in the file, and may change; a new version may add parts, but every old one stays as it was
function Get-Shell { [uint32]$n = 0; $h = [Hold]::FindWindowW('Shell_TrayWnd', $null); if ($h -ne [IntPtr]::Zero) { [void][Hold]::GetWindowThreadProcessId($h, [ref]$n); [int]$n } }
function Test-Holding([int]$n) { for ($i = 0; $i -lt 30; $i++) { if ((Get-Process -Id $n).Modules.ModuleName -contains 'AeroSkin.dll') { return $true }; Start-Sleep -Milliseconds 200 } }
# Keeps the library in Explorer for as long as it runs, in the way the agent brings it there.
function Start-Holder {
    $code = @'
$t = Add-Type -PassThru -Name H -MemberDefinition @"
[DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowW(string c, string n);
[DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr p);
[DllImport(@"LIBRARY")] public static extern IntPtr SkinAttach(uint t);
"@
[void]$t::SkinAttach($t::GetWindowThreadProcessId($t::FindWindowW('Shell_TrayWnd', $null), [IntPtr]::Zero)); Start-Sleep 600
'@
    $code.Replace('LIBRARY', "$app\AeroSkin.dll") | Set-Content "$Out\holder.ps1" -Encoding UTF8; Start-Process powershell.exe "-NoProfile -ExecutionPolicy Bypass -File `"$Out\holder.ps1`"" -PassThru -WindowStyle Hidden
}
function Get-State { (& "$app\aeroctl.exe" status | Select-String '^State:').Line }
$begin = Get-Date; Add-Type 'using System;using System.Runtime.InteropServices;public static class Hold{[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindowW(string c,string n);[DllImport("user32.dll")]public static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);}'
$vOld = Get-Version $Old; $vNew = Get-Version $New; "update from $vOld to $vNew"

'--- a theme that is on'
Test-That 'the old version installs' ((Invoke-Msi 'old' "/i `"$Old`" /qn AEROPROFILE=`"Deep Glass`"") -eq 0); $before = Get-Ids; $s = Get-State; $s; Test-That 'its look is on' ($s -match 'Applied \(Deep Glass'); $base = Get-Originals
# Explorer has our library loaded, as on a real desktop. An installer that closes it leaves a black screen, which once happened.
Start-Sleep 3; $shell = Get-Shell; Test-That 'Explorer runs' $shell; $holder = Start-Holder; Test-That 'it has the Aero library loaded' (Test-Holding $shell)
$seen = Start-Job { param($n) while ($true) { if (-not (Get-Process -Id $n -ErrorAction SilentlyContinue)) { "gone at $(Get-Date -Format HH:mm:ss.fff)"; break }; Start-Sleep -Milliseconds 100 } } -ArgumentList $shell
$code = Invoke-Msi 'update' "/i `"$New`" /qn"; Test-That "the update installs, and needs no restart ($code)" ($code -eq 0); Test-That 'Explorer was never closed' ((Get-Shell) -eq $shell -and $seen.State -eq 'Running'); Receive-Job $seen; Stop-Job $seen; Test-That 'the other program was not closed either' (-not $holder.HasExited); if (-not $holder.HasExited) { $holder.Kill() }
Get-WinEvent -FilterHashtable @{ LogName = 'Application'; ProviderName = 'Microsoft-Windows-RestartManager'; StartTime = $begin } -ErrorAction SilentlyContinue | Where-Object Id -notin 10000, 10001 | ForEach-Object { "$($_.Id) $($_.Message)" }; $after = Get-Ids; $e = @(Get-Entry); Test-That 'one entry, with the new version' ($e.Count -eq 1 -and $e[0].DisplayVersion -eq $vNew)
$s = Get-State; $s; Test-That 'the look is kept' ($s -match 'Applied \(Deep Glass'); $now = Get-Originals; $lost = @($base.Keys | Where-Object { $now[$_] -ne $base[$_] }); Test-That "the original values are still in the backup ($($base.Count))" ($base.Count -gt 50 -and $lost.Count -eq 0); $lost | Select-Object -First 10 | ForEach-Object { "$_ : $($base[$_]) -> $($now[$_])" }
$same = @($before.Keys | Where-Object { $after[$_] -and $after[$_][1] -eq $before[$_][1] }); <# AeroSkin.dll is held inside Explorer here, so setup exchanges it for a copy of itself on purpose #> $rewritten = @($same | Where-Object { $after[$_][0] -ne $before[$_][0] -and $_ -ne 'AeroSkin.dll' }); $changed = @($after.Keys | Where-Object { $before[$_] -and $after[$_][1] -ne $before[$_][1] }); "$($after.Count) files: $($same.Count) the same, $($changed.Count) changed, $(@($after.Keys | Where-Object { -not $before[$_] }).Count) new"
Test-That 'files that are the same were not written again' ($same.Count -gt 0 -and $rewritten.Count -eq 0); $rewritten | Select-Object -First 10; Test-That 'the programs have the new version' ((Get-Item "$app\FrutigerAero.exe").VersionInfo.FileVersion -like "$vNew*")
$agent = @(Get-Process FrutigerAero.Agent -ErrorAction SilentlyContinue); Test-That 'the agent runs again' ($agent.Count -eq 1)
Test-That 'an older package is refused' ((Invoke-Msi 'downgrade' "/i `"$Old`" /qn") -ne 0); Test-That 'and changes nothing' (@(Get-Entry).Count -eq 1 -and @(Get-Entry)[0].DisplayVersion -eq $vNew)
Test-That 'repair' ((Invoke-Msi 'repair' "/fa `"$New`" /qn") -eq 0); Test-That 'removal' ((Invoke-Msi 'remove' "/x `"$New`" /qn") -eq 0); Test-That 'no entry and no programs are left' (@(Get-Entry).Count -eq 0 -and -not (Test-Path "$app\FrutigerAero.exe")); Get-ChildItem $app -Recurse -File -ErrorAction SilentlyContinue | Select-Object -First 5 -ExpandProperty FullName

'--- a theme that is off, updated by hand'
Test-That 'the old version installs' ((Invoke-Msi 'old-off' "/i `"$Old`" /qn AEROPROFILE=None") -eq 0); $s = Get-State; $s; $off = $s
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing; Add-Type -ReferencedAssemblies System.Drawing 'using System;using System.Drawing;using System.Runtime.InteropServices;public static class Shot{[DllImport("user32.dll")]static extern bool PostMessageW(IntPtr h,uint m,IntPtr w,IntPtr l);public static void Click(int h){PostMessageW((IntPtr)h,0xF5,IntPtr.Zero,IntPtr.Zero);}[DllImport("user32.dll")]static extern bool PrintWindow(IntPtr h,IntPtr d,uint f);[DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr h,out Rectangle r);public static void Of(IntPtr h,string f){Rectangle r;GetWindowRect(h,out r);using(var b=new Bitmap(r.Width-r.X,r.Height-r.Y)){using(var g=Graphics.FromImage(b)){var d=g.GetHdc();PrintWindow(h,d,2);g.ReleaseHdc(d);}b.Save(f);}}}'
$A = [Windows.Automation.AutomationElement]; function Find-Button([string]$name, [int]$seconds) { $end = (Get-Date).AddSeconds($seconds); while ((Get-Date) -lt $end) { $w = $A::RootElement.FindFirst('Children', (New-Object Windows.Automation.PropertyCondition($A::NameProperty, 'Frutiger Aero Setup'))); if ($w) { $b = $w.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition($A::NameProperty, $name))); if ($b -and $b.Current.IsEnabled -and $b.Current.NativeWindowHandle) { return @($w, $b) } }; Start-Sleep -Milliseconds 200 } }
$p = Start-Process msiexec.exe "/i `"$New`" /l*v `"$Out\update-window.log`"" -PassThru; $f = Find-Button 'Update' 60; Test-That 'setup offers an update instead of an installation' $f
if ($f) {
    [Shot]::Of([IntPtr]$f[0].Current.NativeWindowHandle, "$Out\update.png"); $text = ($f[0].FindAll('Descendants', [Windows.Automation.Condition]::TrueCondition) | ForEach-Object { $_.Current.Name }) -join ' | '; $text; Test-That 'it names both versions' ($text -match [regex]::Escape($vOld) -and $text -match [regex]::Escape($vNew))
    [Shot]::Click($f[1].Current.NativeWindowHandle); $f = Find-Button 'Finish' 180; Test-That 'it finishes' $f
    if ($f) { [Shot]::Of([IntPtr]$f[0].Current.NativeWindowHandle, "$Out\finish.png"); $box = $f[0].FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition($A::ControlTypeProperty, [Windows.Automation.ControlType]::CheckBox))); if ($box) { [Shot]::Click($box.Current.NativeWindowHandle); Start-Sleep -Milliseconds 500 }; [Shot]::Click($f[1].Current.NativeWindowHandle) }
}
if (-not $p.WaitForExit(60000)) { $p.Kill() }; $e = @(Get-Entry); Test-That 'one entry, with the new version' ($e.Count -eq 1 -and $e[0].DisplayVersion -eq $vNew); $s = Get-State; $s; Test-That 'the theme is still off' ($s -eq $off -and $s -notmatch 'Applied')
Test-That 'removal' ((Invoke-Msi 'remove2' "/x `"$New`" /qn") -eq 0); Test-That 'nothing is left' (@(Get-Entry).Count -eq 0 -and -not (Test-Path "$app\FrutigerAero.exe"))
if ($script:bad) { throw "$($script:bad) check(s) failed." }; 'All checks passed.'
