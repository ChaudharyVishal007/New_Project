"""
One engine sound set per playable bus. SYNTHESISED (no recordings): representative of the engine type, not a recording of it.

  python3 Tools/Audio/synth_engines.py <out dir> [--preview]
    <out>/<profile>/Load_<rpm>.wav, Coast_<rpm>.wav   seamless loops: engine pulling / engine turned by the road
    <out>/<profile>/Start.wav                         starter, catch, settle to idle
    <out>/<profile>_preview.wav (--preview)           start, idle, pull through the gears, lift off, idle

Model: every firing is a pressure pulse with a fixed error per cylinder (gives the half-order lope of a real diesel); the pulse
train rings the block and the exhaust pipe (damped resonances) and gates the injection clatter; timing gears, pump and turbo
are added as shaft-locked tones. Engine FACTS (cylinders, speed range) are listed below with their basis; timbre numbers are ESTIMATED.
"""
import argparse, os, wave, zlib
import numpy as np

SR = 22050
# modes: (Hz, decay s, gain). clatter = injection/valve noise, turbo = whistle, gear = timing-gear whine, muffle = low-pass Hz
PROFILES = {
    # Volvo D8K, inline 6, 7.7 l, turbo, common rail (maker data sheet); in the rear, well insulated
    "volvo_d8k": dict(tilt=0.95, cyl=6, idle=600, top=2200, refs=(600, 950, 1450, 2050), block=[(62, .050, 1.0), (118, .030, .7), (236, .014, .30), (520, .006, .10)],
                      pipe=[(41, .080, .9), (83, .050, .5), (166, .020, .22)], uneven=.05, clatter=.10, clat_band=(900, 2600), turbo=.10, turbo_hz=(2300, 5200), gear=(37, .012), muffle=3000,
                      crank=175, gears=[5.95, 3.40, 2.12, 1.49], up=1800),
    # Tata 697 family, inline 6, 5.7 l, turbo (dealer listings; exact version of this bus not confirmed); front engine beside the driver
    "tata_697": dict(tilt=0.75, cyl=6, idle=600, top=2500, refs=(600, 1050, 1650, 2350), block=[(88, .034, .9), (187, .020, .8), (410, .010, .55), (980, .005, .32)],
                     pipe=[(58, .050, .7), (131, .030, .5), (262, .014, .3)], uneven=.13, clatter=.42, clat_band=(1200, 4800), turbo=.05, turbo_hz=(2600, 5600), gear=(29, .050), muffle=5200,
                     crank=165, gears=[6.2, 3.4, 2.1, 1.4], up=2150),
    # Ashok Leyland H series, inline 6, 5.66-5.76 l, turbo (maker page and listings); front engine
    "leyland_h6": dict(tilt=0.85, cyl=6, idle=600, top=2400, refs=(600, 1000, 1550, 2250), block=[(74, .044, 1.0), (149, .026, .75), (331, .012, .42), (760, .006, .22)],
                       pipe=[(49, .066, .9), (104, .040, .6), (209, .018, .3)], uneven=.09, clatter=.28, clat_band=(1000, 3800), turbo=.13, turbo_hz=(2000, 4700), gear=(43, .038), muffle=4400,
                       crank=170, gears=[6.4, 3.6, 2.2, 1.45], up=2050),
    # Hill Midi has no real counterpart: generic 4-cylinder turbo diesel (ESTIMATED)
    "midi_4cyl": dict(tilt=0.8, cyl=4, idle=650, top=2600, refs=(650, 1100, 1700, 2450), block=[(96, .032, 1.0), (203, .018, .7), (455, .009, .40), (1100, .004, .2)],
                      pipe=[(66, .046, .8), (139, .026, .5), (280, .012, .25)], uneven=.08, clatter=.24, clat_band=(1300, 4600), turbo=.09, turbo_hz=(2800, 6000), gear=(33, .026), muffle=4800,
                      crank=200, gears=[5.6, 3.1, 1.9, 1.3], up=2250),
}


def ring(modes, n=4096):
    t = np.arange(n) / SR
    return sum(g * np.sin(2 * np.pi * f * t) * np.exp(-t / d) for f, d, g in modes)


def shape(x, lo, hi):
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR)
    return np.fft.irfft(X / (1 + (lo / np.maximum(f, .01)) ** 4) / (1 + (f / hi) ** 4), len(x))


