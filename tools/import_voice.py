"""Local, explicitly approved RVC v2/40k/F0 & FAISS import. Never loads remote files."""
from pathlib import Path
import hashlib, sys
import numpy as np
source = Path(sys.argv[1])
target = Path(sys.argv[2])
if source.suffix.lower() == ".index":
    import faiss
    idx = faiss.read_index(str(source))
    if idx.d != 768 or not 0 < idx.ntotal <= 2000000:
        raise ValueError("expected 768 features")
    if hasattr(idx, "make_direct_map"):
        idx.make_direct_map()
    rows = np.array([idx.reconstruct(int(i)) for i in
        np.linspace(0,idx.ntotal-1,min(idx.ntotal,4096),dtype=int)],dtype="<f4")
    if not np.isfinite(rows).all() or np.abs(rows).max() > 100:
        raise ValueError("invalid index")
    rows.tofile(target/"features.f32")
    sys.exit(0)
lib = Path(__file__).with_name("synth_modules.py")
if hashlib.sha256(lib.read_bytes()).hexdigest() != "a844252a015e05431cb7cd009dc8cc8b0a4237289dc12144e562175176bda06a":
    raise ValueError("mobile-rvc module changed")
import torch
from importlib.util import module_from_spec, spec_from_file_location
spec=spec_from_file_location("synth_modules",lib)
synth=module_from_spec(spec)
spec.loader.exec_module(synth)
MobileSynth=synth.MobileSynth
torch.set_num_threads(4)
data=torch.load(str(source),map_location='cpu',weights_only=True)
if data.get("version")!="v2" or int(data.get("f0",1))!=1 or int(data["config"][-1])!=40000:
    raise ValueError("expected v2/40k/f0")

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
    torch.onnx.export(net,inputs,str(target/'voice.onnx'),input_names=['phone','pitch','noise','source'],output_names=['audio'],opset_version=17,dynamo=False)
    import onnxruntime as ort
    import numpy as np
    sess=ort.InferenceSession(str(target/'voice.onnx'),providers=['CPUExecutionProvider'])
    out=sess.run(None,{i.name:v.numpy() for i,v in zip(sess.get_inputs(),inputs)})[0]
    print(out.shape,'max error',np.max(np.abs(net(*inputs).numpy()-out)))

    if out.size!=9600 or not np.isfinite(out).all(): raise ValueError("bad output")
