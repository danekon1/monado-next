# Changelog

## v0.1.7

- Add NVIDIA DLSS Frame Generation at 2×, 3× and 4× on supported GPUs. AMD FSR 3.1 offers 2×, including with Basic scaling. The game keeps its 60 FPS target.
- Capture the scene before the HUD for both generators. Pause interpolation when the matching image is missing, F1 is open or video memory runs low.
- Automatically protect against stretched geometry when the active GPU has enough video memory. Remove the manual switch from the launcher, F1 and RecompLauncher.
- Correct unwanted sharpening in Basic scaling, speed up the final resize after automatic DLSS and skip unnecessary texture cache sorting.
- Keep Save changes visible while scrolling and prompt before leaving unsaved changes. Show guidance for incompatible graphics options and include frame generation in diagnostic reports.

See [setup and hardware requirements](docs/releases/v0.1.7.md) and [gameplay measurements](docs/FRAME-RATE.md#v017-gameplay-checks).

## v0.1.6

- Update NVN-HLE to 0.5.1 for the upstream read-only terrain image fix, reduced grass-pass buffer copies, and pipeline preparation improvements.
- Keep the faster final upscale when NVIDIA DLSS Super Resolution is selected, using the new renderer's supported FSR 1 path after DLSS.
- Add an opt-in geometry compatibility mode for stretched or missing models. It uses more VRAM and cleared the reproduced Corridor of Silence corruption on the RTX 5080 test PC.
- Add opt-in experimental AMD FSR 3.1 2× frame generation for displays set to 120 Hz or higher. The game uses its usual 60 FPS timing.
- Include configured graphics options and separate rendered and generated frame measurements in diagnostic reports.

## v0.1.5

- Reuse read-only GPU buffers across rendering passes and batch updates to reduce repeated uploads in demanding scenes.
- Keep the game's standard 60 FPS target and normal display presentation. Higher game frame rates remain in development.
- Add a large animated Play-page banner with the full game title above the Monado Next wordmark, an original blade, and orbiting lights. It follows the Windows animation preference.
- Check for new stable GitHub releases automatically when the standalone launcher opens and show an update button when a newer version is available.
- Download and verify updates after confirmation, then restart into the new version. Reuse the existing game installation, settings, saves, and cached setup tools.

## v0.1.4

- Keep NVIDIA DLSS for scene reconstruction and use a faster final upscale for the Switch 2 Edition's 1080p-to-4K network pass.
- Add an optional **Reduced effects** setting in the launcher, F1 and the RecompLauncher graphics menu. It uses a lighter shadow mask, disables screen-space reflections, and cuts redundant Vulkan work.
- Feed NVN-HLE frame updates into the freeze watchdog so normal rendering no longer triggers a missing-frame report.
- Redraw in-game PlayStation, Xbox, and keyboard/mouse prompts with colored symbols and distinct stick, trigger, key, and mouse artwork.
- Disable the renderer's periodic Windows memory scan during normal play to address the hitch it caused about once a minute.
- Group the built-in cheats under **F1 → Cheats**. Options include party damage immunity, increased party attack damage, full party gauge, max gold, no fall damage, adjustable jump height, and multipliers for battle EXP, AP, SP, party Affinity EXP, material drop odds and higher-tier treasure chest odds.

## v0.1.3

- Restored standard 60 FPS pacing and removed the frame-rate selector after reproducing a New Game loading crash with experimental 120 FPS. Existing settings also run at 60 FPS.
- Updates the bundled runtime when launching a verified existing Monado Next build.

## v0.1.2

- Added a setup progress bar, percent complete, an estimated time remaining, and the current stage below **Validate and build**.
- Added a **Ready to play** prompt after a successful installation.

## v0.1.1

- Fixed NUP validation, build, and play on Windows desktops where `pwsh.exe` is absent from PATH. The launcher uses built-in Windows PowerShell.
- Added a guided first-run setup with a suggested installation folder and a single **Validate and build** action. NVIDIA DLSS is opt-in for new installations.

## v0.1.0

- Established the local Monado Next development repository and pinned the initial Windows baseline.
- Added read-only NUP compatibility checks for the retail 2.0.0 Switch 2 program, original RomFS and upgrade pack.
- Added synthetic coverage for raw and compressed modules, reordered packages, the wrong executable build, and corrupted data.
- Built the retail 2.0.0 program into a native Windows x64 executable from the local NUP and verified the title screen and the New Game transition.
- Enabled the baseline's optional DLSS Super Resolution path on the RTX 5080. The renderer confirmed DLSS was active, and Danekon confirmed the texture flicker was gone.
- Added a native Windows launcher with original artwork and Danekon credit, NUP setup, persistent graphics and input controls, RomFS profiles, save snapshots, shader cache archiving and renderer diagnostics.
- Reworked Graphics around plain-language choices with help that follows the selected option. Moved refresh, resizing and DLSS models into Advanced graphics.
- Added a local Windows ZIP build and a RecompLauncher manifest.
- Restyled the launcher and F1 settings in charcoal, red and blue. Added shared Low, Medium, High and Ultra presets and a live keyboard and controller guide in F1.
- Added in-game controller and keyboard artwork overrides for the base game and Switch 2 upgrade.
- Added shared internal resolution, anisotropic filtering and motion blur controls.
- Added F1 toggles for supported, build-matched runtime cheats imported into a launcher profile.
- Added a built-in High jump option using a build-checked native game hook.
- Added shared graphics and prompt settings to the RecompLauncher manifest.
- Added 60 FPS and opt-in 120 FPS (experimental) to the launcher, F1 and RecompLauncher settings.
