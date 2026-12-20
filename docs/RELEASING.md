# Releasing Monado Next

## Prepare a new version

1. Update `VERSION` and `CHANGELOG.md` and add `docs/releases/vX.Y.Z.md`. The launcher version and ZIP filename use `VERSION`.
2. Run the local tests and verify changed behavior in the game. Record the test coverage in [development progress](../DEVELOPMENT.md#release-verification). Build a new runtime when the runtime patch changes.
3. Run the release script with the tested runtime DLL. It builds the ZIP, checks for accidentally packaged game files, and writes the SHA-256 file.

```powershell
./tools/Prepare-Release.ps1 -RuntimeDll 'D:\Builds\xc2_rt.dll'
```

4. Commit and push the reviewed source to the default branch. To stage the ZIP and checksum on GitHub, sign in with `gh auth login` and run the same command with `-UploadDraft`. The draft targets the exact commit and starts marked as a pre-release.

```powershell
./tools/Prepare-Release.ps1 -RuntimeDll 'D:\Builds\xc2_rt.dll' -UploadDraft
```

5. Review the draft and its assets on GitHub before publishing. Keep the root `recomplauncher.json` in the ZIP so the client can discover its setup, play and settings options.

The standalone launcher checks GitHub's latest published stable release. Keep the tag in `vX.Y.Z` format and upload the generated `Monado-Next-X.Y.Z-Windows-x64.zip` and its matching `.zip.sha256` together. Launch the extracted package and test the updater before publishing.

## Rebuild the runtime

The runtime uses Duck912's pinned XC:DE host, the interface runtime patch, and NVN-HLE **0.5.1** with Monado Next's frame-generation patch. Build the host and renderer together so they share the same overlay callbacks. [Pinned host source](https://github.com/Duck912/xcde-ns2-recomp/tree/27403b72675140b34f3cfb677200f8852ee01529) · [Interface runtime patch](../patches/interface-runtime.patch) · [Renderer patch](../patches/n2den-xcde-framegen.patch)

Clone the pinned host source into `.local/runtime-interface-src`. Extract the matching NVN-HLE source archive into `.local/n2den-source`, with `CMakeLists.txt` at its root. The archive identifies commit `1c423ef737c370f11a0e8a1dc1969210108da977` and includes the static dependencies. [NVN-HLE source archive](https://github.com/Duck912/xcde-ns2-recomp/releases/download/v0.1.4/n2den-nvnhle-src-0.5.1.zip)

Download the verified upstream Windows distribution for its source notice and licences.

```powershell
$zip = '.local/n2den-nvnhle-0.5.1-windows-x64.zip'
Invoke-WebRequest 'https://github.com/Duck912/xcde-ns2-recomp/releases/download/v0.1.4/n2den-nvnhle-0.5.1-windows-x64.zip' -OutFile $zip
if ((Get-FileHash $zip).Hash -ne 'c18c37c9f1c6315010a9a08e3c841db66ab7ab345ffc740f836442a13d0030bd') {
    throw 'Unexpected renderer archive SHA-256.'
}
Expand-Archive $zip '.local/renderer-051-upstream'
```

Run `./tools/Get-Baseline.ps1` to stage the recompiler headers. The pinned runtime source also supports static libvpx 1.16.0, libvorbis 1.3.7 and libogg 1.3.6, staged with the vcpkg `x64-windows-static` triplet. See the upstream tree for other build dependencies and notices.

Run from a Visual Studio x64 developer PowerShell 7 with CMake, Ninja, `clang-cl` and `llvm-lib` on the path. Set `$glslang` to the path of Khronos glslangValidator and `$codecs` to the directory containing the static codec `include` and `lib` folders.

```powershell
$root = (Get-Location).Path
$rendererSource = "$root/.local/n2den-source"
$rendererDist = "$root/.local/renderer-051"
$glslang = 'D:/Builds/glslang/bin/glslang.exe'
$source = "$root/.local/runtime-interface-src"
$codecs = 'D:/Builds/vcpkg/installed/x64-windows-static'
git -C $rendererSource apply "$root/patches/n2den-xcde-framegen.patch"
if ($LASTEXITCODE -ne 0) { throw 'Could not apply the Monado Next renderer patch.' }
./tools/Build-NvnRenderer.ps1 -SourceDirectory $rendererSource `
    -BuildDirectory "$root/.local/n2den-build" -BundleDirectory $rendererDist `
    -GlslangValidator $glslang
Copy-Item -LiteralPath "$root/.local/renderer-051-upstream/LICENSE.txt" -Destination $rendererDist
Copy-Item -LiteralPath "$root/.local/renderer-051-upstream/LICENSES" -Destination $rendererDist -Recurse
Copy-Item -LiteralPath "$root/.local/renderer-051-upstream/SOURCE.txt" -Destination $rendererDist
Add-Content "$rendererDist/SOURCE.txt" 'Monado Next adds patches/n2den-xcde-framegen.patch to this upstream source.'
git -C $source checkout 27403b72675140b34f3cfb677200f8852ee01529
git -C $source apply "$root/patches/interface-runtime.patch"
cmake -S "$source/xc2/release" -B "$root/.local/runtime-build" -G Ninja `
    -DCMAKE_BUILD_TYPE=Release -DCMAKE_CXX_COMPILER=clang-cl -DCMAKE_C_COMPILER=clang-cl `
    -DNXRT_ASTC2BC7=OFF "-DNXRT_N2DEN_DIST=$rendererDist" `
    "-DNXRT_RECOMP_INCLUDE=$root/.local/xcde-baseline/third_party/nxrecomp/recomp/include" `
    "-DNXRT_LIBVPX_ROOT=$codecs" "-DNXRT_VORBIS_ROOT=$codecs"
cmake --build "$root/.local/runtime-build" --target xc2_rt --parallel
./tools/Prepare-Release.ps1 -RuntimeDll "$root/.local/runtime-build/xc2_rt.dll" `
    -RendererDist $rendererDist -RuntimeSource $source
```
