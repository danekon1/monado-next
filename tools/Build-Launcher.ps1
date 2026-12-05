# SPDX-License-Identifier: GPL-3.0-or-later
#requires -Version 7.0
param([string]$Output = (Join-Path $PSScriptRoot '../dist/Monado Next.exe'))

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$version = (Get-Content -LiteralPath "$root/VERSION" -Raw).Trim()
if ($version -notmatch '^(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)\.(0|[1-9][0-9]*)$') {
    throw 'VERSION must contain a major.minor.patch version.'
}
$framework = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319'
$target = [IO.Path]::GetFullPath($Output)
$directory = Split-Path -Parent $target
$null = New-Item -ItemType Directory -Path $directory -Force
$icon = Join-Path $directory 'Monado Next.ico'

Add-Type -AssemblyName System.Drawing
$image = [Drawing.Bitmap]::new(64, 64)
$paint = [Drawing.Graphics]::FromImage($image)
$png = [IO.MemoryStream]::new()
$fill = [Drawing.SolidBrush]::new([Drawing.ColorTranslator]::FromHtml('#922D42'))
$stroke = [Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#78C7FF'), 2)
try {
    $paint.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $paint.Clear([Drawing.Color]::Transparent)
    $diamond = [Drawing.Point[]]@([Drawing.Point]::new(32,2),[Drawing.Point]::new(62,32),
        [Drawing.Point]::new(32,62),[Drawing.Point]::new(2,32))
    $spark = [Drawing.Point[]]@([Drawing.Point]::new(16,37),[Drawing.Point]::new(31,16),
        [Drawing.Point]::new(35,28),[Drawing.Point]::new(47,22),[Drawing.Point]::new(33,48),[Drawing.Point]::new(29,36))
    $paint.FillPolygon($fill, $diamond)
    $paint.DrawPolygon($stroke, $diamond)
    $stroke.Width = 4
    $paint.DrawPolygon($stroke, $spark)
    $image.Save($png, [Drawing.Imaging.ImageFormat]::Png)
    $file = [IO.BinaryWriter]::new([IO.File]::Create($icon))
    try {
        $file.Write([byte[]]@(0,0,1,0,1,0,64,64,0,0,1,0,32,0))
        $file.Write([uint32]$png.Length)
        $file.Write([uint32]22)
        $file.Write($png.ToArray())
    }
    finally { $file.Dispose() }
}
finally {
    $stroke.Dispose(); $fill.Dispose(); $png.Dispose(); $paint.Dispose(); $image.Dispose()
}

$references = @(
    "$framework/WPF/PresentationCore.dll", "$framework/WPF/PresentationFramework.dll",
    "$framework/WPF/WindowsBase.dll", "$framework/System.Xaml.dll",
    "$framework/System.Drawing.dll", "$framework/System.Windows.Forms.dll",
    "$framework/System.Web.Extensions.dll", "$framework/System.IO.Compression.dll",
    "$framework/System.IO.Compression.FileSystem.dll"
) | ForEach-Object { "/reference:$_" }
$sources = 'Infrastructure.cs', 'Launcher.cs', 'LauncherArt.cs', 'LauncherUpdater.cs' |
    ForEach-Object { Join-Path "$root/launcher" $_ }
$presets = Join-Path $root 'config/graphics-presets.tsv'
$arguments = @('/nologo', '/platform:x64', '/target:winexe', '/optimize+', "/win32icon:$icon", "/out:$target",
    "/resource:$presets,MonadoNext.GraphicsPresets") + $references + $sources
$response = Join-Path $directory ('csc-' + [Guid]::NewGuid().ToString('N') + '.rsp')
$assemblyInfo = [IO.Path]::ChangeExtension($response, '.cs')
try {
    @(
        "[assembly: System.Reflection.AssemblyVersion(`"$version.0`")]"
        "[assembly: System.Reflection.AssemblyFileVersion(`"$version.0`")]"
    ) | Set-Content -LiteralPath $assemblyInfo -Encoding utf8BOM
    $arguments += $assemblyInfo
    $arguments | ForEach-Object { '"' + $_ + '"' } | Set-Content -LiteralPath $response -Encoding utf8BOM
    & "$framework/csc.exe" "@$response"
}
finally {
    foreach ($temporary in $response, $assemblyInfo) {
        if (Test-Path -LiteralPath $temporary) { Remove-Item -LiteralPath $temporary }
    }
}
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
$target
