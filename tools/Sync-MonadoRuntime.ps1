# SPDX-License-Identifier: GPL-3.0-or-later
#requires -Version 5.1
param(
    [Parameter(Mandatory)][string]$InstallDirectory,
    [switch]$KeepUpstreamBackup
)

$ErrorActionPreference = 'Stop'
$runtime = Join-Path $PSScriptRoot '../runtime/xc2_rt.dll'
if (!(Test-Path -LiteralPath $runtime -PathType Leaf)) {
    $runtime = Join-Path $PSScriptRoot '../dist/current/runtime/xc2_rt.dll'
}
if (!(Test-Path -LiteralPath $runtime -PathType Leaf)) { return }

$installed = Join-Path $InstallDirectory 'xc2_rt.dll'
if ((Get-FileHash -LiteralPath $runtime).Hash -eq (Get-FileHash -LiteralPath $installed).Hash) { return }
if ($KeepUpstreamBackup) {
    $backup = Join-Path $InstallDirectory 'xc2_rt.upstream-v0.1.0.dll'
    if (!(Test-Path -LiteralPath $backup -PathType Leaf)) {
        Copy-Item -LiteralPath $installed -Destination $backup
    }
}
$pending = Join-Path $InstallDirectory ('xc2_rt.' + [Guid]::NewGuid().ToString('N') + '.tmp')
try {
    Copy-Item -LiteralPath $runtime -Destination $pending
    [IO.File]::Replace($pending, $installed, [NullString]::Value)
} finally {
    if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending }
}
