"""Audit one 720-frame D3D11 or D3D12 query capture. No dependencies."""
import csv
import sys
from pathlib import Path
from statistics import quantiles


def read_capture(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        samples = list(csv.DictReader(stream))
    if len(samples) != 720:
        raise ValueError(f"{path}: expected 720 frames")
    for expected, sample in enumerate(samples, 240):
        frame, start, split, end, hz = (
            int(sample[key]) for key in ("frame", "start", "split", "end", "hz")
        )
        if frame != expected or hz <= 0 or not 0 < start < split < end:
            raise ValueError(f"{path}: invalid timestamps at frame {expected}")
        yield tuple(1000 * ticks / hz for ticks in (split-start, end-split, end-start))


if __name__ == "__main__":
    for capture in sys.argv[1:] or ["gpu-ticks.csv"]:
        print(capture, "ms (p50, p95, p99)")
        columns = zip(*read_capture(Path(capture)))
        for label, series in zip(("Evolution", "Trace", "Combined"), columns, strict=True):
            values = quantiles(series, n=100, method="inclusive")
            print(label, *(f"{values[i-1]:.4f}" for i in (50, 95, 99)))
