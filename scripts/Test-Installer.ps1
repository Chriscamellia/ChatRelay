#requires -Version 5.1
[CmdletBinding()]
param([Parameter(Mandatory)][string]$MakeNsis)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

# Compile the same installer into an isolated sandbox. Neither the actual
# uninstall key nor the user's shortcuts, desktop or app directory are touched.
$root = Split-Path -Parent $PSScriptRoot
$build = Get-Item -LiteralPath (Join-Path $root 'build')
if ($build.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw 'Unsafe build folder' }
$name = 'MewRelay-QA-' + [guid]::NewGuid().ToString('N')
$lab = Join-Path $build.FullName $name
$reg = "HKCU:\Software\$name"
if ((Test-Path -LiteralPath $lab) -or (Test-Path -LiteralPath $reg)) { throw 'Unexpected lab' }
[void](New-Item -Path $lab -ItemType Directory)
$setup = Join-Path $lab 'MewRelay-Lab-x64.exe'
$script = Join-Path $lab 'Sandbox.nsi'
$nsis = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Setup.nsi'))
$nsis = $nsis.Replace('Software\Microsoft\Windows\CurrentVersion\Uninstall\MewRelay', "Software\$name")
$nsis = $nsis.Replace('Software\Microsoft\Windows\CurrentVersion\Uninstall\ChatRelay', "Software\$name-Old")
$nsis = $nsis.Replace('$LOCALAPPDATA\Programs\ChatRelay', "$lab\old")
$nsis = $nsis.Replace('$SMPROGRAMS\ChatRelay.lnk', "$lab\oldmenu.lnk")
$nsis = $nsis.Replace('$SMSTARTUP\ChatRelay.lnk', "$lab\oldstartup.lnk")
$nsis = $nsis.Replace('$DESKTOP\ChatRelay.lnk', "$lab\olddesktop.lnk")
$nsis = $nsis.Replace('Local\ChatRelay.SingleInstance.v1', "Local\$name")
$nsis = $nsis.Replace('$LOCALAPPDATA\Programs\MewRelay', "$lab\app")
$nsis = $nsis.Replace('$SMPROGRAMS\MewRelay for Codex.lnk', "$lab\menu.lnk")
$nsis = $nsis.Replace('$SMSTARTUP\MewRelay for Codex.lnk', "$lab\startup.lnk")
$nsis = $nsis.Replace('$DESKTOP\MewRelay for Codex.lnk', "$lab\desktop.lnk")
$nsis = $nsis.Replace('..\dist\MewRelay-Setup-x64.exe', $setup)
# Substitute only the final launch. No real tray or desktop process starts.
$nsis = $nsis.Replace('Exec ''"$INSTDIR\MewRelay.exe" --updated=$EXEFILE''',
    'WriteRegStr HKCU "${APPKEY}" "Restart" "$EXEFILE"')
