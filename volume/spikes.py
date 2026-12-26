"""Report queue outliers without dropping frames or summing marginal quantiles."""
from pathlib import Path
import sys
from statistics import median, quantiles
from gpu_report import read_capture


def audit(path):
    rows = list(read_capture(path))
    total = [r[2] for r in rows]
    spikes = [i for i, t in enumerate(total) if t > 12]
    print(f"{path.name}: p99 {quantiles(total, n=100, method='inclusive')[98]:.3f}, "
          f"max {max(total):.3f} ms, >12 ms {len(spikes)}/{len(rows)}")
    for start, (solver, _, _) in enumerate(rows):
        if solver <= 3 or (start and rows[start - 1][0] > 3):
            continue
        stop = start + 1
        while stop < len(rows) and rows[stop][0] > 3:
            stop += 1
        burst = rows[start:stop]
        rest = rows[:start] + rows[stop:]
        print(f"  solver >3 ms, frames {start+240}..{stop+239}, "
              f"{sum(x[2] > 12 for x in burst)} above combined budget")
        for label, group in (("burst", burst), ("rest", rest)):
            if group:
                print(label, "solver / trace median", *(round(median(c), 3)
                      for c in list(zip(*group))[:2]))
    return len(spikes)


if __name__ == "__main__":
    files = [Path(p) for p in sys.argv[1:]] or sorted(Path("tail").glob("*.csv"))
    for path in files:
        if path.name != "pixelsLean.csv":
            audit(path)
