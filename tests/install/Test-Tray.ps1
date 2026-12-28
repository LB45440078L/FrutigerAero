<#
.SYNOPSIS  Starts the Aero taskbar over a real Explorer, shows a real notification icon, and opens every panel. FOR THROW-AWAY MACHINES ONLY: it covers the taskbar it runs on.
.NOTES     Runs in the GitHub workflow. It refuses to start anywhere else, unless -ThisMachineIsDisposable is given.
#>
param([Parameter(Mandatory)][string]$Stage, [string]$Out = "$PWD\tray-test", [switch]$ThisMachineIsDisposable)
$ErrorActionPreference = 'Stop'; if ($env:GITHUB_ACTIONS -ne 'true' -and -not $ThisMachineIsDisposable) { throw 'This test covers the taskbar of the desktop. Run it only on a machine that can be thrown away.' }
$Stage = (Resolve-Path $Stage).Path; New-Item -ItemType Directory -Force "$Out\data" | Out-Null; $script:bad = 0; function Test-That([string]$what, $ok) { if ($ok) { "ok    $what" } else { $script:bad++; "FAIL  $what" } }
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms
Add-Type 'using System;using System.Runtime.InteropServices;public static class T{[DllImport("user32.dll",CharSet=CharSet.Unicode)]public static extern IntPtr FindWindowW(string c,string n);[DllImport("user32.dll")]public static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();}'
Add-Type 'using System;using System.Runtime.InteropServices;public static class K{[DllImport("user32.dll")]public static extern void keybd_event(byte k,byte s,uint f,UIntPtr e);[DllImport("user32.dll")]public static extern bool IsWindowVisible(IntPtr h);[DllImport("user32.dll")]public static extern bool SetCursorPos(int x,int y);[DllImport("user32.dll")]public static extern void mouse_event(uint f,int x,int y,int d,UIntPtr e);}'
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
    $c0 = $bar.TotalProcessorTime.TotalMilliseconds; Start-Sleep 20; $bar.Refresh(); $use = ($bar.TotalProcessorTime.TotalMilliseconds - $c0) / 20; $mem = $bar.PrivateMemorySize64 / 1MB; Test-That ('at rest it needs little: {0:0.0} ms of CPU per second, {1:0} MB' -f $use, $mem) ($use -lt 40 -and $mem -lt 160)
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
    # the shortcuts of Windows open our panels, and those of Windows stay closed
    function Send-Key([byte[]]$keys) { foreach ($k in $keys) { [K]::keybd_event($k, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 40 }; [array]::Reverse($keys); foreach ($k in $keys) { [K]::keybd_event($k, 0, 2, [UIntPtr]::Zero); Start-Sleep -Milliseconds 40 } }
    function Get-Program([string]$exe, [string]$title) { foreach ($q in @(Get-Process $exe -ErrorAction SilentlyContinue)) { foreach ($v in $A::RootElement.FindAll($kids, (Is $A::ProcessIdProperty $q.Id))) { if ($v.Current.Name -like "$title*") { return $v } } } }
    function Get-WindowsPanel { $h = [T]::FindWindowW('ControlCenterWindow', [NullString]::Value); $h -ne [IntPtr]::Zero -and [K]::IsWindowVisible($h) }
    $names = Get-Process ShellHost -ErrorAction SilentlyContinue; "      ShellHost: $(if ($names) { 'runs' } else { 'does not run here' })"; if ($names) { Test-That 'the listener is inside ShellHost' (Wait-For { (Get-Process ShellHost).Modules.ModuleName -contains 'AeroTray.dll' }) }
    foreach ($x in @(@('Windows+A', 0x41, 'Quick settings'), @('Windows+N', 0x4E, 'Action centre')))
    {
        Send-Key 0x5B, $x[1]; $q = Wait-For { Get-Mine $x[2] }; Test-That "$($x[0]) opens $($x[2])" $q; Start-Sleep -Milliseconds 1200; Save-Screen ('key-' + $x[2] -replace ' ', '-'); Test-That '  and the panel of Windows stays closed' (-not (Get-WindowsPanel)); Send-Key 0x5B, $x[1]; Test-That '  the same keys close it' (Wait-For { -not (Get-Mine $x[2]) })
    }
    Send-Key 0x5B, 0x58; $m = Wait-For { $A::RootElement.FindFirst($all, (New-Object Windows.Automation.AndCondition (Is $A::ProcessIdProperty $bar.Id), (Is $A::NameProperty 'Device Manager'))) }; Test-That 'Windows+X opens the quick menu' $m; Start-Sleep 1; Save-Screen 'key-menu'; Send-Key 0x1B; Start-Sleep 1
    $orb = $w.FindFirst($all, (Is $A::NameProperty 'Start')); Test-That 'the menu closes with Escape' (Wait-For { -not $A::RootElement.FindFirst($all, (New-Object Windows.Automation.AndCondition (Is $A::ProcessIdProperty $bar.Id), (Is $A::NameProperty 'Device Manager'))) })
    Send-Key 0xAF; $q = Wait-For { Get-Mine 'Volume' } 4; Test-That 'a volume key shows the glass display' $q; Save-Screen 'key-volume'; Test-That '  which goes away by itself' (Wait-For { -not (Get-Mine 'Volume') } 6)
    foreach ($x in @(@('Windows+S', 0x53, 'AeroSearch', ''), @('Windows+I', 0x49, 'FrutigerAero', ''))) { Send-Key 0x5B, $x[1]; Test-That "$($x[0]) opens $($x[2])" (Wait-For { Get-Program $x[2] $x[3] } 20); Start-Sleep 2; Save-Screen "key-$($x[2])"; Get-Process $x[2] -ErrorAction SilentlyContinue | Stop-Process -Force }
    # the list of a taskbar button
    $any = @($w.FindAll($all, (Is $A::ControlTypeProperty ([Windows.Automation.ControlType]::Button)))) | Where-Object { $_.Current.Name -match 'Explorer|Edge|Store' } | Select-Object -First 1
    if ($any) { $r = $any.Current.BoundingRectangle; [void][K]::SetCursorPos([int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2)); [K]::mouse_event(8, 0, 0, 0, [UIntPtr]::Zero); [K]::mouse_event(16, 0, 0, 0, [UIntPtr]::Zero); $l = Wait-For { $A::RootElement.FindFirst($all, (New-Object Windows.Automation.AndCondition (Is $A::ProcessIdProperty $bar.Id), (New-Object Windows.Automation.OrCondition (Is $A::NameProperty 'Pin to the taskbar'), (Is $A::NameProperty 'Unpin from the taskbar')))) }; Test-That 'a right click on a button opens its list' $l; Start-Sleep 1; Save-Screen 'list'; Send-Key 0x1B } else { '      no taskbar button to right-click here' }
}
finally
{
    $e = $null; Get-ChildItem "$Out\data" -Recurse -Filter *.log | Get-Content | Select-Object -Last 12; Add-Type -Path "$Stage\FrutigerAero.Core.dll"; Test-That 'the taskbar ends when it is asked to' ([FrutigerAero.Companion]::Close('Taskbar') -and $bar.WaitForExit(8000)); if (-not $bar.HasExited) { $bar.Kill(); $bar.WaitForExit() }; if (-not $sample.HasExited) { $sample.Kill() }
}
Test-That 'Explorer is still the same' ((Get-Shell) -eq $shell); Test-That 'the listener leaves Explorer when the taskbar ends' (Wait-For { (Get-Process -Id $shell).Modules.ModuleName -notcontains 'AeroTray.dll' }); Start-Sleep 7; Save-Screen 'after'
if (Get-Process ShellHost -ErrorAction SilentlyContinue) { Test-That 'the listener leaves ShellHost too' (Wait-For { (Get-Process ShellHost).Modules.ModuleName -notcontains 'AeroTray.dll' }); Send-Key 0x5B, 0x41; Test-That 'Windows+A opens the panel of Windows again' (Wait-For { Get-WindowsPanel }); Save-Screen 'key-windows'; Send-Key 0x1B }
# keyboards and notifications, through the real interfaces of Windows
$k = [FrutigerAero.Languages]::Available() | Where-Object Code -eq '0407:00000407'; Test-That 'a keyboard can be added' ([FrutigerAero.Languages]::Add($k) -and (Wait-For { @([FrutigerAero.Languages]::Installed().Code) -contains '0407:00000407' }))
Test-That 'and removed' ([FrutigerAero.Languages]::Remove($k) -and (Wait-For { @([FrutigerAero.Languages]::Installed().Code) -notcontains '0407:00000407' }))
[void][Windows.UI.Notifications.ToastNotificationManager, Windows.UI.Notifications, ContentType = WindowsRuntime]
function Test-Notice([string]$id) { try { [Windows.UI.Notifications.ToastNotificationManager]::History.Clear($id) } catch { }; Start-Sleep 1; try { $x = [Windows.UI.Notifications.ToastNotificationManager]::GetTemplateContent([Windows.UI.Notifications.ToastTemplateType]::ToastText01); [Windows.UI.Notifications.ToastNotificationManager]::CreateToastNotifier($id).Show((New-Object Windows.UI.Notifications.ToastNotification $x)) } catch { }; Start-Sleep 2; try { @([Windows.UI.Notifications.ToastNotificationManager]::History.GetHistory($id)).Count -gt 0 } catch { $false } }
New-Item 'HKCU:\Software\Classes\AppUserModelId\FrutigerAero.Sample' -Force | Out-Null; Set-ItemProperty 'HKCU:\Software\Classes\AppUserModelId\FrutigerAero.Sample' DisplayName 'Sample program'; $R = [FrutigerAero.NoticeRules]
foreach ($id in 'FrutigerAero.Sample', '{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe') { Test-That "$(Split-Path $id -Leaf) shows a notification" (Wait-For { Test-Notice $id } 20) }
foreach ($turn in 'once', 'twice') # twice, because a switch that works only one time is a trap
{
    $R::All = $false; Test-That "all notifications off, ${turn}: the service takes it" ($R::Refresh()); Start-Sleep 4; Test-That '  none is shown' (-not (Test-Notice 'FrutigerAero.Sample')); $R::All = $true; Test-That '  all on: the service takes it' ($R::Refresh()); Test-That '  they are shown again within seconds' (Wait-For { Test-Notice 'FrutigerAero.Sample' } 20)
}
$names = New-Object 'Collections.Generic.Dictionary[string,string]'; $names['{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\WindowsPowerShell\v1.0\powershell.exe'] = 'PowerShell'; Test-That 'a program with a path as its id is in the list' (@($R::List($names) | Where-Object Name -eq 'PowerShell').Count -eq 1)
# the lock screen picture, through the real interface of Windows
Add-Type -Path "$Stage\FrutigerAero.Core.dll"; $was = "$Out\lock-before.jpg"; $has = [FrutigerAero.Modern]::SaveLockPicture($was); "      lock screen: the present picture $(if ($has) { 'is handed out' } else { 'is not handed out here' })"
[FrutigerAero.LockArt]::Draw("$Stage\Assets\Wallpapers\Tropical Lagoon.jpg", "$Out\lock-ours.jpg", [FrutigerAero.Tint]::Parse('#2A9FD6'), 1920, 1080); $set = [FrutigerAero.Modern]::SetLockPicture("$Out\lock-ours.jpg").Result; "      lock screen: our picture $(if ($set) { 'is accepted' } else { 'is not accepted here' })"
if ($set) { Test-That 'Windows shows our lock screen picture' ([FrutigerAero.Modern]::SaveLockPicture("$Out\lock-now.jpg") -and [FrutigerAero.LockArt]::Same("$Out\lock-now.jpg", "$Out\lock-ours.jpg")); if ($has) { Test-That 'and takes the old one back' ([FrutigerAero.Modern]::SetLockPicture($was).Result -and [FrutigerAero.Modern]::SaveLockPicture("$Out\lock-then.jpg") -and [FrutigerAero.LockArt]::Same("$Out\lock-then.jpg", $was)) } }
if ($script:bad) { "$script:bad failed"; exit 1 }; 'All checks passed'
