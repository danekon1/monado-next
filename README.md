<p align="center">
  <img src="docs/monado-next-logo.png" width="112" alt="Monado Next emblem">
</p>

<h1 align="center">
  <img src="docs/monado-next-wordmark.png" width="540" alt="Monado Next">
</h1>

Monado Next is an unofficial Windows PC launcher and recompiler for *Xenoblade Chronicles: Definitive Edition – Nintendo Switch 2 Edition* 2.0.0. Developed by **Danekon**, it turns your own decrypted game dump (`.nup`) into a game you can run on Windows.

**[Download the latest Windows release](https://github.com/danekon1/monado-next/releases/latest)**

[Try the v0.1.6 public preview](https://github.com/danekon1/monado-next/releases/tag/v0.1.6) for Geometry compatibility and experimental frame generation.

## What you can do now

- **Set up from one screen.** Choose your game dump and an install folder. The launcher checks the file, downloads the tools it needs, and builds the game on your PC.
- **Tune the graphics.** Pick a Low, Medium, High, or Ultra preset in the launcher or the in-game **F1** menu. Adjust resolution, texture filtering, and motion blur individually, and enable DLSS Super Resolution on supported NVIDIA RTX cards. Graphics changes apply when you restart the game.
- **Reduce frame drops.** The Vulkan renderer prepares known shaders at startup and cuts buffer copies in grass-heavy scenes. The game targets 60 FPS, and **Reduced effects** can help in demanding scenes.
- **Recover stretched or missing models.** Try **Graphics → Advanced graphics → Geometry compatibility** and restart. It uses more graphics memory, so it starts off.
- **Try 2× frame generation.** Enable **AMD FSR 3.1 2× (Experimental)** under **Graphics → Frame generation** and restart. A display set to 120 Hz or higher can show an extra frame between rendered frames. It works best when the game already runs near 60 FPS.
- **Update in the launcher.** The standalone launcher checks GitHub on startup and shows **Update to [version]** when a new release is available. Confirm to download, verify, and restart into the update.
- **See familiar button prompts.** Pick Nintendo Switch, Xbox, PlayStation, or keyboard icons. The F1 guide follows your input during play, and shared in-game prompts update at the next launch.
- **Try mods and cheats.** Import compatible mods and cheats, or open **F1 → Cheats** for built-in combat, progression, loot, and exploration options. Use **Mods & cheats → Rebuild game** to make the newest built-in cheats available in an existing installation.
- **Back up saves and check performance.** Create or restore a save snapshot, and use **Diagnostics** to see how smoothly the game is rendering.

## Download and play

1. Extract the Windows x64 ZIP and open **Monado Next.exe**.
2. Choose your own decrypted Switch 2 Edition 2.0.0 NUP and an empty install folder on a drive with at least **42 GiB** free.
3. Select **Validate and build**. The launcher shows the current step, percentage, and estimated time remaining once it has enough progress to estimate.
4. After the **Ready to play** prompt, select **Play game**. In-game settings are under **F1**.

You'll need .NET Framework 4.8 and a Vulkan-capable graphics driver. If you already built the game with an earlier Monado Next release, select the same installation folder. The launcher updates the runtime on the next play and keeps your game data, settings, and saves.

Download v0.1.5 manually if you're coming from an older release. After that, keep opening **Monado Next.exe** from the folder you extracted. It opens the installed update automatically.

## What’s next

The local build has reached the opening battle. The next milestones focus on making it easier to install, play, and troubleshoot across more PCs.

- **Playthrough and save verification.** Test the main story and *Future Connected*, including quitting, reloading, and restoring saves.
- **Higher native frame rates.** Work toward native 120 FPS, higher caps, and an uncapped mode while preserving game speed, animation timing, and audio sync.
- **More hardware testing.** Improve prompt switching and test more physical controllers and AMD, Intel, and NVIDIA graphics hardware.
- **Easier troubleshooting.** Add a graphics reset option for the next launch and a shareable diagnostic report.
- **RecompLauncher catalogue support.** The ZIP already includes setup, launch, and settings integration. The next step is verifying a clean install and update through the client as a separate Monado Next entry.

## Development

- [Development progress](DEVELOPMENT.md) records the latest local build and verification.
- [Foundation review](docs/FOUNDATIONS.md) documents the source, target build and dependency licences.
- [Roadmap](ROADMAP.md) defines the acceptance checks for each milestone.
- [Frame-rate development](docs/FRAME-RATE.md) tracks measurements and timing checks.
- [Changelog](CHANGELOG.md) tracks Monado Next changes.
- [Release workflow](docs/RELEASING.md) documents version bumps, runtime source and draft uploads.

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

## Thanks and credits

- **Duck912 and contributors** for the *Xenoblade Chronicles: Definitive Edition – Switch 2 Edition* Windows recompilation and setup engine that Monado Next builds on. [XCDE Switch 2 recompilation](https://github.com/Duck912/xcde-ns2-recomp)
- **Monado Reborn contributors** for documenting the Switch reward routines, and **Gamerjin** for researching the original game's party gauge. [Monado Reborn reward research](https://github.com/Ivanprestef2/Monado-Reborn/blob/main/runtime/hle/cheats_rewards.c) · [Switch cheat research](https://gbatemp.net/threads/cheat-codes-ams-and-sx-os-add-and-request.520293/post-10894604)
- **weile10000 and the XC2 Switch 2 recompilation team** for the Windows and Vulkan foundation behind Duck912’s port. Thanks also to **Goldoire and the fefw-recomp contributors** for the runtime inherited through the XC2 project. [XC2 Switch 2 recompilation](https://github.com/weile10000/xc2-ns2-recomp) · [fefw-recomp runtime history](https://github.com/Duck912/xcde-ns2-recomp/blob/27403b72675140b34f3cfb677200f8852ee01529/third_party/fefw-recomp/UPSTREAM.md)
- **drakolordx7 and nxrecomp contributors** for the tool that translates the game code for the Windows build, and **the n2den contributors** for the Vulkan renderer. [nxrecomp](https://github.com/drakolordx7/nxrecomp) · [n2den renderer source release](https://github.com/Duck912/xcde-ns2-recomp/releases/tag/v0.1.0)
- **a55uka** for publishing the NUP format specification used by the launcher’s game-file checks, and **seedds and nxnative contributors** for Switch 2 research and audio work carried into the upstream runtime. [NUP v1 specification](https://github.com/a55uka/nup/blob/a4840f06c94ddeb414eea5b33c9704ffe995f11c/SPEC.md) · [nxnative](https://github.com/seedds/nxnative)
- **vinitaison and Ivanprestef2** for Monado and Monado-Reborn, which were reference projects for launcher integration and save handling. [Monado](https://github.com/vinitaison/Monado) · [Monado-Reborn](https://github.com/Ivanprestef2/Monado-Reborn)
- **elripalda and the RecompLauncher contributors** for the manifest format and developer guide used to connect setup, settings, and play. [RecompLauncher developer guide](https://github.com/elripalda/RecompLauncher/blob/main/docs/DEVELOPERS.md)
- **IvanBarbosaFilho and the Yakuza Kenzan Recomp team** for the animated launcher presentation that inspired the new Play page. [Yakuza Kenzan Recomp](https://github.com/IvanBarbosaFilho/Yakuza-Kenzan-Recomp)
- **Monolith Soft and Nintendo** for the original game, and everyone who tested early builds and reported issues.

The release ZIP carries third-party notices for its runtime. See the upstream notices and project notes for the libraries, tools, and other references behind the build. [Upstream third-party notices](https://github.com/Duck912/xcde-ns2-recomp/blob/27403b72675140b34f3cfb677200f8852ee01529/THIRD_PARTY_NOTICES.md) · [Foundation review](docs/FOUNDATIONS.md) · [Runtime source and build guide](docs/RELEASING.md#rebuild-the-runtime)
