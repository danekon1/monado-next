# SPDX-License-Identifier: GPL-3.0-or-later
#requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$InstallDirectory,
    [Parameter(Mandatory)][string]$Nup,
    [switch]$NoStreamline,
    [ValidateRange(1, 20)][int]$Jobs = 4,
    [switch]$CheckOnly
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
$dump = (Resolve-Path -LiteralPath $Nup).ProviderPath
$destination = [IO.Path]::GetFullPath($InstallDirectory)
$bundle = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../.local/xcde-baseline'))
& "$PSScriptRoot/Get-Baseline.ps1" -Directory $bundle
$python = Join-Path $bundle 'tools/python/python.exe'
& $python "$PSScriptRoot/check_nup.py" $dump
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
if ($CheckOnly) { exit 0 }

$root = [IO.Path]::GetPathRoot($destination)
if ($destination.TrimEnd('\') -eq $root.TrimEnd('\')) {
    throw 'Choose an installation folder below the drive root.'
}
if (Get-Process -Name xcde -ErrorAction SilentlyContinue | Where-Object Path -EQ (Join-Path $destination 'xcde.exe')) {
    throw 'Close this game installation before building it.'
}

# A partial setup can resume only with the same dump, so upstream never reuses another dump's files.
$stamp = Join-Path $destination '.monado-nup.json'
$item = Get-Item -LiteralPath $dump
$identity = @{ path=$item.FullName; bytes=$item.Length; changed=$item.LastWriteTimeUtc.Ticks }
if (Test-Path -LiteralPath $stamp -PathType Leaf) {
    $previous = Get-Content -LiteralPath $stamp -Raw | ConvertFrom-Json
    if ($previous.path -ne $identity.path -or $previous.bytes -ne $identity.bytes -or $previous.changed -ne $identity.changed) {
        throw 'This setup is associated with a different NUP. Choose a fresh install folder.'
    }
}
else {
    if (Test-Path -LiteralPath $destination) {
        if (Get-ChildItem -LiteralPath $destination -Force | Select-Object -First 1) {
            throw 'Choose an empty folder for a new build. Use Play to launch an existing installation.'
        }
    }
    if ([IO.DriveInfo]::new($root).AvailableFreeSpace -lt 42GB) {
        throw 'A new installation needs at least 42 GiB of free space on the destination drive.'
    }
    $null = New-Item -ItemType Directory -Path $destination -Force
    $identity | ConvertTo-Json -Compress | Set-Content -LiteralPath $stamp -Encoding utf8NoBOM
}

$env:XC2_PYTHON = $python
$env:PYTHONUTF8 = '1'
$options = @('--repo', $bundle, '--install', $destination, '--nup', $dump, '--jobs', $Jobs)
if ($NoStreamline) { $options += '--no-streamline' }
& $python "$bundle/engine/xcde_setup.py" @options
$code = $LASTEXITCODE
if ($code -ne 0) { exit $code }

# A local package can pair the pinned upstream executable with Monado Next's interface runtime.
$runtime = Join-Path $PSScriptRoot '../runtime/xc2_rt.dll'
if (!(Test-Path -LiteralPath $runtime -PathType Leaf)) {
    $runtime = Join-Path $PSScriptRoot '../dist/current/runtime/xc2_rt.dll'
}
if (Test-Path -LiteralPath $runtime -PathType Leaf) {
    $installed = Join-Path $destination 'xc2_rt.dll'
    $backup = Join-Path $destination 'xc2_rt.upstream-v0.1.0.dll'
    if (!(Test-Path -LiteralPath $backup -PathType Leaf)) { Copy-Item -LiteralPath $installed -Destination $backup }
    $pending = Join-Path $destination ('xc2_rt.' + [Guid]::NewGuid().ToString('N') + '.tmp')
    try {
        Copy-Item -LiteralPath $runtime -Destination $pending
        [IO.File]::Move($pending, $installed, $true)
    } finally {
        if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending }
    }
}
exit 0
