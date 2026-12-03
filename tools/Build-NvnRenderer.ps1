# SPDX-License-Identifier: GPL-3.0-or-later
#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$SourceDirectory,
    [Parameter(Mandatory)][string]$BuildDirectory,
    [Parameter(Mandatory)][string]$BundleDirectory,
    [Parameter(Mandatory)][string]$GlslangValidator
)

$ErrorActionPreference = 'Stop'
$source = (Resolve-Path -LiteralPath $SourceDirectory).ProviderPath
$glslang = (Resolve-Path -LiteralPath $GlslangValidator).ProviderPath
$build = [IO.Path]::GetFullPath($BuildDirectory)
$bundle = [IO.Path]::GetFullPath($BundleDirectory)
$compiler = (Get-Command clang-cl -CommandType Application | Select-Object -First 1).Source.Replace('\', '/')
$git = (Get-Command git -CommandType Application | Select-Object -First 1).Source.Replace('\', '/')

cmake -S $source -B $build -G Ninja -DCMAKE_BUILD_TYPE=Release `
    "-DCMAKE_C_COMPILER=$compiler" "-DCMAKE_CXX_COMPILER=$compiler" "-DGIT_EXECUTABLE=$git" `
    '-DCMAKE_C_FLAGS=-DWIN32 -D_WINDOWS -DNOMINMAX' `
    '-DCMAKE_CXX_FLAGS=-EHsc -DWIN32 -D_WINDOWS -DNOMINMAX' `
    -DGALAXIA_STATIC_CRT=ON -DYUZU_USE_BUNDLED_SIRIT=OFF `
    -DENABLE_QT=OFF -DYUZU_CMD=OFF -DGALAXIA_EMU=OFF `
    -DYUZU_TESTS=OFF -DDYNARMIC_TESTS=OFF -DENABLE_NVIDIA_DLSS=ON `
    -DENABLE_WERROR=OFF "-DGLSLANGVALIDATOR=$glslang"
if ($LASTEXITCODE -ne 0) { throw 'Could not configure the n2den renderer.' }

cmake --build $build --target nvnhle_embed_smoke --parallel 8
if ($LASTEXITCODE -ne 0) { throw 'Could not build the n2den renderer.' }

# Reuse the embed test's link inputs, as n2den's make_dist.sh does. The runtime links its own zstd.
$ninja = Get-Content -LiteralPath (Join-Path $build 'build.ninja')
$embedRule = $ninja | Select-String '^build bin/nvnhle_embed_smoke.exe:' | Select-Object -First 1
if (!$embedRule) { throw 'Could not find the renderer embed link rule.' }
$fields = $ninja[$embedRule.LineNumber..($embedRule.LineNumber + 8)]
$link = ($fields | Where-Object { $_ -match '^  LINK_LIBRARIES = ' }) -replace '^  LINK_LIBRARIES = ', ''
$libraries = [regex]::Matches($link, '"[^"]+"|[^ ]+') | ForEach-Object {
    $path = $_.Value.Trim('"')
    if (![IO.Path]::IsPathRooted($path)) { $path = Join-Path $build $path }
    if ([IO.Path]::GetFileName($path) -ne 'zstd_static.lib' -and (Test-Path -LiteralPath $path -PathType Leaf)) { $path }
} | Select-Object -Unique
if ($libraries.Count -lt 2) { throw 'The renderer static link inputs are missing.' }

$null = New-Item -ItemType Directory -Path "$bundle/lib","$bundle/include/nvnhle" -Force
llvm-lib /nologo "/out:$bundle/lib/n2den_nvnhle_bundle.lib" @libraries
if ($LASTEXITCODE -ne 0) { throw 'Could not archive the n2den renderer.' }
Copy-Item -LiteralPath "$source/src/nvnhle/embed.h" -Destination "$bundle/include/nvnhle/embed.h" -Force
