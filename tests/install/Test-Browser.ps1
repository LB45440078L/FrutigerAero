<#
.SYNOPSIS  Starts Aero Browser with its real engine and visits pages of a small web server on this computer. Nothing on the internet is opened.
.NOTES     The parts do not depend on each other. All runs them side by side, each with its own data, and with -Keys the keys last, alone. Everything is written below -Out, also favourites and downloads. -Keys presses real keys and is for throw-away machines only.
#>
param([Parameter(Mandatory)][string]$Stage, [string]$Out = "$PWD\browser-test", [switch]$Keys, [ValidateSet('All', 'Pages', 'Asks', 'Traces', 'Choices', 'Adds')][string]$Part = 'All', [int]$Port = 47831)
$ErrorActionPreference = 'Stop'; $Stage = (Resolve-Path $Stage).Path; New-Item -ItemType Directory -Force "$Out\data" | Out-Null; $Out = (Resolve-Path $Out).Path; $script:bad = 0; $script:at = Get-Date; function Test-That([string]$what, $ok) { $now = Get-Date; $s = ' ({0:0.0} s)' -f ($now - $script:at).TotalSeconds; $script:at = $now; if ($ok) { "ok    $what$s" } else { $script:bad++; "FAIL  $what$s" } }
if ($Part -eq 'All')
{
    $n = 0; $runs = foreach ($x in 'Pages', 'Asks', 'Traces', 'Choices', 'Adds') { $n++; $o = "$Out\$($x.ToLowerInvariant())"; New-Item -ItemType Directory -Force $o | Out-Null; @{ Name = $x; Out = $o; P = Start-Process powershell.exe "-NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Stage `"$Stage`" -Out `"$o`" -Part $x -Port $($Port + $n)" -PassThru -WindowStyle Hidden -RedirectStandardOutput "$o\result.txt" -RedirectStandardError "$o\errors.txt" } }
    foreach ($r in $runs) { if (-not $r.P.WaitForExit(240000)) { $r.P.Kill(); $script:bad++; "FAIL  $($r.Name) did not finish" }; "--- $($r.Name)"; Get-Content "$($r.Out)\result.txt", "$($r.Out)\errors.txt"; if ((Get-Content "$($r.Out)\result.txt" | Select-Object -Last 1) -ne '0 failed') { $script:bad++ } }
    if ($Keys) { '--- Keys'; & powershell.exe -NoProfile -ExecutionPolicy Bypass -File $PSCommandPath -Stage $Stage -Out "$Out\keys" -Part Pages -Keys -Port $Port; if ($LASTEXITCODE) { $script:bad++ } }
    exit [int]($script:bad -gt 0)
}
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms; Add-Type -Path "$Stage\FrutigerAero.Core.dll"
Add-Type 'using System;using System.Runtime.InteropServices;public static class B{[StructLayout(LayoutKind.Sequential)]public struct R{public int L,T,Ri,B;}[DllImport("user32.dll")]public static extern bool GetWindowRect(IntPtr h,out R r);[DllImport("user32.dll")]public static extern bool PrintWindow(IntPtr h,IntPtr d,uint f);[DllImport("user32.dll")]public static extern bool SetProcessDPIAware();[DllImport("user32.dll")]public static extern bool SetForegroundWindow(IntPtr h);[DllImport("user32.dll")]public static extern IntPtr GetForegroundWindow();[DllImport("user32.dll")]public static extern void mouse_event(uint f,int x,int y,uint d,UIntPtr e);[DllImport("user32.dll")]public static extern bool SetCursorPos(int x,int y);[DllImport("user32.dll")]public static extern bool SetWindowPos(IntPtr h,IntPtr a,int x,int y,int w,int t,uint f);}'
[void][B]::SetProcessDPIAware(); $A = [Windows.Automation.AutomationElement]; $all = [Windows.Automation.TreeScope]::Descendants; $site = "http://localhost:$Port"
function Wait-For([scriptblock]$what, [int]$seconds = 12) { $end = (Get-Date).AddSeconds($seconds); do { $r = & $what; if ($r) { return $r }; Start-Sleep -Milliseconds 150 } while ((Get-Date) -lt $end) }
function Is($p, $v) { New-Object Windows.Automation.PropertyCondition $p, $v }
function Get-Window { $p.Refresh(); if ($p.MainWindowHandle -ne 0) { $A::FromHandle($p.MainWindowHandle) } }
function Find([string]$name) { $w = Get-Window; if ($w) { $w.FindFirst($all, (Is $A::NameProperty $name)) } }
function Press([string]$name, [int]$seconds = 8) { $can = New-Object Windows.Automation.AndCondition (Is $A::NameProperty $name), (Is $A::IsInvokePatternAvailableProperty $true); $e = Wait-For { $w = Get-Window; if ($w) { $w.FindFirst($all, $can) } } $seconds; if (-not $e) { return $false }; try { $e.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() } catch { <# the page has just drawn itself anew, and the button is another one #> Start-Sleep -Milliseconds 500; (Get-Window).FindFirst($all, $can).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke() }; $true }
function Get-Tabs { @((Get-Window).FindAll($all, (Is $A::ControlTypeProperty ([Windows.Automation.ControlType]::RadioButton))) | ForEach-Object { $_.Current.Name } | Where-Object { $_ -notin 'Favourites', 'History', 'Downloads' }) }
function Test-Title([string]$t, [int]$seconds = 15) { [bool](Wait-For { $p.Refresh(); $p.MainWindowTitle -like "$t*" } $seconds) }
function Save-Window([string]$name) { $r = New-Object B+R; $p.Refresh(); [void][B]::GetWindowRect($p.MainWindowHandle, [ref]$r); $b = New-Object Drawing.Bitmap ($r.Ri - $r.L), ($r.B - $r.T); $g = [Drawing.Graphics]::FromImage($b); $d = $g.GetHdc(); [void][B]::PrintWindow($p.MainWindowHandle, $d, 2); $g.ReleaseHdc($d); $g.Dispose(); $b.Save("$Out\$name.png"); $b.Dispose() }
function Open([string]$arguments = '/new') { Start-Process "$Stage\AeroBrowser.exe" $arguments -PassThru }
# the real pointer, so only with -Keys. Messages sent to the window do not do: WPF asks Windows whether the button is down
function Get-Heads { @((Get-Window).FindAll($all, (Is $A::ControlTypeProperty ([Windows.Automation.ControlType]::RadioButton))) | Where-Object { $_.Current.Name -notin 'Favourites', 'History', 'Downloads' } | Sort-Object { $_.Current.BoundingRectangle.X }) }
function Send-Mouse([double]$x, [double]$y, [string]$what, [int]$tox = 0) {
    $at = New-Object Drawing.Point ([int]$x), ([int]$y)
    [void][B]::SetCursorPos($at.X, $at.Y); Start-Sleep -Milliseconds 150; if ($what -eq 'middle') { [B]::mouse_event(32, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 60; [B]::mouse_event(64, 0, 0, 0, [UIntPtr]::Zero) } else { [B]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 60; if ($what -eq 'drag') { foreach ($i in 1..12) { [void][B]::SetCursorPos([int]($x + ($tox - $x) * $i / 12), $at.Y); Start-Sleep -Milliseconds 25 } }; [B]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero) }
    Start-Sleep -Milliseconds 400
}
function Click-Tab([int]$i, [string]$what = 'left') { $r = (Get-Heads)[$i].Current.BoundingRectangle; Send-Mouse ($r.X + $r.Width * .4) ($r.Y + $r.Height / 2) $what }
function Send-Keys([string]$k) { $p.Refresh(); $front = Wait-For { if ([B]::GetForegroundWindow() -eq $p.MainWindowHandle) { $true } else { $h = $p.MainWindowHandle; [void][B]::SetWindowPos($h, [IntPtr]-1, 0, 0, 0, 0, 0x13); $r = New-Object B+R; [void][B]::GetWindowRect($h, [ref]$r); [void][B]::SetCursorPos([Math]::Max(10, $r.L + 360), $r.T + 12); [B]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); [B]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 700; [void][B]::SetWindowPos($h, [IntPtr]-2, 0, 0, 0, 0, 0x13) } } 12 <# a click on the title, as a person would do; Windows does not let a program without input do it #>; if (-not $front) { throw 'The browser does not come to the front.' }; [Windows.Forms.SendKeys]::SendWait($k); Start-Sleep -Milliseconds 500 }

$server = Start-Job -ArgumentList $Port, "$Out\server.txt" {
    param($port, $log) $l = New-Object Net.HttpListener; $l.Prefixes.Add("http://localhost:$port/"); $l.Prefixes.Add("http://127.0.0.1:$port/"); $l.Start()
    $style = '<meta charset="utf-8"><link rel="icon" href="data:,"><style>body{font:17px Segoe UI;margin:40px}</style>'
    $pages = @{
        '/meadow' = "<title>Meadow notes</title>$style<h1>Meadow notes</h1><p>The river runs past the old mill. In June the river is warm, and by the river grow irises.<p><a href='/second'>Second page</a> <a href='/third' target='_blank'>Third page in a new window</a> <a href='/file.bin'>A file</a>"
        '/second' = "<title>Second page</title>$style<h1>Second page</h1>"; '/third' = "<title>Third page</title>$style<h1>Third page</h1>"; '/secret' = "<title>Secret page</title>$style<h1>Secret page</h1>"
        '/pushy'  = "<title>Pushy page</title>$style<h1>Pushy page</h1><script>window.open('/third')</script>"
        '/leave'  = "<title>Leave page</title>$style<h1>Leave page</h1><button onclick='window.close()'>Close myself</button>"; '/door' = "<title>Door page</title>$style<h1>Door page</h1><a href='/leave' target='_blank' rel='opener'>Open the leaver</a><script>addEventListener('click',()=>fetch('/pressed'),true)</script>"
        '/shade'  = "<title>Shade page</title>$style<h1>Shade page</h1><script>document.title=(matchMedia('(prefers-color-scheme: dark)').matches?'Dark':'Light')+' shade'+(navigator.globalPrivacyControl?' signal':'')</script>"
        '/outer'  = "<title>Outer page</title>$style<h1>Outer page</h1><iframe src='http://localhost:$port/inner'></iframe><script>setTimeout(()=>{document.querySelector('iframe').src='http://localhost:$port/inner?again'},900)</script>"; '/inner' = '<title>Inner page</title><p>Inner'
        '/keep'   = "<title>Keep page</title>$style<h1>Keep page</h1><a href='/second'>Go on</a><script>addEventListener('pageshow',e=>{if(e.persisted)document.title='Kept page'})</script>"
        '/where'  = "<title>Where page</title>$style<h1>Where page</h1><p id=a>waiting<script>navigator.geolocation.getCurrentPosition(()=>a.textContent='allowed',e=>{a.textContent='refused '+e.code;fetch('/told?refused'+e.code)})</script>"
    }
    while ($true) {
        $c = $l.GetContext(); $u = $c.Request.Url; if ($u.AbsolutePath -eq '/stop') { $c.Response.Close(); $l.Stop(); return }; Add-Content $log "$($u.PathAndQuery) cookie=[$($c.Request.Headers['Cookie'])] gpc=[$($c.Request.Headers['Sec-GPC'])]"; $r = $c.Response
        try {
            if ($u.AbsolutePath -eq '/file.bin') { $r.ContentType = 'application/octet-stream'; $r.AddHeader('Content-Disposition', 'attachment; filename="meadow data.bin"'); $b = New-Object byte[] 300000 }
            elseif ($pages[$u.AbsolutePath]) { $r.ContentType = 'text/html'; $r.AddHeader('Set-Cookie', $(if ($u.AbsolutePath -eq '/inner') { 'follower=here; Max-Age=9999; SameSite=None; Secure' } else { 'visitor=known; Max-Age=9999' })); $b = [Text.Encoding]::UTF8.GetBytes('<!DOCTYPE html>' + $pages[$u.AbsolutePath]) } else { $r.StatusCode = 404; $b = [Text.Encoding]::UTF8.GetBytes('nothing') }
            $r.ContentLength64 = $b.Length; $r.OutputStream.Write($b, 0, $b.Length); $r.Close()
        } catch { }
    }
}
$env:FRUTIGER_AERO_DATA = "$Out\data"; $env:FRUTIGER_AERO_QUIET = '1'; $p = $null; $data = "$Out\data\browser"
function Find-Any([string]$name) { $A::RootElement.FindAll([Windows.Automation.TreeScope]::Children, (Is $A::ProcessIdProperty $p.Id)) | ForEach-Object { $_.FindFirst([Windows.Automation.TreeScope]::Subtree, (Is $A::NameProperty $name)) } | Where-Object { $_ } | Select-Object -First 1 }
function Press-Any([string]$name, [int]$seconds = 10) { $e = Wait-For { Find-Any $name } $seconds; if (-not $e) { return $false }; foreach ($k in [Windows.Automation.InvokePattern], [Windows.Automation.TogglePattern], [Windows.Automation.SelectionItemPattern]) { $q = $null; if ($e.TryGetCurrentPattern($k::Pattern, [ref]$q)) { if ($q.PSObject.Methods['Invoke']) { $q.Invoke() } elseif ($q.PSObject.Methods['Toggle']) { $q.Toggle() } else { $q.Select() }; return $true } }; $false }
function Set-Choice([hashtable]$h) { New-Item -ItemType Directory -Force $data | Out-Null; $f = "$data\browser.json"; $j = if (Test-Path $f) { Get-Content $f -Raw | ConvertFrom-Json } else { New-Object PSObject }; foreach ($k in $h.Keys) { $j | Add-Member -NotePropertyName $k -NotePropertyValue $h[$k] -Force }; [IO.File]::WriteAllText($f, ($j | ConvertTo-Json -Depth 5)) }
function Close-Browser { $p.Refresh(); [void]$p.CloseMainWindow(); [void](Wait-For { $p.Refresh(); $p.MainWindowHandle -eq 0 } 8); Start-Sleep 1; Stop-Browser }
function Stop-Browser { [void][FrutigerAero.Companion]::Close('Browser'); [void]$p.WaitForExit(12000); Start-Sleep 2 }
function Get-Log { if (Test-Path "$Out\server.txt") { Get-Content "$Out\server.txt" } }
try
{
    if ($Part -eq 'Pages')
    {
        # the engine is ready before the first address, and going back does not load again, also after some time on the start page: with no page visible for a while, the engine once kept none
        $p = Open; Test-That 'the engine starts while the start page is shown' (Wait-For { Test-Path "$data\profile\EBWebView\Default" } 25); Start-Sleep 7; (Open "$site/keep").WaitForExit(9000) | Out-Null; Test-That 'the first page uses the tab of the start page' ((Test-Title 'Keep page' 30) -and (Get-Tabs).Count -eq 1); [void](Press 'Go on'); [void](Test-Title 'Second page'); $n = @(Get-Log).Count; Test-That 'back brings the page from memory' ((Press 'Back (Alt+Left)') -and (Test-Title 'Kept page')); Test-That 'and asks the site for nothing' (@(Get-Log).Count -eq $n); Stop-Browser
        # pages and tabs
        $p = Open "$site/meadow"; Test-That 'a page opens' (Test-Title 'Meadow notes' 40)
        Test-That 'one tab' ((Get-Tabs).Count -eq 1); Test-That 'the address says that the connection is not encrypted' (Find 'The connection to this site is not encrypted')
        Test-That 'a link opens' ((Press 'Second page') -and (Test-Title 'Second page')); Test-That 'back' ((Press 'Back (Alt+Left)') -and (Test-Title 'Meadow notes')); Test-That 'forward' ((Press 'Forward (Alt+Right)') -and (Test-Title 'Second page')); [void](Press 'Back (Alt+Left)'); [void](Test-Title 'Meadow notes')
        Test-That 'a link for a new window opens one new tab' ((Press 'Third page in a new window') -and (Test-Title 'Third page') -and (Get-Tabs).Count -eq 2); Save-Window 'two-tabs'
        Test-That 'the button for a new tab opens exactly one' ((Press 'New tab (Ctrl+T)') -and (Wait-For { (Get-Tabs).Count -eq 3 } 4)); Start-Sleep 1; Test-That 'and no more follow' ((Get-Tabs).Count -eq 3)
        Test-That 'closing tabs' ((Press 'Close tab') -and (Wait-For { (Get-Tabs).Count -eq 2 } 4))
        (Open "$site/meadow").WaitForExit(9000) | Out-Null; Test-That 'a second start gives its page to the open window' (Test-Title 'Meadow notes')

        if ($Keys) {
            [void](Test-Title 'Meadow notes' 3); Send-Keys '{ESC}' # the window is in front from here on
            # every tab comes to the front with one click on it, whichever is in front
            $heads = Get-Heads; $wrong = @(); foreach ($i in (0..($heads.Count - 1)) + (($heads.Count - 1)..0)) { $name = (Get-Heads)[$i].Current.Name; Click-Tab $i; if (-not (Wait-For { $p.Refresh(); $s = (Get-Heads)[$i].GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected; $s -and $p.MainWindowTitle -like "$name*" } 4)) { $wrong += "$i $name" } }; Test-That "a click on a tab brings it to the front ($($heads.Count) tabs) $($wrong -join ', ')" ($heads.Count -ge 2 -and $wrong.Count -eq 0)
            Click-Tab 0; $names = @(Get-Heads | ForEach-Object { $_.Current.Name }); $one = (Get-Heads)[0].Current.BoundingRectangle; $two = (Get-Heads)[1].Current.BoundingRectangle; Send-Mouse ($one.X + $one.Width * .4) ($one.Y + $one.Height / 2) 'drag' ($two.X + $two.Width * .7); $new = @(Get-Heads | ForEach-Object { $_.Current.Name }); Test-That "a tab can be dragged to another place ($($names -join ', ') -> $($new -join ', '))" ($new[1] -eq $names[0] -and $new[0] -eq $names[1])
            Click-Tab 0; Test-That 'and a click works after that' (Test-Title $new[0] 4); Click-Tab 1; Test-That 'on every tab' (Test-Title $new[1] 4)
            [void](Press 'New tab (Ctrl+T)'); $n = (Wait-For { $c = (Get-Heads).Count; if ($c -gt $names.Count) { $c } } 4); $r = (Get-Heads)[$n - 1].Current.BoundingRectangle; Click-Tab 0; Send-Mouse ($r.X + $r.Width - 16) ($r.Y + $r.Height / 2) 'left'; Test-That 'the cross closes a tab behind, and the one in front stays' ((Wait-For { (Get-Heads).Count -eq $n - 1 } 4) -and (Test-Title $new[0] 4))
            [void](Press 'New tab (Ctrl+T)'); [void](Wait-For { (Get-Heads).Count -eq $n } 4); Click-Tab ($n - 1) 'middle'; Test-That 'the middle button closes a tab' (Wait-For { (Get-Heads).Count -eq $n - 1 } 4); $back = [array]::IndexOf(@(Get-Heads | ForEach-Object { $_.Current.Name }), 'Meadow notes'); if ($back -ge 0) { Click-Tab $back }
            Send-Keys '^f'; Send-Keys 'river'; Test-That 'find counts the matches' (Wait-For { Find '1 of 3' } 6); Save-Window 'find'; Send-Keys '{ESC}'
            Send-Keys '^l'; Send-Keys "localhost:$Port/second{ENTER}"; Test-That 'an address is typed' (Test-Title 'Second page'); Send-Keys '%{LEFT}'; Test-That 'Alt+Left goes back' (Test-Title 'Meadow notes')
            $n = (Get-Tabs).Count; Send-Keys '^t'; Test-That 'Ctrl+T' (Wait-For { (Get-Tabs).Count -eq $n + 1 } 4); Send-Keys '^w'; Test-That 'Ctrl+W' (Wait-For { (Get-Tabs).Count -eq $n } 4); Send-Keys '^+t'; Start-Sleep 1
            $was = New-Object B+R; [void][B]::GetWindowRect($p.MainWindowHandle, [ref]$was); Send-Keys '{F11}'; $r = New-Object B+R; [void][B]::GetWindowRect($p.MainWindowHandle, [ref]$r); $s = [Windows.Forms.Screen]::PrimaryScreen.Bounds; Test-That 'F11 fills the screen' ($r.L -eq 0 -and $r.T -eq 0 -and $r.Ri -eq $s.Width -and $r.B -eq $s.Height); Send-Keys '{F11}'; [void][B]::GetWindowRect($p.MainWindowHandle, [ref]$r); Test-That 'and F11 gives it back' (($r.L, $r.T, $r.Ri, $r.B -join ' ') -eq ($was.L, $was.T, $was.Ri, $was.B -join ' ') -and $r.B -lt $s.Height)
            $some = @{ Page = 'View source'; Safety = 'Delete browsing history...'; Tools = 'Quick Tabs' }; foreach ($m in 'Page', 'Safety', 'Tools') { $done = Press $m; Test-That "the menu $m opens" ($done -and (Wait-For { $A::RootElement.FindFirst($all, (New-Object Windows.Automation.AndCondition (Is $A::ProcessIdProperty $p.Id), (Is $A::ControlTypeProperty ([Windows.Automation.ControlType]::MenuItem)), (Is $A::NameProperty $some[$m]))) } 5)); Start-Sleep -Milliseconds 400; $b = [Windows.Forms.Screen]::PrimaryScreen.Bounds; $c = New-Object Drawing.Bitmap $b.Width, $b.Height; $g = [Drawing.Graphics]::FromImage($c); $g.CopyFromScreen(0, 0, 0, 0, $b.Size); $c.Save("$Out\menu-$m.png"); $g.Dispose(); $c.Dispose(); [Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 300 }
        }
    }
    if ($Part -eq 'Asks')
    {
        # what a page may not do by itself
        $p = Open "$site/pushy"; [void](Test-Title 'Pushy page' 40); $n = (Get-Tabs).Count; Test-That 'a window that opens by itself is blocked, and it is said' ((Wait-For { Find 'Open it once' } 6) -and (Get-Tabs).Count -eq $n); Save-Window 'blocked'
        (Open "$site/where").WaitForExit(9000) | Out-Null; [void](Test-Title 'Where page'); Test-That 'a page has to ask for the location' (Wait-For { Find 'Never here' } 8); Test-That 'and gets no when refused' ((Press 'Never here') -and (Wait-For { (Get-Log) -match '^/told\?refused1' } 8))

        # downloads and favourites
        (Open "$site/meadow").WaitForExit(9000) | Out-Null; [void](Test-Title 'Meadow notes'); Test-That 'a file is downloaded whole' ((Press 'A file') -and (Wait-For { (Get-Item "$Out\data\Downloads\meadow data.bin" -ErrorAction SilentlyContinue).Length -eq 300000 } 12)); Test-That 'and it is said' (Wait-For { Find 'Open folder' } 6)
        Test-That 'a page is added to the favourites' ((Press 'Add this page to the favourites (Ctrl+D)') -and (Wait-For { Get-ChildItem "$Out\data\Favourites" -Filter '*.url' -Recurse -ErrorAction SilentlyContinue } 5)); Save-Window 'download'
    }
    if ($Part -eq 'Traces')
    {
        # ended by force, then started again
        $p = Open "$site/meadow"; [void](Test-Title 'Meadow notes' 40); (Open "$site/second").WaitForExit(9000) | Out-Null; [void](Test-Title 'Second page'); Start-Sleep 4; $p.Kill(); [void]$p.WaitForExit(5000); Start-Sleep 1; $p = Open; Test-That 'after a crash it offers the pages again' (Wait-For { Find 'Open those pages again' } 15); Test-That 'and opens them' ((Press 'Open those pages again') -and (Wait-For { (Get-Tabs).Count -eq 2 } 8)); Save-Window 'again'
        Test-That 'it ends when asked' ([FrutigerAero.Companion]::Close('Browser') -and $p.WaitForExit(8000)); $saved = (Get-ChildItem $data -File | Get-Content -Raw) -join ''; Test-That 'the history is kept' ($saved -match '/second')

        # nothing stays of a private window
        $p = Open "/private $site/secret"; Test-That 'a private window opens' (Test-Title 'Secret page' 20); Test-That 'and says so' ($p.MainWindowTitle -like '*InPrivate*'); Save-Window 'private'; Test-That 'a site does not recognise the visitor there' ((Get-Log) -match '^/secret cookie=\[\]'); Test-That 'and gets the privacy signal' ((Get-Log) -match '^/secret .*gpc=\[1\]'); [void][FrutigerAero.Companion]::Close('Browser'); [void]$p.WaitForExit(8000)
        $saved = (Get-ChildItem $data -File | Get-Content -Raw) -join ''; Test-That 'nothing about it is written down' ($saved -notmatch '/secret'); $trace = Get-ChildItem $data -Recurse -File -ErrorAction SilentlyContinue | Where-Object { $_.Length -lt 20MB } | Select-String -Pattern "localhost:$Port/secret" -SimpleMatch -List -ErrorAction SilentlyContinue; Test-That "nor in the files of the engine $(@($trace | ForEach-Object { Split-Path $_.Path -Leaf }) -join ', ')" (-not $trace)
    }
    if ($Part -eq 'Choices')
    {
        # a page that closes itself takes only its tab with it. The engine can lose a simulated click on a page that has just appeared; it is repeated only if the page saw none
        $p = Open "$site/door"; [void](Test-Title 'Door page' 40); Test-That 'a page opens a second one' ((Press 'Open the leaver') -and ((Test-Title 'Leave page' 6) -or ($(if (-not ((Get-Log) -match '^/pressed')) { Press 'Open the leaver' }) -or $true) -and (Test-Title 'Leave page'))); if ($script:bad) { "      tabs: $((Get-Tabs) -join ' | '); requests: $((Get-Log) -join ' ; '); blocked: $([bool](Find 'Open it once'))" }; Save-Window 'leave'; Test-That 'which closes itself, and the window stays' ((Press 'Close myself') -and (Test-Title 'Door page') -and -not $p.HasExited)

        # the window for settings, and cookies
        (Open '/settings:Cookies').WaitForExit(9000) | Out-Null; Test-That 'the settings open' (Wait-For { Find-Any 'Find a site' } 15); Test-That 'the site with a cookie is listed' (Wait-For { Find-Any 'Delete the cookies of localhost' } 10); Test-That 'its cookies are deleted' ((Press-Any 'Delete the cookies of localhost') -and (Wait-For { Find-Any 'No site has left cookies.' } 8)); Start-Sleep 1
        (Open "$site/second").WaitForExit(9000) | Out-Null; [void](Test-Title 'Second page'); Test-That 'the site does not know the visitor any more' (Wait-For { (Get-Log) -match '^/second cookie=\[\]' } 6); Test-That 'the signal against selling data is sent' ((Get-Log) -match '^/second .*gpc=\[1\]'); Test-That 'every page of the settings opens' (-not ('General', 'Appearance', 'Search', 'Privacy and safety', 'Extensions' | Where-Object { -not (Press-Any $_) })); Stop-Browser

        # dark, and forgetful
        Set-Choice @{ Colours = 'Dark'; Edges = $true; EndCookies = $true; EndHistory = $true; Signal = $false }; $p = Open "$site/shade"; Test-That 'a dark browser asks for dark pages' (Test-Title 'Dark shade' 30); Test-That 'and the signal can be turned off' ($p.MainWindowTitle -notlike '*signal*'); Save-Window 'dark'; $b = New-Object Drawing.Bitmap "$Out\dark.png"; $c = $b.GetPixel([int]($b.Width / 2), [int]($b.Height * 0.7)); $b.Dispose(); Test-That 'and black words without a background of their own stay on white' ($c.R -gt 240 -and $c.G -gt 240); (Open "$site/meadow").WaitForExit(9000) | Out-Null; [void](Test-Title 'Meadow notes'); Test-That 'the cookie is there while it runs' ((Get-Log) -match '^/meadow cookie=\[visitor=known\]')
        Close-Browser; $saved = (Get-ChildItem $data -File | Get-Content -Raw) -join ''; Test-That 'no history is left at the end' ($p.HasExited -and $saved -notmatch '/meadow'); $n = @(Get-Log).Count; $p = Open "$site/second"; [void](Test-Title 'Second page' 30); Test-That 'and no cookies' ((Get-Log | Select-Object -Skip $n) -match '^/second cookie=\[\]')
        $p.Kill(); [void]$p.WaitForExit(5000); Start-Sleep 3; $n = @(Get-Log).Count; $p = Open "$site/second"; [void](Test-Title 'Second page' 30); Test-That 'after a crash they are deleted before the first page' ((Get-Log | Select-Object -Skip $n) -match '^/second cookie=\[\]'); Stop-Browser
        Set-Choice @{ Colours = 'Light'; EndCookies = $false; EndHistory = $false; Never = @('Geolocation') }; $p = Open "$site/where"; [void](Test-Title 'Where page' 30); Test-That 'what may never be asked is refused at once' ((Wait-For { (Get-Log) -match '^/told\?refused1' } 8) -and -not (Find 'Never here'))
    }
    if ($Part -eq 'Choices')
    {
        # cookies of other sites, and pages without a dark version: once on, once off. 127.0.0.1 and localhost are two sites for the engine
        Stop-Browser; foreach ($on in $true, $false) { Set-Choice @{ Colours = 'Dark'; Darken = $on; Others = $on; Signal = $on; Never = @() }; $n = @(Get-Log).Count; $p = Open "http://127.0.0.1:$Port/outer"; [void](Test-Title 'Outer page' 30); $again = Wait-For { Get-Log | Select-Object -Skip $n | Where-Object { $_ -match '^/inner\?again' } } 8; Test-That "the signal is $(('not sent', 'sent')[[int]$on]) to frames of other sites" ($again -and ($again -match 'gpc=\[1\]') -eq $on); Test-That "cookies of other sites are $(('sent', 'not sent')[[int]$on])" ($again -and ($again -match 'follower=here') -ne $on); Start-Sleep 1; Save-Window "darken-$on"; $b = New-Object Drawing.Bitmap "$Out\darken-$on.png"; $c = $b.GetPixel([int]($b.Width / 2), [int]($b.Height * 0.8)); $b.Dispose(); Test-That "a page without a dark version is $(('left white', 'darkened')[[int]$on])" (($c.R -lt 60) -eq $on); Stop-Browser }
    }
    if ($Part -eq 'Adds')
    {
        # an extension of its own, as the browser stores them after it has checked their signatures
        $id = 'gndggepainkgigjdhdlmclnlcggebnaj'; $key = 'MIIBIjANBgkqhkiG9w0BAQEFAAOCAQ8AMIIBCgKCAQEA1rMoJpwX/PpMv+HijvENB084pOPp3L7aoNuJmeWtxCZCuHeJ5ZL3UkWZfHKvwCc5rgZPPjfatGRBflxyp5DoESbsBAzoMS4FKAt3//C/UdPUGH6QDsp6sssDQHncB5C5I7xVW7B1GJ6O4Pi54d11AAQBftANLfZhSTBe2/S87MqGoHAixu3Lje7EIBvtmc9ou0Lzclgrhe72DHGAvqXudrBqz9cSoPL1S4XkNyOskCmiYg5HTpbQynaXzQSIZQOga3yPOaoqF5Z645bd8PLwyCopFX1qXXCx0EM8YuPkxvDMDKH7rZtF+UVQrpPvIMCEx4/M8ppTvBzDJNK5Qc/48wIDAQAB'; $x = "$data\extensions\$id"; New-Item -ItemType Directory -Force $x | Out-Null
        [IO.File]::WriteAllText("$x\manifest.json", ('{"manifest_version":3,"name":"Meadow test","version":"1.0","key":"KEY","permissions":["tabs","storage"],"host_permissions":["http://localhost/*"],"action":{"default_popup":"panel.html"},"options_page":"options.html","background":{"service_worker":"back.js"},"content_scripts":[{"matches":["http://localhost/*"],"js":["mark.js"]}]}' -creplace 'KEY', $key))
        [IO.File]::WriteAllText("$x\mark.js", "document.title='Marked '+document.title"); [IO.File]::WriteAllText("$x\back.js", "chrome.runtime.onInstalled.addListener(()=>{})"); [IO.File]::WriteAllText("$x\options.html", '<!DOCTYPE html><title>Options of the test</title><h1>Options of the test</h1>')
        [IO.File]::WriteAllText("$x\panel.html", '<!DOCTYPE html><meta charset="utf-8"><title>Panel</title><body style="width:260px"><h2 id=a>...</h2><button id=t>Open a tab</button><button id=c>Leave</button><script src="panel.js"></script>'); [IO.File]::WriteAllText("$x\panel.js", "chrome.tabs.query({active:true,currentWindow:true},l=>{document.getElementById('a').textContent='Front '+new URL(l[0].url).pathname});document.getElementById('t').onclick=()=>chrome.tabs.create({url:'http://localhost:$Port/third'});document.getElementById('c').onclick=()=>window.close()")
        [IO.File]::WriteAllText("$data\extensions\extensions.json", "[{""Id"":""$id"",""Store"":""Chrome Web Store"",""Version"":""1.0"",""Name"":""Meadow test"",""About"":""A test"",""Panel"":""panel.html"",""Options"":""options.html"",""Kind"":3,""On"":true,""Fresh"":true,""May"":[]}]"); Set-Choice @{ Signal = $true }
        $p = Open "$site/meadow"; Test-That 'an extension works on the first page' (Test-Title 'Marked Meadow notes' 40)
        function Open-Panel { foreach ($try in 1..4) { if ((Press-Any 'Extensions') -and (Press-Any 'Meadow test' 3)) { return $true } }; $false } # a menu of a window in the background closes when another window comes
        Test-That 'its panel opens and knows the page in front' ((Open-Panel) -and (Wait-For { Find-Any 'Front /meadow' } 15)); Test-That 'a panel that closes itself leaves the browser alone' ((Press-Any 'Leave') -and (Wait-For { -not (Find-Any 'Front /meadow') } 6) -and -not $p.HasExited -and (Get-Tabs).Count -eq 1)
        Test-That 'it opens a page in a tab' ((Open-Panel) -and (Press-Any 'Open a tab' 15) -and (Test-Title 'Marked Third page') -and (Get-Tabs).Count -eq 2)
        (Open "/private $site/secret").WaitForExit(9000) | Out-Null; Test-That 'it does not see private windows' (Wait-For { Find-Any 'Secret page' } 15)
        (Open '/settings:Extensions').WaitForExit(9000) | Out-Null; Test-That 'it is turned off' (Press-Any 'Meadow test is on' 12); Start-Sleep 2; (Open "$site/second").WaitForExit(9000) | Out-Null; Test-That 'and then does nothing' (Test-Title 'Second page')
        Test-That 'its options open in a tab' (Press-Any 'Meadow test is on'); Start-Sleep 1; Test-That 'when it is on' ((Press-Any 'Options: Meadow test') -and (Test-Title 'Options of the test'))
        Test-That 'it is removed' ((Press-Any 'Remove: Meadow test') -and (Press-Any 'Remove it' 6) -and (Wait-For { (Get-Content "$data\extensions\extensions.json" -Raw) -notmatch $id } 8)); Stop-Browser; $p = Open "$site/meadow"; Test-That 'and is gone after the next start' ((Test-Title 'Meadow notes' 30) -and -not (Test-Path $x))
    }
}
catch { $script:bad++; "FAIL  $($_.Exception.Message) at line $($_.InvocationInfo.ScriptLineNumber)" }
finally { if ($p -and -not $p.HasExited) { $p.Kill() }; try { [void](Invoke-WebRequest "$site/stop" -UseBasicParsing -TimeoutSec 5) } catch { }; [void](Wait-Job $server -Timeout 5); Remove-Job $server -Force; Get-ChildItem "$Out\data\logs" -Filter *.log -ErrorAction SilentlyContinue | Get-Content | Select-String 'ERROR|WARN' | Select-Object -Last 8 | ForEach-Object { $_.Line.Substring(0, [Math]::Min(500, $_.Line.Length)) } }
"$script:bad failed"; exit [int]($script:bad -gt 0)
