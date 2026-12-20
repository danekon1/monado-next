# SPDX-License-Identifier: GPL-3.0-or-later
#requires -Version 7.0
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path "$PSScriptRoot/..").ProviderPath
$temp = (Resolve-Path ([IO.Path]::GetTempPath())).ProviderPath
$name = 'Monado-settings-' + [Guid]::NewGuid().ToString('N')
$folder = New-Item -ItemType Directory -Path (Join-Path $temp $name)
$before = $env:MONADO_NEXT_ENABLE_DLSSG_UI
try {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
    $references = @(
        'WPF/PresentationCore', 'WPF/PresentationFramework', 'WPF/WindowsBase',
        'System.Xaml', 'System.Drawing', 'System.Windows.Forms', 'System.Web.Extensions',
        'System.IO.Compression', 'System.IO.Compression.FileSystem'
    ) | ForEach-Object { "/reference:$framework/$_.dll" }
    $sources = Get-ChildItem "$root/launcher" -Filter '*.cs' | Select-Object -ExpandProperty FullName
    $arguments = @(
        '/nologo', '/platform:x64', '/target:exe', '/main:SettingsVerification',
        "/resource:$root/config/graphics-presets.tsv,MonadoNext.GraphicsPresets",
        "/out:$folder/Settings.exe", "$PSScriptRoot\SettingsVerification.cs"
    ) + $references + $sources
    $arguments | ForEach-Object { '"' + $_ + '"' } | Set-Content "$folder/settings.rsp" -Encoding utf8BOM
    & "$framework/csc.exe" "@$folder/settings.rsp"
    if ($LASTEXITCODE) { throw 'Could not compile settings tests.' }
    foreach ($mode in '0', $null) {
        $env:MONADO_NEXT_ENABLE_DLSSG_UI = $mode
        & "$folder/Settings.exe" $root $folder.FullName
        if ($LASTEXITCODE) { throw 'Launcher settings test failed.' }
    }
} finally {
    $env:MONADO_NEXT_ENABLE_DLSSG_UI = $before
    $path = (Resolve-Path -LiteralPath $folder.FullName).ProviderPath
    if ($path -eq (Join-Path $temp $name) -and !$folder.LinkType) {
        Remove-Item -LiteralPath $path -Recurse -Force
    }
}
