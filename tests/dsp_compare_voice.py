"""Compare baseline and current VoiceCore on the authorized real-voice fixture. No devices."""
import ctypes as c, hashlib, math, struct, sys, wave
from pathlib import Path
F=c.c_float
def load(path):
    dll=c.CDLL(str(Path(path).resolve()))
    dll.convertClip.argtypes=[c.POINTER(F),c.c_int,c.POINTER(F),c.POINTER(F),c.c_void_p,c.c_void_p]
    return dll
if not __debug__:raise RuntimeError("Assertions required for regression tests")
if len(sys.argv)!=4:raise SystemExit("usage: dsp_compare_voice.py baseline.dll current.dll authorized.wav")
old,new=map(load,sys.argv[1:3]);assert old._handle!=new._handle
with wave.open(sys.argv[3],"rb") as w:
    assert w.getnchannels()==1 and w.getframerate()==48000 and w.getsampwidth()==2
    raw=w.readframes(w.getnframes())
sample=struct.unpack("<%dh"%(len(raw)//2),raw)
signal=(F*len(sample))(*(x/32768.0 for x in sample))
for pitch,formant in [(-3,-2),(4,2),(-5,-3),(0,3)]:
    params=(F*7)(pitch,formant,1,1,0,0,1)
    outs=[]
    for dll in (old,new):
        out=(F*len(sample))()
        assert dll.convertClip(signal,len(sample),out,params,None,None)==1
        assert all(math.isfinite(x) for x in out) and max(out)>.005
        outs.append(bytes(out))
    assert outs[0]==outs[1]
    print("PASS DSP voice",pitch,formant,len(sample),"frames",hashlib.sha256(outs[1]).hexdigest())
