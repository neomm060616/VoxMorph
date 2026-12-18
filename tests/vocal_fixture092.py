# -*- coding: utf-8 -*-
# Build local acceptance fixtures for the AI vocal extraction walkthrough.
# Usage: python vocal_fixture092.py <outdir> [voice.wav] [music.wav]
import math, os, sys, wave
import numpy as np


def read_wav(path):
    with wave.open(path, "rb") as w:
        ch = w.getnchannels()
        rate = w.getframerate()
        sw = w.getsampwidth()
        raw = w.readframes(w.getnframes())
    if sw != 2:
        raise ValueError("PCM16 only")
    x = np.frombuffer(raw, dtype="<i2").astype(np.float32) / 32768.0
    if ch > 1:
        x = x.reshape(-1, ch).mean(axis=1)
    return x, rate


def write_wav(path, x, rate=48000):
    x = np.clip(np.asarray(x, dtype=np.float32), -1, 1)
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(rate)
        w.writeframes(np.round(x * 32767).astype("<i2").tobytes())


def main():
    out = sys.argv[1]
    os.makedirs(out, exist_ok=True)
    here = os.path.dirname(os.path.abspath(__file__))
    repo = os.path.dirname(here)
    voice_path = sys.argv[2] if len(sys.argv) > 2 else os.path.join(repo, "release", "免安装版", "默认音源", "参考人声", "zm_yunxi.wav")
    music_path = sys.argv[3] if len(sys.argv) > 3 else os.path.join(repo, "release", "免安装版", "默认音源", "伴奏", "像素.wav")
    voice, sr = read_wav(voice_path)
    if sr != 48000:
        raise ValueError("voice must be 48k")
    write_wav(os.path.join(out, "voice.wav"), voice)
    music, msr = read_wav(music_path)
    if msr != 48000:
        raise ValueError("music must be 48k")
    n = len(voice)
    m = np.zeros(n, dtype=np.float32)
    k = min(n, len(music))
    m[:k] = music[:k]
    write_wav(os.path.join(out, "mix_music.wav"), voice * 0.95 + m * 0.30)
    rng = np.random.default_rng(20261218)
    noise = rng.standard_normal(n).astype(np.float32)
    # simple one-pole low-pass to make the noise more fan-like
    a = 0.98; y = 0.0; low = np.empty(n, dtype=np.float32)
    for i in range(n):
        y = a * y + (1 - a) * noise[i]
        low[i] = y
    low = low / (np.max(np.abs(low)) + 1e-9)
    write_wav(os.path.join(out, "mix_fan.wav"), voice + low * 0.12)
    write_wav(os.path.join(out, "fan_only.wav"), low * 0.2)
    write_wav(os.path.join(out, "silence.wav"), np.zeros(48000 * 3, dtype=np.float32))
    long = 0.2 * np.sin(2 * np.pi * 220 * np.arange(48000 * 61) / 48000.0)
    write_wav(os.path.join(out, "long.wav"), long.astype(np.float32))
    with open(os.path.join(out, "corrupt.wav"), "wb") as f:
        f.write(b"not an audio file")
    print("fixtures written to", out)


if __name__ == "__main__":
    main()
