# Monado Next roadmap

Milestones 1–4 are complete for the local Switch 2 Edition 2.0.0 build. The local launcher and clean game rebuild are complete. Runtime and gameplay qualifications are tracked below and in [development progress](DEVELOPMENT.md).

| Milestone | Status | Acceptance |
| --- | --- | --- |
| 1. Research the foundations | Complete | Pin the target and review the exact-title port, related work and licence obligations. |
| 2. Establish the local project | Complete | Maintain a Git history, build notes and a read-only NUP compatibility check. |
| 3. Analyse the game build | Complete | Identify the retail Switch 2 executable, original RomFS and upgrade content in the supplied package. |
| 4. Native Windows boot | Complete | Recompile and link from the local NUP, run the Windows x64 executable, and record whether it reaches the game's entry point and renders. |
| 5. Title and initial gameplay | Partial | Title and New Game verified. Record player-controlled movement and Sword Valley combat from a fresh save. |
| 6. Core runtime | Partial | Verify in-game audio, cutscenes and save/reload. Qualify DualSense, DualShock 4, Xbox, Steam Input and keyboard/mouse mappings, device prompts, motion and rumble on real hardware. |
| 7. Full progression | Open | Test story through credits and Future Connected, side quests, loading between areas, upgrades and save compatibility. |
| 8. Performance | Partial | v0.1.3 targets 60 FPS. To bring back 120 FPS, verify scene loading, gameplay speed, menu animations, cutscenes, and audio sync, including when the PC misses the target. Then explore higher caps and an uncapped mode with the same checks. [Frame-rate checks](docs/FRAME-RATE.md) |
| 9. Graphics | Partial | Window mode and DLSS Super Resolution checked locally. Qualify output and internal resolution, HDR, ultrawide, FSR 3+, XeSS, frame generation and Reflex across supported GPUs. |
| 10. Launcher and extensions | Partial | Local Windows UI, setup, graphics, inputs, save snapshots, diagnostics and loose RomFS profiles implemented. Qualify individual runtime cheats and broader mod formats. |
| 11. Test breadth | Partial | Clean rebuild verified on RTX 5080. Run long-play checks across NVIDIA, AMD and Intel hardware, multiple controllers and display modes. |
| 12. Release preparation | Partial | Local Windows archive and schema-validated RecompLauncher manifest. Verify managed setup in RecompLauncher, licence notices, install docs and contribution guidance before public release approval. |
