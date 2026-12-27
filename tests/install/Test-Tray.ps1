<#
.SYNOPSIS  Starts the Aero taskbar over a real Explorer, shows a real notification icon, and opens every panel. FOR THROW-AWAY MACHINES ONLY: it covers the taskbar it runs on.
.NOTES     Runs in the GitHub workflow. It refuses to start anywhere else, unless -ThisMachineIsDisposable is given.
#>
param([Parameter(Mandatory)][string]$Stage, [string]$Out = "$PWD\tray-test", [switch]$ThisMachineIsDisposable)
$ErrorActionPreference = 'Stop'; if ($env:GITHUB_ACTIONS -ne 'true' -and -not $ThisMachineIsDisposable) { throw 'This test covers the taskbar of the desktop. Run it only on a machine that can be thrown away.' }
$Stage = (Resolve-Path $Stage).Path; New-Item -ItemType Directory -Force "$Out\data" | Out-Null; $script:bad = 0; function Test-That([string]$what, $ok) { if ($ok) { "ok    $what" } else { $script:bad++; "FAIL  $what" } }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type 'using System;using System.Runtime.InteropServices;public static class T{[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindowW(string c,string n);[DllImport("user32.dll")]public static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();}'
[void][T]::SetProcessDPIAware()
function Get-Shell { [uint32]$n = 0; $h = [T]::FindWindowW('Shell_TrayWnd', $null); if ($h -ne [IntPtr]::Zero) { [void][T]::GetWindowThreadProcessId($h, [ref]$n); [int]$n } }
function Wait-For([scriptblock]$what, [int]$seconds = 12) { $end = (Get-Date).AddSeconds($seconds); do { $r = & $what; if ($r) { return $r }; Start-Sleep -Milliseconds 200 } while ((Get-Date) -lt $end) }
function Save-Screen([string]$name) { $b = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $p = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($p); $g.CopyFromScreen(0, 0, 0, 0, $b.Size); $p.Save("$Out\$name.png"); $g.Dispose(); $p.Dispose() }
$A = [Windows.Automation.AutomationElement]; $all = [Windows.Automation.TreeScope]::Descendants; $kids = [Windows.Automation.TreeScope]::Children
function Is($p, $v) { New-Object Windows.Automation.PropertyCondition $p, $v }
function Get-Mine([string]$title) { foreach ($w in $A::RootElement.FindAll($kids, (Is $A::ProcessIdProperty $bar.Id))) { if ($w.Current.Name -eq $title) { return $w } } }
function Press($e) { $e.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }

