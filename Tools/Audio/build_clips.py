#!/usr/bin/env python3
"""Turns CC0 recordings into game clips (brief 3, audio).

  python3 Tools/Audio/build_clips.py <recipe.json> <source dir> <out dir> [--ref <dir with the placeholders>]

recipe.json: {"Engine_Idle": {"src": "fs418436.mp3", "start": 72.0, "end": 80.0, "loop": true, "xfade": 0.25,
              "fade_in": 0, "fade_out": 0, "highpass": 0, "pitch": 1.0, "note": "..."}, ...}
pitch != 1 resamples the cut (a DERIVED clip: e.g. a 1560 rpm cruise at pitch 0.64 stands in for 1000 rpm).
For each clip: decode (ffmpeg) to mono 44.1 kHz, cut start..end, optional high-pass, then
  loop:     equal-power crossfade of the tail into the head (the file repeats without a click; length = end - start - xfade)
  one-shot: optional fade in / out.
Level: with --ref, matched to the RMS of the placeholder of the same name (keeps the existing mix and volumes);
otherwise loops to -20 dBFS RMS. Peaks are limited to -1 dBFS. Writes 16-bit PCM WAV and prints one line per clip.
Observations only: it does not judge how a clip sounds.
"""
import json, os, subprocess, sys, wave
import numpy as np

SR = 44100


def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32).astype(np.float64)


def rms(x):
    return float(np.sqrt(np.mean(x ** 2)) + 1e-12)


def highpass(x, hz):
    if hz <= 0:
        return x
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR)
    X *= np.clip((f - hz * 0.5) / (hz * 0.5), 0, 1)   # gentle ramp, offline only
    return np.fft.irfft(X, len(x))


def build(spec, src_dir, ref_dir, name):
    x = load(os.path.join(src_dir, spec["src"]))
    s, e = int(spec["start"] * SR), int(spec["end"] * SR)
    seg = highpass(x[s:e].copy(), spec.get("highpass", 0))
    r = float(spec.get("pitch", 1.0))   # resample: 0.64 plays the recording 0.64x as fast (lower and longer); DERIVED clip
    if abs(r - 1.0) > 1e-6:
        seg = np.interp(np.arange(0, len(seg) - 1, r), np.arange(len(seg)), seg)
    seg -= seg.mean()
    if spec.get("loop"):
        xf = int(spec.get("xfade", 0.25) * SR)
        body, tail = seg[:-xf], seg[-xf:]
        t = np.linspace(0, np.pi / 2, xf)
        body[:xf] = body[:xf] * np.sin(t) + tail * np.cos(t)
        seg = body
    else:
        fi, fo = int(spec.get("fade_in", 0) * SR), int(spec.get("fade_out", 0) * SR)
        if fi: seg[:fi] *= np.linspace(0, 1, fi)
        if fo: seg[-fo:] *= np.linspace(1, 0, fo)
    target = None
    ref = os.path.join(ref_dir, name + ".wav") if ref_dir else None
    if ref and os.path.exists(ref):
        target = rms(load(ref))
    elif spec.get("loop"):
        target = 10 ** (-20 / 20)
    if target:
        seg *= target / rms(seg)
    peak = np.abs(seg).max()
    if peak > 10 ** (-1 / 20):
        seg *= 10 ** (-1 / 20) / peak
    return seg, target


def write(path, x):
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR)
        w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())


if __name__ == "__main__":
    a = sys.argv[1:]
    if len(a) < 3:
        sys.exit(__doc__)
    recipe, src_dir, out_dir = a[0], a[1], a[2]
    ref_dir = a[a.index("--ref") + 1] if "--ref" in a else None
    os.makedirs(out_dir, exist_ok=True)
    for name, spec in json.load(open(recipe)).items():
        if name.startswith("_"):
            continue
        x, target = build(spec, src_dir, ref_dir, name)
        write(os.path.join(out_dir, name + ".wav"), x)
        print(f"{name:16s} {len(x) / SR:6.2f} s  rms {20 * np.log10(rms(x)):6.1f} dBFS  peak {20 * np.log10(np.abs(x).max() + 1e-12):5.1f}"
              f"  {'loop' if spec.get('loop') else 'one-shot'}{'  pitch x%.2f' % spec['pitch'] if spec.get('pitch', 1) != 1 else ''}  from {spec['src']} {spec['start']}-{spec['end']} s"
              f"{'  (level matched to placeholder)' if target and ref_dir else ''}")
