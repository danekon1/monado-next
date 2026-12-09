# SPDX-License-Identifier: GPL-3.0-or-later
#requires -Version 7.0
param([string]$RuntimeDll, [string]$RendererDist, [string]$RuntimeSource)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$version = (Get-Content -LiteralPath "$root/VERSION" -Raw).Trim()
$dist = Join-Path $root 'dist'
$package = Join-Path $dist ('package-' + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path "$package/tools" -Force
try {
    & "$PSScriptRoot/Build-Launcher.ps1" -Output (Join-Path $package 'Monado Next.exe')
    if ($LASTEXITCODE -ne 0) { throw 'Could not build the launcher.' }
    foreach ($file in 'README.md','LICENSE','CHANGELOG.md','ROADMAP.md','DEVELOPMENT.md','recomplauncher.json','VERSION') {
        Copy-Item -LiteralPath (Join-Path $root $file) -Destination $package
    }
    Copy-Item -LiteralPath "$root/docs" -Destination $package -Recurse
    Copy-Item -LiteralPath "$root/launcher" -Destination $package -Recurse
    Copy-Item -LiteralPath "$root/config" -Destination $package -Recurse
    Copy-Item -LiteralPath "$root/patches" -Destination $package -Recurse
    if ($RuntimeDll) {
        $runtime = (Resolve-Path -LiteralPath $RuntimeDll).ProviderPath
        $null = New-Item -ItemType Directory -Path "$package/runtime"
        Copy-Item -LiteralPath $runtime -Destination "$package/runtime/xc2_rt.dll"
        $source = if ($RuntimeSource) { (Resolve-Path -LiteralPath $RuntimeSource).ProviderPath } else { Join-Path $root '.local/runtime-interface-src' }
        $renderer = if ($RendererDist) { (Resolve-Path -LiteralPath $RendererDist).ProviderPath } else { Join-Path $root '.local/renderer-051' }
        if (Test-Path -LiteralPath "$source/THIRD_PARTY_NOTICES.md" -PathType Leaf) {
            Copy-Item -LiteralPath "$source/THIRD_PARTY_NOTICES.md" -Destination "$package/runtime/THIRD_PARTY_NOTICES.md"
            Copy-Item -LiteralPath "$source/third_party/fefw-recomp/MODIFICATIONS.md" -Destination "$package/runtime/MODIFICATIONS.md"
            Copy-Item -LiteralPath "$source/licenses" -Destination "$package/runtime/upstream-licenses" -Recurse
        }
        if (Test-Path -LiteralPath "$renderer/SOURCE.txt" -PathType Leaf) {
            Copy-Item -LiteralPath "$renderer/SOURCE.txt" -Destination "$package/runtime/NVNHLE_SOURCE.txt"
            Add-Content -LiteralPath "$package/runtime/NVNHLE_SOURCE.txt" -Value '
See docs/RELEASING.md for the exact source archive and runtime build steps.'
            Copy-Item -LiteralPath "$renderer/LICENSE.txt" -Destination "$package/runtime/NVNHLE_LICENSE.txt"
            Copy-Item -LiteralPath "$renderer/LICENSES" -Destination "$package/runtime/nvnhle-licenses" -Recurse
        }
    }
    foreach ($script in 'Build-Game.ps1','Build-Launcher.ps1','Build-NvnRenderer.ps1','Package-Launcher.ps1','Get-Baseline.ps1',
        'Start-Baseline.ps1','Sync-MonadoRuntime.ps1','check_nup.py','local_data.py','prompt_atlases.py') {
        Copy-Item -LiteralPath (Join-Path $PSScriptRoot $script) -Destination "$package/tools"
    }
    $zip = Join-Path $dist "Monado-Next-$version-Windows-x64.zip"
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
