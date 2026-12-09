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

The runtime uses [Duck912's pinned XC:DE host source](https://github.com/Duck912/xcde-ns2-recomp/tree/27403b72675140b34f3cfb677200f8852ee01529), this repository's [interface runtime patch](../patches/interface-runtime.patch), and the upstream NVN-HLE **0.5.1** static library. Its matching [n2den source archive](https://github.com/Duck912/xcde-ns2-recomp/releases/download/v0.1.4/n2den-nvnhle-src-0.5.1.zip) identifies commit `1c423ef737c370f11a0e8a1dc1969210108da977` and includes the static dependencies and `src/nvnhle/make_dist.sh`. The two renderer patches in `patches/` are retained for rebuilding v0.1.5.

Clone the pinned host source into `.local/runtime-interface-src`. For NVN-HLE, use the following verified distribution, including its `SOURCE.txt` and licences, or build the linked source archive using its `make_dist.sh`.

```powershell
$zip = '.local/n2den-nvnhle-0.5.1-windows-x64.zip'
Invoke-WebRequest 'https://github.com/Duck912/xcde-ns2-recomp/releases/download/v0.1.4/n2den-nvnhle-0.5.1-windows-x64.zip' -OutFile $zip
if ((Get-FileHash $zip).Hash -ne 'c18c37c9f1c6315010a9a08e3c841db66ab7ab345ffc740f836442a13d0030bd') {
    throw 'Unexpected renderer archive SHA-256.'
}
Expand-Archive $zip '.local/renderer-051'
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
    -DNXRT_ASTC2BC7=OFF "-DNXRT_N2DEN_DIST=$root/.local/renderer-051" `
    "-DNXRT_RECOMP_INCLUDE=$root/.local/xcde-baseline/third_party/nxrecomp/recomp/include" `
    "-DNXRT_LIBVPX_ROOT=$codecs" "-DNXRT_VORBIS_ROOT=$codecs"
cmake --build "$root/.local/runtime-build" --target xc2_rt --parallel
./tools/Prepare-Release.ps1 -RuntimeDll "$root/.local/runtime-build/xc2_rt.dll"
```
