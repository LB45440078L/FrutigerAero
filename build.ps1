<#
.SYNOPSIS  Builds, tests and packages Frutiger Aero into .\release.
.EXAMPLE   .\build.ps1                 compile, test, package, validate, checksums
.EXAMPLE   .\build.ps1 -GetTools       first download the pinned .NET SDK and WiX into .\.tools (about 300 MB)
.EXAMPLE   .\build.ps1 -Assets         also redraw every wallpaper, icon, pointer and sound (takes several minutes)
.EXAMPLE   .\build.ps1 -DocsOnly       refresh release\docs and the checksums, leaving the tested MSI as it is
.NOTES     Needs no administrator rights and installs nothing on the PC. Nothing is downloaded without -GetTools.
#>
param([switch]$GetTools, [switch]$Assets, [switch]$SkipTests, [switch]$DocsOnly)
$ErrorActionPreference = 'Stop'; $root = $PSScriptRoot; $tools = "$root\.tools"
$sdk = '10.0.405'; $wixVersion = '5.0.2'
$sdkHash = '0f6f74b00a3a610520f722ae54ef00fdd5039df797eae23f42ed705a0d7d156759ca4aedbf888f5039d60d75e9a547e330e03e3f73a567a06c519fb09237c282'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'; $env:DOTNET_NOLOGO = '1'; $env:DOTNET_ROOT = "$tools\dotnet"
$version = ([xml](Get-Content "$root\Directory.Build.props")).Project.PropertyGroup.Version  # the only place where the version is written
$dotnet = "$tools\dotnet\dotnet.exe"; $wix = "$tools\wix\wix.exe"
function Invoke-Tool([string]$what, [string]$exe, [string[]]$arguments) { Write-Host "  $what"; & $exe @arguments; if ($LASTEXITCODE -ne 0) { throw "$what failed (exit code $LASTEXITCODE)." } }

