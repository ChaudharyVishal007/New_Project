"""
GENERATED PLACEHOLDER ambience for the Kangra route (P2-04): no recordings, no third-party audio. Replace any file with a
licensed/recorded sound of the SAME filename later (loops must stay seamless; mono; 22.05 kHz).

  python3 Tools/Audio/synth_ambience.py   ->  Assets/BharatBus/Audio/Ambience/*.wav

Loops are rendered circularly (events wrap) so they repeat without a seam:
  Amb_Birds_Day.wav     hill-forest daytime: sparse chirps and short trills of several synthetic "species", soft air bed
  Amb_Night_Insects.wav night: cricket pulse trains (two rates) over a very soft bed
  Amb_Rain.wav          steady monsoon rain: broadband noise shaped like rain, plus random drop ticks
  Amb_Bazaar.wav        bus-stand murmur: band-limited babble (formant-filtered noise with syllable-rate modulation),
                        occasional distant calls and a far horn; no words, no recognisable voices
  Amb_Traffic_Far.wav   distant traffic hum with slow swells
  Amb_Wind_Trees.wav    wind through pine: low rushing noise with gusts
One-shots: Traffic_Horn_Car.wav, Traffic_Horn_Truck.wav, Traffic_Horn_Bike.wav (short beeps, different pitches),
           Traffic_Engine.wav (a short seamless idle/cruise loop pitched per vehicle in the game).
"""
import numpy as np, wave, os

SR = 22050
OUT = "Assets/BharatBus/Audio/Ambience"
rng = np.random.default_rng(2024)
os.makedirs(OUT, exist_ok=True)


def save(name, x, peak=0.85):
    x = np.asarray(x, dtype=np.float64); m = np.max(np.abs(x)) or 1.0; x = x / m * peak
    data = (np.clip(x, -1, 1) * 32767).astype("<i2").tobytes()
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(data)
    print(f"{name:24s} {len(x) / SR:5.2f} s")


def band(x, lo=None, hi=None, order=4):
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR); g = np.ones_like(f)
    if lo: g *= 1 / (1 + (lo / np.maximum(f, 1e-3)) ** order)
    if hi: g *= 1 / (1 + (f / hi) ** order)
    return np.fft.irfft(X * g, len(x))


def noise(n): return rng.standard_normal(n)


def add_wrapped(buf, start, sig):
    n = len(buf); idx = (np.arange(len(sig)) + start) % n; np.add.at(buf, idx, sig)


def smooth_lfo(n, cycles, depth, phase=0.0):
    t = np.arange(n) / n
    return 1 + depth * np.sin(2 * np.pi * (cycles * t) + phase)


def chirp(f0, f1, dur, amp=1.0, harm=0.25):
    n = int(dur * SR); t = np.arange(n) / SR
    f = np.linspace(f0, f1, n); ph = 2 * np.pi * np.cumsum(f) / SR
    env = np.sin(np.pi * np.linspace(0, 1, n)) ** 2
    return amp * env * (np.sin(ph) + harm * np.sin(2 * ph))


def birds(sec=24.0):
    n = int(sec * SR); x = band(noise(n), 300, 2500) * 0.02 * smooth_lfo(n, 2, 0.3)
    species = [(3200, 4200, 0.08), (2400, 1800, 0.12), (4800, 5600, 0.05), (2800, 3600, 0.06)]
    t = 0.0
    while t < sec:
        f0, f1, d = species[rng.integers(len(species))]
        k = rng.integers(1, 6)                                   # a short trill of k notes
        for j in range(k):
            jitter = rng.uniform(0.9, 1.1)
            add_wrapped(x, int((t + j * d * 1.4) * SR), chirp(f0 * jitter, f1 * jitter, d, rng.uniform(0.15, 0.5)))
        t += rng.uniform(0.4, 2.2)
    return x


def insects(sec=12.0):
    n = int(sec * SR); x = band(noise(n), 200, 1500) * 0.01; t = np.arange(n) / SR
    for f, rate, amp, ph in ((4300, 18.0, 0.35, 0.0), (3700, 11.0, 0.25, 1.3), (5100, 23.0, 0.15, 2.1)):
        gate = (np.sin(2 * np.pi * rate * t + ph) > 0.55).astype(float)
        gate = band(gate, None, 400)                              # soft pulse edges
        cyc = round(f * sec) / sec                                # whole cycles per loop: seamless
        x += amp * gate * np.sin(2 * np.pi * cyc * t) * smooth_lfo(n, 3, 0.4, ph)
    return x


