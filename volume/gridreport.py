"""Summarize binary snapshots emitted by -recordKerr."""
import numpy as np
from pathlib import Path
import sys
import csv

root=Path(sys.argv[1])
writer=csv.writer(sys.stdout,lineterminator='\n')
writer.writerow(['step','mass','min_D','max_D','rms_divB','peak_abs_divB','azimuth_contrast','max_transverse_B'])
for n in [1,40,80,120,160,200,240]:
    d=np.fromfile(root/f'state{n}.bin','<f4').reshape(32,64,64,8).astype(float)
    if not np.isfinite(d).all() or d[...,0].min()<=0:
        raise ValueError(f'Invalid state at {n}')
    div=sum(np.roll(d[...,4+i],-1,2-i)-np.roll(d[...,4+i],1,2-i) for i in range(3))[1:-1,1:-1,1:-1]
    mass=d[...,0]
    contrast=np.mean(abs(mass-np.rot90(mass,axes=(1,2))))/mass.mean()
    writer.writerow([n,*[f'{x:.7g}' for x in (mass.sum()/8,mass.min(),mass.max(),np.sqrt(np.mean(div**2)),abs(div).max(),contrast,np.max(abs(d[...,4:6])))]] )