def conv(x, ir):   # circular: loops stay seamless; the preview's tail is silence anyway
    return np.fft.irfft(np.fft.rfft(x) * np.fft.rfft(ir, len(x)), len(x))


def render(p, rpm, load, rng, fire=None):
    """rpm, load, fire: one value per sample. Load 0 = overrun."""
    n = len(rpm); fire = np.ones(n) if fire is None else fire
    phase = np.cumsum(rpm) / 120 / SR; phase *= round(phase[-1]) / phase[-1] if np.ptp(rpm) == 0 else 1   # in 4-stroke cycles
    c = p["cyl"]; amp = 1 + p["uneven"] * np.linspace(-1, 1, c)[np.argsort(np.random.default_rng(c * 7 + int(p["uneven"] * 100)).random(c))]
    k = np.floor(phase * c - 1e-9).astype(int); hits = np.flatnonzero(np.diff(k, prepend=k[0] - 1) > 0); cyl = k[hits] % c
    a = amp[cyl] * (1 + .035 * rng.standard_normal(len(hits)))
    burn = (.30 + .95 * load[hits]) * fire[hits]
    train = np.zeros(n); train[hits] = a * burn
    gas = np.zeros(n); gas[hits] = a * (.35 + .65 * load[hits]) * (.4 + .6 * fire[hits])
    body = conv(train, ring(p["block"])); pipe = conv(gas, ring(p["pipe"]))
    env = np.zeros(n); env[hits] = a * (.35 + .65 * load[hits]) * fire[hits]
    clat = shape(rng.standard_normal(n), *p["clat_band"]) * conv(env, np.exp(-np.arange(2048) / SR / .0032)) * p["clatter"] * 2.2
    hiss = shape(rng.standard_normal(n), 60, 420) * (.05 + .16 * load * rpm / p["top"])
    r01 = np.clip((rpm - p["idle"]) / (p["top"] - p["idle"]), 0, 1); teeth, gg = p["gear"]
    cyc = 2 * np.pi * phase * 2
    gear = gg * (.4 + .9 * r01) * (np.sin(cyc * teeth) + .5 * np.sin(cyc * teeth * 2 + 1)) * np.clip(rpm / p["idle"], 0, 1)
    lo, hi = p["turbo_hz"]; tf = lo + (hi - lo) * r01
    tp = np.cumsum(tf) / SR; tp *= (round(tp[-1]) / tp[-1]) if np.ptp(tf) == 0 else 1
    turbo = p["turbo"] * .55 * r01 * load * np.sin(2 * np.pi * tp)
    x = body * .55 + pipe * .5 + clat + hiss + gear + turbo
    # balance measured on real CC0 bus recordings (Freesound 418436 idle outside, 846043 under way): the plain pulse model is far too bass-heavy
    X = np.fft.rfft(x); f = np.fft.rfftfreq(n, 1 / SR); x = np.fft.irfft(X * (np.clip(f, 30, 500) / 100) ** p["tilt"], n)
    return shape(x, 28, p["muffle"] * (1.0 if np.ptp(load) else .6 + .4 * load[0]))


