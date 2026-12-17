"""Offline synthetic engine-only baseline. No model downloads, device I/O or profile."""
import ctypes as c
import hashlib
import math
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[1]
ASSETS = ROOT / "release/免安装版"
BASE = ROOT / "build/baseline/免安装版/VoiceCore.dll"
CANDIDATE = ASSETS / "VoiceCore.dll"
N = 48000 * 3
F = c.c_float
FP = c.POINTER(F)


def digest(path):
    with path.open("rb") as source:
        h = hashlib.sha256()
        for chunk in iter(lambda: source.read(1048576), b""):
            h.update(chunk)
    return h.hexdigest().upper()


def run(version, mode):
    binary = BASE if version == "base" else CANDIDATE
    dll = c.CDLL(str(binary))
    dll.configure.argtypes = [FP, FP, c.c_wchar_p]
    dll.profileVoice.argtypes = [c.c_wchar_p, c.c_wchar_p, FP, c.c_int, c.c_int, FP]
    dll.convertClip.argtypes = [FP, c.c_int, FP, FP, c.c_wchar_p, c.c_wchar_p]
    controls = (F * 26)()
    controls[18], controls[19], controls[20], controls[25] = mode, 6, 605, 80
    params = (F * 7)(0, 0, 1, 1, 0, 0, 1)
    signal = (F * N)(*(.18 * math.sin(.031*j) + .05 * math.sin(.062*j)
                       if j % 48000 > 4000 else 0 for j in range(N)))
    runtime, directory = str(ASSETS / "onnxruntime.dll"), str(ASSETS)
    if dll.configure(controls, None, None) != 1:
        raise RuntimeError("configuration rejected")
    stats = (F * 3)()
    if dll.profileVoice(runtime, directory, signal, N, mode, stats) != 1:
        raise RuntimeError("engine profile failed")
    if not (0 < stats[0] <= stats[1] and stats[2] == (140 if mode == 1 else 90)):
        raise RuntimeError("invalid profile")
    out = (F * N)()
    if dll.convertClip(signal, N, out, params, runtime, directory) != 1:
        raise RuntimeError("offline render failed")
    if not all(math.isfinite(v) for v in out) or max(map(abs, out)) <= .0001:
        raise RuntimeError("silent or malformed output")
    print(f"BENCH RVC {version} mode={mode} threads=6 context=605 4 warmup + 20 measured"
          f" p50={stats[0]:.3f} p95={stats[1]:.3f} hop_ms={stats[2]:.0f}"
          f" input={hashlib.sha256(signal).hexdigest()} dll={digest(binary)}",
          file=sys.stderr, flush=True)
    sys.stdout.buffer.write(bytes(out))


def compare():
    if digest(BASE) != "CF3ACDD2006E6BA94C3BA120178F1E62BC8A8532C7AF5D7C451CA3EE63D7C816":
        raise RuntimeError("unverified baseline")
    pins = (ROOT / "tools/a1-assets.sha256").read_text("utf-8-sig").splitlines()
    expected = {line.split()[1]: line.split()[0] for line in pins}
    for name in ("content.onnx", "voice.onnx", "onnxruntime.dll", "DirectML.dll"):
        if digest(ASSETS / name) != expected[name]:
            raise RuntimeError("asset drift " + name)
    for mode in (1, 2):
        outputs = [subprocess.check_output([sys.executable, __file__, version, str(mode)],
                                           timeout=180) for version in ("base", "candidate")]
        if any(len(data) != N * 4 for data in outputs):
            raise RuntimeError("wrong PCM length")
        if outputs[0] != outputs[1]:
            a, b = (memoryview(data).cast("f") for data in outputs)
            raise RuntimeError(f"mode {mode} output drift max={max(abs(x-y) for x,y in zip(a,b))}")
        print(f"PASS offline RVC mode={mode} identical {N} frames SHA256 "
              + hashlib.sha256(outputs[0]).hexdigest(), flush=True)


if __name__ == "__main__":
    if len(sys.argv) == 1:
        compare()
    else:
        run(sys.argv[1], int(sys.argv[2]))
