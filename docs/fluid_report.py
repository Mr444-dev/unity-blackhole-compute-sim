"""Check the ABBA run and summarize the interior of each measured block."""
import csv
import math
from pathlib import Path
import sys


def report(path):
    with path.open(encoding='utf-8-sig', newline='') as stream:
        samples = list(csv.DictReader(stream))
    if len(samples) != 4*840:
        raise ValueError('Expected four blocks of 840 steps')
    grouped = {False: [], True: []}
    for block, active in enumerate([False, True, True, False]):
        rows = samples[840*block:840*(block+1)]
        for index, row in enumerate(rows):
            if row['fluid'] != str(active) or int(row['step']) != index:
                raise ValueError(f'Unexpected mode or index in block {block}')
            gpu = float(row['gpu_ms'])
            if not math.isfinite(gpu) or gpu < 0:
                raise ValueError('Invalid GPU timing')
            if gpu > 0 and 30 <= index < 830:
                grouped[active].append(gpu)
    for active, times in grouped.items():
        times.sort()
        if not times:
            raise ValueError('No valid GPU times')
        yield [active,len(times),*[round(times[math.ceil(q*len(times))-1],3) for q in (.5,.95,.99)]]


if __name__ == '__main__':
    for record in report(Path(sys.argv[1]) if len(sys.argv)>1 else Path(__file__).with_name('fluid.csv')):
        print(record)