$shell = Wait-For { Get-Shell }; Test-That 'Explorer runs' $shell; if (-not $shell) { exit 1 }
# a program with an icon, which writes down what is done to it
@'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing; $i = New-Object Windows.Forms.NotifyIcon; $i.Icon = [Drawing.SystemIcons]::Information; $i.Text = 'Sample program'; $i.Visible = $true
$i.add_MouseClick({ Add-Content 'LOG' "$($_.Button)" }); $t = New-Object Windows.Forms.Timer; $t.Interval = 300; $t.add_Tick({ if (Test-Path 'LOG.rename') { Remove-Item 'LOG.rename'; $i.Text = 'New name' }; if (Test-Path 'LOG.stop') { $i.Dispose(); [Windows.Forms.Application]::Exit() } }); $t.Start(); [Windows.Forms.Application]::Run()
'@.Replace('LOG', "$Out\clicks") | Set-Content "$Out\sample.ps1" -Encoding UTF8
$sample = Start-Process powershell.exe "-NoProfile -ExecutionPolicy Bypass -File `"$Out\sample.ps1`"" -PassThru -WindowStyle Hidden; Start-Sleep 3 # before the taskbar, so that it has to ask for it

$env:FRUTIGER_AERO_DATA = "$Out\data"; $bar = Start-Process "$Stage\AeroTaskbar.exe" -PassThru
try
{
    $w = Wait-For { Get-Mine 'Aero taskbar' } 20; Test-That 'the taskbar is shown' $w; Start-Sleep 3; Save-Screen 'bar'
    Test-That 'the listener is inside Explorer' (Wait-For { (Get-Process -Id $shell).Modules.ModuleName -contains 'AeroTray.dll' })
    $buttons = @($w.FindAll($all, (Is $A::ControlTypeProperty ([Windows.Automation.ControlType]::Button)))); $buttons | ForEach-Object { "      $($_.Current.Name)" }
    function Get-Button([string]$start) { $buttons | Where-Object { $_.Current.Name -like "$start*" } | Select-Object -First 1 }
    $up = Get-Button 'Show hidden icons'; Press $up; $p = Wait-For { Get-Mine 'Hidden icons' }; Test-That 'hidden icons open' $p; Start-Sleep 1; Save-Screen 'hidden'
    $icon = Wait-For { $p.FindFirst($all, (Is $A::NameProperty 'Sample program')) }; Test-That 'the icon of the program is there' $icon
    if ($icon) { Press $icon; Test-That 'a click reaches the program' (Wait-For { (Test-Path "$Out\clicks") -and (Get-Content "$Out\clicks") -contains 'Left' }) }
    New-Item "$Out\clicks.rename" | Out-Null; if (-not (Get-Mine 'Hidden icons')) { Press $up }; Test-That 'a new name is noticed' (Wait-For { $q = Get-Mine 'Hidden icons'; if ($q) { $q.FindFirst($all, (Is $A::NameProperty 'New name')) } })
    New-Item "$Out\clicks.stop" | Out-Null; Test-That 'the icon goes with its program' (Wait-For { $q = Get-Mine 'Hidden icons'; $q -and -not $q.FindFirst($all, (Is $A::NameProperty 'New name')) })
    $clock = $buttons | Where-Object { $_.Current.Name -match '\d{4}' } | Select-Object -First 1
    foreach ($x in @(@('Action centre', (Get-Button 'Action centre')), @('Networks', (Get-Button 'Network')), @('Volume', (Get-Button 'Volume')), @('Date and time', $clock)))
    {
        if (-not $x[1]) { Test-That "$($x[0]) has a button" $false; continue }; Press $x[1]; $q = Wait-For { Get-Mine $x[0] }; Test-That "$($x[0]) opens" $q; Start-Sleep -Milliseconds 1200; Save-Screen ($x[0] -replace ' ', '-')
        if ($q) { $r = $q.Current.BoundingRectangle; $b = $w.Current.BoundingRectangle; Test-That '  above the taskbar and on the screen' ($r.Bottom -le $b.Top + 1 -and $r.Left -ge 0 -and $r.Right -le $b.Right + 1 -and $r.Top -ge 0) }; Press $x[1]; Test-That '  the same button closes it' (Wait-For { -not (Get-Mine $x[0]) } 5)
    }
}
finally
{
    $e = $null; Get-ChildItem "$Out\data" -Recurse -Filter *.log | Get-Content | Select-Object -Last 12; if (-not $bar.HasExited) { $bar.Kill(); $bar.WaitForExit() }; if (-not $sample.HasExited) { $sample.Kill() }
}
Test-That 'Explorer is still the same' ((Get-Shell) -eq $shell); Test-That 'the listener leaves Explorer when the taskbar ends' (Wait-For { (Get-Process -Id $shell).Modules.ModuleName -notcontains 'AeroTray.dll' }); Start-Sleep 7; Save-Screen 'after'
# the lock screen picture, through the real interface of Windows
Add-Type -Path "$Stage\FrutigerAero.Core.dll"; $was = "$Out\lock-before.jpg"; $has = [FrutigerAero.Modern]::SaveLockPicture($was); "      lock screen: the present picture $(if ($has) { 'is handed out' } else { 'is not handed out here' })"
[FrutigerAero.LockArt]::Draw("$Stage\Assets\Wallpapers\Tropical Lagoon.jpg", "$Out\lock-ours.jpg", [FrutigerAero.Tint]::Parse('#2A9FD6'), 1920, 1080); $set = [FrutigerAero.Modern]::SetLockPicture("$Out\lock-ours.jpg").Result; "      lock screen: our picture $(if ($set) { 'is accepted' } else { 'is not accepted here' })"
if ($set) { Test-That 'Windows shows our lock screen picture' ([FrutigerAero.Modern]::SaveLockPicture("$Out\lock-now.jpg") -and (Get-FileHash "$Out\lock-now.jpg").Hash -eq (Get-FileHash "$Out\lock-ours.jpg").Hash); if ($has) { Test-That 'and takes the old one back' ([FrutigerAero.Modern]::SetLockPicture($was).Result -and [FrutigerAero.Modern]::SaveLockPicture("$Out\lock-now.jpg") -and (Get-FileHash "$Out\lock-now.jpg").Hash -eq (Get-FileHash $was).Hash) } }
if ($script:bad) { "$script:bad failed"; exit 1 }; 'All checks passed'
