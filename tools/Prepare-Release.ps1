# SPDX-License-Identifier: GPL-3.0-or-later
#requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RuntimeDll,
    [string]$RendererDist,
    [string]$RuntimeSource,
    [switch]$UploadDraft,
    [string]$GitHubCli = 'gh'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$version = (Get-Content -LiteralPath "$root/VERSION" -Raw).Trim()
$tag = "v$version"
$notes = Join-Path $root "docs/releases/$tag.md"
if (!(Test-Path -LiteralPath $notes -PathType Leaf)) { throw "Add release notes at docs/releases/$tag.md." }

if ($UploadDraft) {
    if (git -C $root status --porcelain) { throw 'Commit the release source and notes before uploading a draft.' }
    $commit = git -C $root rev-parse HEAD
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
    $repo = if ((git -C $root remote get-url origin) -match '^https://github\.com/([^/]+/[^/]+?)(\.git)?$') {
        $Matches[1]
    } else { throw 'Set origin to the GitHub repository HTTPS URL.' }
    $default = & $GitHubCli repo view $repo --json defaultBranchRef --jq '.defaultBranchRef.name'
    if ($LASTEXITCODE -or !$default) { throw 'Push the release source to GitHub before uploading a draft.' }
    $remoteCommit = & $GitHubCli api "repos/$repo/commits/$default" --jq .sha
    if ($LASTEXITCODE -or $remoteCommit -ne $commit) {
        throw 'Push the exact release commit to the GitHub default branch first.'
    }
}

$runtime = (Resolve-Path -LiteralPath $RuntimeDll).ProviderPath
& "$PSScriptRoot/Package-Launcher.ps1" -RuntimeDll $runtime -RendererDist $RendererDist -RuntimeSource $RuntimeSource | Out-Host
if ($LASTEXITCODE) { exit $LASTEXITCODE }
$zip = Join-Path $root "dist/Monado-Next-$version-Windows-x64.zip"
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $paths = $archive.Entries.FullName
    foreach ($required in 'Monado Next.exe','VERSION','LICENSE','recomplauncher.json',
        'runtime/xc2_rt.dll','runtime/THIRD_PARTY_NOTICES.md','runtime/MODIFICATIONS.md',
        'runtime/NVNHLE_SOURCE.txt','runtime/NVNHLE_LICENSE.txt','patches/interface-runtime.patch',
        'patches/n2den-xcde-framegen.patch','config/sites-main.txt','tools/Build-NvnRenderer.ps1',
        'docs/monado-next-logo.png','docs/monado-next-wordmark.png','docs/RELEASING.md',
        'tools/Build-Game.ps1','tools/Sync-MonadoRuntime.ps1','tools/prompt_atlases.py') {
        if ($required -notin $paths) { throw "Release archive is missing $required." }
    }
    if (@($paths -match '(?i)(^|/)(\.local|recompdata|romfs|exefs|saves?|shader_cache)/|\.(nup|nca|nsp|xci|nso|keys|wilay|pdb|spv)$|(^|/)xcde\.exe$').Count) {
        throw 'The archive contains local game or build data.'
    }
    $stream = $archive.GetEntry('runtime/xc2_rt.dll').Open()
    try {
        $actual = Get-FileHash -InputStream $stream -Algorithm SHA256
        if ($actual.Hash -ne (Get-FileHash -LiteralPath $runtime -Algorithm SHA256).Hash) {
            throw 'The packaged runtime differs from the supplied DLL.'
        }
    } finally { $stream.Dispose() }
} finally { $archive.Dispose() }

$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$checksum = "$zip.sha256"
"$hash  $([IO.Path]::GetFileName($zip))" | Set-Content -LiteralPath $checksum -Encoding ascii
Write-Output $zip, $checksum

if ($UploadDraft) {
    & $GitHubCli release create $tag $zip $checksum --repo $repo --title "Monado Next $tag" `
        --notes-file $notes --target $commit --draft --prerelease
    if ($LASTEXITCODE) { exit $LASTEXITCODE }
}
