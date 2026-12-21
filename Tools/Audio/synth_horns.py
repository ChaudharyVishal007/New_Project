#!/usr/bin/env python3
"""GENERATED PLACEHOLDER horns for brief 4 (cockpit, horn profiles). No recordings, no third-party audio.

  python3 Tools/Audio/synth_horns.py   ->  Assets/BharatBus/Audio/Bus/Horn_Electric.wav, Horn_Air.wav

The existing Horn.wav (Tools/Audio/synth_bus_audio.py, twin tone 330 + 415 Hz) is the dual-tone horn. These two add:
  Horn_Electric  a single disc (electromagnetic) horn: 420 Hz with strong odd harmonics and the buzz of the diaphragm,
                 the bright "meep" of a small vehicle horn.
  Horn_Air       a pneumatic trumpet horn: 220 Hz, brassy (many harmonics, slow rolloff), a slight breath of air noise,
                 the deep blast truck and coach air horns are known for.
No claim is made that any real coach uses these; they are distinct, plausible placeholders for a licensed recording of
the same file name. Seamless 1 s loops (integer cycles), mono, 22.05 kHz like the other placeholders. Run only this
script: re-running synth_bus_audio.py would rewrite every bus sound.
"""
import numpy as np, os, wave

SR = 22050
OUT = "Assets/BharatBus/Audio/Bus"
rng = np.random.default_rng(4)


def save(name, x, peak=0.89):
    x = np.asarray(x, dtype=np.float64); x = x / (np.max(np.abs(x)) or 1.0) * peak
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x, -1, 1) * 32767).astype("<i2").tobytes())
    print(f"{name:20s} {len(x) / SR:5.2f} s")


def band(x, lo=None, hi=None):
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR); g = np.ones_like(f)
    if lo: g *= 1 / (1 + (lo / np.maximum(f, 1e-3)) ** 4)
    if hi: g *= 1 / (1 + (f / hi) ** 4)
    return np.fft.irfft(X * g, len(x))


def electric():
    n = SR; t = np.arange(n) / SR; f = 420
    x = sum((1.0 if h % 2 else 0.35) * np.sin(2 * np.pi * f * h * t) / h ** 0.6 for h in range(1, 18))
    x *= 1 + 0.25 * np.sin(2 * np.pi * f * t) ** 8            # diaphragm buzz
    x = band(x, 300, 7000)
    return np.tanh(x * 2.6 / np.max(np.abs(x)))


def air():
    n = SR; t = np.arange(n) / SR; f = 220
    x = sum(np.sin(2 * np.pi * f * h * t + 0.3 * h) / h ** 0.45 for h in range(1, 26))
    x += 0.08 * band(rng.standard_normal(n), 800, 5000) * np.max(np.abs(x))   # breath of the air jet
    x = band(x, 120, 6500)
    return np.tanh(x * 1.5 / np.max(np.abs(x)))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    save("Horn_Electric.wav", electric())
    save("Horn_Air.wav", air())
