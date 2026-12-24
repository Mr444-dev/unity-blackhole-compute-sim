"""Run in a fresh pinned checkout of HARMPI on Windows."""
from pathlib import Path
import subprocess as sp,sys
if Path("dumps").exists() or sp.check_output(["git","rev-parse","HEAD"],text=True).strip() != "d2673a9231a1d106c479b36b49fd5832a2ffe1fa":
    raise SystemExit("Use a fresh pinned checkout without restart files")
def edit(path,a,b):
 p=Path(path)
 s=p.read_bytes().replace(a.encode(),b.encode())
 p.write_bytes(s)
edit('init.c','tf = 10000.0','tf = 12.0')
edit('init.c','DTd = 10.','DTd = 0.5')
edit('main.c','system("mkdir -p dumps images")','(void)0')
edit('init.c','Rout = 1e5','Rout = 60.')
edit('init.c','Rin = 0.87','Rin = 0.78')
for d in ['dumps','images']:Path(d).mkdir(exist_ok=True)
src=Path('makefile').read_text().split('SRCS =')[1].split('mpi.c')[0].replace(chr(92),' ').split()+['mpi.c']
sp.run([sys.executable,'-m','ziglang','cc','-O2','-fcommon','-w',*src,'-o','harm.exe'],check=True)
with open('run.log','w') as log:sp.run(['./harm.exe'],stdout=log,stderr=log,check=True)
