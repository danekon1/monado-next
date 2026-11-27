# Changelog

## Unreleased · 2026-11-27

- Established the local Monado Next development repository and pinned the initial Windows baseline.
- Added read-only NUP compatibility checks for the retail 2.0.0 Switch 2 program, original RomFS and upgrade pack.
- Added synthetic coverage for raw and compressed modules, reordered packages, the wrong executable build, and corrupted data.
- Built the retail 2.0.0 program into a native Windows x64 executable from the local NUP and verified the title screen and the New Game transition.
- Enabled the baseline's optional DLSS Super Resolution path on the RTX 5080. The renderer confirmed DLSS was active, and Danekon confirmed the texture flicker was gone.