if ($GetTools) {
    New-Item -ItemType Directory -Force "$tools\dl" | Out-Null; $zip = "$tools\dl\sdk.zip"
    if (-not (Test-Path $dotnet)) {
        Write-Host "Downloading .NET SDK $sdk"; $ProgressPreference = 'SilentlyContinue'
        Invoke-WebRequest "https://builds.dotnet.microsoft.com/dotnet/Sdk/$sdk/dotnet-sdk-$sdk-win-x64.zip" -OutFile $zip -UseBasicParsing
        if ((Get-FileHash $zip -Algorithm SHA512).Hash -ne $sdkHash) { Remove-Item $zip; throw 'The downloaded SDK does not match its pinned SHA-512. Nothing was unpacked.' }
        Expand-Archive $zip "$tools\dotnet" -Force; Remove-Item $zip
    }
    if (-not (Test-Path $wix)) { Invoke-Tool "WiX $wixVersion" $dotnet @('tool', 'install', 'wix', '--version', $wixVersion, '--tool-path', "$tools\wix") }
    Invoke-Tool 'WiX dialogs' $wix @('extension', 'add', '-g', "WixToolset.UI.wixext/$wixVersion")
}
if (-not $DocsOnly) {
if (-not (Test-Path $dotnet) -or -not (Test-Path $wix)) { throw 'Build tools are missing. Run .\build.ps1 -GetTools once.' }

if ($Assets) {
    Write-Host 'Assets'; $forge = "$root\build\forge"
    Invoke-Tool 'AssetForge' $dotnet @('build', "$root\tools\AssetForge", '-c', 'Release', '-v', 'q', '-o', $forge)
    # Every part draws on its own, so four processes at a time share the work.
    $parts = @(, @('installer', "$root\installer\art")) + , @('cursors', "$root\assets\Cursors") + , @('sounds', "$root\assets\Sounds") + , @('icons', "$root\assets\Icons", '1/2') + , @('icons', "$root\assets\Icons", '2/2')
    foreach ($i in 1..4) { $parts += , @('apps', "$root\assets\Icons\Apps", "$i/4") }; $parts += , @('walls', "$root\assets\Wallpapers", '3840', '2400')
    $run = @(); foreach ($x in $parts) {
        while (@($run | Where-Object { -not $_.HasExited }).Count -ge 4) { Start-Sleep -Milliseconds 200 }
        $q = Start-Process "$forge\AssetForge.exe" (($x | ForEach-Object { '"' + $_ + '"' }) -join ' ') -NoNewWindow -PassThru; $null = $q.Handle; $run += $q
    }
    $run | ForEach-Object { $_.WaitForExit(); if ($_.ExitCode) { throw "Drawing the artwork failed ($($_.StartInfo.Arguments), exit code $($_.ExitCode))." } }
}
$old = "$root\release\FrutigerAero-Setup.msi"; if (Test-Path $old) { Remove-Item $old } # a build that stops half-way must not leave a package that looks like the result
Write-Host 'Compile'
$projects = 'App', 'Explorer', 'AeroStart', 'Search', 'Gadgets', 'Flip', 'Taskbar', 'Frames', 'Calculator', 'Notepad', 'Paint', 'Photos', 'Snip', 'Tasks', 'Terminal', 'Store', 'Mail', 'Browser', 'Agent', 'Ctl', 'Screensaver'
foreach ($p in $projects) { Invoke-Tool $p $dotnet @('build', "$root\src\$p", '-c', 'Release', '-v', 'q') }
Invoke-Tool 'Setup helper' $dotnet @('build', "$root\src\Setup", '-c', 'Release', '-v', 'q')
# AeroSkin.dll and AeroTray.dll are the only native parts. They need the C++ build tools of Visual Studio 2022, which -GetTools does not download.
$native = "$root\build\native"; New-Item -ItemType Directory -Force $native | Out-Null; Invoke-Tool 'AeroSkin (C++)' "$root\src\Skin\build.cmd" @($native); Invoke-Tool 'AeroTray (C++)' "$root\src\TrayHook\build.cmd" @($native)
if (-not $SkipTests) { Write-Host 'Test'; Invoke-Tool 'Automated tests' $dotnet @('test', "$root\tests", '-c', 'Release', '-v', 'm') }

Write-Host 'Package'; $stage = "$root\build\stage"; if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force "$stage\Assets", "$root\release\docs" | Out-Null
foreach ($p in $projects) { Copy-Item "$root\src\$p\bin\Release\net48\*" $stage -Include *.exe, *.dll -Force }
Copy-Item "$native\AeroSkin.dll", "$native\AeroTray.dll", "$root\src\Mail\bin\Release\net48\AeroMail.exe.config", "$root\src\Browser\bin\Release\net48\AeroBrowser.exe.config", "$root\licenses\Third-party notices.txt" $stage; Copy-Item "$root\LICENSE" "$stage\License.txt"; Copy-Item "$root\TRADEMARKS.md" "$stage\Trademarks.txt"; Copy-Item "$root\docs\MAIL.md" "$stage\Aero Mail guide.md"
Move-Item "$stage\AeroBubbles.exe" "$stage\AeroBubbles.scr"; Copy-Item "$root\assets\*" "$stage\Assets" -Recurse; Copy-Item "$root\recovery\*" $stage
$msi = "$root\release\FrutigerAero-Setup.msi"; Push-Location "$root\installer"
try { Invoke-Tool 'MSI' $wix @('build', 'Package.wxs', '-arch', 'x64', '-ext', 'WixToolset.UI.wixext', '-d', "Stage=$stage", '-d', "Version=$version", '-d', "Helper=$root\src\Setup\bin\Release\net48\AeroSetupHelper.exe", '-o', $msi, '-pdbtype', 'none') } finally { Pop-Location }
Invoke-Tool 'Validate MSI (one ICE61 notice about same-version upgrades is expected)' $wix @('msi', 'validate', $msi)
}
New-Item -ItemType Directory -Force "$root\release\docs" | Out-Null
$msi = "$root\release\FrutigerAero-Setup.msi"
Remove-Item "$root\release\docs\*" -Recurse -Force; Copy-Item "$root\docs\*" "$root\release\docs" -Recurse -Force
Copy-Item "$root\CHANGELOG.md", "$root\LICENSE", "$root\TRADEMARKS.md" "$root\release" -Force; if (Test-Path "$root\release\RELEASE-NOTES.md") { Remove-Item "$root\release\RELEASE-NOTES.md" }
$sums = Get-ChildItem "$root\release" -Recurse -File | Where-Object Name -ne 'SHA256SUMS.txt' | Sort-Object FullName | ForEach-Object { '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.FullName.Substring("$root\release\".Length).Replace('\', '/') }
[IO.File]::WriteAllText("$root\release\SHA256SUMS.txt", (($sums -join "`n") + "`n"))  # LF, so sha256sum -c accepts it too
Write-Host "Done: $msi"
