# Development progress

## 27 November 2026

Picked Duck912's exact-title Windows x64 port as the baseline. Source and portable runtime are pinned in [the foundation review](docs/FOUNDATIONS.md). The source checkout and bundle are under the ignored `.local/` directory. Preserve those pins when diagnosing a regression.

### Verified on this PC

- The reviewed archive matched GitHub's published SHA-256. Its x64 runtime DLL loaded and the installed Vulkan loader answered with version 1.4.341.
- The verified Zig 0.17.0 toolchain compiled and ran an x64 Windows smoke executable. The upstream Python suite passed 23 tests. The local NUP preflight passed 5 tests.
- The supplied NUP matched the retail executable build and all seven module hash prefixes. Original program RomFS and the 2.0.0 Switch 2 add-on are present in the expected order. The upstream full-archive check verified all 37,718 entries in the three packages. Fresh setup extracted 36.10 decimal GB.
- The lifter reported 5,720,507 instructions translated across the seven modules and zero untranslated instructions. The build uses four parallel compiler jobs.
- The local graphical test host had an RTX 5080 with driver 617.42, a Core Ultra 7 265KF and about 32 GB of physical memory reported by Windows.

### Local build and launch

The private test build lives at `D:\Monado Next Work\xcde-200`. A separate drive workspace gives the build enough room for the extracted data and compiler output. Use a fresh installation directory for a different dump because the baseline reuses files and cached results.

After the [README](README.md) preflight returns successfully, run the following from the Monado Next repository with the same `$bundle` and `$dump` values. Use PowerShell 7 for the start helper.

```powershell
$runDirectory = 'D:\Monado Next Work\xcde-200'
$env:XC2_PYTHON = "$bundle/tools/python/python.exe"
& "$bundle/tools/python/python.exe" "$bundle/engine/xcde_setup.py" --repo $bundle --install $runDirectory --nup $dump --no-streamline --jobs 4
```

The first build uses four jobs and the baseline's fallback renderer without downloading optional NVIDIA Streamline. Setup writes `setup/setup.log` and `setup/status.json` under the run directory. After setup completes:

```powershell
./tools/Start-Baseline.ps1 -InstallDirectory $runDirectory
```

The helper starts the vanilla, locally recompiled executable with the baseline setup settings, separate save and shader storage, and a timestamped boot log. This path exercises the same native host and Vulkan window backend as the portable launcher.
