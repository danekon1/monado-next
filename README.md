<p align="center">
  <img src="docs/monado-next-logo.png" width="112" alt="Monado Next emblem">
</p>

<h1 align="center">
  <img src="docs/monado-next-wordmark.png" width="540" alt="Monado Next">
</h1>

Monado Next is an unofficial Windows PC launcher and recompiler for *Xenoblade Chronicles: Definitive Edition – Nintendo Switch 2 Edition* 2.0.0. Developed by **Danekon**, it turns your own decrypted game dump (`.nup`) into a game you can run on Windows.

**[Download the latest Windows release](https://github.com/danekon1/monado-next/releases/latest)**

## What you can do now

- **Set up from one screen.** Choose your game dump and an install folder. The launcher checks the file, downloads the tools it needs, and builds the game on your PC.
- **Tune the graphics.** Pick a Low, Medium, High, or Ultra preset in the launcher or the in-game **F1** menu. Adjust resolution, texture filtering, and motion blur individually, and enable DLSS Super Resolution on supported NVIDIA RTX cards. Graphics changes apply when you restart the game.
- **Choose your frame rate.** Target **60 FPS** by default or try **120 FPS (experimental)**.
- **See familiar button prompts.** Pick Nintendo Switch, Xbox, PlayStation, or keyboard icons. The F1 guide follows your input during play, and shared in-game prompts update at the next launch.
- **Try mods and cheats.** Create profiles, import supported game-file mods and compatible cheats, or try the built-in **High jump** toggle. Use **Play without mods** to skip your mod profile.
- **Back up saves and check performance.** Create or restore a save snapshot, and use **Diagnostics** to see how smoothly the game is rendering.

## Download and play

1. Extract the Windows x64 ZIP and open **Monado Next.exe**.
2. Choose your own decrypted Switch 2 Edition 2.0.0 NUP and an empty install folder on a drive with at least **42 GiB** free.
3. Select **Validate and build**. The launcher shows the current step, percentage, and estimated time remaining once it has enough progress to estimate.
4. After the **Ready to play** prompt, select **Play game**. In-game settings are under **F1**.

You'll need .NET Framework 4.8 and a Vulkan-capable graphics driver. If you already built the game with an earlier release, keep using the same installation folder to retain your game data, settings, and saves.

## What’s next

The local build has reached the opening battle. The next milestones focus on making it easier to install, play, and troubleshoot across more PCs.

- **Playthrough and save verification.** Test the main story and *Future Connected*, including quitting, reloading, and restoring saves.
- **Smoother PC play.** Check animation, combat, and cutscene timing at 120 FPS, improve prompt switching, and test more physical controllers and AMD, Intel, and NVIDIA graphics hardware.
- **Easier troubleshooting.** Add a graphics reset option for the next launch and a shareable diagnostic report.
- **RecompLauncher catalogue support.** The ZIP already includes setup, launch, and settings integration. The next step is verifying a clean install and update through the client as a separate Monado Next entry.

## Development

- [Development progress](DEVELOPMENT.md) records the latest local build and verification.
- [Foundation review](docs/FOUNDATIONS.md) documents the source, target build and dependency licences.
- [Roadmap](ROADMAP.md) defines the acceptance checks for each milestone.
- [Frame-rate development](docs/FRAME-RATE.md) tracks measurements and timing checks.
- [Changelog](CHANGELOG.md) tracks Monado Next changes.
- [Release workflow](docs/RELEASING.md) documents version bumps, runtime source and draft uploads.

The project builds on Duck912's Windows recompilation and the n2den NVN-HLE runtime. [Upstream source](https://github.com/Duck912/xcde-ns2-recomp)

<details>
<summary>Run a standalone NUP check</summary>

The pinned v0.1.0 baseline bundle provides Python and Zstandard. Run this read-only preflight from the repository root after staging the bundle under `.local/xcde-baseline`.

```powershell
$bundle = (Resolve-Path -LiteralPath '.local/xcde-baseline').Path
$dump = 'D:\Path to your dump\XCDE.nup'
& "$bundle/tools/python/python.exe" tools/check_nup.py $dump
```

The preflight checks the table of contents and selected payload hashes, the retail build ID, the original game RomFS structure, and upgrade version. The validated package order is required by the upstream NUP setup path. Full RomFS validation is outside the preflight.

</details>

Monado Next is distributed under [GPL-3.0-or-later](LICENSE). Extracted game data, saves, generated game code, translated shaders and locally linked game binaries stay on the player's PC. Monado Next is an independent fan project.
