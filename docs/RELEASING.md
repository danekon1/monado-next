# Releasing Monado Next

## Prepare a new version

1. Update `VERSION` and `CHANGELOG.md` and add `docs/releases/vX.Y.Z.md`. The launcher version and ZIP filename use `VERSION`.
2. Run the local tests and check the current [release acceptance list](../DEVELOPMENT.md#before-a-public-release). Build a new runtime when the runtime patch changes.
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

The matching runtime source comprises [Duck912's pinned source tree](https://github.com/Duck912/xcde-ns2-recomp/tree/27403b72675140b34f3cfb677200f8852ee01529), this repository's [interface runtime patch](../patches/interface-runtime.patch), and the [n2den source archive](https://github.com/Duck912/xcde-ns2-recomp/releases/tag/v0.1.0) from the same upstream release. The n2den distribution identifies source commit `5afc024b6f1dc1f4e78734988c5adfb591f0948a`. Its source archive contains `src/nvnhle/make_dist.sh` and the code for the static dependencies.

Clone the pinned upstream tree into `.local/runtime-interface-src` and apply the interface patch. Preserve the upstream n2den distribution's source and license notices in `.local/renderer-dist`. Extract the pinned n2den source archive and apply the [upscaling](../patches/n2den-xcde-upscale.patch) and [buffer mirror](../patches/n2den-buffer-mirrors.patch) patches in that order. Build the patched library with CMake, Ninja, `clang-cl`, `llvm-lib` and [Khronos glslang](https://github.com/KhronosGroup/glslang/releases/tag/16.6.0) from a Visual Studio x64 developer PowerShell.

```powershell
$renderer = 'D:/Builds/n2den-nvnhle-src-0.1.0'
$glslang = 'D:/Builds/glslang/bin/glslang.exe'
$rendererPatch = (Resolve-Path './patches/n2den-xcde-upscale.patch').ProviderPath
git -C $renderer apply --no-index $rendererPatch
$bufferPatch = (Resolve-Path './patches/n2den-buffer-mirrors.patch').ProviderPath
git -C $renderer apply --no-index $bufferPatch
./tools/Build-NvnRenderer.ps1 -SourceDirectory $renderer -BuildDirectory 'D:/Builds/n2den-build' `
    -BundleDirectory '.local/renderer-dist' -GlslangValidator $glslang
```

Run `./tools/Get-Baseline.ps1` to stage the recompiler headers. The pinned runtime source also supports static libvpx 1.16.0, libvorbis 1.3.7 and libogg 1.3.6, staged with the vcpkg `x64-windows-static` triplet. See the upstream tree for other build dependencies and notices.

Run from a Visual Studio x64 developer PowerShell with CMake, Ninja and `clang-cl` on the path. Set `$codecs` to the directory containing the static codec `include` and `lib` folders.

```powershell
$root = (Get-Location).Path
$source = "$root/.local/runtime-interface-src"
$codecs = 'D:/Builds/vcpkg/installed/x64-windows-static'
git -C $source checkout 27403b72675140b34f3cfb677200f8852ee01529
git -C $source apply "$root/patches/interface-runtime.patch"
cmake -S "$source/xc2/release" -B "$root/.local/runtime-build" -G Ninja `
    -DCMAKE_BUILD_TYPE=Release -DCMAKE_CXX_COMPILER=clang-cl -DCMAKE_C_COMPILER=clang-cl `
    -DNXRT_ASTC2BC7=OFF "-DNXRT_N2DEN_DIST=$root/.local/renderer-dist" `
    "-DNXRT_RECOMP_INCLUDE=$root/.local/xcde-baseline/third_party/nxrecomp/recomp/include" `
    "-DNXRT_LIBVPX_ROOT=$codecs" "-DNXRT_VORBIS_ROOT=$codecs"
cmake --build "$root/.local/runtime-build" --target xc2_rt --parallel
./tools/Prepare-Release.ps1 -RuntimeDll "$root/.local/runtime-build/xc2_rt.dll"
```
