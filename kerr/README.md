# What bends the light and what moves the gas?

The fluid calculation uses [HARMPI](https://github.com/atchekho/harmpi/tree/d2673a9231a1d106c479b36b49fd5832a2ffe1fa) by Alexander Tchekhovskoy and contributors. My contribution is the run configuration, diagnostic extraction, coordinate resampling, Kerr shader, camera path and GPU measurement pipeline. The solver stays in its own checkout under its upstream licence.

## Physics

The torus evolves under ideal GRMHD in a fixed Kerr spacetime with G = c = M = 1 and spin 0.9. The 128 × 128 × 1 mesh imposes axisymmetry. The inner edge is 0.78 times the outer horizon radius and the outer boundary is 60 M. An initial run with a much wider grid reported insufficient cells inside the horizon and unstable energy. I discarded that run.

The retained run reached 12 M in 614 steps. HARMPI reported relative changes of −0.0128962% in mass and −0.011405% in energy. The maximum absolute divergence diagnostic across recorded grids was 1.34 × 10⁻¹³. These numbers describe one short run with open boundaries. They do not establish convergence, sustained turbulence or a steady accretion rate.

The renderer reads 42 single precision values per cell. It maps density and the square root of the magnetic four-vector contraction to a log radius and cosine latitude texture. It keeps the last snapshot for duplicate timestamps and interpolates between 25 distinct times.

## Optics and colour

The shader evolves inverse radius and cosine of polar angle in Mino time with a second order leapfrog scheme, integrating azimuth at the midpoint. See [Gralla and Lupsasca, The Null Geodesics of the Kerr Exterior](https://arxiv.org/abs/1910.12881). Rays stop at the approximate horizon, escape, opacity cutoff or 420 steps. Near critical rays can exhaust that budget.

The colour map uses magnetic strength, equatorial weighting, decorative spiral modulation and an approximate circular velocity shift. The shift ignores the fluid velocity and omits the circular orbit normalization factor 1/(1+a/r^1.5). The film uses a single time per frame and omits radiative transfer through a time dependent plasma. It cannot predict an observed spectrum or jet power.

## Reproduce on Windows

From this directory with Python 3.10, FFmpeg on PATH, Consolas and OpenGL 4.3, use a fresh sibling working folder. The solver script edits only the disposable clone. Alternatively extract the release archive here and start at audit.py.

```powershell
python -m pip install numpy==1.26.4 Pillow==10.0.0 moderngl==5.13.0 ziglang==0.13.0
git clone https://github.com/atchekho/harmpi.git harm-run
git -C harm-run checkout d2673a9231a1d106c479b36b49fd5832a2ffe1fa
Push-Location harm-run
python ../solve.py
Pop-Location
python audit.py harm-run/dumps
python render.py harm-run/dumps
```

The GTX 1660 SUPER rendered at 1920 × 1080. After 12 warmup draws, OpenGL elapsed queries measured 360 draws with a moving camera. Median 12.603 ms, p95 13.240 ms, p99 13.586 ms. Queries exclude solver time, texture upload, readback, annotations and encoding. The film plays at 24 fps by design. Unity frame times have a different scope.
