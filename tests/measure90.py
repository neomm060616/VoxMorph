import numpy as np,ctypes as c,pathlib,json,time,subprocess
from scipy.io import wavfile
import sys
base=pathlib.Path(sys.argv[1])
out=pathlib.Path(sys.argv[2])
out.mkdir(exist_ok=True)
d=c.CDLL(str(pathlib.Path('build/VoiceCore.dll').resolve()))
ptr=lambda x:c.c_void_p(x.ctypes.data)
def decode(f):
 x=np.zeros(720000,'f');n=d.decodeFile(str(f.resolve()),ptr(x),len(x));assert n>0;return x[:n]
def render(x,p):
 y=np.zeros_like(x);z=np.zeros(6);assert d.render90(ptr(x),len(x),ptr(p),ptr(y),ptr(z));assert np.isfinite(y).all();return y,z
def rms(x):return np.mean(x.astype(float)**2)**.5
def wav(name,x):wavfile.write(out/(name+'.wav'),48000,(np.clip(x,-1,1)*32767).astype('int16'))
def voice(x):
 w=np.zeros((len(x)//240+1,68),'f');ft=c.c_int()
 n=d.worldFrames(ptr(x),len(x),ptr(w),len(w),c.byref(ft));assert n>0
 return np.median(w[w[:,2]>0,1]),20*np.log10(rms(x))
p=np.array(json.loads((out/'zf_xiaobei.json').read_text())['p'],'f')
x=decode(base/'zm_yunxi.wav');b=decode(base/'zf_xiaobei.wav')
x.tofile('build/source.bin');p.tofile('build/profile.bin')
subprocess.run([str(pathlib.Path('build/matchTest.exe').resolve())],cwd='build',check=True)
start=time.process_time();y,z=render(x,p);cpu=(time.process_time()-start)/(len(x)/48000)*100
r=np.fromfile('build/realtime.bin','f')
print('n, CPU single-core, stats',len(y),cpu,z)
print('offline f0/dB',voice(y),'callback f0/dB',voice(r),'delta rms',rms(r-y),'peak',max(abs(r-y)))
for name,a in [('A-原声',x),('B-目标',b),('C-匹配',y),('D-实时回调',r),('E-差异',r-y)]:wav(name,a)
for i,v in enumerate([2,-2,60,0,60,80,85,0,0]):
 q=p.copy();q[i]=v;w,_=render(x,q);print('control',i,'rms delta',rms(y-w));assert rms(y-w)>1e-6
 if i==8:print('zero bypass delta',rms(x-w))
for f in sorted(out.glob('z*.json')):
 obj=json.loads(f.read_text());print(f.name,f.stat().st_size,round(obj['p'][0],3),round(obj['p'][1],3),round(max(map(abs,obj['p'][15:79])),3),obj['pairs'])

tone=(.1*np.sin(2*np.pi*220*np.arange(144000)/48000)).astype('f')
q=np.zeros(80,'f');q[:12]=[12,0,100,0,0,0,0,0,100,150,220,300]
w,z=render(tone,q);print('220+12',np.argmax(abs(np.fft.rfft(w[24000:120000])))/2,len(w),z)
for v in [-3,0,3]:
 q[0]=0;q[1]=v
 w,_=render(x,q)
 a=abs(np.fft.rfft(w))**2;freq=np.fft.rfftfreq(len(w),1/48000);print('formant',v,'centroid',np.sum(freq*a)/np.sum(a))

for bus in ['B1','B2']:
 for test in ['control','zero','emergency','switch','fault','disconnect']:
  tag=test+'-'+bus
  a=np.fromfile('build/'+tag+'.bin','f').reshape(-1,2)
  assert a.shape==(240,2)
  assert (np.max(np.abs(a))>0)==(test=='control')
  wav(tag,a)
