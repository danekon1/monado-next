# Monado Next

**Developed by Danekon**

Monado Next targets *Xenoblade Chronicles: Definitive Edition – Nintendo Switch 2 Edition* 2.0.0 on Windows x64. It uses ahead-of-time ARM64 recompilation and a Vulkan runtime. Players supply their own legally obtained game data in a decrypted NUP container and build game-derived files locally.

The first local build reached the game's title screen and advanced through New Game to the opening bonus notice. See the development log for the exact build and what was verified.

## Monado Next launcher

Windows x64 with .NET Framework 4.8 and PowerShell 7. Open **Monado Next.exe** and choose the installation folder under **Play → Installation**. For a new build, select your NUP and an empty folder on a drive with at least 42 GiB free. Choose **Validate** to check the build, then **Build game**. The setup fetches the pinned recompiler and runtime and builds the game on your PC. RTX users can choose the optional NVIDIA DLSS component.

**Graphics** offers Low, Medium, High and Ultra presets for output target and window resizing. **F1 → Graphics** uses the same presets and saves to the same settings. Output target and upscaling changes apply after a restart. **F1 → Controls** shows Confirm and Back for your current input when Button prompts is set to Automatic. Game artwork uses Switch icons. **Diagnostics** reads frame times from the Vulkan renderer. The default game pacing targets 60 FPS. [Frame-rate development](docs/FRAME-RATE.md)

**Mods & cheats** can load loose base-game RomFS replacements from a named profile. Use **Play vanilla** to temporarily bypass all profile content. Cheat files can be imported and version-checked while runtime activation is pending. **Saves** can back up the current save tree and restore a snapshot while keeping the previous save.

Run `./tools/Build-Launcher.ps1` to compile the launcher. Run `./tools/Package-Launcher.ps1` to make a local Windows ZIP.

## Development

- [Development progress](DEVELOPMENT.md) records the latest local build and verification.
- [Foundation review](docs/FOUNDATIONS.md) documents the source, target build and dependency licences.
- [Roadmap](ROADMAP.md) defines the acceptance checks for each milestone.
- [Changelog](CHANGELOG.md) tracks Monado Next changes.

The private development baseline is Duck912's `xcde-ns2-recomp` v0.1.0. Its portable bundle includes a Python interpreter with the Zstandard decoder. With the verified bundle unpacked into `.local/xcde-baseline`, run a read-only preflight from the root of this repository.

```powershell
$bundle = (Resolve-Path -LiteralPath '.local/xcde-baseline').Path
$dump = 'D:\Path to your dump\XCDE.nup'
& "$bundle/tools/python/python.exe" tools/check_nup.py $dump
```

The preflight checks the table of contents and selected payload hashes, the retail build ID, the original game RomFS structure, and upgrade version. The validated package order is required by the upstream NUP setup path. Full RomFS validation is outside the preflight.

Keep any extracted game data, saves, generated code, translated shaders and locally linked game binaries outside version control. Public release and distribution require Danekon's explicit approval.
