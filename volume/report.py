"""Summarize the two clocks independently. Run inside volume/."""
import csv
from pathlib import Path
import numpy as np

def rows(name):
    with Path(name).open(encoding="utf-8-sig") as file:
        return list(csv.DictReader(file))

frames = rows("final.csv")
if len(frames) != 720 or len({f["timestamp"] for f in frames}) != 720:
    raise ValueError("Expected 720 distinct timestamps")
interval = [float(f["interval_ms"]) for f in frames]
gpu = np.array([float(f["gpu_ms"]) for f in frames])
if not np.isfinite(interval).all() or min(interval) <= 0:
    raise ValueError("Invalid frame interval")
if not np.isfinite(gpu).all() or min(gpu) < 0:
    raise ValueError("Invalid GPU timing")
if not gpu.any():
    print("GPU timestamps unavailable. Frame intervals include presentation.")
print("Frame interval p50, p95, p99 (ms)", np.percentile(interval, [50, 95, 99]))
print("Positive GPU timings", sum(float(f["gpu_ms"]) > 0 for f in frames))

engines = rows("engines.csv")
for engine in sorted({r["Engine"] for r in engines}):
    samples = [r for r in engines if r["Engine"] == engine]
    def delta(key):
        return (int(samples[-1][key]) - int(samples[0][key])) / 1e7
    elapsed = delta("Timestamp_Sys100NS")
    active = delta("RunningTime")
    print(f"{engine}: {active:.5f} active seconds over {elapsed:.3f}s")

states = rows("fields.csv")
if [int(r["step"]) for r in states] != [1, 40, 80, 120, 160, 200, 240]:
    raise ValueError("Unexpected checkpoint sequence")
for row in states:
    if not all(np.isfinite(float(x)) for x in row.values()) or float(row["mass"]) <= 0:
        raise ValueError(f"Invalid state at step {row['step']}")
mass = np.array([float(r["mass"]) for r in states])
print(f"Grid mass change from step 1 to 240: {100*(mass[-1]/mass[0]-1):.3f}%")
print("Largest sampled |div B|", max(float(r["peak_abs_divB"]) for r in states))
