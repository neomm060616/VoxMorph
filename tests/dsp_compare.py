"""Compare two Windows x64 VoiceCore builds on generated signals. No devices."""
import ctypes as c, math, hashlib, sys
from pathlib import Path
N=48000*3
F=c.c_float
def load(path):
    dll=c.CDLL(str(Path(path).resolve()))
    dll.convertClip.argtypes=[c.POINTER(F),c.c_int,c.POINTER(F),c.POINTER(F),c.c_void_p,c.c_void_p]
    return dll
if not __debug__:raise RuntimeError("Assertions required for regression tests")
old,new=map(load,sys.argv[1:3])
assert old._handle != new._handle
signal=(F*N)(*(.23*math.sin(.015*j+1e-7*j*j)+.06*math.sin(.043*j) if j%24000>1800 else 0 for j in range(N)))
for pitch,formant in [(4,2),(-5,-3),(0,3)]:
    params=(F*7)(pitch,formant,1,1,0,0,1)
    outputs=[]
    for dll in (old,new):
        out=(F*N)()
        assert dll.convertClip(signal,N,out,params,None,None)==1
        assert all(math.isfinite(x) for x in out) and max(out)>.01
        outputs.append(bytes(out))
    assert outputs[0]==outputs[1]
    print("PASS DSP", pitch,formant,N,"frames",hashlib.sha256(outputs[1]).hexdigest())
