#requires -Version 5.1
[CmdletBinding()]
param([switch]$Test, [switch]$Preview)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
if (-not [Environment]::Is64BitOperatingSystem -or -not $env:windir) {
    throw 'Use a Windows x64 machine to build ChatRelay.'
}
$framework = Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319'
$compiler = Join-Path $framework 'csc.exe'
$metadata = Join-Path $env:windir 'System32\WinMetadata'
$refs = @(
    'System', 'System.Core', 'System.Security', 'System.Web.Extensions', 'System.Runtime.Serialization', 'System.Xml', 'System.Windows.Forms', 'System.Drawing', 'Microsoft.CSharp',
    'System.Runtime', 'System.Runtime.InteropServices.WindowsRuntime',
    'System.Runtime.WindowsRuntime', 'System.Threading.Tasks',
    'WPF\WindowsBase', 'WPF\UIAutomationClient', 'WPF\UIAutomationTypes'
) | ForEach-Object { Join-Path $framework "$_.dll" }
$refs += @('Foundation','Globalization','Graphics','Media','Storage') |
    ForEach-Object { Join-Path $metadata "Windows.$_.winmd" }

foreach ($file in @($compiler) + $refs) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
        throw "Missing Windows build component $file"
    }
}

$source = Join-Path $root 'src'
$output = Join-Path $root 'build'
if (-not (Test-Path -LiteralPath $output)) {
    [void](New-Item -ItemType Directory -Path $output)
}
if ((Get-Item -LiteralPath $output).Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw 'Build output cannot be a junction or symlink.'
}
$files = @(Get-ChildItem -LiteralPath $source -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName)
$common = @('/nologo', '/utf8output', '/platform:x64', '/codepage:65001', '/optimize+', '/warn:4', '/warnaserror+')
$common += @($refs | ForEach-Object { "/reference:$_" })
$common += "/win32icon:$(Join-Path $source 'chat.ico')"
# Keep both original skins embedded. The installed app needs neither
# Blender nor a loose directory of images next to the executable.
foreach ($skin in 'bonnet','pastry') {
    foreach ($pose in 'rest','awake','work','tap','blink','ask','wave','done','oops','read','think','stretch','sign','cheer') {
        $sprite = Join-Path $source "kitten\$skin\$pose.png"
        if (-not (Test-Path -LiteralPath $sprite -PathType Leaf)) { throw "Missing $skin / $pose" }
        $common += "/resource:$sprite,ChatRelay.Kitten.$skin.$pose.png"
    }
}
$exe = Join-Path $output 'ChatRelay.exe'
& $compiler @common '/target:winexe' '/main:Relay' "/out:$exe" @files
if ($LASTEXITCODE -ne 0) { throw 'ChatRelay compilation failed.' }
Write-Output "Built $exe"

if ($Test -or $Preview) {
    $checks = @(Get-ChildItem -LiteralPath (Join-Path $root 'tests') -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName)
    $runner = Join-Path $output 'ChatRelay.Tests.exe'
    & $compiler @common '/target:exe' '/main:Suite' '/define:RELAY_TESTS' "/out:$runner" @files @checks
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed.' }
    $options = @()
    if ($Preview) { $options += (Join-Path $root 'docs') }
    & $runner @options
    if ($LASTEXITCODE -ne 0) { throw 'Checks failed.' }
}
