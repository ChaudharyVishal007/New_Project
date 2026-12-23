#!/usr/bin/env python3
"""Garage workshop horns, all cut from one real recording: Freesound 174819, a truck air horn (CC0).
  python3 Tools/Audio/build_workshop_horns.py <fs174819.mp3> <output folder>
Horn_WsDeep    REAL      the held blast, resampled down 20 % (DERIVED pitch)
Horn_WsTwoTone DERIVED   two copies of the blast a major third apart
Horn_WsMusical DERIVED   the blast played as a short phrase of six notes (our own phrase, not a known tune)
Loops are mono 44.1 kHz 16-bit, -3 dBFS peak, and equally loud (RMS)."""
import subprocess, sys, os, wave
import numpy as np
SR = 44100
src, out = sys.argv[1], sys.argv[2]
x = np.frombuffer(subprocess.run(["ffmpeg", "-v", "error", "-i", src, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"], capture_output=True, check=True).stdout, np.float32).astype(float)
held = x[int(2.9 * SR):int(4.25 * SR)]                         # the steady part of the blast

def pitch(a, k): n = int(len(a) / k); return np.interp(np.arange(n) * k, np.arange(len(a)), a)
def loop(a, fade=.2):
    f = int(fade * SR); w = np.linspace(0, 1, f); b = a[:-f].copy()
    b[:f] = a[:f] * np.sqrt(w) + a[-f:] * np.sqrt(1 - w); return b
def level(a, rms=.22): a = a - a.mean(); a = a * rms / np.sqrt((a ** 2).mean()); p = abs(a).max(); return a * min(1, .707 / p)
def save(name, a):
    a = level(a)
    with wave.open(os.path.join(out, name + ".wav"), "wb") as f: f.setnchannels(1); f.setsampwidth(2); f.setframerate(SR); f.writeframes((a * 32767).astype("<i2").tobytes())
    print(f"{name}: {len(a) / SR:.2f} s, rms {np.sqrt((a ** 2).mean()):.3f}, peak {abs(a).max():.3f}, end-to-start step {abs(a[0] - a[-1]):.3f}")

save("Horn_WsDeep", loop(pitch(held, .80)))
lo, hi = pitch(held, .90), pitch(held, 1.125); n = min(len(lo), len(hi)); save("Horn_WsTwoTone", loop(lo[:n] + .85 * hi[:n]))
phrase = [(0, .17), (4, .17), (7, .17), (4, .17), (9, .30), (7, .34)]   # semitones above the base note, seconds
notes = []
for semi, sec in phrase:
    a = pitch(held, .95 * 2 ** (semi / 12)); a = np.tile(loop(a, .15), 2)[:int(sec * SR)].copy()
    e = int(.012 * SR); a[:e] *= np.linspace(0, 1, e); a[-e:] *= np.linspace(1, 0, e); notes += [a, np.zeros(int(.02 * SR))]
save("Horn_WsMusical", np.concatenate(notes))
