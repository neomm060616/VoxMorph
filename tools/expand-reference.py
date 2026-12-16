"""Fold static weight-only DQ nodes once for ORT CPU streaming."""
import sys
from pathlib import Path
import numpy as np
import onnx
from onnx import numpy_helper

for file in ("dit_40ms.onnx","vocoder.onnx"):
    graph=onnx.load(Path(sys.argv[1])/file)
    g=graph.graph
    weights={i.name:i for i in g.initializer}
    folded=set()
    for node in list(g.node):
        if node.op_type!="DequantizeLinear" or not all(i in weights for i in node.input):continue
        w,s,z=[numpy_helper.to_array(weights[i]) for i in node.input]
        shape=[1]*w.ndim
        axis=next((a.i for a in node.attribute if a.name=="axis"),1)
        if s.size>1:shape[axis]=-1
        data=(w.astype(np.float32)-z.reshape(shape))*s.reshape(shape)
        g.initializer.append(numpy_helper.from_array(data,node.output[0]))
        folded.update(node.input)
        g.node.remove(node)
    used={i for n in g.node for i in n.input}
    for key in folded-used:g.initializer.remove(weights[key])
    onnx.checker.check_model(graph)
    onnx.save(graph,Path(sys.argv[2])/file)
    print(file,len(folded))
