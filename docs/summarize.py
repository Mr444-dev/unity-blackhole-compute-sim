"""Recompute nearest-rank percentiles. Run with Python 3 and a timings CSV."""
import csv
from math import ceil, isfinite
from pathlib import Path
import sys


def summarize(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        samples = list(csv.DictReader(stream))
    for backend in ("CPUBurstJobs", "GPUCompute"):
        block = [row for row in samples if row["backend"] == backend]
        if [int(row["frame"]) for row in block] != list(range(240)):
            raise ValueError(f"Incomplete or unordered block: {backend}")
        for column in ("gpu_frame_ms", "frame_ms"):
            times = sorted(float(row[column]) for row in block)
            if any(not isfinite(t) or t < 0 for t in times):
                raise ValueError("Invalid timing")
            valid = [t for t in times if t > 0]
            print(backend, column, len(valid), "valid samples")
            for p in (50, 95, 99):
                if valid:
                    print(f"  p{p}: {valid[ceil(p * len(valid) / 100) - 1]:.3f} ms")


if __name__ == "__main__":
    summarize(Path(sys.argv[1]) if len(sys.argv) > 1 else Path(__file__).with_name("player.csv"))
