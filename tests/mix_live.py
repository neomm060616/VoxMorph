"""Opt-in physical mic -> CABLE diagnostic, optionally play a local test WAV.
Run python tests/mix_live.py build Realtek [path.wav]. No recording or monitor playback.
"""
import ctypes as c
from pathlib import Path
import sys, time, winsound

folder=Path(sys.argv[1]).resolve()
core=c.CDLL(str(folder/'VoiceCore.dll'))
assert core.scan()==0
def find(inp,part):
    buf=c.create_unicode_buffer(512)
    for i in range(256):
        if not core.endpoint(inp,i,buf,0):break
        if part.lower() in buf.value.lower() and (not inp or 'cable' not in buf.value.lower()):
            return i
    raise ValueError(part)
mic=find(1,sys.argv[2])
cable=find(0,'CABLE Input')
params=(c.c_float*7)(-3,-2,.9,1,1,0,1)
levels=(c.c_float*8)()
data=(c.c_float*3)()
stats=(c.c_double*24)()
ms=c.c_float()
blocks=c.c_int()
for ai in (False,True):
    knobs=(c.c_float*7)(0,0,0,4,-54,0,20)
    core.mixSettings(knobs,0)
    # Intentionally invalid monitor. Must leave the send branch active.
    assert core.startEngine(mic,cable,cable,params,str(folder/'onnxruntime.dll'),str(folder) if ai else None)==0
    try:
        for i in range(300):
            time.sleep(.1)
            core.stats(stats)
            assert not stats[4],stats[4]
            if not ai or core.aiStatus(c.byref(ms),c.byref(blocks))==3:break
        else:raise RuntimeError('startup timeout')
        core.change(params,0,1,1)
        assert core.beginCheck()
        if len(sys.argv)>3:
            winsound.PlaySound(sys.argv[3],winsound.SND_FILENAME|winsound.SND_ASYNC|winsound.SND_NODEFAULT)
        maxima=[0]*8
        for i in range(80):
            time.sleep(.1)
            core.readMeters(levels)
            maxima=list(map(max,maxima,levels))
            k=core.checkState(data)
            if k!=1:break
        core.stats(stats)
        print('AI' if ai else 'DSP','GPU',core.gpuActive(),'check',k,list(data),'peaks',maxima[1::2],'fault/under',stats[4],stats[16],flush=True)
        assert not maxima[7] and not stats[4]
        core.mixSettings(knobs,1)
        time.sleep(.15)
        core.readMeters(levels)
        assert not core.beginCheck() and not levels[4] and not levels[5]
        print('mute OK',flush=True)
    finally:
        if len(sys.argv)>3:winsound.PlaySound(None,0)
        core.halt()
