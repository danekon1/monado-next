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
$start.Environment['MONADO_NEXT_GRAPHICS_PRESETS'] = Join-Path (Split-Path -Parent $PSScriptRoot) 'config/graphics-presets.tsv'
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