def save(path, x, peak):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with wave.open(path, "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes((np.clip(x * peak, -1, 1) * 32767).astype("<i2").tobytes())


def loop(p, rpm, load, rng, seconds=3.6):
    n = int(round(round(seconds * rpm / 120) * 120 / rpm * SR)); o = np.ones(n)
    return render(p, o * rpm, o * load, rng)


def start_curves(p, dur=4.4, crank=1.6):
    t = np.arange(int(SR * dur)) / SR; idle = p["idle"]
    rpm = np.where(t < crank, p["crank"] * (1 + .10 * np.sin(2 * np.pi * p["crank"] / 60 * p["cyl"] / 2 * t)),
                   np.where(t < crank + .5, p["crank"] + (idle + 330 - p["crank"]) * np.clip((t - crank) / .5, 0, 1) ** .7, idle + 330 * np.exp(-np.clip(t - crank - .5, 0, None) / .45)))
    return t, rpm, np.where(t < crank, 0, np.clip(.9 - (t - crank) * .5, .12, 1)), np.where(t < crank - .1, .04, 1.0), crank


def starter(p, t, rpm, crank, rng):
    f = rpm / 60 * 11 * 9                                          # pinion on ring gear, about 1:11, 9 teeth
    m = np.sin(2 * np.pi * np.cumsum(f) / SR) + .4 * np.sin(4 * np.pi * np.cumsum(f) / SR)
    return (m * .16 + shape(rng.standard_normal(len(t)), 900, 3500) * .10) * np.clip((crank + .12 - t) / .12, 0, 1) * np.clip(t / .03, 0, 1)


def preview(p, rng):
    t, r0, l0, f0, crank = start_curves(p); seg = [(r0, l0)]
    def add(s, a, b, la, lb): u = np.linspace(0, 1, int(SR * s)); seg.append((a + (b - a) * u, la + (lb - la) * u))
    idle, up = p["idle"], p["up"]; add(2.5, r0[-1], idle, .12, .12); r = idle + 100
    add(.5, idle, r, .12, .9)
    for i, g in enumerate(p["gears"]):
        add(2.0 + i * .7, r, up, 1, 1)
        if i + 1 < len(p["gears"]): r = up * p["gears"][i + 1] / g; add(.5, up, r, .05, .3)
    add(4.0, up, idle + 350, 0, 0); add(.8, idle + 350, idle, 0, .12); add(2, idle, idle, .12, .12)
    rpm = np.concatenate([s[0] for s in seg]); load = np.concatenate([s[1] for s in seg]); w = np.ones(441) / 441
    load = np.convolve(load, w, "same"); fire = np.concatenate([f0, np.ones(len(rpm) - len(f0))])
    x = render(p, rpm, load, rng, fire); x[:len(t)] += starter(p, t, r0, crank, rng) * np.max(np.abs(x)) * .8
    lev = np.sqrt(np.convolve(x ** 2, np.ones(4410) / 4410, "same")) + 1e-6      # same loudness rule as the loops
    r01 = np.clip((rpm - idle) / (p["top"] - idle), 0, 1); want = 10 ** ((r01 * 4.5 - 9 * np.clip(1 - load / .12, 0, 1) * (rpm > idle * 1.1)) / 20)
    x = np.tanh(x / lev * .35) * np.convolve(want, np.ones(2205) / 2205, "same")
    return x * np.clip((len(x) - np.arange(len(x))) / SR / .8, 0, 1)


def main():
    ap = argparse.ArgumentParser(); ap.add_argument("out"); ap.add_argument("--preview", action="store_true"); a = ap.parse_args()
    for name, p in PROFILES.items():
        rng = np.random.default_rng(zlib.crc32(name.encode())); clips = {}
        for rpm in p["refs"]:
            clips[f"Load_{rpm}"] = loop(p, rpm, .22 if rpm == p["idle"] else 1.0, rng); clips[f"Coast_{rpm}"] = loop(p, rpm, .12 if rpm == p["idle"] else 0.0, rng)
        t, rpm, load, fire, crank = start_curves(p); x = render(p, rpm, load, rng, fire); clips["Start"] = x + starter(p, t, rpm, crank, rng) * np.max(np.abs(x)) * .8
        # loudness by design, not by which resonance a speed happens to hit: louder with revs, 9 dB quieter on the overrun
        for k, c in clips.items():
            i = 0 if k == "Start" else p["refs"].index(int(k.split("_")[1])); clips[k] = np.tanh(c / np.sqrt(np.mean(c ** 2)) * .35) * 10 ** ((i * 1.5 - (9 if k.startswith("Coast") and i else 0) + (2 if k == "Start" else 0)) / 20)
        clips["Start"] *= np.clip((len(t) / SR - t) / 1.2, 0, 1)      # fades out over the idle loop, which has taken over by then
        g = .89 / max(np.max(np.abs(c)) for c in clips.values())
        for k, c in clips.items(): save(f"{a.out}/{name}/{k}.wav", c, g)
        rms = {k: 20 * np.log10(np.sqrt(np.mean((c * g) ** 2))) for k, c in clips.items()}
        seam = max(abs(c[0] - c[-1]) / np.max(np.abs(np.diff(c))) for k, c in clips.items() if k != "Start")
        print(name, " ".join(f"{k}:{v:.0f}" for k, v in rms.items()), f"dB | worst loop seam {seam:.2f} of the largest step inside")
        if a.preview: x = preview(p, rng); save(f"{a.out}/{name}_preview.wav", x, .89 / np.max(np.abs(x)))


main()
