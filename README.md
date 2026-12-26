# Blackhole Compute Simulation

[![CI](https://github.com/Mr444-dev/unity-blackhole-compute-sim/actions/workflows/ci.yml/badge.svg)](https://github.com/Mr444-dev/unity-blackhole-compute-sim/actions/workflows/ci.yml)

**Unity 6 · C# · HLSL · Direct3D 12**

**How much structure survives 240 simulation steps?** My Unity compute kernels evolve a magnetic torus across 131,072 cells. The renderer traces curved light paths through the resulting volume.

[**Explore the captures ↗**](https://portfolio.michaelrusinek.workers.dev/demos/blackhole-simulation/#volume) · [**Watch 10 s · Unity capture**](https://portfolio.michaelrusinek.workers.dev/demos/blackhole-simulation/volume.mp4) · [Case study](https://portfolio.michaelrusinek.workers.dev/work/blackhole-simulation/) · [Architecture](#one-step-on-the-gpu) · [Raw data](volume/fields.csv)

[![Unity Kerr volume with a bright arc above the shadow](demo/volume.jpg)](https://portfolio.michaelrusinek.workers.dev/demos/blackhole-simulation/volume.mp4)

## How it works

<a href="volume/fields.csv">
  <picture>
    <source media="(max-width: 700px)" srcset="docs/overview/mobile.svg">
    <img width="100%" src="docs/overview/overview.svg" alt="Fluid flux to Grid update to Kerr rays. Grid mass. Model units · zero baseline. Step 1 784.2, Step 120 777.2, Step 240 740.5.">
  </picture>
</a>

Grid mass fell **5.566%** between steps 1 and 240. I did not measure a separate boundary flux budget, so I cannot attribute that change entirely to accretion. The weak field run completed with zero cell resets. The stronger field experiment failed.

**Read the code** · [Unity driver](Assets/KerrVolume.cs) → [Compute kernels](Assets/Resources/Kerr.compute) → [Grid diagnostics](volume/gridreport.py)

[1080p film and binary snapshots](https://github.com/Mr444-dev/unity-blackhole-compute-sim/releases/tag/volume-4) · [Run the solver](volume/) · [Raw frame intervals](volume/final.csv)

**Where did the slow frames go?** Across 16 Direct3D 12 launches on a GTX 1660 SUPER at 1080p, the revised ray marcher lowered pooled p99 from **4.289 to 4.177 ms** in batch mode and **6.943 to 6.883 ms** in a hidden window. Both shaders still showed a burst above 12 ms in one windowed run each. [Inspect the two bursts and pixel comparison](volume/#tail-investigation).

![Median batch GPU time per orbit step across twelve loops per shader](volume/batch-cost.svg)

## One step on the GPU

```mermaid
flowchart TD
    Seed[Seed torus] --> Old[Read grid]
    Old --> Flux[Recover primitives and compute fluxes]
    Flux --> Volume[Density, magnetic strength, pressure and vertical velocity]
    Volume --> Trace[Kerr ray integration]
    Trace --> Frame[Display current state]
    Flux --> Advance[Advance conserved state and magnetic curl]
    Advance --> Next[Write next grid]
    Next -->|Swap buffers| Old
```

The displayed image samples the input to a step. Each saved binary snapshot contains its output. This one step offset matters when matching a video frame to the [seven sampled states](volume/fields.csv).

## Earlier offline experiment

### Kerr light paths and a magnetised torus

[![Kerr torus](demo/kerr.jpg)](https://portfolio.michaelrusinek.workers.dev/demos/blackhole-simulation/#kerr)

[Watch in 1080p](https://github.com/Mr444-dev/unity-blackhole-compute-sim/releases/download/kerr-3/Kerr.mp4) · [Reproduce the experiment](kerr/) · [GPU samples](kerr/gpu.csv) · [Fluid diagnostics](kerr/physics.csv)

I connected a CPU run of HARMPI to a standalone OpenGL renderer. As the view moves towards the equator, the far side of the torus appears above the shadow. The camera moves through 360 frames while the gas evolves over 12 gravitational time units. The Unity project below remains a separate experiment.

## Schwarzschild light paths and tidal disruption in Unity 6

![Schwarzschild disk and stellar cloud](docs/stellar.jpg)

[1080p film](https://github.com/Mr444-dev/unity-blackhole-compute-sim/releases/download/stellar-2/Schwarzschild-SPH-1080p.mp4) · [Interactive notebook](https://portfolio.michaelrusinek.workers.dev/demos/blackhole-simulation/) · [Compare both runs](https://portfolio.michaelrusinek.workers.dev/demos/blackhole-simulation/#cloud) · [Raw timings](docs/fluid.csv) · [Cloud snapshots](docs/cloud.csv)

Why does the far side of a flat disk appear above the black hole? The camera receives light from rays that bend through the disk plane before reaching the observer. The blue object in the film is a density field rebuilt from 4,096 stellar particles each frame.

## How much does fluid motion cost?

I fired the same 4,096 particles through the disk four times. In the control runs each particle responds to the central force. In the other two, neighbours also exchange momentum through pressure and viscosity, and the cloud attracts itself. Both modes use the same ray tracer and density grid.

| Mode | Valid GPU frames | Median | p95 | p99 |
|:--|--:|--:|--:|--:|
| Ballistic | 1600 | 8.162 ms | 8.319 ms | 9.198 ms |
| SPH | 1600 | 8.147 ms | 8.252 ms | 8.868 ms |

The median difference was -0.015 ms per frame on a GTX 1660 SUPER at 1920 × 1080 with Direct3D 12. This measures the whole rendered frame, including changes in visible density. It cannot isolate one compute dispatch. The difference is smaller than the variation between repeats. Median frame intervals in block order were 8.391, 8.924, 8.970 and 8.506 ms. Both fluid blocks took longer between frames.

I used Unity 6000.7.0f1 on Windows with 100,000 particles. Each block contains 840 fixed steps of 1/60. The order was off, on, on, off. I kept steps 30 through 829 and excluded missing or repeated GPU readings. Percentiles use nearest rank. Another Unity process was open. No film encoding or synchronous particle readback ran in the timing loop.

In a separate readback run at step 480, the root mean square distance from the active cloud centre was 1.008 world units without SPH and 0.817 with SPH. The radius combines stretching and lateral spread. It is not a measure of stellar mass loss.

![Cloud radius and surviving particle count over 840 steps](docs/cloud.svg)

The curves cross in the right panel. At step 660 the fluid retained 3,542 particles versus 3,309 for the control. By step 840 only 1,127 fluid particles remained versus 1,344 in the control. A more compact cloud at step 480 did not predict the final survival order in this run.

## How light reaches the camera

For each pixel I trace a ray backwards from a static observer. In units of the Schwarzschild radius the radial equation is `u'' = 1.5 u² − u`, where `u = Rs / r`. Fourth order Runge–Kutta advances the ray in its orbital plane. A ray can hit the thin disk more than once, enter the horizon or escape to the sky. The renderer integrates the blue cloud along each path. The bright arc above the shadow is a view of the far disk.

The tracer has a 320 step budget. Disk emission uses a procedural temperature profile with gravitational and orbital frequency shifts. A small raster contribution preserves particle grain and the polar flare. The flare is an authored response to a crossing at 1.5 Rs. It is not a prediction of jet physics.

## Where the model stops

The light paths assume a nonrotating black hole. The gas uses a Paczyński–Wiita central force, fixed smoothing length SPH and softened Newtonian self gravity. This is a hybrid visualization. It omits relativistic fluid dynamics, magnetic fields, gas energy evolution, light travel delays and scattering. The stellar volume covers a finite region and updates for 24 simulation time units after launch. The desktop compute path is required for SPH.

## Reproduce the experiment

Build with **Tools > Blackhole > Build Windows capture player**. Run in a writable folder with a visible graphics surface. The two measurements and the film are separate processes. The interactive player exposes Lens, Doppler, SPH and Launch Star. SPH is available on the desktop compute path.

```powershell
.\Orbit.exe -orbitFluid -force-d3d12 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080
.\Orbit.exe -orbitInspect -force-d3d12 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080
.\Orbit.exe -orbitFilm -force-d3d12 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080
```

The timing run produces fluid.csv. The inspection run reads the stellar buffer every 60 steps and writes cloud.csv. Film mode uses a moving camera at 24 simulation steps per second. It is an illustration of the effect, not a frame-for-frame replay of the experiments.

### Numerical checks

* [Ray reference](docs/check_rays.py) checks 322 impact parameters with each of two step schedules, including the two sides of the Schwarzschild critical impact parameter 3√3/2. This is a double precision reference, not a GPU pixel comparison.
* [Fluid report](docs/fluid_report.py) checks block order and timing values. Run both Python scripts from the checkout with Python 3.
* At the potential pole, the earlier integrator could accelerate particles through the sink and fling them far beyond the disk. The revised CPU and GPU paths remove stellar particles on crossing 1.5 Schwarzschild radii. The sink is a numerical boundary outside the event horizon. A regression test checks the CPU flags and recycling. The inspection run checks the velocity of surviving particles at each snapshot.

### Implementation

The [fragment shader](Assets/Shaders/Blackhole/BlackholeLensing.shader) uses the local screen direction of a centred, unrolled perspective camera. The demo assumes a hole at the origin and a disk in the XZ plane. Photon paths use the Schwarzschild orbit equation. See [Bruneton, section 3](https://ebruneton.github.io/black_hole_shader/paper.pdf) for the derivation. This implementation marches rays directly instead of using deflection lookup tables.

The [compute kernels](Assets/Shaders/Blackhole/BlackholeGravity.compute) read 128 neighbours per shared memory tile. Density uses a poly6 kernel. The symmetric pressure term uses a spiky gradient with compression only, plus viscosity and softened pair gravity. [Kernel reference](https://www.cs.cornell.edu/~bindel/class/cs5220-s14/sphderivation.pdf). Each star has 4,096 equal mass samples, total normalized mass one, smoothing radius 0.14 and rest density 1.8. The pressure coefficient is 0.013, viscosity coefficient 0.00065 and effective self gravity 0.006 with softening length 0.08. These values tune the illustration, not a measured star.

[StellarFluid](Assets/Scripts/Blackhole/Systems/StellarFluid.cs) separates force calculation and velocity updates to avoid reading partially updated neighbours. A Gaussian splat deposits integer weights in a 128 × 32 × 128 volume. The shader samples a floating point copy. Display density is distinct from the pressure solver density. Gas outside the volume is clipped. All pairs cost O(N²). The 4,096 slot limit is deliberate.

## Archive · Original raster player

All measurements below this point describe earlier versions. The current film and timing table are above.

## Do both integrators agree?

The [comparison harness](Assets/Editor/OrbitParity.cs) initializes 256 circular orbits at radii from 3 to 10.96875. It advances the CPU job and the actual HLSL kernel 600 times at 1/60 s per step, then reads the GPU buffer once. On Direct3D 12, the final position error was **0.000084 RMS** and **0.0002585 maximum** in world units. The regression threshold is 0.001. This checks trajectory agreement outside the capture zone. Both implementations could share the same modelling error.

Run **Tools > Blackhole > Compare CPU and GPU trajectories**. The comparison deliberately excludes recycling, culling correctness and image quality.

## Previous Windows player at 1080p

One run on a GTX 1660 SUPER with Direct3D 12, Unity 6000.7.0f1 and 100,000 particles. Both paths render on the GPU. The first integrates with CPU jobs, uses synchronous CPU culling for the benchmark and uploads the buffer. The second runs integration and culling in compute.

| Integration | Timer | Valid | p50 ms | p95 ms | p99 ms |
|:--|:--|--:|--:|--:|--:|
| CPUBurstJobs | GPU frame | 152 | 1.243 | 1.476 | 1.548 |
| CPUBurstJobs | Frame interval | 240 | 1.872 | 2.812 | 3.219 |
| GPUCompute | GPU frame | 238 | 1.276 | 1.478 | 1.524 |
| GPUCompute | Frame interval | 240 | 1.43 | 2.131 | 2.609 |

I discarded 150 warmup frames per backend and sampled 240 frames in each block. The GPU timer covers the whole frame. It arrives asynchronously and is not paired with the current CPU row. Zero GPU entries mean unavailable or repeated samples. Percentiles use nearest rank over positive samples. Frame interval comes from Unity's unscaled delta time. The CPU step column is inactive in compute mode. Other Unity processes were open. The order was fixed, Burst then compute, so this run cannot establish a general speedup.

Median frame interval fell from 1.872 to 1.430 ms in this run. Median GPU time increased slightly. Moving integration to compute can free CPU time while adding work to the GPU. The uneven GPU sample coverage makes small differences particularly hard to interpret. Recalculate with `python docs/summarize.py`.

### Reproduce the capture

The repository retains Unity 6000.6.3f1. I built a copy in 6000.7.0f1 with URP 17.7 and omitted optional IDE, collaboration, AI and pipeline packages. Select **Tools > Blackhole > Build Windows capture player**. Open a writable working directory and run each command separately with a visible window.

```powershell
.\Orbit.exe -orbitMeasure -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -force-d3d12
.\Orbit.exe -orbitFilm -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -force-d3d12
```

The first command writes timings.csv. The second writes 360 JPEGs at a fixed simulation cadence of 24 fps. Do not infer frame rate from playback. The star enters at frame 32. Its 4,096 independent tracers start with a radial velocity gradient and transverse compression. The crossing triggers an authored jet. This is a ballistic illustration without fluid pressure or self gravity.

**[Launch Orbit Lab](https://portfolio.michaelrusinek.workers.dev/demos/blackhole-simulation/orbit)** · [Browser implementation](demo/orbit.js) · [Unity force law](Assets/Scripts/Blackhole/Core/RelativisticGravityMath.cs)

Start at 107% of Newtonian circular speed, then try 95%. The amber path plunges while the cyan particle keeps orbiting. Both start eight Schwarzschild radii from the centre. The experiment uses velocity Verlet in a plane. Run the boundary search at two step sizes and export the selected trajectories to CSV. The browser uses double precision and a separate numerical cutoff at 1.05 radii. These results describe the simplified model, not GPU performance or a relativistic geodesic.

![Orbit comparison](docs/orbit.jpg)

## Earlier editor runs

Compare frame times across 10,000, 100,000 and 250,000 particles. In the 100,000 particle capture the editor frame took 35.429 ms on the CPU path and 44.746 ms on the compute path.

![Particle disk in a Unity 6 simulation](docs/interactive-preview.jpg)

**[Compare six runs](https://portfolio.michaelrusinek.workers.dev/demos/blackhole-simulation/)** · [Case study](https://portfolio.michaelrusinek.workers.dev/work/blackhole-simulation/) · [Browser source](demo/)

**Try a frame budget.** Select 100k and 30 fps. The 33.33 ms budget leaves the CPU path 2.10 ms over and the compute path 11.41 ms over. The comparison uses whole editor frame means and cannot tell you the proportion of missed frames.

**Read the timers carefully.** The 0.039 ms dispatch figure measures CPU submission. Those editor runs lack GPU timestamps. The separate player measurements above cover whole GPU frames. A second Unity project was running, so these captures cannot establish an isolated speedup. Changing a preset selects existing measurements. The film stays the same.

From the repository root, run `python -m http.server 8000 --bind 127.0.0.1 --directory demo` and open [localhost:8000](http://localhost:8000/). The browser view needs no account or API key.

A Unity 6 URP prototype for a GPU-driven black-hole accretion disk. The project combines deterministic particle populations, Paczynski-Wiita gravity, a Burst CPU backend, GPU compute integration and culling, velocity-stretched HDR billboards, and a stylized RenderGraph lensing pass.

**Original editor setup:** Unity 6000.6.3f1 with URP 17.6.0. The default scene uses the GPU Compute backend and 100,000 particles. Five EditMode checks passed in that version. The six-case benchmark below was captured in the Unity Editor on the listed Windows/DX12 hardware.

## Portfolio capture

![Clean 1920 by 1080 Game View of the black-hole simulation](docs/screenshots/blackhole-game-view.png)

The PNG is a 1920 x 1080 capture of the camera output with the telemetry panel composited at its Game View position. It excludes Unity Editor chrome.

## Engineering snapshot

| Property | Value |
|---|---:|
| Particle record | 32 bytes, 16-byte field groups |
| Rendering | GPU visible-index list and indirect draw; CPU procedural draw or dynamic mesh fallback |
| GPU culling | Six camera frustum planes in the compute dispatch |
| CPU backend | Burst `IJobParallelFor`, `FloatMode.Fast`, `FloatPrecision.Low` |
| Gravity | Paczynski-Wiita pseudo-Newtonian potential, velocity Verlet |
| Population presets | 10k, 25k browser fallback, 100k, 250k, 500k |
| Default backend | GPU Compute on desktop; CPU Burst + mesh on WebGL |
| Benchmark cases | 10k, 100k, 250k on CPU Burst and GPU Compute |

## Visual setup

The demo camera sits at `(0, 3.2, -18.5)` with a 42-degree field of view. The configured Schwarzschild radius is `0.65`, the ISCO is `3 r_s = 1.95`, the outer disk radius is `11`, and the disk half-thickness is `0.10`. Particle radii are biased toward the hot inner disk with a power-law sample.

The procedural disk shader aligns each soft billboard with projected particle velocity, stretches it with speed, and applies gravitational redshift, Lorentz time dilation, and relativistic Doppler beaming to the emitted blackbody color. The dynamic mesh fallback uses a separate shader. The Doppler switch is specific to the procedural path. The renderer feature adds screen-space gravitational bending, a dark shadow mask, and photon-ring glow. A procedural starfield skybox provides contrast. The global URP Volume uses Bloom (`threshold 0.9`, `intensity 1.25`, `scatter 0.68`) and ACES tonemapping. That older screen space approximation was replaced by the Schwarzschild integrator in the current release.

During Play Mode, click the disk or press **Space** to launch a 4,096-particle stellar body on a plunging orbit. The particles integrate through the same Paczynski-Wiita potential as the disk and develop a tidal stream; crossing `1.5 r_s` triggers a brief pair of polar jet beams. Launches have a 10-second cooldown. Hold **right mouse** and drag, use **WASD** or arrow keys to orbit, and scroll to zoom. These controls are suppressed during the benchmark and screenshot capture flows.

On WebGL, or when compute and indirect drawing are unavailable, the simulation starts with the CPU Burst backend and 25,000 particles. It renders through the dynamic-mesh fallback with larger streaks. In the Editor, choose **Tools > Blackhole > 4. Build WebGL for itch.io** to switch to the WebGL target, compile the browser-specific fallback, and build `Builds/WebGL-ItchIo/` with Gzip compression, decompression fallback, and a 1280 x 720 default canvas. The Unity Editor's Web Build Support module must be installed.

## Running and Inspecting in Unity Editor

1. Open the project with Unity `6000.6.3f1` and let package import and script compilation finish.
2. Open `Assets/Scenes/SampleScene.unity`. To rebuild the demo setup, choose **Tools > Blackhole > 1. Wire & Save Demo SampleScene**.
3. Press **Play** and inspect the **Game** tab. The camera renders the simulation; the Scene tab shows the editor scene.
4. Select **Blackhole Simulation** in the Hierarchy to inspect the `BlackholeSimulationController`. Its Backend and Population Preset fields can be changed in the Inspector. Stop and restart Play Mode after changing the population preset.
5. To refresh the portfolio image, choose **Tools > Blackhole > 3. Capture 1080p Portfolio Screenshot**. The Editor waits for 60 warmup frames and writes `docs/screenshots/blackhole-game-view.png`.
6. To verify and collect measurements, choose **Tools > Blackhole > 2. Run EditMode Checks & Export Benchmark Markdown**. The menu runs the EditMode checks, then the six-case Play Mode benchmark, writes `Blackhole-Benchmark-Results.md` to the repository root, and returns to Edit Mode.

The previous HUD toggled screen space lensing, Doppler shift on procedural particles and the orbit camera. Adjust the rate slider, then launch a star. The GPU frame timer and CPU submission timer use different clocks. The lens combines a thin lens sky remap with an approximate disk arc. It does not integrate null geodesics.

## Measured benchmark

The [historical capture](Blackhole-Benchmark-Results.md) reports means. The preview exports all six rows as CSV, including hardware, concurrent editor activity, visible counts and empty cells for metrics outside each backend. At 100k particles, dispatch submission took 0.039 ms but the full compute frame took 44.746 ms. A fast submission tells us very little about when the GPU finished.

The updated [recorder](Assets/Scripts/Blackhole/Systems/BlackholeBenchmarkRecorder.cs) also reports p50, p95 and p99 on future sweeps. It fills one reusable buffer per case and sorts after sampling. With 120 samples, nearest rank p99 is the 119th sorted frame. That makes it sensitive to a single slow frame. Repeat the sweep in a standalone player with the other editor closed before drawing conclusions about tail latency. There are no raw frame samples for the archived run.

Captured on **NVIDIA GeForce GTX 1660 SUPER (Direct3D12)** with a **13th Gen Intel Core i3-13100F**. Each case used 30 warmup frames followed by 120 measured frames in the Unity Editor.

**Capture condition:** Another Unity project was in Play Mode on the same machine during collection. Frame-time values include that concurrent editor workload and are not an isolated performance baseline.

| Backend | Particles | Frame time (ms) | CPU integration (ms) | Total CPU step (ms) | GPU dispatch submission (ms) | Visible particles | Visible-count status | Managed GC alloc / frame (B) |
|---|---:|---:|---:|---:|---:|---:|---|---:|
| CPUBurstJobs | 10,000 | 65.855 | 0.966 | 1.819 | — | 9,991 | CPU culling | 0.0 |
| CPUBurstJobs | 100,000 | 35.429 | 0.534 | 1.726 | — | 99,896 | CPU culling | 0.0 |
| CPUBurstJobs | 250,000 | 40.096 | 0.908 | 5.079 | — | 249,717 | CPU culling | 0.0 |
| GPUCompute | 10,000 | 42.807 | — | — | 0.063 | 9,989 | Valid | 0.0 |
| GPUCompute | 100,000 | 44.746 | — | — | 0.039 | 99,895 | Valid | 0.0 |
| GPUCompute | 250,000 | 36.754 | — | — | 0.047 | 249,719 | Valid | 0.0 |

CPU integration excludes culling and uploads. Total CPU step includes Burst integration, Burst culling, particle/index uploads, and draw submission. GPU dispatch submission is CPU wall time, not GPU execution time. Managed allocation measures bytes allocated on the simulation controller's main thread during each update. GPU visible counts are reported only when asynchronous readback succeeds.

The full generated report is [Blackhole-Benchmark-Results.md](Blackhole-Benchmark-Results.md). For hardware GPU timings, use Unity Profiler or a GPU capture tool.

## Simulation details

`ParticlePopulationGenerator` creates a persistent `NativeArray<Particle>` from a repeatable Wang-hash sequence. It biases radial sampling toward the ISCO, applies the configured vertical thickness and eccentricity, and initializes circular or eccentric velocities from the Paczynski-Wiita potential.

The CPU and compute backends use velocity Verlet with a bounded acceleration near the event horizon. Disk particles are recycled after crossing the horizon or when state becomes invalid; crossing inside the ISCO alone does not count as capture. The TDE segment additionally records the first inward crossing of `1.5 r_s` to trigger its capture flare. The GPU culling path appends visible particle indices without CPU readback. The CPU backend compacts visible particles in Burst jobs using preallocated native buffers.

The packed particle layout is 32 bytes: `float3 position`, `float temperature`, `float3 velocity`, and `uint flagsAndSeed`. These fields form two 16-byte groups matching the HLSL structure.

## Tests

The original EditMode suite contained five checks for particle and indirect-argument layouts, deterministic finite population generation, stable circular orbits, and event-horizon capture. Run them through **Window > General > Test Runner > EditMode**, or use the combined verification and benchmark menu item above.

## Repository map

```text
Assets/Scripts/Blackhole/Core/          particle layout, generator, and gravity math
Assets/Scripts/Blackhole/Systems/       simulation orchestration, TDE interaction, and benchmark recorder
Assets/Scripts/Blackhole/Rendering/     culling, procedural/fallback rendering, orbit camera, and RenderGraph lensing
Assets/Scripts/Blackhole/UI/            runtime telemetry HUD
Assets/Shaders/Blackhole/               compute integration and rendering shaders
Assets/Tests/EditMode/                  EditMode verification checks
Assets/Editor/                          scene setup, screenshot capture, and benchmark tools
```

Original project code by Michał Rusinek (Mr444-dev) is not offered under an open-source license; all rights are reserved. See [LICENSE](LICENSE).

## Continuous verification

Windows compiles each declared compute kernel with FXC (cs_5_0). Linux checks 644 CPU reference rays, parses the recorded runs and exercises the cloud timeline in Chromium at 390 and 1440 pixels. These checks do not launch Unity or measure GPU execution. Reproduce the steps in [ci.yml](.github/workflows/ci.yml).
