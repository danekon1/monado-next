# Native frame-rate development

Target build `BB7B2F62784F5FAA1282AA5F5C61EF168763DCD7` is the Switch 2 Edition. v0.1.3 uses the standard 60 FPS target and removes the frame-rate selector. Configuration files from earlier versions can still contain the experimental `[nvnhle] frame_rate = 120` value. They use standard pacing with the updated runtime.

## Opening battle performance

An RTX 5080 trace found the GPU busy for more than 99% of the slowest battle sample. A separate warm-cache run without GPU timestamp profiling confirmed the slowdown. The game reconstructs the scene to 1080p with DLSS, then runs another compute network to produce a 4K image. The launcher requested 1440p in these runs. The game still rendered its own 4K output surface.

Monado Next v0.1.4 keeps the game's first DLSS pass when NVIDIA DLSS is selected. For the verified XC:DE shader and its 1080p-to-4K layout, the renderer uses the existing FSR1 scaling path for the second pass. Reduced effects also uses a lower-resolution shadow mask, turns off screen-space reflections, reuses staged geometry across more passes, and merges redundant Vulkan barriers.

| Warm-cache opening-battle sample | Mean FPS | 99th percentile frame time |
| --- | ---: | ---: |
| v0.1.3 with DLSS and Full resolution request | 43.3 | 27.6 ms |
| v0.1.4 renderer with the same graphics settings | 53.6 | 21.6 ms |
| v0.1.4 renderer with Reduced effects, dynamic resolution and motion blur off | 59.4 | 19.3 ms |
| v0.1.4 launcher after moving both renderer options before startup | 59.4 | 19.3 ms |

These are 38-second samples on the same PC, using the game's opening battle at 1440p with a warm cache. The optimized sample includes player-controlled camera motion and had no frames over 25 ms in this window. The launcher passes the geometry and barrier options to the renderer before its DLL loads. Busy areas later in the game still need playthrough coverage.

## New Game loading regression

The original experiment hit the same guest access violation during New Game loading with both stock and forced internal resolution. Testing the game wait hook and the faster display independently passed that transition at 60 FPS or below. A follow-up test changed Xenoblade's display-period virtual at `main+0x98ba00`, giving the limiter a 120 FPS target and using recent present timings for other callers. The title screen reached about 100 FPS, and loading still faulted in the same guest routine. The 120 FPS mode remains under investigation.

One caller of that virtual at `main+0x979120` uses the display period to express an elapsed duration as a frame-budget percentage. The game limiter reads the period separately. The loading fault at `main+0x6902c0` is a read through an invalid pointer while processing indexed spatial data. The trace does not establish how that pointer became invalid. Future probes should keep the frame-budget consumer stable and trace the object's creation and lifetime through the loading transition. A 120 FPS frame also has only 8.33 ms available, compared with the warm battle sample's 19.3 ms at the 99th percentile.

A separate local probe left the game's limiter alone through New Game and shortened its wait 80 seconds after the first present. The renderer's queue accepted 120 Hz from startup, and the host clocks kept their normal rate. The opening battle continued after the switch. Between 82 and 103 seconds it averaged 62.8 FPS, with a 20.5 ms 99th-percentile frame time and about 8.1 ms per frame spent recording renderer work. This run also tested a lower internal resolution ceiling and disabled ambient occlusion. The same experiment averaged 57.8 FPS before the switch, below the 59.3 FPS from the standard Reduced effects build in the matching 65–79 second window. The release settings use the tested standard configuration. Later scene loads and game-speed checks need more coverage.

Uniform-buffer mirroring produced the same 59.4 FPS as the standard Reduced effects build. The Vulkan log confirmed that the embedded memory interface lacks the write tracking the mirror requires, so the renderer kept the buffers in guest memory.

## Periodic stalls

The 60 FPS playtest had a 51.6 ms frame around the first minute. A longer pacing probe recorded a 54.3 ms frame at the same point and five further 42–64 ms frames spaced about 60.5 seconds apart. The renderer logged a Windows process memory scan of about 100,000 allocations at each of those points. No shader compilation was recorded on those frames.

Repeating the opening battle with the memory scan disabled lowered the worst frame from 54.3 ms to 24.3 ms between 55 and 65 seconds. The run ended after 78 seconds. The built-in runtime now disables the periodic scan by default. Set `EDEN_MEMORY_CENSUS_SEC=60` before launch to restore it when diagnosing memory growth.

Scaling the renderer's targets to 75% in a separate probe averaged 64.2 FPS after the late limiter change in the 82–103 second window. It averaged 55.2 FPS in the 65–79 second window, below the standard render-target run's 59.7 FPS. The playtest keeps the standard render targets and timing.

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
