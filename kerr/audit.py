"""Validate the specific 128 x 128 HARMPI torus run before rendering."""
import csv
from pathlib import Path
import sys
import numpy as np

def measure(path):
    with path.open('rb') as f:
        time = float(f.readline().split()[0])
        cells = np.fromfile(f,'<f4').reshape(16384,42)
    if not np.isfinite(cells).all() or np.min(cells[:,9:11]) <= 0:
        raise ValueError(f'Invalid primitives in {path}')
    if not np.array_equal(np.unique(cells[:,0]*128 + cells[:,1]),np.arange(16384)):
        raise ValueError(f'Incomplete grid in {path}')
    dot = lambda i: (cells[:,i:i+4].astype(float)*cells[:,i+4:i+8]).sum(axis=1)
    b2 = dot(27)
    error = np.abs(dot(19)+1)
    return time, cells[:,9].max(), cells[:,10].max(), np.abs(cells[:,18]).max(), b2.min(), b2.max(), error.max()

if __name__ == '__main__':
    rows = [measure(path) for path in sorted(Path(sys.argv[1]).glob('dump[0-9][0-9][0-9]'))]
    rows = list({row[0]:row for row in rows}.values())
    if len(rows)!=25 or rows[0][0]!=0 or rows[-1][0]!=12 or min(np.diff([r[0] for r in rows]))<=0:
        raise ValueError('Expected 25 unique increasing samples from 0 to 12 M')
    with open('physics.csv','w',newline='') as f:
        writer=csv.writer(f)
        writer.writerow(['time_M','max_density','max_internal_energy','max_abs_divB','min_b_squared','max_b_squared','max_u_norm_error'])
        writer.writerows(rows)
