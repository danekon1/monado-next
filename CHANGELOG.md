# Changelog

## Unreleased · 2026-11-27

- Established the local Monado Next development repository and pinned the initial Windows baseline.
- Added read-only NUP compatibility checks for the retail 2.0.0 Switch 2 program, original RomFS and upgrade pack.
- Added synthetic coverage for raw and compressed modules, reordered packages, the wrong executable build, and corrupted data.
- Built the retail 2.0.0 program into a native Windows x64 executable from the local NUP and verified the title screen and the New Game transition.
- Enabled the baseline's optional DLSS Super Resolution path on the RTX 5080. The renderer confirmed DLSS was active, and Danekon confirmed the texture flicker was gone.
- Added a native Windows launcher with original artwork and Danekon credit, NUP setup, persistent graphics and input controls, RomFS profiles, save snapshots, shader cache archiving and renderer diagnostics.
- Reworked Graphics around plain-language choices with help that follows the selected option. Moved refresh, resizing and DLSS models into Advanced graphics.
- Added a local Windows ZIP build and a RecompLauncher manifest.
- Restyled the launcher and F1 settings in charcoal, red and blue. Added shared Low, Medium, High and Ultra presets and a live keyboard and controller guide in F1.
