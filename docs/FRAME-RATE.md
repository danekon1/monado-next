# Native frame-rate development

Target build `BB7B2F62784F5FAA1282AA5F5C61EF168763DCD7` is the Switch 2 Edition. v0.1.3 uses the standard 60 FPS target and removes the frame-rate selector. Configuration files from earlier versions can still contain the experimental `[nvnhle] frame_rate = 120` value. They use standard pacing with the updated runtime.

## New Game loading regression

The original experiment hit the same guest access violation during New Game loading with both stock and forced internal resolution. Testing the game wait hook and the faster display independently passed that transition at 60 FPS or below. A follow-up test changed Xenoblade's display-period virtual at `main+0x98ba00`, giving the limiter a 120 FPS target and using recent present timings for other callers. The title screen reached about 100 FPS, and loading still faulted in the same guest routine. The 120 FPS mode remains under investigation.

## Baseline Windows probe

On the separate clean QA install, I requested 120 through both of the existing host environment settings, `NXRT_XC2_FPS` and `NXRT_NVN_PRESENT_INTERVAL_HZ`. The title screen averaged 16.780 ms over a warm sample of 600 presents, around 59.6 FPS. The boot log confirmed the Switch 2 Edition bypasses Xenoblade Chronicles 2's main-module hooks, including that title's timing hook. NVN-HLE uses its own display pacing. The original launch configuration was restored immediately after creating the test process.

The Switch 1 Monado port's 2.0.0 timing work is a reference for separating simulation time from presentation. The user's NUP contains the exact Switch 1 build expected by that port alongside the different Switch 2 program. A binary comparison found no unique matching eight-instruction windows in the sampled limiter, scene clock, cloud update, cutscene camera and track routines after masking basic PC-relative addresses. The Switch 1 limiter's exact 0.997 float literal was also absent at aligned offsets in the Switch 2 module. Trace and map the Switch 2 timing paths before porting changes. [Monado-Reborn timing source](https://github.com/Ivanprestef2/Monado-Reborn/blob/a5265d4adc4afc4d93899eb457a11d2710a018fc/runtime/hle/framepace.c)

Fortune's Weave changes its in-game gameplay target and display rate together, measures elapsed time when frames miss the target, and leaves menus at 60 FPS. The Xenoblade test above used its own display-period virtual to apply the same separation between presentation and game timing. [Fortune's Weave timing source](https://github.com/Dittobyte/fefw-recomp/blob/master/runtime/games/fefw/fefw_play.cpp)

Baseline probe files are under `D:\Monado Next Work\monado-clean-setup`. The host log is `work/logs/monado-next-20261127-112316-669.log`. The Vulkan log recorded the 600-present sample at 22.106 s.

## NVN-HLE and game-thread timing

The diagnostic runtime shortens the virtual display period from 16.67 ms to 8.33 ms for program `0x0400FF500E34A001`. Both settings ran on an RTX 5080 at a 1280 × 720 window size with DLSS Super Resolution and immediate presentation. Timing came from actual NVN presents because the upstream overlay's frame counter misses this renderer path.

| Requested rate | Warm frame times | Measured rate | Time spent in the NVN present limiter |
| --- | --- | --- | --- |
| 60 Hz | 16.679 and 16.695 ms | 59.9–60.0 FPS | 9.728 and 13.356 ms per frame |
| 120 Hz | 16.677 and 16.680 ms | 60.0 FPS | Under 1 µs per frame in both samples |

In a matching nine-second trace window, the presenting thread's median condition-variable wait rose from 1.21 ms to 14.62 ms when the renderer wait was removed. The presenting thread waits at `main+0x7c033c` through `main+0x9b6144`. The same event is signaled on the main thread through `nn::os::SignalEvent`. The main thread's scheduling path leads to `main+0x979680`, where the executable constructs the 0.997 frame limiter factor in a register.

### Game limiter probe

The opt-in inline hook at `main+0x97970c` halves that factor after checking its original register value. The host and guest clocks keep their original rates. The local relift verified the exact main NSO build ID before emitting the inline site. The hook applies only when both `MONADO_NEXT_PACING_PROBE=120` and `MONADO_NEXT_GAME_PACING_PROBE=1` are set.

With both probes active, three warm title-screen samples averaged 10.250, 10.283 and 10.264 ms, about 97 FPS. The renderer logged 600 new DLSS Super Resolution evaluations per 600 presents, with frame generation disabled. Earlier in boot, 256 evaluations took 2.202 seconds, about 116 per second. An equal nine-second window contained 270 main-thread fiber switches at both settings. That is evidence for this scheduling cadence. Visual and gameplay timing still require direct checks in menus, movement, combat and cutscenes.

A repeat with room for two in-flight presents produced warm samples of 9.847–10.175 ms, about 98–102 FPS. It did not sustain 120 FPS. The queue-depth override was limited to that run.

The source patch is pinned to `xcde-ns2-recomp` commit `27403b72675140b34f3cfb677200f8852ee01529`. Local replays used the release's NVN-HLE library and rebuilt only the Windows `xc2_rt` target under `xc2/release`. The resulting x64 DLL matched the stock runtime's 17 named exports. The diagnostic build omits optional movie decoders and the legacy renderer's ASTC transcoder. Use it for timing investigation in a separate installation. [Diagnostic source patch](../patches/nvnhle-pacing-probe.patch)

Apply the patch with `git apply` in the pinned upstream checkout. Configure the CMake target with `NXRT_N2DEN_DIST` pointing to the release library and headers and `NXRT_RECOMP_INCLUDE` to nxrecomp's `recomp/include`. For an NVN-only probe without the legacy ASTC dependency, configure `NXRT_ASTC2BC7=OFF`. To enable the game limiter probe, verify the main NSO build ID, relift it with `xcde/sites/sites-main.txt`, and relink the local game executable. Start a separate QA copy with `tools/Start-Baseline.ps1 -Vanilla` and these environment options.

| Environment option | Values and use |
| --- | --- |
| `MONADO_NEXT_PACING_PROBE` | `60` or `120` to request a virtual display rate |
| `MONADO_NEXT_GAME_PACING_PROBE` | `1` to shorten the game limiter at a 120 Hz request in a relifted build |
| `NXRT_PROF_TRACE` | Absolute path for the runtime's timing trace |
| `NXRT_DIAG_WAIT_SITES` | `1` to collect wait-site timings |
| `NXRT_DIAG_WAIT_SITES_THREAD` | The presenting thread's name, `guest-83` in these runs |
| `NXRT_DIAG_WAIT_SITES_WAKES` | `1` to sample signals for the selected thread's wait keys |

Local evidence is under `D:\Monado Next Work\monado-pacing-evidence`. Use `60-renderer.log` and `120-target-renderer.log` for the table and `60-trace.tsv` and `120-trace.tsv` for the scheduling comparison. The run with the game limiter hook is recorded in the `120-limiter-final` logs and trace. The two-deep queue run is under `120-limiter-depth2`.

## Acceptance for a selectable 120 FPS mode

1. Locate and verify the Switch 2 build's frame limiter, simulation timestep, and scene-specific timing paths. Attach any change to the exact build and validate the original instructions or state before modifying it.
2. Measure native presents at 60 and 120 on the same resolution, timing route, GPU, and driver. Record frame generation state and verify new frames are actually generated by the game.
3. Compare menu transitions, movement distance, combat cooldowns and effects, camera motion, and in-engine cinematic beats against wall time. Aim for 1% agreement after allowing for one original update step. Check pre-rendered movie timestamps and audio synchronisation.
4. Check a busy area and missed frame deadlines. Preserve game speed when a system cannot reach its selected FPS.
