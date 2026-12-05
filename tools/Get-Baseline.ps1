# SPDX-License-Identifier: GPL-3.0-or-later
#requires -Version 5.1
param([string]$Directory = $env:MONADO_NEXT_BASELINE_DIR)

$ErrorActionPreference = 'Stop'
if (!$Directory) { $Directory = Join-Path $PSScriptRoot '../.local/xcde-baseline' }
$target = [IO.Path]::GetFullPath($Directory)
if (Test-Path -LiteralPath "$target/engine/xcde_setup.py" -PathType Leaf) {
    return
}
if (Test-Path -LiteralPath $target) {
    throw "The baseline folder already exists but lacks the setup engine: $target"
}

$parent = [IO.Path]::GetDirectoryName($target)
$null = New-Item -ItemType Directory -Path $parent -Force
$stage = Join-Path $parent ('baseline-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $stage
$zip = Join-Path $stage 'xcde.zip'
$url = 'https://github.com/Duck912/xcde-ns2-recomp/releases/download/v0.1.0/xcde-ns2-recomp-0.1.0-windows-x64.zip'
$expected = '6a38d15038908a2d1e89a2fc12fae532d7413e243ac007e2ef62aef3b7498afd'
try {
    Write-Output 'Fetching the pinned Windows runtime and recompiler.'
    if ($PSVersionTable.PSEdition -eq 'Desktop') {
        [Net.ServicePointManager]::SecurityProtocol = [Net.ServicePointManager]::SecurityProtocol -bor [Net.SecurityProtocolType]::Tls12
    }
    Invoke-WebRequest -Uri $url -OutFile $zip -TimeoutSec 120 -UseBasicParsing
    if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash -ne $expected) {
        throw 'The Windows baseline did not match the pinned SHA-256.'
    }
    $expanded = Join-Path $stage 'expanded'
    Expand-Archive -LiteralPath $zip -DestinationPath $expanded
    if (!(Test-Path -LiteralPath "$expanded/engine/xcde_setup.py" -PathType Leaf)) {
        throw 'The verified archive has no setup engine.'
    }
    [IO.Directory]::Move($expanded, $target)
}
finally {
    $resolved = (Resolve-Path -LiteralPath $stage).ProviderPath
    if ([IO.Path]::GetDirectoryName($resolved) -eq $parent -and
        [IO.Path]::GetFileName($resolved) -match '^baseline-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
