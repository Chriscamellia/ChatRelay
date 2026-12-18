#requires -Version 5.1
[CmdletBinding()]
param(
    [string]$MakeNsis,
    [switch]$PortableOnly,
    [ValidatePattern('^[A-Fa-f0-9]{40}$')][string]$SigningThumbprint,
    [string]$SignTool
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
& (Join-Path $PSScriptRoot 'Build.ps1') -Test
$exe = Join-Path $root 'build\MewRelay.exe'
$signOptions = @()
$nsisFlags = @()
if ($SigningThumbprint) {
    $cert = Get-Item -LiteralPath "Cert:\CurrentUser\My\$SigningThumbprint" -ErrorAction Stop
    if (-not $cert.HasPrivateKey -or $cert.NotAfter -le (Get-Date) -or
        $cert.EnhancedKeyUsageList.ObjectId.Value -notcontains '1.3.6.1.5.5.7.3.3') {
        throw 'A current user code signing identity with a private key is required.'
    }
    if (-not $SignTool) { $SignTool = (Get-Command signtool.exe -CommandType Application).Source }
    $SignTool = (Get-Item -LiteralPath $SignTool).FullName
    if ($SignTool -match '[&|<>^%!$]' -or (Get-AuthenticodeSignature -LiteralPath $SignTool).Status -ne 'Valid') {
        throw 'Use a signed Windows SDK SignTool in a simple path.'
    }
    $signOptions = @('sign','/sha1',$SigningThumbprint,'/fd','SHA256','/tr','http://timestamp.digicert.com','/td','SHA256')
    $nsisFlags += '/DSIGN_CMD="' + $SignTool + '" ' + ($signOptions -join ' ')
}
function Set-MewRelaySignature([string]$Path) {
    if (-not $SigningThumbprint) { return }
    & $SignTool @signOptions $Path
    if ($LASTEXITCODE -ne 0) { throw 'Signing failed.' }
    $result = Get-AuthenticodeSignature -LiteralPath $Path
    if ($result.Status -ne 'Valid' -or $result.SignerCertificate.Thumbprint -ne $SigningThumbprint) {
        throw 'Authenticode verification failed.'
    }
}
Set-MewRelaySignature $exe
$output = Join-Path $root 'dist'
if (-not (Test-Path -LiteralPath $output)) {
    [void](New-Item -ItemType Directory -Path $output)
}
if ((Get-Item -LiteralPath $output).Attributes -band [IO.FileAttributes]::ReparsePoint) {
    throw 'Package output cannot be a junction or symlink.'
}
$archive = Join-Path $output 'MewRelay-Background-windows-x64.zip'
$checksum = Join-Path $output 'SHA256SUMS.txt'
# A fixed allowlist keeps local profiles, build logs and test fixtures out of releases.
$contents = @($exe, (Join-Path $root 'LICENSE'), (Join-Path $root 'QUICKSTART.txt'))
foreach ($file in $contents + @($archive, $checksum)) {
    if ((Test-Path -LiteralPath $file) -and ((Get-Item -LiteralPath $file).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Release files cannot be symlinks.'
    }
}
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$stream = [IO.File]::Open($archive, [IO.FileMode]::Create, [IO.FileAccess]::Write)
try {
    $zip = [IO.Compression.ZipArchive]::new($stream, [IO.Compression.ZipArchiveMode]::Create, $true)
    try {
        foreach ($file in $contents) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $file, [IO.Path]::GetFileName($file))
        }
    } finally { $zip.Dispose() }
} finally { $stream.Dispose() }
$check = [IO.Compression.ZipFile]::OpenRead($archive)
try {
    if ($check.Entries.Count -ne $contents.Count) { throw 'Unexpected ZIP contents.' }
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        foreach ($file in $contents) {
            $entry = $check.GetEntry([IO.Path]::GetFileName($file))
            $data = $entry.Open()
            try { $actual = [BitConverter]::ToString($sha.ComputeHash($data)).Replace('-', '') }
            finally { $data.Dispose() }
            if ($actual -ne (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash) { throw 'Package verification failed.' }
        }
    } finally { $sha.Dispose() }
} finally { $check.Dispose() }
$published = @($archive, $exe)
if (-not $PortableOnly) {
    if (-not $MakeNsis) {
        $tool = Get-Command makensis.exe -ErrorAction SilentlyContinue
        if ($tool) { $MakeNsis = $tool.Source }
        else { $MakeNsis = Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'NSIS\makensis.exe' }
    }
    if (-not (Test-Path -LiteralPath $MakeNsis -PathType Leaf)) {
        throw 'NSIS 3 is required for setup. Pass -MakeNsis with the path to makensis.exe or -PortableOnly for a ZIP.'
    }
    $setup = Join-Path $output 'MewRelay-Background-Setup-x64.exe'
    if ((Test-Path -LiteralPath $setup) -and ((Get-Item -LiteralPath $setup).Attributes -band [IO.FileAttributes]::ReparsePoint)) {
        throw 'Installer output cannot be a symlink.'
    }
    & $MakeNsis '/V2' '/WX' '/INPUTCHARSET' 'UTF8' @nsisFlags (Join-Path $PSScriptRoot 'Setup.nsi')
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $setup -PathType Leaf)) { throw 'Setup build failed.' }
    Set-MewRelaySignature $setup
    # Only this one-click installer appears in the optional release.
    $published = @($setup, $exe)
}
$hashes = foreach ($file in $published) {
    (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + [IO.Path]::GetFileName($file)
}
[IO.File]::WriteAllLines($checksum, [string[]]$hashes, [Text.Encoding]::ASCII)
Write-Output $hashes
