# Development progress

## 27 November 2026

Picked Duck912's exact-title Windows x64 port as the baseline. Source and portable runtime are pinned in [the foundation review](docs/FOUNDATIONS.md). The source checkout and bundle are under the ignored `.local/` directory. Preserve those pins when diagnosing a regression.

### Verified on this PC

- The reviewed archive matched GitHub's published SHA-256. Its x64 runtime DLL loaded and the installed Vulkan loader answered with version 1.4.341.
- The verified Zig 0.17.0 toolchain compiled and ran an x64 Windows smoke executable. The upstream Python suite passed 23 tests. The local NUP preflight passed 5 tests.
- The supplied NUP matched the retail executable build and all seven module hash prefixes. Original program RomFS and the 2.0.0 Switch 2 add-on are present in the expected order. The upstream full-archive check verified all 37,718 entries in the three packages. Fresh setup extracted 36.10 decimal GB.
- The lifter reported 5,720,507 instructions translated across the seven modules and zero untranslated instructions. The build uses four parallel compiler jobs.
- The full build took 6 minutes and 2 seconds after the compiler was staged. The resulting `xcde.exe` was verified as an AMD64 PE executable, then launched with `tools/Start-Baseline.ps1`. The native runtime mounted both RomFS trees and rendered the Switch 2 Edition 2.0.0 title screen. New Game advanced to the opening bonus notice.
- Warm title-screen windows of 600 presents averaged about 16.7 ms per present (about 60 FPS). Startup included five presents over 100 ms in the first sample. The renderer reported a 2560 × 1440 window and game-side upscaling to 1920 × 1080 through FSR 1. XAudio2 opened and received buffers. Listening and broader gameplay performance are pending.

### Texture flicker retest

Danekon reported generally soft, slightly flickering textures during the first session. The renderer logged inputs as low as 960 × 540 and used its spatial FSR 1 fallback. After the game exited, the baseline setup engine installed the official NVIDIA Streamline 2.14.16 bundle into the local game's `user/streamline` directory using its pinned SHA-256. On relaunch the Vulkan log confirmed Streamline 2.14.16, DLSS 310.9.16 and actual output from the DLSS Super Resolution stage. Danekon reported the flicker was gone. The retest retained the existing render settings and left frame generation disabled. [NVIDIA Streamline release](https://github.com/NVIDIA-RTX/Streamline/releases/tag/v2.14.16)

The run directory keeps the first Vulkan log at `work/logs/eden-fsr1-first-boot.txt` and the DLSS boot log at `work/logs/monado-next-20261127-110225-658.log`. The live Vulkan log is at `user/log/eden_log.txt`.

### Open issues from the baseline

- The watchdog generated `xcde_freeze.txt` with a frame count of zero while NVN-HLE continued to present at around 60 FPS. The settings overlay's live FPS also showed 0.0. Use the NVN present counters in `user/log/eden_log.txt` for this build. Correct the renderer's watchdog and overlay frame reporting before relying on them.
- The original runtime identifies the renderer's settings page as Xenoblade Chronicles 2. The Monado Next interface runtime supplies its own settings page branding.
- A recorded movement and combat run, save/reload, higher refresh rates, frame generation, controller compatibility, and full progression still need direct verification.
- The local graphical test host had an RTX 5080 with driver 617.42, a Core Ultra 7 265KF and about 32 GB of physical memory reported by Windows.

### Local build and launch

The private test build lives at `D:\Monado Next Work\xcde-200`. A separate drive workspace gives the build enough room for the extracted data and compiler output. Use a fresh installation directory for a different dump because the baseline reuses files and cached results.

After the [README](README.md) preflight returns successfully, run the following from the Monado Next repository with the same `$bundle` and `$dump` values. Use PowerShell 7 for the start helper.

```powershell
$runDirectory = 'D:\Monado Next Work\xcde-200'
$env:XC2_PYTHON = "$bundle/tools/python/python.exe"
& "$bundle/tools/python/python.exe" "$bundle/engine/xcde_setup.py" --repo $bundle --install $runDirectory --nup $dump --no-streamline --jobs 4
```

The first build uses four jobs and skips optional NVIDIA Streamline. The Vulkan backend uses its FSR 1 fallback for the game's DLSS pass. Setup writes `setup/setup.log` and `setup/status.json` under the run directory. After setup completes, start the game with PowerShell 7.

```powershell
./tools/Start-Baseline.ps1 -InstallDirectory $runDirectory
```

The helper starts the vanilla, locally recompiled executable with the baseline setup settings, separate save and shader storage, and a timestamped boot log. This path exercises the same native host and Vulkan window backend as the portable launcher.

First boot log: `work/logs/monado-next-20261127-105756-023.log` under the run directory.

For an RTX setup with DLSS Super Resolution, run the same setup command without `--no-streamline`. Confirm the Vulkan log contains `written by the DLSS stage` after launch.

## Launcher and milestone work

