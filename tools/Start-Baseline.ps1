# SPDX-License-Identifier: GPL-3.0-or-later
#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$InstallDirectory,
    [string]$ModDirectory,
    [string]$DisabledMods,
    [switch]$Vanilla,
    [switch]$WaitForExit
)

$ErrorActionPreference = 'Stop'
$runDirectory = (Resolve-Path -LiteralPath $InstallDirectory).ProviderPath
$game = Join-Path $runDirectory 'xcde.exe'
$setupEnvironment = Join-Path $runDirectory 'launch.env'
if (!(Test-Path -LiteralPath $game -PathType Leaf) -or
    !(Test-Path -LiteralPath $setupEnvironment -PathType Leaf)) {
    throw 'Complete the portable baseline build before starting the game.'
}
if (Get-Process -Name xcde -ErrorAction SilentlyContinue | Where-Object Path -EQ $game) {
    throw 'This local build is already running.'
}

$logDirectory = Join-Path $runDirectory 'work/logs'
$null = New-Item -ItemType Directory -Path $logDirectory -Force
$log = Join-Path $logDirectory ('monado-next-{0}.log' -f [DateTime]::UtcNow.ToString('yyyyMMdd-HHmmss-fff'))

$start = [System.Diagnostics.ProcessStartInfo]::new($game)
$start.WorkingDirectory = $runDirectory
$start.UseShellExecute = $false
$start.CreateNoWindow = $true
$start.Environment['NXRT_FS_ROMFS'] = Join-Path $runDirectory 'romfs'
$start.Environment['NXRT_AOC_DIR'] = Join-Path $runDirectory 'dlc'
foreach ($line in [System.IO.File]::ReadLines($setupEnvironment)) {
    if ($line -match '^([A-Z_][A-Z0-9_]*)=(.*)$') {
        $start.Environment[$Matches[1]] = $Matches[2]
    }
}
$start.Environment['NXRT_FS_SAVE_DIR'] = Join-Path $runDirectory 'save'
$start.Environment['NXRT_INI'] = Join-Path $runDirectory 'nxrt.ini'
$root = Split-Path -Parent $PSScriptRoot
$start.Environment['MONADO_NEXT_GRAPHICS_PRESETS'] = Join-Path $root 'config/graphics-presets.tsv'
$start.Environment['NXRT_MONADO_BASE_OVERRIDES'] = ''
$start.Environment['NXRT_MONADO_UPGRADE_OVERRIDES'] = ''
$start.Environment['NXRT_MONADO_BUILT_IN_SITES'] = '0'
$sitesMarker = Join-Path $runDirectory 'monado-data/sites-exe.sha256'
$sites = Join-Path $root 'config/sites-main.txt'
if ((Test-Path -LiteralPath $sitesMarker -PathType Leaf) -and
    (Test-Path -LiteralPath $sites -PathType Leaf) -and
    ((Get-Content -LiteralPath $sitesMarker -Raw).Trim() -eq "$((Get-FileHash -LiteralPath $sites -Algorithm SHA256).Hash) $((Get-FileHash -LiteralPath $game -Algorithm SHA256).Hash)")) {
    $start.Environment['NXRT_MONADO_BUILT_IN_SITES'] = '1'
}
$start.Environment['NXRT_MONADO_PROMPT_DEVICE'] = Join-Path $runDirectory 'monado-data/prompt-device.txt'
$null = New-Item -ItemType Directory -Path (Split-Path -Parent $start.Environment['NXRT_MONADO_PROMPT_DEVICE']) -Force
$python = Join-Path $root '.local/xcde-baseline/tools/python/python.exe'
if (Test-Path -LiteralPath $python -PathType Leaf) {
    foreach ($volume in 'base','upgrade') {
        $overrides = & $python -X utf8 -B (Join-Path $PSScriptRoot 'prompt_atlases.py') $runDirectory --volume $volume 2>&1
        if ($LASTEXITCODE -ne 0) {
            Write-Warning "Using original $volume game files for prompts and graphics. $overrides"
        }
        elseif ($overrides -and (Test-Path -LiteralPath $overrides -PathType Container)) {
            $start.Environment['NXRT_MONADO_' + $volume.ToUpperInvariant() + '_OVERRIDES'] = $overrides
        }
    }
}
$start.Environment['NXRT_NVN_SHADER_CACHE'] = Join-Path $runDirectory 'shader_cache/spirv'
if ($Vanilla) {
    $start.Environment['NXRT_FS_MODS'] = Join-Path $runDirectory ('monado-data/vanilla/' + [Guid]::NewGuid().ToString('N'))
}
elseif ($PSBoundParameters.ContainsKey('ModDirectory')) {
    $start.Environment['NXRT_FS_MODS'] = [System.IO.Path]::GetFullPath($ModDirectory)
}
if ($PSBoundParameters.ContainsKey('DisabledMods')) {
    $start.Environment['NXRT_MODS_DISABLED'] = $DisabledMods
}

foreach ($argument in @('--exefs', (Join-Path $runDirectory 'exefs'), '--link', 'host', '--gfx', 'window', '--log', $log)) {
    $start.ArgumentList.Add($argument)
}

$process = [System.Diagnostics.Process]::Start($start)
[pscustomobject]@{ ProcessId = $process.Id; Log = $log }
if ($WaitForExit) {
    $process.WaitForExit()
    exit $process.ExitCode
}
$global:LASTEXITCODE = 0
