# Monado Next roadmap

Milestones 1–4 are complete for the local Switch 2 Edition 2.0.0 build. Milestone 5 has reached the New Game opening notice. The remaining checks are recorded in [development progress](DEVELOPMENT.md).

| Milestone | Acceptance |
| --- | --- |
| 1. Research the foundations | Pin the target and review the exact-title port, related work and licence obligations. |
| 2. Establish the local project | Maintain a Git history, build notes and a read-only NUP compatibility check. |
| 3. Analyse the game build | Identify the retail Switch 2 executable, original RomFS and upgrade content in the supplied package. |
| 4. Native Windows boot | Recompile and link from the local NUP, run the Windows x64 executable, and record whether it reaches the game's entry point and renders. |
| 5. Title and initial gameplay | Verify title and menus, New Game, the opening, and player-controlled movement or Sword Valley combat. |
| 6. Core runtime | Check Vulkan rendering, in-engine and video cutscenes, audio, controls and save/reload. Add DualSense, DualShock 4, Xbox and keyboard/mouse remapping, active-device prompts, dead zones, sensitivity and rumble. Evaluate Steam Input and DualSense-specific features on physical hardware. |
| 7. Full progression | Test story through credits and Future Connected, side quests, loading between areas, upgrades and save compatibility. |
| 8. Performance | Establish stable native 60 FPS at recorded settings. Test CPU/GPU frame times, work scheduling and shader compilation. Before enabling 120, 144+ or uncapped FPS, verify simulation, combat, physics, animation, cutscenes and audio timing. |
| 9. Graphics | Test adjustable and dynamic resolutions, 1080p through 4K+, render settings and window modes. Qualify HDR and ultrawide, then evaluate DLSS, FSR, XeSS, frame generation and Reflex individually across supported GPUs. |
| 10. Launcher and extensions | Build an original Monado Next UI and icon. Connect input, build, launch, graphics, saves and backups, cache, performance, updates, and diagnostics. Verify texture, gameplay and graphics mods and external cheats with profiles, compatibility checks and clean disable/revert. |
| 11. Test breadth | Run clean setup and long-play checks across NVIDIA, AMD and Intel hardware, multiple controllers and display modes. Record hardware, settings and known regressions. |
| 12. Release preparation | Verify reproducible packaging and upstream notices, installation docs, contribution guidance and RecompLauncher support. Obtain explicit approval before publishing. |
