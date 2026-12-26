"""Compare adjacent GPU timestamp ranges, accounting for loop resets."""
from csv import DictReader
from pathlib import Path
from statistics import median, quantiles
from gpu_report import read_capture


def audit(path):
    intervals = list(read_capture(path))
    with path.open(encoding="utf-8-sig") as file:
        raw = list(DictReader(file))
    # Adjacent D3D11 queries have distinct disjoint windows. Compare their
    # raw boundaries only on the same apparent clock, never across launches.
    gaps = {False: [], True: []}
    for i, (prev, curr) in enumerate(zip(raw, raw[1:]), 1):
        if curr["hz"] != prev["hz"] or int(curr["start"]) < int(prev["end"]):
            continue
        gap = (int(curr["start"]) - int(prev["end"])) * 1000 / int(curr["hz"])
        gaps[intervals[i][0] > 3].append(gap)
    print(path, "long solver samples after first frame:", len(gaps[True]),
          "exact boundary matches:", gaps[True].count(0),
          "ordinary matches:", gaps[False].count(0), "/", len(gaps[False]),
          "ordinary preceding gap (ms):", round(median(gaps[False]), 3),
          "long at reseed:", sum(s[0] > 3 for s in intervals[::240]))
    return [s[2] for s in intervals]


if __name__ == "__main__":
    for name in ("gpu-ticks.csv", "gpu-repeat.csv", "window11.csv", "batch11.csv"):
        audit(Path(name))
    for variant in ("ref", "opt"):
        combined = []
        for run in (1, 2):
            combined.extend(audit(Path(f"{variant}{run}.csv")))
        q = quantiles(combined, n=100, method="inclusive")
        print(variant, "pooled p50/p95/p99 (ms)", *(round(q[i], 4) for i in (49, 94, 98)))

    with Path("pixels.csv").open(encoding="utf-8-sig") as file:
        frames = list(DictReader(file))
    if len(frames) != 240 or any(int(r["step"]) != i or int(r["changed_pixels"]) != 0
                                 or int(r["total_pixels"]) != 1920*1080 for i, r in enumerate(frames)):
        raise ValueError("Incomplete or mismatched 1080p image comparison")
