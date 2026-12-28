<#
.SYNOPSIS  The glass frame around another program: one per window, also when messages of Windows cross each other, and none after the program is gone.
.NOTES     Uses its own data folder and a small program made here, so it can run beside an installed theme. Nothing else is framed.
#>
param([Parameter(Mandatory)][string]$Stage, [string]$Out = "$PWD\frames-test", [int]$Rounds = 3)
$ErrorActionPreference = 'Stop'; $Stage = (Resolve-Path $Stage).Path; New-Item -ItemType Directory -Force $Out | Out-Null; $Out = (Resolve-Path $Out).Path; $script:bad = 0; $tag = "AeroFrameTarget$PID"
function Test-That([string]$what, $ok) { if ($ok) { "ok    $what" } else { $script:bad++; "FAIL  $what" } }
function Wait-For([scriptblock]$what, [int]$seconds = 8) { $end = (Get-Date).AddSeconds($seconds); do { $r = & $what; if ($r) { return $r }; Start-Sleep -Milliseconds 100 } while ((Get-Date) -lt $end) }
# a program without a title bar of its own that shows itself once more while it is asked for its icon
$code = 'using System;using System.Drawing;using System.Windows.Forms;using System.Runtime.InteropServices;class T:Form{[DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int c);[DllImport("user32.dll")]static extern int GetWindowLongW(IntPtr h,int i);[DllImport("user32.dll")]static extern int SetWindowLongW(IntPtr h,int i,int v);int n;T(){FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;Bounds=new Rectangle(300,200,500,300);Text="Frame target";ShowInTaskbar=true;}protected override bool ShowWithoutActivation{get{return true;}}protected override CreateParams CreateParams{get{var c=base.CreateParams;c.Style|=0x20000;return c;}}protected override void WndProc(ref Message m){if(m.Msg==0x7F&&n<4){n++;ShowWindow(Handle,0);ShowWindow(Handle,8);System.Threading.Thread.Sleep(60);}base.WndProc(ref m);}[STAThread]static void Main(){Application.Run(new T());}}'
Add-Type -TypeDefinition $code -OutputAssembly "$Out\$tag.exe" -OutputType WindowsApplication -ReferencedAssemblies System.Windows.Forms, System.Drawing
Add-Type 'using System;using System.Text;using System.Collections.Generic;using System.Runtime.InteropServices;public static class F{delegate bool P(IntPtr h,IntPtr l);[DllImport("user32.dll")]static extern bool EnumWindows(P p,IntPtr l);[DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out uint p);[DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr h);[DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowTextW(IntPtr h,StringBuilder s,int n);[DllImport("user32.dll")]public static extern bool PostMessageW(IntPtr h,uint m,IntPtr w,IntPtr l);public static IntPtr[] Of(int id,string title){var o=new List<IntPtr>();EnumWindows((h,l)=>{uint p;GetWindowThreadProcessId(h,out p);if(p==id&&IsWindowVisible(h)){var s=new StringBuilder(99);GetWindowTextW(h,s,99);if(s.ToString()==title)o.Add(h);}return true;},IntPtr.Zero);return o.ToArray();}}'
$data = "$Out\data"; New-Item -ItemType Directory -Force $data | Out-Null; "{`"FramedApps`":[`"$tag`"]}" | Set-Content "$data\settings.json" -Encoding ascii; $env:FRUTIGER_AERO_DATA = $data; $env:FRUTIGER_AERO_QUIET = '1'
$f = Start-Process "$Stage\AeroFrames.exe" -PassThru; Start-Sleep 2; $made = New-Object Collections.ArrayList
function Get-Frames { @([F]::Of($f.Id, 'Aero frame')) }
try {
    Test-That 'the program runs' (-not $f.HasExited)
    foreach ($end in 'closed', 'ended by force') { for ($i = 1; $i -le $Rounds; $i++) {
        $t = Start-Process "$Out\$tag.exe" -PassThru; [void]$made.Add($t); $one = Wait-For { (Get-Frames).Count -ge 1 }; Start-Sleep 1; $n = (Get-Frames).Count; Test-That "one window has one frame ($n)" ($one -and $n -eq 1)
        if ($end -eq 'closed') { [void][F]::PostMessageW(@([F]::Of($t.Id, 'Frame target'))[0], 0x10, [IntPtr]::Zero, [IntPtr]::Zero) } else { $t.Kill() }; [void]$t.WaitForExit(5000); [void](Wait-For { (Get-Frames).Count -eq 0 } 4); Test-That "none is left when the program is $end ($((Get-Frames).Count))" ((Get-Frames).Count -eq 0) } }
    Test-That 'the program still runs' (-not $f.HasExited)
} finally { foreach ($x in @($made) + $f) { if (-not $x.HasExited) { $x.Kill() } } }
if (Test-Path "$data\logs") { Get-ChildItem "$data\logs" -Filter *.log | Get-Content | Where-Object { $_ -match 'ERROR|WARN' } }
"$($script:bad) failed"; if ($script:bad) { exit 1 }
