<#
.SYNOPSIS  The agent's part that brings AeroSkin.dll into a classic program: at once, and after a library of an earlier version has left. FOR THROW-AWAY MACHINES ONLY, with the agent stopped.
.NOTES     It uses the names of the installed agent, so on a PC in use it would take the glass out of every program. The mark of an earlier library is imitated.
#>
param([string]$App = "$env:LOCALAPPDATA\Programs\FrutigerAero", [switch]$ThisMachineIsDisposable)
$ErrorActionPreference = 'Stop'; if ($env:GITHUB_ACTIONS -ne 'true' -and -not $ThisMachineIsDisposable) { throw 'Run this only on a machine that can be thrown away.' }; $script:bad = 0
function Test-That([string]$what, $ok) { if ($ok) { "ok    $what" } else { $script:bad++; "FAIL  $what" } }
$core = [Reflection.Assembly]::LoadFrom("$App\FrutigerAero.Core.dll"); $agent = [Reflection.Assembly]::LoadFrom("$App\FrutigerAero.Agent.exe"); $type = $agent.GetType('FrutigerAero.Agent.ProgramStyler'); $any = [Reflection.BindingFlags]'Static,Instance,Public,NonPublic'
$type.GetField('Only', $any).SetValue($null, 'charmap'); $file = "$env:TEMP\styler.log"; Remove-Item $file -ErrorAction SilentlyContinue
Add-Type -ReferencedAssemblies "$App\FrutigerAero.Core.dll" 'using System; public static class No { public static readonly Func<IntPtr, bool> One = p => false; }'; $type.GetField('Refuse', $any).SetValue($null, [No]::One) # a script block cannot answer on the thread of the styler
$paths = $core.GetType('FrutigerAero.ProductPaths').GetConstructors()[0].Invoke(@($App, "$env:TEMP\styler")); $log = $core.GetType('FrutigerAero.Log').GetConstructors()[0].Invoke(@($file)); $settings = [Activator]::CreateInstance($core.GetType('FrutigerAero.Settings'))
function Test-Loaded([int]$id) { (Get-Process -Id $id).Modules.ModuleName -contains 'AeroSkin.dll' }; function Wait-Loaded([int]$id, [int]$seconds) { for ($i = 0; $i -lt $seconds * 5; $i++) { if (Test-Loaded $id) { return $true }; Start-Sleep -Milliseconds 200 }; $false }
function Start-Map { $p = Start-Process charmap.exe -PassThru; [void]$p.WaitForInputIdle(10000); for ($i = 0; $i -lt 50 -and $p.MainWindowHandle -eq 0; $i++) { Start-Sleep -Milliseconds 100; $p.Refresh() }; $p }
Get-ChildItem "$env:SystemRoot\SystemResources\*.mun" -File | ForEach-Object { [void][IO.File]::ReadAllBytes($_.FullName).Length } # the library puts the icons of Windows back from these files; the first reading on a fresh machine can take very long, and is not what is tested
$one = Start-Map; $two = Start-Map; $mark = New-Object Threading.EventWaitHandle $true, 'ManualReset', "Local\FrutigerAero.Skin.$($two.Id)"; $s = $type.GetConstructors()[0].Invoke(@($paths, $log))
try {
    $type.GetMethod('Configure').Invoke($s, @($settings)); Test-That 'a classic program gets the library' (Wait-Loaded $one.Id 15); Start-Sleep 3; Test-That 'one that still holds an earlier library does not yet' (-not (Test-Loaded $two.Id)); Test-That 'and the log says so' ((Get-Content $file -Raw) -match 'charmap still holds')
    $mark.Dispose(); Test-That 'it gets the library as soon as the earlier one is gone' (Wait-Loaded $two.Id 15); $type.GetMethod('Configure').Invoke($s, @($settings)); Start-Sleep 2; Test-That 'nobody is entered twice' (@(Get-Content $file | Select-String 'Styled charmap').Count -eq 2)
} finally { $s.Dispose(); Get-Content $file; for ($i = 0; $i -lt 150 -and ((Test-Loaded $one.Id) -or (Test-Loaded $two.Id)); $i++) { Start-Sleep -Milliseconds 200 }; Test-That "the library leaves both programs ($([int]($i / 5)) s after the agent)" ($i -lt 150); $one.Kill(); $two.Kill() }
if ($script:bad) { exit 1 }
