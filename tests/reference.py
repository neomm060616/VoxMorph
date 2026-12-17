"""Run from project root after build. Input folder contains ref.wav, line0.wav and line1.wav."""
import ctypes as c, numpy as np, sys, time, json
from pathlib import Path
from scipy.io import wavfile
folder=Path(sys.argv[1]).resolve()
base=Path(sys.argv[2] if len(sys.argv)>2 else 'build').resolve()
lib=c.CDLL(str(base/'VoiceCore.dll'))
dll=str(base/'onnxruntime.dll')
ptr=lambda a:c.c_void_p(a.ctypes.data)
def load(name):
    data=np.zeros(48000*16,'f')
    n=lib.decodeFile(str(folder/name),ptr(data),len(data))
    assert 0<n<len(data)
    return data[:n]
def embed(x):
    vec=np.zeros(256,'f')
    t=time.perf_counter()
    assert lib.embedVoice(dll,str(base),ptr(x),len(x),ptr(vec))
    print('embed ms',round(1000*(time.perf_counter()-t)),flush=True)
    return vec
def similarity(a,b):
    return float(a@b/(np.linalg.norm(a)*np.linalg.norm(b)))
ref=load('ref.wav')
target=embed(ref)
target.tofile(folder/'id.bin')
(folder/'voice.json').write_text(json.dumps(target.tolist()))
reopen=np.array(json.loads((folder/'voice.json').read_text()),'f')
assert np.array_equal(target,reopen)
params=np.array([-3,-2,.9,1,1,0,1],'f')
def convert(x,vector,db=0):
    k=np.zeros(26,'f')
    k[19]=1;k[24]=2;k[2]=db
    lib.configure(ptr(k),ptr(vector),None)
    y=np.zeros_like(x)
    t=time.perf_counter()
    assert lib.convertClip(ptr(x),len(x),ptr(y),ptr(params),dll,str(base))
    print('render ms',round(1000*(time.perf_counter()-t)),len(x)/48000,flush=True)
    assert np.isfinite(y).all() and y.std()>.001
    return y
def save(name,x):
    wavfile.write(folder/(name+'.wav'),48000,(np.clip(x,-1,1)*32767).astype('int16'))
for i in range(2):
    x=load('line%d.wav'%i)
    y=convert(x,reopen)
    save('out%d'%i,y)
    print('cosine source,converted to ref',similarity(embed(x),target),similarity(embed(y),target),flush=True)
    if i==0:
        z=convert(x,target,-6)
        save('down6',z)
        print('gain delta',20*np.log10(z.std()/y.std()),flush=True)
