"""Estimate physical callback to real CABLE Output delivery via normalized correlation.
No microphone samples are used as an output substitute. Ignore silent and ambiguous windows.
"""
import sys
import numpy as np
from scipy.io import wavfile
from scipy.signal import correlate
for stem in sys.argv[1:]:
    pts,source,tc=np.loadtxt(stem+'-pts.csv',delimiter=',').T
    arrival=np.loadtxt(stem+'-cable.csv',delimiter=',')[:,0]
    ref=np.fromfile(stem+'-reference.f32','<f4').astype(float)
    rate,cable=wavfile.read(stem+'-cable.wav')
    assert len(cable)==240*len(arrival) and rate==48000
    cable=cable.astype(float)/32768
    rows=[]
    for i in range(0,len(pts)-20,5):
        if tc[i]<500 or tc[i]>arrival[-1]-400 or source[i]<0:continue
        n=2400
        x=ref[int(pts[i]):int(pts[i])+n].copy()
        x-=x.mean()
        if x.std()<.00025:continue
        lo=np.searchsorted(arrival,tc[i]-15)*240
        y=cable[lo:lo+n+48*300]
        cc=correlate(y,x,mode='valid')/(np.linalg.norm(x)*np.sqrt(np.maximum(1e-12,correlate(y*y,np.ones(n),'valid'))))
        k=int(np.argmax(cc))
        if cc[k]<.65:continue
        origin=tc[np.searchsorted(pts,source[i],side='right')-1]
        end=arrival[(lo+k)//240]
        rows.append([origin,end,end-origin,cc[k],end-tc[i]])
    if len(rows):
        print(stem,len(rows),np.percentile(np.array(rows)[:,2:],[5,50,95],axis=0))
        np.savetxt(stem+'-matches.csv',rows,fmt='%.4f',delimiter=',',header='mic_ms,cable_ms,delta_ms,correlation,postprocess_to_read_ms',comments='')
    else: print(stem,'no matches')

