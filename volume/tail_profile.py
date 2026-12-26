"""Audit fixed 240-step loops. Compute percentiles from paired GPU endpoints."""
from pathlib import Path
from statistics import median, quantiles
import sys

from gpu_report import read_capture


def p(series, rank):
    return quantiles(series, n=100, method="inclusive")[rank-1]


def describe(paths):
    rows = []
    for path in paths:
        capture = list(read_capture(Path(path)))
        rows.extend(capture)
        print(path, "combined p99", round(p([r[2] for r in capture], 99), 4))
    total = [r[2] for r in rows]
    print("Combined p50 / p95 / p99", *(round(p(total, rank), 4) for rank in [50, 95, 99]))
    print("Trace p99",round(p([r[1] for r in rows],99),4))
    tail = p(total, 99)
    slow = [i for i, t in enumerate(total) if t >= tail]
    print("At or above p99:", len(slow), "in second half:", sum(i % 240 >= 120 for i in slow))
    print("Median solver / trace in tail:", *(round(median(rows[i][k] for i in slow), 4) for k in (0, 1)))
    print("Median solver / trace overall:", *(round(median(r[k] for r in rows), 4) for k in (0, 1)))
    print("Loop phase | solver p50 | trace p50 | total p99 | tail count")
    for start in range(0, 240, 40):
        ids = [i for i in range(len(rows)) if start <= i % 240 < start + 40]
        phase = [rows[i] for i in ids]
        print(f"{start:03d}..{start+39:03d}",
              *(round(median(r[k] for r in phase), 4) for k in (0, 1)),
              round(p([r[2] for r in phase], 99), 4),
              sum(total[i] >= tail for i in ids))


if __name__ == "__main__":
    if sys.argv[1:]:
        describe(sys.argv[1:])
    else:
        import csv
        for group in ("prior", "lean", "batchPrior", "batchLean"):
            describe([f"tail/{group}{letter}.csv" for letter in "ABCD"])
        with open("tail/pixelsLean.csv", newline="") as file:
            pixels = list(csv.reader(file))[1:]
        if pixels != [[str(i), "0", "2073600"] for i in range(240)]:
            raise ValueError("Unexpected RGBA8 comparison")
