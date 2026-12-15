"""Optional Windows WASAPI probe. No recording. Set VOX_TEST_MIC to an input substring."""
import ctypes as c, os, time, pathlib, sys
folder=pathlib.Path(sys.argv[1]).resolve()
core=c.CDLL(str(folder/'VoiceCore.dll'))
assert not core.scan()
buf=c.create_unicode_buffer(512)
def names(i):
 d={}
 while core.endpoint(i,len(d),buf,0):
  d[len(d)]=buf.value
 return d
inputs=names(1)
print(inputs,names(0),flush=True)
sel=os.environ['VOX_TEST_MIC'].lower()
i=next(i for i,n in inputs.items() if sel in n.lower() and 'cable' not in n.lower())
par=(c.c_float*7)(-3,-2,.9,1,1,0,1)
metrics=(c.c_double*24)()
for mode in ['DSP','RVC','DSP']:
 r=core.start(i,-1,-1,par) if mode=='DSP' else core.startEngine(i,-1,-1,par,str(folder/'onnxruntime.dll'),str(folder))
 assert r==0,r
 try:
  ms=c.c_float();blocks=c.c_int();states=set();times={}
  for j in range(450 if mode=='RVC' else 25):
   time.sleep(.1)
   states.add(core.aiStatus(c.byref(ms),c.byref(blocks)))
   if blocks.value:times[blocks.value]=ms.value
   core.stats(metrics)
   if metrics[4]:break
  print(mode,'phase',states,'pts',metrics[3],'fault',metrics[4],'blocks',blocks.value,'callbackP95',metrics[23],flush=True)
  if times:print([round(v) for v in list(times.values())[-32:]])
  if times:print("worker ms min mean max",min(times.values()),sum(times.values())/len(times),max(times.values()),flush=True)
  assert not metrics[4] and metrics[3]>48000
  if mode=='RVC':assert 3 in states
  else:assert states=={0}
 finally:core.halt()