- Built the Windows x64 launcher with an original icon and Danekon credit. Verified all six pages against a QA installation. Graphics choices display plain-language labels and explain the selected option. Advanced options are collapsed by default.
- The clean setup in `D:\Monado Next Work\monado-clean-setup` extracted, lifted and linked the supplied NUP in about 3 minutes 33 seconds with eight compiler jobs and a warm toolchain. It booted to the title screen. The graphical launcher honours the same build entry point and its managed prepare command ran successfully against this installation.
- The separate `D:\Monado Next Work\monado-qa` installation started borderless at 2560 × 1440 with DLSS active. The game still used a 1920 × 1080 DLSS output buffer in sampled scenes. The graphics control advertises a resolution target so this distinction is visible.
- Verified loose RomFS profile mounting against the game log using a same-content replacement. A register-only cheat fixture was imported but produced no activation log. The bundled runtime calls its cheat VM on its other renderer's present path, so the launcher keeps cheat activation unavailable on NVN-HLE.
- Backups, restore rollback, shader cache archiving and import compatibility passed automated tests. A save tree snapshot was also created from the QA install. A gameplay save/reload round trip remains open.
- The RecompLauncher manifest passes the upstream JSON schema. The application supports managed prepare and play arguments, with full client integration still pending. The local package contains the launcher and its source plus tooling and documentation. Setup fetches the upstream runtime separately.
- The exact-build frame limiter probe reached about 97 native FPS in a warm title-screen run. The main-thread fiber switch count matched the stock run over equal wall time. Gameplay and animation timing still need direct verification. The source patch and trace procedure are in the frame-rate notes. [Frame-rate development](docs/FRAME-RATE.md)

## Interface runtime

- The launcher and F1 share `config/graphics-presets.tsv`, `[am] resolution` and `[nvnhle]` in `nxrt.ini`, and `[display] window_mode` and `[prompts] style` in `controls.ini`. Presets set the output target and window filter. They retain the selected upscaler and DLSS model.
- In QA, the game showed Low after the launcher saved it. Saving Medium in F1 then wrote the 1080p target and matching filter back to the shared file. The NVN-HLE page omits legacy renderer controls and counters that the active renderer does not report.
- The F1 guide followed keyboard, PlayStation and Xbox in the live virtual-controller test. The game received a remapped virtual PlayStation shoulder press as Confirm. A standalone SDL probe opened a Bluetooth DualSense as PS5. The native Options menu displayed Circle after loading the PlayStation art generated for the Switch 2 upgrade. Shared in-game artwork refreshes at launch. Physical controller and wider prompt coverage remain open.
- Rebuild from pinned upstream `27403b72675140b34f3cfb677200f8852ee01529` with [the interface runtime patch](patches/interface-runtime.patch). Configure `xc2/release` and build `xc2_rt` with the release `NXRT_N2DEN_DIST`, nxrecomp's `recomp/include` as `NXRT_RECOMP_INCLUDE`, and static libvpx and libvorbis roots from vcpkg. The local NVN-HLE build uses `NXRT_ASTC2BC7=OFF` for the unused legacy texture path. The DLL has the same 17 named exports as the release runtime.
- `tools/Package-Launcher.ps1 -RuntimeDll <path>` builds the local ZIP with the matching runtime. The local setup keeps a copy of the original release DLL as `xc2_rt.upstream-v0.1.0.dll`.
- The normal shortcut opened the refreshed launcher, and the updated `xcde-200` installation reached its title screen with DLSS active and showed the refreshed F1 menu. The installed button guide was switched from fixed PlayStation prompts to Automatic, with the prior controls file kept as `controls.before-interface.ini`.

## Local release candidate

- Graphics in the launcher, F1 and the RecompLauncher manifest offers 60 FPS and 120 FPS (experimental). The default is 60 FPS. The timing setting takes effect at launch and the 120 FPS option uses the game's checked frame-limiter hook. Older executables use 60 FPS until rebuilt with this release.
- On the RTX 5080, the normal mode averaged about 60 FPS in a warm 600-present window. The experimental mode activated the native hook and averaged about 92–108 FPS across warm 600-present windows. Full playthrough timing remains open.
- The NVN-HLE runtime applies the anisotropic filtering setting and reads the game graphics overrides for internal resolution and motion blur. Exact render sizes and visual effects still need comparisons during play.
- The F1 Cheats tab supports compatible build-matched Atmosphère files imported into a launcher profile. In a live test, the game executed an imported test entry and stopped it from F1. The ZIP includes the built-in High jump toggle, disabled by default. Its hook passed a reversible runtime test and registered during a live boot. No community cheat pack is bundled.
- A clean managed build from the exact NUP and a managed launch passed. The manifest passes the RecompLauncher schema. The installed client's folder scanner matched the existing Monado entry, so a separate Monado Next entry remains to be checked in the client.

## Before a public release

- [ ] Play through the main story and Future Connected. Confirm save, quit, reload and backup restore using test saves.
- [ ] Compare 60 and experimental 120 FPS in menus, combat, traversal, cutscenes and A/V sync. Check behavior when the machine cannot reach the target.
- [ ] Check native button icons with physical Xbox and PlayStation controllers and keyboard during combat and menus. Test a reversible High jump toggle during traversal.
- [ ] Compare visual effects for internal resolution and motion blur in representative areas. Check at least one non-NVIDIA setup.
- [ ] Test a distinct Monado Next install, settings and launch through the RecompLauncher client. Keep the old Monado entry separate.
- [ ] Review the release archive, corresponding source and third-party notices before publishing.

Suggested additions are a small diagnostic export with the active renderer and frame rate, and a launcher recovery preset that restores conservative graphics settings for the next boot.
