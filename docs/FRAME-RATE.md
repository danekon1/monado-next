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

## GPU work to reduce

The released renderer's detailed opening-battle trace at the 60 FPS target measured 19.34 ms of GPU work per frame in a 515-frame sample ending at 62 seconds. Per-pass instrumentation adds overhead. Earlier frame-only measurements put the same scene around 16 ms of GPU work per frame. Native 120 FPS needs the complete frame in 8.33 ms.

The largest tagged cost was copying temporary storage-buffer snapshots, at 1.70 ms per frame across about 28 copies. One geometry pass took 0.65 ms per frame and render-target feedback copies took another 0.64 ms. These are candidates for reducing renderer work while preserving buffer visibility and draw order. Adding the three measured costs together still leaves substantial work to reach 120 FPS. The trace is in `D:\Monado Next Work\v013 frame QA\014 detailed battle pipeline\user\log\eden_log.txt`.

Reducing the ordinary snapshot limit to 256 KiB left the expensive 384,000-byte copies active. The renderer uses a separate limit when it cannot mirror a pool. Applying 256 KiB to that fallback removed those copies from the top profile tags, and the 52–62 second window went from 19.34 ms to 20.36 ms of GPU work per frame. The 99th percentile rose from 22.44 ms to 23.55 ms. The fallback lets shaders work in device-local memory, so the copy cost alone is a poor guide to whether the fallback pays off. Keep the released limits.

A half-resolution target probe used the same late limiter change as the 75% trial. Between 82 and 103 seconds it averaged 58.37 FPS with a 19.76 ms 99th percentile. The comparable standard-target probe averaged 61.87 FPS, and the 75% probe averaged 64.24 FPS. The half-resolution probe's first DLSS output was 960 × 540, but the renderer still logged an FSR1 upscale to a 3840 × 2160 twin. This changed the resource path as well as the dimensions. The next useful comparison isolates the final full-size surface and its associated work while keeping the temporal input and scene timing constant.

With standard render targets and FSR1 selected, the same late pacing experiment averaged 55.47 FPS with a 22.18 ms 99th percentile. The DLSS route remains the faster choice in this sample. Evidence for both tests is under the local QA directories `014 render target 50 percent` and `014 late FSR1 QA`.

### Isolating post-processing and GPU buffer work

The v0.1.5 research build tested writing the final scene upscale at 2880 × 1620 while leaving the guest's 4K image descriptors alone. Scaling scene buffers as well as output averaged 59.32 FPS after the late pacing switch. Scaling only the 4K surfaces, so the first DLSS output remained 1920 × 1080, averaged 63.70 FPS with a 20.03 ms 99th percentile. That tail is still beyond the 16.67 ms budget for a 60 FPS frame.

A separate prototype wrote the FSR1 sharpening pass straight into the game's full-size output and eliminated the intermediate image copy. The battle geometry and HUD rendered in a visual spot check. The run averaged 56.25 FPS with a 20.47 ms 99th percentile after the switch, versus 55.86 FPS and 20.42 ms with the same build's ordinary output path. Those samples show no useful gain. A lighter effects trial averaged 57.35 FPS with a 19.96 ms 99th percentile, also short of sustained 60 FPS.

The embedding API previously supplied no CPU write tracking for persistent GPU buffer mirrors. A local prototype reused the runtime's VAMM write tracker for read-only mirrors and proved that the game can create them. The isolated Windows check verified that collecting one page range preserves writes recorded outside that range and that a mapping change is reported. Querying the tracker for each draw was too costly, so the next prototype collects updates once per replay recording segment, including when work resumes after a wait.

The batched prototype kept 111 MiB in 17 read-only mirrors as the opening battle loaded. It averaged 62.35 FPS with an 18.70 ms 99th-percentile frame time after the late pacing switch. The same-session baseline averaged 55.86 FPS with a 20.42 ms 99th percentile. Both samples cover 82–103 seconds of presents. The normal 60 FPS preview uses the batched mirrors and retains the original clock.

