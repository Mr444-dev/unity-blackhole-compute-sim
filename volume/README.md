# A magnetic torus on the GPU

[Film](https://github.com/Mr444-dev/unity-blackhole-compute-sim/releases/download/volume-4/Unity-Kerr-3D.mp4) · [Compute kernels](../Assets/Resources/Kerr.compute) · [Unity driver](../Assets/KerrVolume.cs) · [Seven binary states](https://github.com/Mr444-dev/unity-blackhole-compute-sim/releases/download/volume-4/grid-240.zip)

The earlier [HARMPI experiment](../kerr) rendered precomputed axisymmetric snapshots. This mode seeds its own nonaxisymmetric torus and advances 131,072 cells on the GPU per frame. No HARMPI dumps or video textures enter the solver. It is an experimental ideal GRMHD implementation on a fixed background. The systems have different initial conditions and do not provide a validation pair.

![Unity capture](../demo/volume.jpg)

## Reproduction

The repository retains Unity 6000.6.3f1. I measured a Windows standalone build in an isolated 6000.7.0f1 project copy with optional packages stripped. Open SampleScene and use Tools → Blackhole → Build Windows capture player. From the project root run one command at a time.

```powershell
.\Builds\Orbit\Orbit.exe -kerr -force-d3d12 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080
.\Builds\Orbit\Orbit.exe -kerr -recordKerr -force-d3d12 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080
.\Builds\Orbit\Orbit.exe -kerr -measureKerr -force-d3d12 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080
```

The first command loops a fixed 240 step experiment. Omit -kerr for the original scene. The other modes overwrite capture files in Application.persistentDataPath/KerrLab. Recording saves the raw shader output before presentation, without UI, plus state files. The film plays the sequence at 24 fps. Each rendered frame shows the input to that step while its binary snapshot stores the result.

## Numerical choices

* Cartesian Kerr–Schild coordinates, spin 0.9 along Z, G = c = M = 1. Grid 64 × 64 × 32, spacing 0.5 M, timestep 0.045 M. The torus has a vertical warp, azimuthal density modulation and a weak uniform densitized vertical field of 0.0003. This is a perturbed initial state, without equilibrium relaxation.
* Seed constructs the conserved density, three covariant momenta, three densitized magnetic components and Killing energy. Flux solves for relativistic enthalpy times the squared Lorentz factor by fixed point iteration with a gamma law of 4/3. It computes stress fluxes and a centered metric derivative for the momentum source. Failure resets a local cell and increments a counter.
* Advance uses first order global Lax–Friedrichs fluxes for gas and energy and a centered curl of a tapered electromotive field with numerical diffusion for induction. Outer cells and the interior at r < 1.12 M stay fixed. The taper suppresses induction near both boundaries. This trades physical fidelity for a simple divergence control mechanism.
* Trace integrates inverse radius and cosine of polar angle with a finite step budget, then samples the Cartesian volume. Density controls opacity, magnetic magnitude and pressure influence colour. Spiral modulation, equatorial weighting and approximate velocity shifts are illustrative. No physical spectrum is inferred.

## What failed and what changed

A first induction update accumulated divergence at fixed boundaries. A curl update with the stronger initial field and abrupt boundary mask recorded 1,741 recovery failures over 240 steps. I tapered the boundary field and reduced the seed by a factor of ten together. The retained weak field sequence recorded zero recoveries. This does not establish stability in the stronger regime.

| Diagnostic | Step 1 | Step 240 |
| --- | ---: | ---: |
| Integrated grid mass | 784.172 | 740.523 |
| Relative density difference after 90° rotation | 0.381 | 0.048 |
| Maximum absolute centered magnetic divergence | 9.27e−10 | 1.23e−9 |

[All seven samples](fields.csv) contain finite conserved variables and positive densitized mass. The divergence check excludes the outermost layer. Grid mass fell 5.566%. Frozen boundaries and excision exchange mass with the active grid. No separate boundary flux budget was measured, so this loss cannot be attributed entirely to accretion. Numerical diffusion also erases structure. A convergence study, independent shock benchmarks and long evolutions remain open.

## Direct3D 12

Three timestamps bracket the solver and trace on Unity's direct command list. [KerrClock12.cpp](KerrClock12.cpp) gets frequency from the graphics queue, resolves all 2,160 queries once per launch and waits for Unity's frame fence before mapping the results. No readback takes place inside the timed interval. These are elapsed queue intervals, excluding the subsequent GUI draw and presentation.

GTX 1660 SUPER, Windows, Unity 6000.7.0f1 standalone, 1920 × 1080. Each launch discards 240 warmup steps and measures 720 more. Same executable, hidden window, reference / optimized / optimized / reference order. Each column below is computed from all 1,440 paired intervals for that mode.

| Combined interval | [Reference A](ref1.csv) + [B](ref2.csv) | [Optimized A](opt1.csv) + [B](opt2.csv) |
| --- | ---: | ---: |
| Median | 5.522 ms | 5.128 ms |
| p95 | 6.297 ms | 6.156 ms |
| p99 | 6.384 ms | 6.550 ms |

The trace dominated the baseline. Skipping gas below the opacity threshold and samples above four vertical units (attenuation below 4.2e-10) lowered the median 7.1%. The p99 regressed. Two repeats cannot establish a stable tail difference. The vertical cutoff is an approximation. [All 240 output frames](pixels.csv) matched byte for byte in a separate 1080p comparison against the same fluid states. Other cameras or parameters may differ.

### Reproduce

1. Close Unity. Run `volume\build-clock.cmd "D:\Unity 6000.7.0f1\Editor\Data\PluginAPI"` from the project root, substituting your editor path. The argument builds both DLLs using Unity's local native headers. Without the argument only D3D11 builds.
2. Build the Windows player. Run `Builds\Orbit\Orbit.exe -kerr -gpuKerr -force-d3d12 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080`. Use `-priorKerr` for the original optimized column or `-referenceKerr` for the unculled trace. Save each successful `KerrLab/gpu12-ticks.csv` before the next launch.
3. Replace `-gpuKerr` with `-compareKerr` for the untimed comparison. Run `python analyze_tails.py` from this directory to audit the committed files. CI checks the stored data and compiles shaders and the D3D11 probe. The Unity SDK build and hardware measurements run locally.

### Tail investigation

All 15 optimized samples at or above p99 in the first experiment occurred in the second half of the orbit. Median ray time rose from 4.58 ms overall to 6.18 ms in that tail. Camera and gas evolve together.

The new kernel tightens the vertical cutoff from 4 to 3.6 M and skips shading at zero absorption. Vertical weight at the cutoff is below 2.6e-8. This approximation changed **zero of 497,664,000 RGBA8 pixels** against the unculled reference in [one separate orbit](tail/pixelsLean.csv). Other presets may differ.

Same hardware, resolution and warmup as above. Each row pools four launches of 720 samples. Each mode alternates prior and revised kernels in ABBA then BAAB order. Values in milliseconds include every sample.

| Mode | Kernel | Median | p95 | p99 | Trace p99 |
| --- | --- | ---: | ---: | ---: | ---: |
| Hidden window | Prior | 6.312 | 6.851 | 6.943 | 6.273 |
| Hidden window | Revised | 6.189 | 6.828 | 6.883 | 6.199 |
| Batch | Prior | 3.572 | 4.219 | 4.289 | 3.684 |
| Batch | Revised | 3.471 | 4.097 | 4.177 | 3.562 |

![Windowed median by step](orbit-cost.svg)
![Batch median by step](batch-cost.svg)

In batch mode 28 of 29 revised tail samples fall in the second half. Windowed captures also contain two bursts of 12 consecutive solver intervals above 3 ms. In [prior C](tail/priorC.csv) frames 341 to 352 the solver median jumped from 0.635 to 7.072 ms. In [revised B](tail/leanB.csv) frames 818 to 829 it jumped from 0.639 to 7.214 ms. Both start near orbit step 100 but most passes through those steps are quiet. Median spacing between successive starts during the bursts remained 16.98 and 16.66 ms respectively.

The bursts occur before tracing. These timestamps cannot separate GPU scheduling waits from shader execution. A correlated scheduler trace would be needed. Per-launch windowed p99 reached 12.923 and 12.841 ms respectively. The small pooled improvement does not guarantee smoother presentation.

Run the D3D12 command above with no kernel flag for revised or `-priorKerr` for prior. Repeat with `-batchmode`. From this directory run `python tail_profile.py` for launch statistics, `python tail_profile.py opt1.csv opt2.csv` for the first experiment and `python tail_plot.py` for the charts. CI audits [saved samples](tail/) offline.

### A repeatable GPU budget check

Run one player at a time. Pass the KerrLab directory printed by the player. The script uses batch mode by default to reduce presentation interference. Add `-Windowed` for the hidden-window control. It saves the complete CSV in your working directory.

```powershell
./profile-kerr.ps1 -Player ./Builds/Orbit/Orbit.exe -CaptureDirectory $kerrLab
python spikes.py
```

[Six additional launches](tail/) alternate present1..3 and isolated1..3 with the revised shader. The maximum measured intervals were 7.72 ms windowed and 5.04 ms batch. No sample exceeded 12 ms in 4,320 observations. GPU clocks were polled with nvidia-smi during this series, which may affect clock residency. Do not compare absolute speeds across campaigns.

The historical runs still matter. Of two twelve-frame solver bursts, 12 combined samples exceeded 12 ms in prior C and 11 in revised B. In revised B the gap from the preceding trace end to solver start fell from 11.432 ms at frame 817 to 3.836 ms at 819. Start spacing remained near 16.67 ms. Frame 829 had a 7.543 ms solver but a 3.111 ms trace. A solver alarm and a total budget violation therefore count different events. A system GPU trace is still needed to distinguish queue preemption from in-pass work. Batch timing is for compute comparisons only. It cannot certify interactive smoothness.

### Why did some D3D11 intervals reach 16 ms?

In the two historical captures, 44 of 49 solver intervals over 3 ms started at the exact tick of the preceding trace end (excluding the first frame of each run). Ordinary intervals usually followed an 11 ms gap. The resets alone cannot explain this pattern.

I repeated the reference trace on D3D11 with the same resolution and executable. In the [windowed run](window11.csv) 29 of 33 long intervals after frame one shared a boundary. Combined p95 was 15.025 ms. Adding `-batchmode` removed the usual presentation path. In [that run](batch11.csv) there were no such long intervals and p95 was 5.131 ms. No D3D12 solver interval exceeded 3 ms in the four runs either.

This is consistent with presentation or queue waits falling inside the D3D11 markers. Batch mode also changes scheduling and load. A timestamp pair cannot separate idle time from active execution or identify a particular driver stall.

## Native D3D11 timestamps

Windows standalone, Unity 6000.7.0f1, GTX 1660 SUPER, driver 32.0.16.1714, 1920 x 1080, hidden window. Each launch warms up for 240 frames and measures three subsequent 240-step loops. GPU intervals include reseeding once per loop and exclude the GUI draw and presentation.

| Capture | Interval (ms) | Median | p95 | p99 |
| --- | --- | ---: | ---: | ---: |
| [A](gpu-ticks.csv) | Evolution | 0.465 | 10.050 | 12.853 |
| A | Trace | 4.834 | 6.165 | 7.663 |
| A | Combined | 5.343 | 16.208 | 16.747 |
| [B](gpu-repeat.csv) | Evolution | 0.488 | 0.543 | 11.266 |
| B | Trace | 5.023 | 5.726 | 6.336 |
| B | Combined | 5.560 | 6.285 | 16.321 |

Ray tracing dominates the typical frame. The long tail varies most in the evolution interval. Queue stalls and scheduling can contribute to elapsed time. These captures cannot isolate the cause or predict uncapped FPS.

[The native probe](KerrClock.cpp) brackets the dispatches with timestamps inside a per-frame disjoint query. It reads back after all dispatches. The player rejects invalid intervals. Keep ticks as integers until after subtraction. Recompute the paired percentiles here with `python gpu_report.py gpu-ticks.csv gpu-repeat.csv`.

### Capture another run

1. Close Unity. From the project root run `volume\build-clock.cmd` with Visual Studio x64 C++ tools and Windows SDK installed.
2. Build the Windows player as above. Run `Builds\Orbit\Orbit.exe -kerr -gpuKerr -referenceKerr -force-d3d11 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080`. Do not combine with recording or the frame pacing mode.
3. Check the log for `GPU queries saved`. Copy `KerrLab/gpu-ticks.csv` from the persistent data directory before repeating. The player replaces that file on success.

## Earlier frame pacing experiment

GTX 1660 SUPER, Windows, D3D12, 1920 × 1080, hidden standalone player. One sequence warms up the player. Three more produce [720 samples](final.csv) with distinct timestamps. Frame intervals measured 16.667 ms at p50, 16.681 ms at p95 and 16.909 ms at p99. Pacing near 60 Hz does not establish uncapped throughput.

Unity returned zero for every GPU duration on D3D12 and in a separate D3D11 attempt. The [Windows process counters](engines.csv) instead recorded 5.396 seconds on Graphics_1 over a 19.547 second sampling window including startup and warmup. That measures GPU engine occupancy across the whole process. It cannot isolate the fluid update or provide per-frame GPU percentiles. Recording and synchronous image readback were disabled for timing.

Run `python report.py` with NumPy from this directory. To recompute grid diagnostics extract the archive to a separate directory and run `python gridreport.py PATH_TO_EXTRACTED_FILES`. For another Windows run, `./capturegpu.ps1 PATH_TO_ORBIT_EXE` overwrites engines.csv in the current directory. Copy performance.csv from KerrLab to final.csv before recomputing.

### References

[HARM conservative formulation](https://arxiv.org/abs/astro-ph/0301509) · [Primitive recovery](https://arxiv.org/abs/astro-ph/0512420) · [Kerr light paths](https://arxiv.org/abs/1910.12881)
