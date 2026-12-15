"""Restore FP32 convolution kernels from quantized weights for Windows CPU."""
import onnx, numpy as np
from onnx import numpy_helper as nh
m=onnx.load("content.onnx")
g=m.graph
nodes=list(g.node)
init={x.name:nh.to_array(x) for x in g.initializer}
def consumer(k):
    result=[n for n in nodes if k in n.input]
    assert len(result)==1
    return result[0]
for node in nodes:
    if node.op_type!='ConvInteger':continue
    x,w,_,z=node.input
    weight=(init[w].astype('f')-init[z])*init[w.replace('_quantized','_scale')]
    name=w+'_float'
    g.initializer.append(nh.from_array(weight,name))
    cast=consumer(node.output[0])
    scale=consumer(cast.output[0])
    assert cast.op_type=='Cast' and scale.op_type=='Mul'
    scale.output[0],node.output[0]=node.output[0]+'_unused',scale.output[0]
    node.op_type='Conv'
    del node.input[:]
    node.input.extend([x.removesuffix('_quantized'),name])

keep={o.name for o in g.output}
kept=[]
for n in nodes[::-1]:
    if any(o in keep for o in n.output):
        kept.append(n)
        keep.update(n.input)
initial=[n for n in g.initializer if n.name in keep]
del g.node[:];g.node.extend(kept[::-1])
del g.initializer[:];g.initializer.extend(initial)
onnx.checker.check_model(m)
onnx.save(m,'content_cpu.onnx')