v0.1.5 enables the batched mirrors for the supported Switch 2 Edition build. The runtime changes are in `patches/interface-runtime.patch`. Apply `patches/n2den-buffer-mirrors.patch` after the upscale patch and rebuild the renderer bundle and runtime together because the embedding interface changed. [Runtime build guide](RELEASING.md#rebuild-the-runtime)

### 60 FPS presentation on high-refresh displays

At a fixed 180 Hz display rate, an evenly delivered 60 FPS frame spans three refreshes. Standard VSync uses the FIFO presentation queue and displays completed frames in order. The preview keeps the ordinary one-frame GPU queue limit. [Vulkan presentation modes](https://docs.vulkan.org/refpages/latest/refpages/source/VkPresentModeKHR.html)

Windows reported 143 Hz on the test PC, so these measurements describe frame delivery from the renderer on that display. The preview's 38-second opening-battle run averaged 59.84 FPS with Mailbox and 59.91 FPS with FIFO. Their 99th-percentile frame times were 19.23 ms and 19.25 ms respectively. The longest frame was 23.89 ms with Mailbox and 21.35 ms with FIFO. Both runs had zero frames over 25 ms. The local preview is set to standard VSync.

The packaged v0.1.5 runtime reached the opening battle at 2560 × 1440 with DLSS, Reduced effects, and standard VSync on the RTX 5080 test PC. The 38-second sample averaged 59.10 FPS, with a 20.36 ms 99th percentile and a longest frame of 22.53 ms. The log confirmed that 17 mirrors held 111 MiB of read-only buffers in VRAM. A full playthrough and 180 Hz testing remain open.

### 90 FPS loading check

The title screen averaged 89.98 FPS with an 11.33 ms 99th percentile. Starting New Game while the higher target was active hit the same guest function and invalid address as the earlier 120 FPS attempt. The guest tried to read `0x23ba582182` inside `main+0x6902c0`. v0.1.5 uses the standard game timing.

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
## v0.1.6 geometry and FSR 3.1 checks

The initial NVN-HLE 0.5.1 candidate spent about 26 ms at the 99th percentile in a ten-second opening-battle sample. After enabling the renderer's FSR 1 final upscale following DLSS, the test averaged 60.0 FPS with an 18.26 ms 99th percentile. Both samples used the same RTX 5080 and graphics settings, with frame generation off. The second run reused the newly populated pipeline cache.

An independent public save reproduced stretched geometry in Corridor of Silence on an RTX 5080. The tests used a 1080p output target, a 2560 × 1440 borderless window, DLSS Super Resolution, and Reduced effects. Turning off vertex and index staging, buffer mirrors, or chunked imports in separate trials left the corruption visible. Switching imported guest memory pools to device-local copies cleared it.

| Test | Rendered FPS | 99th-percentile frame time |
| --- | ---: | ---: |
| Host imports, visible corruption | 54.0 | 20.95 ms |
| Device-local copies, scene rendered correctly | 60.0 | 17.30 ms |

Both rows use a ten-second sample from the same save. Near the test scene, reported device-memory use was about 3.2 GiB with host imports and 8.0 GiB with device-local copies. **Geometry compatibility** starts off because of that cost. Its performance on the reported RTX 4060 Ti and the original Ragrinar Canyon Path route remain open.

With Geometry compatibility and FSR 3.1 enabled, the RTX 5080 handed 600 rendered and 600 generated frames to presentation in about ten seconds in consecutive warm samples. The display was set to 180 Hz. Frame generation produced fewer frames during loading transitions. Game timing uses the standard 60 FPS target. These are renderer measurements for the sampled scene.

## HUD separation and frame pacing preview

The RTX 5080 ran a late-game save in Corridor of Silence with a 1080p game output target, a 2560 × 1440 borderless window at 180 Hz, Reduced effects, and Geometry compatibility. A warm 19-second window included two camera pans. Automatic upscaling used DLSS Super Resolution in both builds. The preview used FSR 1 for the game's final upscale after DLSS.

| Build | Frame generation | Average game FPS | 99th-percentile game frame time |
| --- | --- | ---: | ---: |
| v0.1.6 | Off | 60.00 | 17.39 ms |
| Preview | Off | 60.00 | 17.34 ms |
| Preview | FSR 3.1 2×, Bilinear | 59.98 | 16.86 ms |

The Bilinear test sent 4,798 generated frames and 4,800 game frames to presentation. Generated-only inspection showed a readable minimap, location label, and control prompts with Bilinear and Bicubic. F1 pauses interpolation while open. The preview generates only when the renderer has a same-frame scene image from before the game's HUD. FSR and SGSR window resizing and HDR use game frames if that matching image is unavailable.

The native Vulkan device probe on the RTX 5080 successfully initialized the NVIDIA DLSS Frame Generation plugin with its dedicated queues. The plugin reported support for up to 6× on that adapter. This test measured SDK capability.

## v0.1.7 gameplay checks

Geometry protection now uses the active Vulkan device's budget minus current usage at startup. The measured scene needed about 8 GiB with local copies, so automatic selection requires 10 GiB available for that path. Smaller or unknown budgets retain host imports where supported. The old default `geometry_compatibility=off` follows automatic selection. An existing `on` retains local copies. For diagnostics, set `EDEN_NX2_NVN_NO_HOST_IMPORT=0` to permit host imports or `1` to force local copies. The renderer logs its decision under `geometry protection`.

Select **Graphics → Frame generation** in the launcher or F1 and restart. The game targets 60 rendered FPS. Select a refresh rate of at least 120 Hz. Start with 2× at 120 Hz, 3× at 180 Hz or 4× at 240 Hz on supported hardware. Extra output frames do not speed up the game or increase input polling.

- **NVIDIA DLSS 2×, 3× or 4×** requires the optional NVIDIA files, a GPU that supports the chosen multiplier and Automatic or DLSS upscaling. The renderer checks the adapter limit. It uses immediate presentation when available to avoid a Streamline sync interval warning. This may cause tearing. It leaves the saved VSync choice intact. The in-game FPS counter can still show 60.
- **AMD FSR 3.1 2×** produces one intermediate frame. Its scene preparation can now read motion and depth when Basic scaling or FSR 1 handles colour. Basic scaling now uses bilinear resizing for both stages.
- Use **Bilinear** window resizing for initial testing. The renderer pauses interpolation if a matching pre-HUD image is missing, F1 is open or video memory is under pressure. HDR, the FSR and SGSR window filters, and some loading screens may use only the original frames.

The RTX 5080 tests used a 2560 × 1440 borderless window at 180 Hz, a 1080p target, Reduced effects, motion blur off, Bilinear resizing and Geometry compatibility. The game used a silent paced audio sink and locally installed NVIDIA components with plugin updates disabled. The following windows included camera movement.

| Scene | Mode | Frame trace interval | Rendered FPS | 99th percentile | Output per game frame |
| --- | --- | --- | ---: | ---: | ---: |
| Opening battlefield | DLSS 2× | 80–120 s | 60.00 | 17.29 ms | 600 / 300 |
| Opening battlefield | DLSS 4× | 80–120 s | 60.00 | 17.24 ms | 1,200 / 300 |
| Opening battlefield | FSR 3.1 2×, Basic scaling | 80–120 s | 60.00 | 17.25 ms | 1,200 / 600 |
| Corridor of Silence | DLSS 3× | 65–95 s | 60.00 | 17.17 ms | 900 / 300 |
| Corridor of Silence | DLSS 4× | 65–95 s | 60.00 | 17.34 ms | 1,200 / 300 |

DLSS counts come from Streamline's reported presents in steady 300-frame batches. FSR recorded 7,199 generated and 7,200 real frames by its last complete batch, including startup. A 180 Hz display cannot show 240 separate refreshes each second. First visits can still hitch. The cold opening cinematic included a 53.7 ms frame with 38.6 ms in pipeline work and a 65.4 ms frame with 50.4 ms in texture uploads.

A separate upgrade check with the old geometry setting at off selected device-local copies with 15,209 MiB budget and 344 MiB in use. The run exited on request before a full battle sample was recorded.

The renderer tags the game's depth and motion vectors and a matching scene captured before UI composition. Both generators have the original composited frame for overlay recovery. The sampled screenshots showed readable opening subtitles, battle prompts, minimap and location text. A still screenshot cannot certify every generated frame. NVIDIA reprojection still uses the Super Resolution constants with camera-inclusive motion. Bionis' Interior, the reported RTX 4070 configuration and a longer playthrough remain unverified.

For diagnostics, `MONADO_NEXT_OFFLINE=1` disables Streamline plugin updates, `MONADO_NEXT_ENABLE_DLSSG_UI=0` disables NVIDIA frame generation, and `EDEN_NVN_FG_SHOW=generated` requests generated-only inspection. [NVIDIA DLSS Frame Generation integration guide](https://github.com/NVIDIA-RTX/Streamline/blob/v2.14.16/docs/ProgrammingGuideDLSS_G.md)
