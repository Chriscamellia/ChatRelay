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
$name = 'ChatRelay-QA-' + [guid]::NewGuid().ToString('N')
$lab = Join-Path $build.FullName $name
$reg = "HKCU:\Software\$name"
if ((Test-Path -LiteralPath $lab) -or (Test-Path -LiteralPath $reg)) { throw 'Unexpected lab' }
[void](New-Item -Path $lab -ItemType Directory)
$setup = Join-Path $lab 'ChatRelay-Lab-x64.exe'
$script = Join-Path $lab 'Sandbox.nsi'
$nsis = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'Setup.nsi'))
$nsis = $nsis.Replace('Software\Microsoft\Windows\CurrentVersion\Uninstall\ChatRelay', "Software\$name")
$nsis = $nsis.Replace('Local\ChatRelay.SingleInstance.v1', "Local\$name")
$nsis = $nsis.Replace('$LOCALAPPDATA\Programs\ChatRelay', "$lab\app")
$nsis = $nsis.Replace('$SMPROGRAMS\ChatRelay.lnk', "$lab\menu.lnk")
$nsis = $nsis.Replace('$SMSTARTUP\ChatRelay.lnk', "$lab\startup.lnk")
$nsis = $nsis.Replace('$DESKTOP\ChatRelay.lnk', "$lab\desktop.lnk")
$nsis = $nsis.Replace('..\dist\ChatRelay-Setup-x64.exe', $setup)
# Substitute only the final launch. No real tray or desktop process starts.
$nsis = $nsis.Replace('Exec ''"$INSTDIR\ChatRelay.exe" --updated=$EXEFILE''',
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

function Invoke-ChatRelayLabProcess([string]$File, [string[]]$Options, [int]$Code = 0) {
    $proc = Start-Process -FilePath $File -ArgumentList $Options -WindowStyle Hidden -PassThru
    if (-not $proc.WaitForExit(30000) -or $proc.ExitCode -ne $Code) {
        throw "Unexpected installer status $($proc.ExitCode) for $Code"
    }
}

$mutex = [Threading.Mutex]::new($true, "Local\$name")
try { Invoke-ChatRelayLabProcess $setup @('/S') 4 }
finally { $mutex.ReleaseMutex(); $mutex.Dispose() }
if (Test-Path -LiteralPath "$lab\app") { throw 'Failed busy guard' }
Invoke-ChatRelayLabProcess $setup @('/S')
if (Test-Path -LiteralPath "$lab\desktop.lnk") { throw 'Unexpected desktop link' }
if ((Get-FileHash -LiteralPath "$lab\app\ChatRelay.exe").Hash -ne (Get-FileHash -LiteralPath "$root\build\ChatRelay.exe").Hash) {
    throw 'Installed file mismatch'
}
Invoke-ChatRelayLabProcess $setup @('/S', '/DESKTOP=1')
$mutex = [Threading.Mutex]::new($true, "Local\$name")
try {
    $auto = Start-Process -FilePath $setup -ArgumentList '/S','/RELAYUPDATE=1' -WindowStyle Hidden -PassThru
    Start-Sleep -Milliseconds 850
    if ($auto.HasExited -or (Get-ItemProperty -LiteralPath $reg -Name Restart -ErrorAction SilentlyContinue)) {
        throw 'Update did not wait for the old tray process'
    }
} finally { $mutex.ReleaseMutex(); $mutex.Dispose() }
if (-not $auto.WaitForExit(30000) -or $auto.ExitCode -ne 0 -or
    (Get-ItemProperty -LiteralPath $reg).Restart -ne 'ChatRelay-Lab-x64.exe') { throw 'Update restart failed' }
$wsh = New-Object -ComObject WScript.Shell
foreach ($which in 'desktop','startup','menu') {
    $file = "$lab\$which.lnk"
    if (-not (Test-Path -LiteralPath $file) -or $wsh.CreateShortcut($file).TargetPath -ne "$lab\app\ChatRelay.exe") {
        throw "Invalid $which shortcut"
    }
}
if ((Get-ItemProperty -LiteralPath $reg).DisplayVersion -ne '1.0.0') { throw 'Version mismatch' }
Invoke-ChatRelayLabProcess "$lab\app\Uninstall.exe" @('/S', "_?=$lab\app")
if (Test-Path -LiteralPath $reg) { throw 'Registry entry still present' }
foreach ($f in 'menu.lnk','desktop.lnk','startup.lnk','app\ChatRelay.exe','app\LICENSE','app\QUICKSTART.txt') {
    if (Test-Path -LiteralPath (Join-Path $lab $f)) { throw "Unexpected remaining file $f" }
}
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
Write-Output 'PASS isolated busy guard, install, update handoff, restart marker, upgrade, optional shortcut, payload and uninstall'
