<img src="docs/monado-next-logo.png" width="144" alt="Monado Next logo">

# Monado Next

An unofficial Windows PC recompilation of *Xenoblade Chronicles: Definitive Edition – Nintendo Switch 2 Edition* 2.0.0, developed by **Danekon**. The launcher builds the game on your PC from your own decrypted NUP and runs it with Vulkan.

## Download and play

1. Get the Windows x64 ZIP from [Releases](https://github.com/danekon1/monado-next/releases) and extract it.
2. Open **Monado Next.exe**. First-run setup asks for your decrypted Switch 2 Edition 2.0.0 NUP and an installation folder. Use an empty folder on a drive with at least 42 GiB free. The launcher uses built-in Windows PowerShell and requires .NET Framework 4.8 and a Vulkan-capable graphics driver.
3. Select **Validate and build**. Setup checks your file, downloads the pinned tools, and compiles the game locally. RTX users can opt into NVIDIA DLSS Super Resolution.
4. Select **Play game**. Press **F1** for in-game settings.

If you already built v0.1.0, open the new launcher with your existing installation folder to retain your game data, settings, and saves.

## Features and current limits

**Graphics** and **F1 → Graphics** share Low, Medium, High and Ultra presets. Under **Frame rate**, choose **60 FPS** or **120 FPS (experimental)**. 60 FPS is the default. The experimental mode targets up to 120 FPS, and menu, combat and cutscene timing still need playthrough testing. Graphics changes apply at restart. Existing builds made with an older Monado Next release need **Build game** with this release to add the timing hook.

Advanced graphics includes the game's internal resolution policy, anisotropic filtering and motion blur. The target resolution requests the game's output size.

**Controls** offers Nintendo Switch, Xbox, PlayStation and keyboard prompts in the game's shared artwork. Automatic updates the F1 guide as you switch devices and uses the last device for in-game artwork on the next launch. The replacement files are generated from your own copy.

**F1 → Cheats** includes High jump on builds made with this launcher. It starts off and can be toggled during play. **Mods & cheats** imports loose base-game RomFS replacements and build-matched Atmosphère codes into a profile. Start with that profile to toggle supported runtime codes in F1. Use **Play vanilla** to bypass profile content. **Saves** can back up the save tree and restore a snapshot while keeping the previous save.

**Diagnostics** reads frame times from the Vulkan renderer. [Frame-rate development](docs/FRAME-RATE.md)

Monado Next is in early development. The local build reached the opening battle. Full progression, save and reload, wider hardware coverage, and 120 FPS timing still need playthrough testing. The package includes a RecompLauncher manifest. A separate Monado Next entry in the RecompLauncher client still needs verification.

## Development

- [Development progress](DEVELOPMENT.md) records the latest local build and verification.
- [Foundation review](docs/FOUNDATIONS.md) documents the source, target build and dependency licences.
- [Roadmap](ROADMAP.md) defines the acceptance checks for each milestone.
- [Changelog](CHANGELOG.md) tracks Monado Next changes.
- [Release workflow](docs/RELEASING.md) documents version bumps, runtime source and draft uploads.

The project builds on [Duck912's xcde-ns2-recomp](https://github.com/Duck912/xcde-ns2-recomp) and the n2den NVN-HLE runtime. The pinned v0.1.0 baseline bundle provides Python and Zstandard. Run a read-only preflight from the root of this repository after staging the bundle under `.local/xcde-baseline`.

```powershell
$bundle = (Resolve-Path -LiteralPath '.local/xcde-baseline').Path
$dump = 'D:\Path to your dump\XCDE.nup'
& "$bundle/tools/python/python.exe" tools/check_nup.py $dump
```

The preflight checks the table of contents and selected payload hashes, the retail build ID, the original game RomFS structure, and upgrade version. The validated package order is required by the upstream NUP setup path. Full RomFS validation is outside the preflight.

Monado Next is distributed under [GPL-3.0-or-later](LICENSE). Extracted game data, saves, generated game code, translated shaders and locally linked game binaries stay on the player's PC. Monado Next is an independent fan project.
