#!/usr/bin/env python3
"""Objective look at engine recordings (brief 3, audio). Observations only: it measures, it does not judge by ear.

  python3 Tools/Audio/analyse_engine.py <file> [more files...] [--cyl 6] [--win 1.0]

Decodes with ffmpeg to mono 22.05 kHz, then per window (default 1 s):
  rms dBFS, spectral centroid (Hz), and the firing frequency: harmonic summation over 25-110 Hz (5 harmonics). For a 4-stroke engine, rpm = firing Hz x 120 / cylinders (6 for a coach diesel).
Then it lists the steadiest stretches (low change in rms, centroid and firing Hz), which are the loop candidates.
The cylinder count of a recording is usually unknown; the rpm is an estimate under that assumption.
"""
import subprocess, sys
import numpy as np

SR = 22050


def load(path):
    raw = subprocess.run(["ffmpeg", "-v", "error", "-i", path, "-ac", "1", "-ar", str(SR), "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(raw, dtype=np.float32)


def lowpass(x, hz):
    # simple FFT brick-wall (offline analysis only)
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR); X[f > hz] = 0
    return np.fft.irfft(X, len(x))


def firing_hz(seg):
    """Firing frequency by harmonic summation: for candidates 25-110 Hz (500-2200 rpm on a 6-cylinder 4-stroke), sum the
    spectrum at the first 5 harmonics; the best candidate wins. Body boom below 20 Hz has no harmonic series and is
    ignored. conf = how far the winner stands above the median candidate (0 = no structure)."""
    s = (seg - seg.mean()) * np.hanning(len(seg))
    n = 1 << int(np.ceil(np.log2(len(s) * 4)))
    mag = np.abs(np.fft.rfft(s, n)); f = np.fft.rfftfreq(n, 1 / SR)
    mag = np.log1p(mag / (np.median(mag[(f > 20) & (f < 800)]) + 1e-12))
    cands = np.arange(25.0, 110.0, 0.25)
    score = np.array([sum(np.interp(c * h, f, mag) for h in range(1, 6)) for c in cands])
    # prefer the fundamental over its double: a candidate at c/2 with the same harmonics scores lower (odd harmonics missing)
    k = int(np.argmax(score))
    conf = float((score[k] - np.median(score)) / (np.std(score) + 1e-9)) / 10.0
    return float(cands[k]), conf


def analyse(path, cyl=6, win=1.0):
    x = load(path)
    n = int(win * SR)
    rows = []
    for i in range(0, len(x) - n + 1, n):
        s = x[i:i + n]
        rms = 20 * np.log10(np.sqrt(np.mean(s ** 2)) + 1e-9)
        mag = np.abs(np.fft.rfft(s * np.hanning(len(s)))); f = np.fft.rfftfreq(len(s), 1 / SR)
        cen = float((mag * f).sum() / (mag.sum() + 1e-12))
        fh, conf = firing_hz(s)
        rows.append((i / SR, rms, cen, fh, conf))
    print(f"== {path}: {len(x) / SR:.1f} s, peak {20 * np.log10(np.abs(x).max() + 1e-9):.1f} dBFS")
    print("   t(s)   rms dB  centroid Hz  firing Hz  conf   rpm@%dcyl" % cyl)
    for t, r, c, fh, cf in rows:
        print(f"  {t:5.1f}  {r:7.1f}  {c:10.0f}  {fh:8.1f}  {cf:5.2f}  {fh * 120 / cyl:7.0f}")
    # steadiest 4-window stretches
    if len(rows) >= 4:
        a = np.array(rows)
        scores = []
        for i in range(len(a) - 3):
            w = a[i:i + 4]
            if w[:, 1].mean() < -45:   # near silence
                continue
            scores.append((np.std(w[:, 1]) / 1.5 + np.std(w[:, 2]) / 150 + np.std(w[:, 3]) / 3 - w[:, 4].mean(), w[0, 0]))
        scores.sort()
        print("   steadiest 4-window stretches (start s, score: lower = steadier):",
              ", ".join(f"{t:.0f} ({s:.2f})" for s, t in scores[:4]))


if __name__ == "__main__":
    args = sys.argv[1:]
    cyl = int(args[args.index("--cyl") + 1]) if "--cyl" in args else 6
    win = float(args[args.index("--win") + 1]) if "--win" in args else 1.0
    files = [a for i, a in enumerate(args) if not a.startswith("--") and (i == 0 or not args[i - 1].startswith("--"))]
    if not files:
        sys.exit(__doc__)
    for p in files:
        analyse(p, cyl, win)
