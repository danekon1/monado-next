# SPDX-License-Identifier: GPL-3.0-or-later
#requires -Version 5.1
param(
    [Parameter(Mandatory)][string]$InstallDirectory,
    [Parameter(Mandatory)][string]$Nup,
    [switch]$NoStreamline,
    [ValidateRange(1, 20)][int]$Jobs = 4,
    [switch]$CheckOnly
)

$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
if (!(Test-Path -LiteralPath $Nup -PathType Leaf)) {
    throw 'The selected NUP could not be found. Choose the file again to continue.'
}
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
    [IO.File]::WriteAllText($stamp, ($identity | ConvertTo-Json -Compress))
}

$env:XC2_PYTHON = $python
$env:PYTHONUTF8 = '1'
$sites = Join-Path (Split-Path -Parent $PSScriptRoot) 'config/sites-main.txt'
Copy-Item -LiteralPath $sites -Destination "$bundle/xcde/sites/sites-main.txt" -Force
$liftedMain = Join-Path $destination 'build/lift/main'
$marker = Join-Path $destination 'monado-data/sites-exe.sha256'
$installedExe = Join-Path $destination 'xcde.exe'
$sitesHash = (Get-FileHash -LiteralPath $sites -Algorithm SHA256).Hash
$requiredSites = @(Get-Content -LiteralPath $sites | ForEach-Object {
    if ($_ -match '^inline ([0-9a-f]+)$') { $Matches[1] }
})
$previousBuild = $null
function Test-MainSites {
    if (!(Test-Path -LiteralPath $liftedMain -PathType Container)) { return $false }
    $shards = @(Get-ChildItem -LiteralPath $liftedMain -Filter 'c_*.cpp' -File | ForEach-Object FullName)
    if ($shards.Count -eq 0 -or $requiredSites.Count -eq 0) { return $false }
    $pattern = 'nx_site_inline\(c, 0x(' + ($requiredSites -join '|') + ')ULL\)'
    $found = @(Select-String -LiteralPath $shards -Pattern $pattern -AllMatches |
        ForEach-Object { $_.Matches | ForEach-Object { $_.Groups[1].Value.ToLowerInvariant() } })
    return @($requiredSites | Where-Object { $_ -notin $found }).Count -eq 0
}
function Move-GeneratedMain([string]$relativePath, [string]$backupName) {
    $path = Join-Path $destination $relativePath
    if (!(Test-Path -LiteralPath $path -PathType Container)) { return }
    $installRoot = (Resolve-Path -LiteralPath $destination).ProviderPath.TrimEnd('\')
    $resolved = (Resolve-Path -LiteralPath $path).ProviderPath
    if (!$resolved.Equals((Join-Path $installRoot $relativePath), [StringComparison]::OrdinalIgnoreCase)) {
        throw "Unexpected generated path: $resolved"
    }
    for ($folder = Get-Item -LiteralPath $resolved; $folder.FullName -ne $installRoot; $folder = $folder.Parent) {
        if ($folder.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Generated path is a link: $folder" }
    }
    Move-Item -LiteralPath $resolved -Destination (Join-Path $previousBuild $backupName)
}
if (Test-Path -LiteralPath $installedExe -PathType Leaf) {
    $siteBuildReady = (Test-Path -LiteralPath $marker -PathType Leaf) -and
        ((Get-Content -LiteralPath $marker -Raw).Trim() -eq "$sitesHash $((Get-FileHash -LiteralPath $installedExe -Algorithm SHA256).Hash)")
}
if ((Test-Path -LiteralPath $installedExe -PathType Leaf) -and !$siteBuildReady) {
    $previousBuild = Join-Path $destination ('build/previous-main-' + [Guid]::NewGuid().ToString('N'))
    $null = New-Item -ItemType Directory -Path $previousBuild -Force
    Copy-Item -LiteralPath $installedExe -Destination "$previousBuild/xcde.exe"
    if (!(Test-MainSites)) { Move-GeneratedMain 'build\lift\main' 'lift-main' }
    Move-GeneratedMain 'build\obj-zig\main' 'object-main'
    $linkStamp = Join-Path $destination 'build/link-stamp.json'
    if (Test-Path -LiteralPath $linkStamp -PathType Leaf) {
        Move-Item -LiteralPath $linkStamp -Destination "$previousBuild/link-stamp.json"
    }
}
$options = @('--repo', $bundle, '--install', $destination, '--nup', $dump, '--jobs', $Jobs)
if ($NoStreamline) { $options += '--no-streamline' }
& $python "$bundle/engine/xcde_setup.py" @options
$code = $LASTEXITCODE
if ($code -ne 0 -or !(Test-MainSites)) {
    if ($previousBuild) { Copy-Item -LiteralPath "$previousBuild/xcde.exe" -Destination $installedExe -Force }
    if ($code -ne 0) { exit $code }
    throw 'The build finished without the required native timing and cheat hooks.'
}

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
        [IO.File]::Replace($pending, $installed, [NullString]::Value)
    } finally {
        if (Test-Path -LiteralPath $pending) { Remove-Item -LiteralPath $pending }
    }
}
$null = New-Item -ItemType Directory -Path (Split-Path -Parent $marker) -Force
"$sitesHash $((Get-FileHash -LiteralPath $installedExe -Algorithm SHA256).Hash)" | Set-Content -LiteralPath $marker -Encoding ascii
exit 0
