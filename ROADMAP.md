# Monado Next release status

Monado Next builds Xenoblade Chronicles: Definitive Edition – Nintendo Switch 2 Edition 2.0.0 locally from a matching decrypted NUP. The public Windows launcher includes first-run setup, an updater, save snapshots, graphics and input settings, mods, and cheats.

| Area | Verified coverage |
| --- | --- |
| Installation | Clean Windows x64 build, launcher startup, and game boot with the published assets. |
| Gameplay | New Game through the opening battle, plus loading and rendering a late-game test save in Corridor of Silence. |
| Graphics | Vulkan, DLSS Super Resolution, Reduced effects and automatic geometry protection on an RTX 5080. |
| Presentation | DLSS 2×, 3× and 4× output counts on an RTX 5080, pre-HUD scene capture and FSR 3.1 2× with Basic scaling. The display ran at 180 Hz. See the [measured frame rates](docs/FRAME-RATE.md#v017-gameplay-checks). |
| Launcher integration | Local managed setup and launch passed. The RecompLauncher manifest passed schema validation. |

The published test coverage is limited to the sampled scenes and hardware. See [development progress](DEVELOPMENT.md) and the [changelog](CHANGELOG.md) for details.
