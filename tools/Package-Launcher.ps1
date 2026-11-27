# SPDX-License-Identifier: GPL-3.0-or-later
#requires -Version 7.0

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'dist'
$package = Join-Path $dist ('package-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path "$package/tools" -Force
try {
    & "$PSScriptRoot/Build-Launcher.ps1" -Output (Join-Path $package 'Monado Next.exe')
    if ($LASTEXITCODE -ne 0) { throw 'Could not build the launcher.' }
    foreach ($file in 'README.md','LICENSE','CHANGELOG.md','ROADMAP.md','DEVELOPMENT.md','recomplauncher.json') {
        Copy-Item -LiteralPath (Join-Path $root $file) -Destination $package
    }
    Copy-Item -LiteralPath "$root/docs" -Destination $package -Recurse
    Copy-Item -LiteralPath "$root/launcher" -Destination $package -Recurse
    foreach ($script in 'Build-Game.ps1','Build-Launcher.ps1','Package-Launcher.ps1','Get-Baseline.ps1',
        'Start-Baseline.ps1','check_nup.py','local_data.py') {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $script) -Destination "$package/tools"
    }
    $zip = Join-Path $dist 'Monado-Next-0.1.0-Windows-x64.zip'
    Compress-Archive -Path "$package/*" -DestinationPath $zip -Force
    Get-FileHash -LiteralPath $zip -Algorithm SHA256
}
finally {
    $resolved = (Resolve-Path -LiteralPath $package).ProviderPath
    if ([IO.Path]::GetDirectoryName($resolved) -eq $dist -and
        [IO.Path]::GetFileName($resolved) -match '^package-[a-f0-9]{32}$') {
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
