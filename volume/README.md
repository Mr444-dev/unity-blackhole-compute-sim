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
2. Build the Windows player as above. Run `Builds\Orbit\Orbit.exe -kerr -gpuKerr -force-d3d11 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080`. Do not combine with recording or the frame pacing mode.
3. Check the log for `GPU queries saved`. Copy `KerrLab/gpu-ticks.csv` from the persistent data directory before repeating. The player replaces that file on success.

## Earlier frame pacing experiment

GTX 1660 SUPER, Windows, D3D12, 1920 × 1080, hidden standalone player. One sequence warms up the player. Three more produce [720 samples](final.csv) with distinct timestamps. Frame intervals measured 16.667 ms at p50, 16.681 ms at p95 and 16.909 ms at p99. Pacing near 60 Hz does not establish uncapped throughput.

Unity returned zero for every GPU duration on D3D12 and in a separate D3D11 attempt. The [Windows process counters](engines.csv) instead recorded 5.396 seconds on Graphics_1 over a 19.547 second sampling window including startup and warmup. That measures GPU engine occupancy across the whole process. It cannot isolate the fluid update or provide per-frame GPU percentiles. Recording and synchronous image readback were disabled for timing.

Run `python report.py` with NumPy from this directory. To recompute grid diagnostics extract the archive to a separate directory and run `python gridreport.py PATH_TO_EXTRACTED_FILES`. For another Windows run, `./capturegpu.ps1 PATH_TO_ORBIT_EXE` overwrites engines.csv in the current directory. Copy performance.csv from KerrLab to final.csv before recomputing.

### References

[HARM conservative formulation](https://arxiv.org/abs/astro-ph/0301509) · [Primitive recovery](https://arxiv.org/abs/astro-ph/0512420) · [Kerr light paths](https://arxiv.org/abs/1910.12881)