def rain(sec=10.0):
    n = int(sec * SR); x = band(noise(n), 400, 9000) * 0.5 + band(noise(n), 80, 400) * 0.25
    for _ in range(int(sec * 140)):                               # individual drops
        d = int(rng.uniform(0.004, 0.012) * SR); tick = noise(d) * np.exp(-np.linspace(0, 6, d)) * rng.uniform(0.2, 0.9)
        add_wrapped(x, int(rng.uniform(0, n)), band(np.pad(tick, (0, 0)), 1500, 8000) if d > 64 else tick)
    return x


def bazaar(sec=20.0):
    n = int(sec * SR); x = np.zeros(n)
    for v in range(8):                                            # eight overlapping "voices" of babble
        src = noise(n)
        f1, f2 = rng.uniform(450, 800), rng.uniform(1100, 2200)
        voice = band(src, f1 * 0.6, f1 * 1.6) * 0.6 + band(src, f2 * 0.7, f2 * 1.3) * 0.4
        syl = band(rng.uniform(0, 1, n), None, rng.uniform(3, 6))  # syllable-rate envelope
        syl = np.clip((syl - syl.mean()) * 6 + 0.5, 0, 1)
        phrase = np.clip(np.sin(2 * np.pi * (rng.integers(2, 6) * np.arange(n) / n) + rng.uniform(0, 6)) + 0.3, 0, 1)
        x += voice * syl * phrase * rng.uniform(0.4, 1.0)
    x = band(x, 200, 3200) * 0.7 + band(noise(n), 100, 800) * 0.05
    for _ in range(int(sec / 5)):                                 # a distant call (vowel-like, no words)
        d = rng.uniform(0.4, 0.8); f = rng.uniform(220, 330)
        c = chirp(f, f * rng.uniform(0.85, 1.15), d, 0.25, 0.6)
        add_wrapped(x, int(rng.uniform(0, n)), band(np.concatenate([c, np.zeros(10)]), 200, 2500))
    add_wrapped(x, int(rng.uniform(0, n)), horn(0.35, 410, 0.15))
    return x


def traffic_far(sec=16.0):
    n = int(sec * SR); x = band(noise(n), 40, 300) * smooth_lfo(n, 3, 0.35) + band(noise(n), 300, 1200) * 0.15 * smooth_lfo(n, 5, 0.5, 1)
    return x


def wind_trees(sec=16.0):
    n = int(sec * SR); g = np.clip(smooth_lfo(n, 2, 0.6) * smooth_lfo(n, 5, 0.25, 2), 0.2, None)
    return (band(noise(n), 150, 1800) * 0.8 + band(noise(n), 1800, 5000) * 0.15) * g


def horn(dur=0.4, f=420, amp=1.0, beeps=1):
    out = []
    for b in range(beeps):
        n = int(dur * SR); t = np.arange(n) / SR
        env = np.minimum(1, np.minimum(t / 0.01, (dur - t) / 0.03))
        s = sum(np.sin(2 * np.pi * f * k * t) / k for k in (1, 2, 3)) + 0.4 * np.sin(2 * np.pi * f * 1.26 * t)
        out.append(amp * env * s); out.append(np.zeros(int(0.08 * SR)))
    return np.concatenate(out)


def engine(sec=2.0, f0=32.0):
    n = int(sec * SR); t = np.arange(n) / SR; cyc = round(f0 * sec) / sec
    x = sum(np.sin(2 * np.pi * cyc * k * t) / k ** 1.2 for k in range(1, 9))
    return x * 0.6 + band(noise(n), 80, 900) * 0.35


save("Amb_Birds_Day.wav", birds())
save("Amb_Night_Insects.wav", insects())
save("Amb_Rain.wav", rain())
save("Amb_Bazaar.wav", bazaar())
save("Amb_Traffic_Far.wav", traffic_far())
save("Amb_Wind_Trees.wav", wind_trees())
save("Traffic_Horn_Car.wav", horn(0.28, 440, beeps=2))
save("Traffic_Horn_Truck.wav", horn(0.6, 300))
save("Traffic_Horn_Bike.wav", horn(0.18, 620, beeps=2))
save("Traffic_Engine.wav", engine())
print("done")
