"""No devices or recordings: exercise the shipped native engine with a harmonic probe."""
import ctypes as c, math, os, sys
from pathlib import Path
root=Path(sys.argv[1]).resolve()
dllpath=os.add_dll_directory(str(root))
dll=c.CDLL(str(root/'VoiceCore.dll'))
fp=c.POINTER(c.c_float)
dll.configure.argtypes=[fp,fp,c.c_wchar_p]
dll.mixSettings.argtypes=[fp,c.c_int]
dll.convertClip.argtypes=[fp,c.c_int,fp,fp,c.c_wchar_p,c.c_wchar_p]
N=48000
def arr(*x):return (c.c_float*len(x))(*x)
probe=arr(*[sum(.18/j*math.sin(math.tau*j*175*i/N) for j in range(1,12))*(.7+.3*math.cos(i*.0006)) for i in range(N)])
def render(pitch,formant,ai):
    k=arr(0,0,0,0,0,0,0,0,-48,0,-18,3,0,-1,formant if ai else 0,0,0,0,1,2,605,0,0,4,2,0)
    if not dll.configure(k,None,None):raise RuntimeError('configure')
    dll.mixSettings(arr(0,0,0,pitch,-65,0,20),1)
    y=(c.c_float*N)()
    if not dll.convertClip(probe,N,y,arr(pitch,formant,1,0,0,0,1),str(root/'onnxruntime.dll') if ai else None,str(root) if ai else None):raise RuntimeError('conversion')
    if not all(math.isfinite(v) for v in y) or max(map(abs,y))<.0001:raise RuntimeError('empty')
    return y
def diff(a,b):return math.sqrt(sum((x-y)**2 for x,y in zip(a,b))/N)
for ai in (False,True):
    a=render(2,0,ai)
    p=diff(a,render(8,0,ai))
    f=diff(a,render(2,4,ai))
    noise=diff(a,render(2,0,ai))
    print('RVC CPU' if ai else 'DSP','RMS differences pitch/formant/repeat',p,f,noise,flush=True)
    if min(p,f)<=noise*1.2+1e-6:raise RuntimeError('not distinct from repeat variation')
