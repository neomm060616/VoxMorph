"""Development only. Run from directory containing verified upstream synth_modules.py and voice.pth."""
import sys, hashlib
from pathlib import Path
for file,digest in [('synth_modules.py','a844252a015e05431cb7cd009dc8cc8b0a4237289dc12144e562175176bda06a'),('voice.pth','5e5ea6e998cf5ea3dddef479166ddfe13c04eccff40288a6fd0149a6f2d5478b')]:
    if hashlib.sha256(Path(file).read_bytes()).hexdigest()!=digest: raise ValueError(file)
sys.path.insert(0,str(Path.cwd()))
import torch
from synth_modules import MobileSynth
torch.set_num_threads(4)
data=torch.load('voice.pth',map_location='cpu',weights_only=True)
weights={k:v.float() for k,v in data['weight'].items()}
class Voice(MobileSynth):
    def forward(self,phone,pitch,noise,source):
        mean,logs=self.enc_p(phone,pitch)
        z=self.flow.reverse(mean+torch.exp(logs)*noise*0.4,self.speaker)
        har=torch.tanh(source*self.scale+self.bias)
        return self.dec(z[:,:,-24:],har,self.speaker)
net=Voice(data['config'],768).eval()
net.load_state_dict({k:v for k,v in weights.items() if k in net.state_dict()})
net.register_buffer('speaker',weights['emb_g.weight'][:1,:,None])
net.register_buffer('scale',weights['dec.m_source.l_linear.weight'].reshape(1))
net.register_buffer('bias',weights['dec.m_source.l_linear.bias'].reshape(1))
inputs=(torch.zeros(1,60,768),torch.ones(1,60,dtype=torch.long),torch.randn(1,192,60),torch.randn(1,1,9600))
with torch.no_grad():
    torch.onnx.export(net,inputs,'voice.onnx',input_names=['phone','pitch','noise','source'],output_names=['audio'],opset_version=17,dynamo=False)
    import onnxruntime as ort
    import numpy as np
    sess=ort.InferenceSession('voice.onnx',providers=['CPUExecutionProvider'])
    out=sess.run(None,{i.name:v.numpy() for i,v in zip(sess.get_inputs(),inputs)})[0]
    print(out.shape,'max error',np.max(np.abs(net(*inputs).numpy()-out)))

