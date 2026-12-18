# -*- coding: utf-8 -*-
# VoxMorph local AI vocal extraction helper.
# Usage: vocal_extract.py <input.wav> <output.wav> <model.pt> [cuda|cpu|auto]
# Input is mono 48 kHz PCM WAV prepared by VoxMorph. Output is mono 48 kHz PCM WAV.
import math
import os
import sys
import time
import wave

import numpy as np
import torch
import torchaudio


def emit(text):
    try:
        print(text, flush=True)
    except Exception:
        pass


def load_wave(path):
    with wave.open(path, "rb") as w:
        if w.getnchannels() != 1 or w.getsampwidth() != 2 or w.getframerate() != 48000:
            raise ValueError("input must be mono PCM16 48 kHz")
        frames = w.getnframes()
        raw = w.readframes(frames)
    if frames <= 0 or not raw:
        raise ValueError("empty input")
    data = np.frombuffer(raw, dtype="<i2").astype(np.float32) / 32768.0
    return data


def save_wave(path, data):
    data = np.clip(np.asarray(data, dtype=np.float32), -1.0, 1.0)
    pcm = np.round(data * 32767.0).astype("<i2")
    with wave.open(path, "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(48000)
        w.writeframes(pcm.tobytes())


def spectral_gate(samples):
    """Mild spectral subtraction for stationary background noise, 48 kHz mono."""
    x = torch.from_numpy(np.asarray(samples, dtype=np.float32))
    if x.numel() < 2048:
        return x.numpy()
    n_fft = 1024
    hop = 256
    window = torch.hann_window(n_fft)
    spec = torch.stft(x, n_fft=n_fft, hop_length=hop, window=window, return_complex=True)
    mag = spec.abs()
    noise = torch.quantile(mag, 0.10, dim=1, keepdim=True)
    ratio = noise / (mag + 1e-9)
    gain = torch.sqrt(torch.clamp(1.0 - 1.15 * ratio * ratio, 0.03, 1.0))
    out = torch.istft(spec * gain, n_fft=n_fft, hop_length=hop, window=window, length=x.numel())
    return out.numpy()


def main(argv):
    if len(argv) < 4:
        emit("ERROR_CODE 2")
        emit("ERROR usage")
        return 2
    src, dst, model_path = argv[1], argv[2], argv[3]
    device_arg = argv[4] if len(argv) > 4 else "auto"
    if not os.path.isfile(model_path):
        emit("ERROR_CODE 3")
        emit("ERROR model missing")
        return 3
    try:
        samples = load_wave(src)
    except Exception as e:
        emit("ERROR_CODE 5")
        emit("ERROR input: " + str(e))
        return 5
    if samples.size < 4800 or samples.size > 48000 * 60:
        emit("ERROR_CODE 5")
        emit("ERROR input length")
        return 5
    total = samples.size
    emit("PROGRESS 2")
    try:
        torch.set_grad_enabled(False)
        model = torchaudio.models.hdemucs_high(sources=["drums", "bass", "other", "vocals"])
        state = torch.load(model_path, map_location="cpu", weights_only=True)
        model.load_state_dict(state)
        model.eval()
        device = "cpu"
        if device_arg in ("auto", "cuda") and torch.cuda.is_available():
            device = "cuda"
        model = model.to(device)
        emit("PROGRESS 5")
        t = torch.from_numpy(samples)
        t44 = torchaudio.functional.resample(t, 48000, 44100)
        if t44.numel() < 2048:
            emit("ERROR_CODE 4")
            emit("ERROR no voice")
            return 4
        stereo = torch.stack([t44, t44], dim=0).unsqueeze(0)
        length = stereo.shape[-1]
        sr = 44100
        chunk = sr * 12
        overlap = sr * 2
        step = chunk - overlap
        out = torch.zeros(length, dtype=torch.float32)
        wsum = torch.zeros(length, dtype=torch.float32)
        pos = 0
        while pos < length:
            end = min(pos + chunk, length)
            part = stereo[:, :, pos:end]
            try:
                with torch.inference_mode():
                    est = model(part.to(device))
            except RuntimeError as e:
                if device == "cuda" and "out of memory" in str(e).lower():
                    torch.cuda.empty_cache()
                    device = "cpu"
                    model = model.to("cpu")
                    emit("PROGRESS 10")
                    with torch.inference_mode():
                        est = model(part.to("cpu"))
                else:
                    raise
            vocals = est[0, 3].detach().cpu().float()
            vocals = vocals.mean(dim=0)
            n = end - pos
            win = torch.ones(n, dtype=torch.float32)
            ramp = min(overlap, n // 2)
            if pos > 0 and ramp > 1:
                win[:ramp] = torch.linspace(0.0, 1.0, ramp)
            if end < length and ramp > 1:
                win[-ramp:] = torch.linspace(1.0, 0.0, ramp)
            out[pos:end] += vocals[:n] * win
            wsum[pos:end] += win
            done = int(92.0 * end / length) + 5
            emit("PROGRESS %d" % min(95, done))
            pos += step
        out = out / torch.clamp(wsum, min=1e-4)
        out = torchaudio.functional.resample(out, 44100, 48000)
        if out.numel() < total:
            out = torch.nn.functional.pad(out, (0, total - out.numel()))
        elif out.numel() > total:
            out = out[:total]
        out = torch.from_numpy(spectral_gate(out.numpy()))
    except Exception as e:
        emit("ERROR_CODE 5")
        emit("ERROR " + str(e).replace("\n", " ")[:300])
        return 5

    y = out.numpy().astype(np.float32)
    peak = float(np.max(np.abs(y))) if y.size else 0.0
    peak_db = 20.0 * math.log10(peak + 1e-12)
    if peak_db < -50.0:
        emit("ERROR_CODE 4")
        emit("ERROR no voice")
        return 4
    frame = 960
    rms = []
    for i in range(0, y.size - frame + 1, frame):
        seg = y[i:i + frame]
        value = float(np.sqrt(np.mean(seg * seg)))
        rms.append(20.0 * math.log10(value + 1e-12))
    if not rms:
        emit("ERROR_CODE 4")
        emit("ERROR no voice")
        return 4
    threshold = max(-50.0, peak_db - 35.0)
    active = sum(1 for v in rms if v >= threshold)
    ratio = active / float(len(rms))
    if active * frame < 48000 * 0.25 or ratio < 0.01:
        emit("ERROR_CODE 4")
        emit("ERROR no voice")
        return 4
    try:
        save_wave(dst, y)
    except Exception as e:
        emit("ERROR_CODE 5")
        emit("ERROR output: " + str(e))
        return 5
    emit("PROGRESS 100")
    emit("DONE peak_db=%.2f active_ratio=%.4f" % (peak_db, ratio))
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv))
