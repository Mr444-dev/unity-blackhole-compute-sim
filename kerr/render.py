"""Run from kerr/ with the HARMPI dumps directory as argument."""
from pathlib import Path
import sys, subprocess, csv
import numpy as np
import moderngl as gl
from PIL import Image, ImageDraw, ImageFont

def grid(file):
    with file.open('rb') as f:
        time = float(f.readline().split()[0])
        data = np.fromfile(f, '<f4').reshape(128*128,-1)
    assert np.isfinite(data).all() and data.shape[1]==42
    cells = np.empty((128,128,data.shape[1]),np.float32)
    cells[data[:,0].astype(int),data[:,1].astype(int)] = data
    r = cells[:,0,6]
    mu = np.cos(cells[0,:,7])
    ri = np.interp(np.geomspace(1.44,40,512),r,np.arange(128))
    mi = np.interp(np.linspace(-1,1,512),mu[::-1],np.arange(128)[::-1])
    rho = cells[:,:,9]
    bsq = np.sum(cells[:,:,27:31]*cells[:,:,31:35],axis=-1)
    fields = np.stack([rho,np.sqrt(np.maximum(0,bsq))],axis=2)
    def sample(x,values):
        i = x.astype(int)
        return values[i]+(values[np.minimum(i+1,127)]-values[i])*(x-i)[:,None,None]
    return time,sample(mi,sample(ri,fields).transpose(1,0,2)).astype('f4')

W,H=1920,1080
ctx=gl.create_standalone_context(require=430)
program=ctx.program(vertex_shader="""#version 430
void main(){gl_Position=vec4((gl_VertexID==1?3.:-1.),(gl_VertexID==2?3.:-1.),0.,1.);}""",
                    fragment_shader=Path('ray.frag').read_text())
vao=ctx.vertex_array(program,[])
tex=ctx.texture((512,512),2,dtype='f4')
tex.repeat_x=tex.repeat_y=False
tex.use()
target=ctx.simple_framebuffer((W,H))
target.use()
program['size']=(W,H)
print(ctx.info['GL_RENDERER'],flush=True)
files=sorted(Path(sys.argv[1]).glob('dump[0-9][0-9][0-9]'))
frames=sorted(dict(grid(file) for file in files).items())
times=np.array([t for t,_ in frames])
assert np.all(np.diff(times)>0)
def draw(u):
    t=times[0]+u*(times[-1]-times[0])
    i=min(len(times)-2,max(0,np.searchsorted(times,t)-1))
    w=(t-times[i])/(times[i+1]-times[i])
    tex.write((frames[i][1]*(1-w)+frames[i+1][1]*w).astype('f4'))
    program['angle']=.94+.54*u
    program['phase']=t
    program['scale']=34.-13.*u
    query=ctx.query(time=True)
    with query:
        vao.render(vertices=3)
    ms=query.elapsed/1e6
    img=Image.frombytes('RGB',(W,H),target.read()).transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    pen=ImageDraw.Draw(img)
    for y,label,sz in [(68,'KERR   /   0.90 M',35),(118,'HARMPI     /     AXISYMMETRIC GRMHD',21),(982,f'TIME   {t:06.2f} M      /      INCLINATION   {np.degrees(program["angle"].value):.1f} deg',23)]:
        pen.text((80,y),label,font=ImageFont.truetype('consola.ttf',sz),fill='#ffd29e',stroke_width=1,stroke_fill='#090e15')
    return img,ms

img,_=draw(.6)
img.save('kerr.jpg',quality=94)
if '--preview' in sys.argv:sys.exit()
assert len(frames)==25 and times[-1]==12
for _ in range(12):draw(0)
out=subprocess.Popen(['ffmpeg','-loglevel','error','-y','-f','rawvideo','-pix_fmt','rgb24','-s','1920x1080','-r','24','-i','-','-c:v','libx264','-threads','4','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart','Kerr.mp4'],stdin=subprocess.PIPE)
samples=[]
with open('gpu.csv','w',newline='') as f:
    writer=csv.writer(f)
    writer.writerow(['frame','gpu_draw_ms'])
    for j in range(360):
        img,ms=draw(j/359)
        out.stdin.write(img.tobytes())
        writer.writerow([j,ms])
        samples.append(ms)
out.stdin.close()
assert out.wait()==0
print(np.percentile(samples,[50,95,99]))