if ($nsis -match '(?im)^\s*Exec\b' -or -not $nsis.Contains('"Restart"')) { throw 'Unexpected restart target' }
$nsis = $nsis.Replace('..\', ($root + '\'))
if ($nsis -match '\$(LOCALAPPDATA|SMPROGRAMS|SMSTARTUP|DESKTOP)|CurrentVersion\\Uninstall|ChatRelay\.SingleInstance' -or
    -not $nsis.Contains('OutFile "' + $setup + '"') -or -not $nsis.Contains("Software\$name")) {
    throw 'Installer paths were not fully isolated.'
}
[IO.File]::WriteAllText($script, $nsis, [Text.UTF8Encoding]::new($false))
& $MakeNsis '/V2' '/WX' '/INPUTCHARSET' 'UTF8' $script
if ($LASTEXITCODE -ne 0) { throw 'QA setup compilation failed' }

function Invoke-MewRelayLabProcess([string]$File, [string[]]$Options, [int]$Code = 0) {
    $proc = Start-Process -FilePath $File -ArgumentList $Options -WindowStyle Hidden -PassThru
    if (-not $proc.WaitForExit(30000) -or $proc.ExitCode -ne $Code) {
        throw "Unexpected installer status $($proc.ExitCode) for $Code"
    }
}

$mutex = [Threading.Mutex]::new($true, "Local\$name")
try { Invoke-MewRelayLabProcess $setup @('/S') 4 }
finally { $mutex.ReleaseMutex(); $mutex.Dispose() }
if (Test-Path -LiteralPath "$lab\app") { throw 'Failed busy guard' }
Invoke-MewRelayLabProcess $setup @('/S')
if (Test-Path -LiteralPath "$lab\desktop.lnk") { throw 'Unexpected desktop link' }
if ((Get-FileHash -LiteralPath "$lab\app\MewRelay.exe").Hash -ne (Get-FileHash -LiteralPath "$root\build\MewRelay.exe").Hash) {
    throw 'Installed file mismatch'
}
Invoke-MewRelayLabProcess $setup @('/S', '/DESKTOP=1')
$mutex = [Threading.Mutex]::new($true, "Local\$name")
try {
    $auto = Start-Process -FilePath $setup -ArgumentList '/S','/RELAYUPDATE=1' -WindowStyle Hidden -PassThru
    Start-Sleep -Milliseconds 850
    if ($auto.HasExited -or (Get-ItemProperty -LiteralPath $reg -Name Restart -ErrorAction SilentlyContinue)) {
        throw 'Update did not wait for the old tray process'
    }
} finally { $mutex.ReleaseMutex(); $mutex.Dispose() }
if (-not $auto.WaitForExit(30000) -or $auto.ExitCode -ne 0 -or
    (Get-ItemProperty -LiteralPath $reg).Restart -ne 'MewRelay-Lab-x64.exe') { throw 'Update restart failed' }
$wsh = New-Object -ComObject WScript.Shell
foreach ($which in 'desktop','startup','menu') {
    $file = "$lab\$which.lnk"
    if (-not (Test-Path -LiteralPath $file) -or $wsh.CreateShortcut($file).TargetPath -ne "$lab\app\MewRelay.exe") {
        throw "Invalid $which shortcut"
    }
}
if ($wsh.CreateShortcut("$lab\startup.lnk").Arguments -ne '--background') { throw 'Login must start in the background' }
if ((Get-ItemProperty -LiteralPath $reg).DisplayName -ne 'MewRelay for Codex') { throw 'Display name mismatch' }
if ((Get-ItemProperty -LiteralPath $reg).DisplayVersion -ne '1.1.1') { throw 'Version mismatch' }
Invoke-MewRelayLabProcess "$lab\app\Uninstall.exe" @('/S', "_?=$lab\app")
if (Test-Path -LiteralPath $reg) { throw 'Registry entry still present' }
foreach ($f in 'menu.lnk','desktop.lnk','startup.lnk','app\MewRelay.exe','app\LICENSE','app\QUICKSTART.txt') {
    if (Test-Path -LiteralPath (Join-Path $lab $f)) { throw "Unexpected remaining file $f" }
}
# _?= keeps the executing uninstaller in this private test directory.
$leftover = Get-Item -LiteralPath "$lab\app\Uninstall.exe"
if ($leftover.FullName -ne "$lab\app\Uninstall.exe" -or ($leftover.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
    throw 'Unexpected QA uninstaller'
}
$leftover.Delete()
[IO.Directory]::Delete("$lab\app", $false)
# Simulate a genuine older install, including v1's desktop shortcut without
# an ownership flag. An unrelated link and unrelated file must both survive.
$legacy = "$reg-Old"
if (Test-Path -LiteralPath $legacy) { throw "Unexpected legacy QA key" }
[void](New-Item -Path $legacy)
[void](New-Item -Path "$lab\old" -ItemType Directory)
foreach ($f in 'LICENSE','QUICKSTART.txt','ChatRelay.exe','Uninstall.exe','my-notes.txt') {
    [IO.File]::WriteAllText("$lab\old\$f", 'synthetic')
}
foreach ($pair in @(@('DisplayName','ChatRelay'),@('InstallLocation',"$lab\old"),@('DisplayIcon',"$lab\old\ChatRelay.exe"))) {
    [void](New-ItemProperty -LiteralPath $legacy -Name $pair[0] -Value $pair[1] -PropertyType String)
}
foreach ($link in 'oldmenu','olddesktop','oldstartup') {
    $shortcut = $wsh.CreateShortcut("$lab\$link.lnk")
    $shortcut.TargetPath = if ($link -eq 'oldmenu') { "$lab\old\my-notes.txt" } else { "$lab\old\ChatRelay.exe" }
    $shortcut.Save()
}
Invoke-MewRelayLabProcess $setup @('/S')
foreach ($f in 'olddesktop.lnk','oldstartup.lnk','old\ChatRelay.exe','old\Uninstall.exe','old\LICENSE','old\QUICKSTART.txt') {
    if (Test-Path -LiteralPath "$lab\$f") { throw "Legacy item not migrated $f" }
}
foreach ($link in 'desktop','menu','startup') {
    if ($wsh.CreateShortcut("$lab\$link.lnk").TargetPath -ne "$lab\app\MewRelay.exe") { throw "Migration missed $link" }
}
if ((Test-Path -LiteralPath $legacy) -or !(Test-Path -LiteralPath "$lab\oldmenu.lnk") -or
    !(Test-Path -LiteralPath "$lab\old\my-notes.txt")) { throw 'Unsafe legacy cleanup' }
Invoke-MewRelayLabProcess "$lab\app\Uninstall.exe" @('/S', "_?=$lab\app")
if (Test-Path -LiteralPath $reg) { throw 'Migration uninstall entry remains' }
[IO.File]::Delete("$lab\oldmenu.lnk")
[IO.File]::Delete("$lab\old\my-notes.txt")
[IO.Directory]::Delete("$lab\old", $false)
# _?= keeps the executing uninstaller on disk, remove only those exact QA files.
foreach ($file in @("$lab\app\Uninstall.exe", $setup, $script)) {
    if (Test-Path -LiteralPath $file) {
        $entry = Get-Item -LiteralPath $file
        if ($entry.FullName -ne $file -or ($entry.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw 'Unexpected link'
        }
        $entry.Delete()
    }
}
if (Test-Path -LiteralPath "$lab\app") { [IO.Directory]::Delete("$lab\app", $false) }
[IO.Directory]::Delete($lab, $false)
Write-Output 'PASS isolated busy guard, install, update handoff, restart marker, upgrade, ChatRelay migration, unrelated links, startup, optional shortcut, payload and uninstall'
