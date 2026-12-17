"""Offline Qwen3-TTS Base. Text is read from UTF-8 JSON, never shell arguments."""
import os
import sys
import json
from pathlib import Path

os.environ["HF_HUB_OFFLINE"] = "1"
os.environ["TRANSFORMERS_OFFLINE"] = "1"
import numpy as np
import soundfile as sf
import soxr
import torch
from qwen_tts import Qwen3TTSModel


def main(model_path, reference, request, output):
    prompt, text = json.loads(Path(request).read_text(encoding="utf-8-sig"))
    if not prompt.strip() or not text.strip() or prompt.strip() == text.strip():
        raise ValueError("Provide the transcript and a different sentence")
    audio, rate = sf.read(reference, dtype="float32")
    if audio.ndim != 1 or not 2 <= len(audio) / rate <= 15 or audio.std() < 0.0001:
        raise ValueError("Invalid reference")
    gpu = torch.cuda.is_available()
    torch.manual_seed(81)
    model = Qwen3TTSModel.from_pretrained(
        str(Path(model_path).resolve()), device_map="cuda:0" if gpu else "cpu",
        dtype=torch.bfloat16 if gpu else torch.float32, local_files_only=True)
    with torch.inference_mode():
        waves, sr = model.generate_voice_clone(
            text=text, language="Chinese", ref_audio=(audio, rate),
            ref_text=prompt, max_new_tokens=720)
    y = soxr.resample(waves[0], sr, 48000)
    if not np.isfinite(y).all() or not 4800 < len(y) < 48000*60 or y.std() < .0001:
        raise ValueError("Invalid synthesis")
    sf.write(output, y, 48000, subtype="PCM_16")


if __name__ == "__main__":
    main(*sys.argv[1:])
