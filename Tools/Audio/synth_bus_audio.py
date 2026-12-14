"""
GENERATED PLACEHOLDER audio for the HRTC Volvo-style coach (no recordings, no third-party audio).
Physically-motivated synthesis so the game is not silent; replace any file with a licensed/recorded
sound of the SAME filename later (loops must stay seamless; mono; 22.05 kHz is enough for most).

  python3 Tools/Audio/synth_bus_audio.py   ->  Assets/BharatBus/Audio/Bus/*.wav

Engine model: 6-cylinder 4-stroke diesel (Volvo D8K class). Firing frequency = rpm/60 * 3.
Each firing = low body thump + short diesel knock (filtered noise) with a fixed per-cylinder
imbalance, plus gear-train whine, exhaust rumble and a load-dependent turbo whistle.
Loops are rendered circularly (events wrap) so they repeat without a seam; each engine loop is
rendered at a reference RPM and pitched by the game around it.
"""
import numpy as np, wave, os

SR = 22050
OUT = "Assets/BharatBus/Audio/Bus"
rng = np.random.default_rng(503)
os.makedirs(OUT, exist_ok=True)


def save(name, x, peak=0.89):
    x = np.asarray(x, dtype=np.float64)
    m = np.max(np.abs(x)) or 1.0
    x = x / m * peak
    data = (np.clip(x, -1, 1) * 32767).astype("<i2").tobytes()
    with wave.open(os.path.join(OUT, name), "wb") as w:
        w.setnchannels(1); w.setsampwidth(2); w.setframerate(SR); w.writeframes(data)
    print(f"{name:22s} {len(x) / SR:5.2f} s")


def band(x, lo=None, hi=None):
    """Circular FFT band filter (perfect for loops)."""
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1 / SR); g = np.ones_like(f)
    if lo: g *= 1 / (1 + (lo / np.maximum(f, 1e-3)) ** 4)
    if hi: g *= 1 / (1 + (f / hi) ** 4)
    return np.fft.irfft(X * g, len(x))


def noise(n): return rng.standard_normal(n)


def add_wrapped(buf, start, sig):
    n = len(buf); idx = (np.arange(len(sig)) + start) % n
    np.add.at(buf, idx, sig)


def event(kind, ff, knock, load, ex):
    """One firing event (combustion) as a short signal."""
    L = int(SR * 0.09); t = np.arange(L) / SR
    body_f = 55 + ff * 0.9
    thump = np.sin(2 * np.pi * body_f * t) * np.exp(-t / 0.018) * (0.55 + 0.6 * load)
    sub = np.sin(2 * np.pi * body_f * 0.5 * t) * np.exp(-t / 0.03) * 0.5
    k = band(noise(L), 900, 3500) * np.exp(-t / 0.0035) * knock
    exh = band(noise(L), 120, 900) * np.exp(-t / 0.02) * ex
    return thump + sub + k + exh


def engine_loop(rpm, seconds, load, overrun=False, turbo=0.0):
    ff = rpm / 60 * 3                                  # firing frequency (Hz)
    cycles = max(2, round(seconds * rpm / 120))        # 1 cycle = 2 revolutions = 6 firings
    n = int(round(cycles * 120 / rpm * SR))
    buf = np.zeros(n)
    imbalance = np.array([1.0, 0.92, 1.08, 0.96, 1.05, 0.9])
    knock = 0.32 if rpm < 900 else 0.2
    if overrun: knock *= 0.25
    for k in range(cycles * 6):
        a = imbalance[k % 6] * (1 + 0.05 * rng.standard_normal())
        start = int(round(k * n / (cycles * 6)))
        sig = event("c", ff, knock, 0.15 if overrun else load, 0.9 if overrun else 0.25) * a * (0.35 if overrun else 1.0)
        add_wrapped(buf, start, sig)
    t = np.arange(n) / SR
    rev = rpm / 60
    # gear-train / injection-pump whine: integer cycles per loop (rev*cycles*2 is integral)
    whine = sum(np.sin(2 * np.pi * rev * h * t) / h for h in (18, 27, 36)) * (0.05 + 0.05 * (rpm / 2200))
    rumble = band(noise(n), 40, 260) * (0.25 + 0.25 * load)
    whistle = 0
    if turbo > 0:
        wf = round((1800 + 2400 * (rpm - 600) / 1600) * n / SR) * SR / n   # integral cycles per loop
        whistle = np.sin(2 * np.pi * wf * t) * turbo * 0.08
    x = buf + whine + rumble + whistle
    x = band(x, 25, 2600)          # deep, low-frequency diesel character
    return np.tanh(x * 1.6 / (np.max(np.abs(x)) or 1))


# ---------------------------------------------------------------- engine layers (reference RPM)
save("Engine_Idle.wav", engine_loop(650, 4.0, 0.2))
save("Engine_Low.wav", engine_loop(1000, 4.0, 0.55, turbo=0.2))
save("Engine_Mid.wav", engine_loop(1500, 4.0, 0.8, turbo=0.6))
save("Engine_High.wav", engine_loop(2050, 4.0, 1.0, turbo=1.0))
save("Engine_Brake.wav", engine_loop(1500, 4.0, 0.1, overrun=True))


# ---------------------------------------------------------------- start: crank → catch → settle
def start_sequence():
    dur = 4.6; n = int(SR * dur); t = np.arange(n) / SR
    rpm = np.where(t < 1.7, 190 + 20 * np.sin(2 * np.pi * 1.5 * t),
          np.where(t < 2.5, 190 + (980 - 190) * (np.clip(t - 1.7, 0, None) / 0.8) ** 0.6,
                   650 + 330 * np.exp(-(t - 2.5) / 0.55)))
    x = np.zeros(n)
    # starter motor: geared whine + brush noise, loaded down by each compression stroke
    comp = np.cumsum(rpm / 60 * 3) / SR                    # compression/firing phase
    load_mod = 0.6 + 0.4 * np.cos(2 * np.pi * comp)
    starter = (np.sin(2 * np.pi * np.cumsum(430 + rpm * 0.4) / SR) * 0.5 + band(noise(n), 1500, 5000) * 0.15) * load_mod
    starter *= np.clip((1.95 - t) / 0.3, 0, 1)
    x += starter * 0.6
    # cranking compressions (no combustion), then combustion once it catches
    nxt = 0.0; ph = 0.0
    for i in range(n):
        ph += rpm[i] / 60 * 3 / SR
        if ph >= 1:
            ph -= 1
            fire = t[i] > 1.55
            sig = event("c", rpm[i] / 20, 0.6 if fire else 0.05, 0.7 if fire else 0.1, 0.4) * (1.0 if fire else 0.35)
            end = min(n, i + len(sig)); x[i:end] += sig[:end - i]
    x += band(noise(n), 40, 260) * 0.25 * np.clip((t - 1.6) / 0.5, 0, 1)
    x = band(x, 25, 5000)
    fade = np.clip((dur - t) / 0.4, 0, 1)                   # hands over to the idle loop
    return np.tanh(x * 1.4 / np.max(np.abs(x))) * np.minimum(1, fade + 0.6)
save("Engine_Start.wav", start_sequence())


# ---------------------------------------------------------------- transmission / retarder
def retarder():
    n = SR * 3; t = np.arange(n) / SR
    x = sum(np.sin(2 * np.pi * 220 * h * t) / h ** 1.2 for h in (1, 2, 3, 5)) * 0.4 + band(noise(n), 300, 1800) * 0.35
    x += np.sin(2 * np.pi * 73 * t) * 0.3                   # drive-line hum
    return band(x, 50, 3500)
save("Retarder.wav", retarder())


def gear_shift():
    n = int(SR * 0.5); t = np.arange(n) / SR
    clunk = np.sin(2 * np.pi * 62 * t) * np.exp(-t / 0.05) + band(noise(n), 300, 2500) * np.exp(-t / 0.012) * 0.7
    whoosh = band(noise(n), 1500, 6000) * np.exp(-((t - 0.18) / 0.06) ** 2) * 0.25
    return clunk + whoosh
save("Gear_Shift.wav", gear_shift())


# ---------------------------------------------------------------- horn: twin-tone air horn (1 s seamless loop)
def horn():
    n = SR; t = np.arange(n) / SR
    x = np.zeros(n)
    for f in (330, 415):                                    # integral cycles in 1 s → seamless
        vib = 1 + 0.004 * np.sin(2 * np.pi * 6 * t)
        ph = 2 * np.pi * f * np.cumsum(vib) / SR
        ph -= ph[-1] * 0 if True else 0
        x += sum(np.sin(h * 2 * np.pi * f * t) / h ** 0.8 for h in range(1, 14))
    x = band(x, 180, 6000)
    return np.tanh(x * 1.8 / np.max(np.abs(x)))
save("Horn.wav", horn())


# ---------------------------------------------------------------- air, doors, clicks
def brake_air():
    n = int(SR * 0.7); t = np.arange(n) / SR
    return band(noise(n), 1800, 9000) * np.exp(-t / 0.18) * np.clip(t / 0.01, 0, 1) + band(noise(n), 200, 900) * np.exp(-t / 0.05) * 0.4
save("Brake_Air.wav", brake_air())


def door(opening):
    n = int(SR * 1.6); t = np.arange(n) / SR
    hiss_t = 0.0 if opening else 0.85
    hiss = band(noise(n), 2000, 9000) * np.exp(-np.maximum(t - hiss_t, 0) / 0.2) * (t >= hiss_t) * 0.6
    mech_win = ((t > 0.25) & (t < 1.15)) if opening else ((t > 0.02) & (t < 0.85))
    mech = (np.sign(np.sin(2 * np.pi * 95 * t)) * 0.15 + band(noise(n), 400, 2500) * 0.25) * mech_win
    thump_t = 1.25 if opening else 1.3
    tt = np.maximum(t - thump_t, 0)
    thump = (np.sin(2 * np.pi * 70 * tt) * np.exp(-tt / 0.06) + band(noise(n), 500, 3000) * np.exp(-tt / 0.01) * 0.5) * (t >= thump_t)
    return band(hiss + mech + thump * (0.7 if opening else 1.0), 40, 9500)
save("Door_Open.wav", door(True))
save("Door_Close.wav", door(False))


def click(f=2600, dur=0.05, decay=0.006):
    n = int(SR * dur); t = np.arange(n) / SR
    return np.sin(2 * np.pi * f * t) * np.exp(-t / decay) + band(noise(n), 1500, 8000) * np.exp(-t / 0.0015) * 0.8
save("Indicator_Tick.wav", click(2300, 0.06, 0.008))
save("Switch_Click.wav", click(3200, 0.04, 0.004))


def reverse_beep():
    n = SR; t = np.arange(n) / SR
    on = t < 0.45
    tone = np.sign(np.sin(2 * np.pi * 1000 * t)) * 0.6 + np.sin(2 * np.pi * 1000 * t) * 0.4
    env = np.clip(t / 0.01, 0, 1) * np.clip((0.45 - t) / 0.01, 0, 1)
    return band(tone * on * env, 300, 5000)
save("Reverse_Beep.wav", reverse_beep())


# ---------------------------------------------------------------- rolling, wind, cabin (seamless)
def tyre(gravel=False):
    n = SR * 3
    x = band(noise(n), 30, 700) * 1.0 + band(noise(n), 700, 2200) * 0.15
    if gravel:
        crackle = np.zeros(n); idx = rng.integers(0, n, 900); crackle[idx] = rng.standard_normal(900)
        x += band(crackle, 1200, 6000) * 4.0
    return x
save("Tyre_Roll.wav", tyre())
save("Tyre_Gravel.wav", tyre(True))


def wind():
    n = SR * 4; t = np.arange(n) / SR
    return band(noise(n), 250, 2200) * (0.75 + 0.25 * np.sin(2 * np.pi * 0.5 * t))
save("Wind.wav", wind())


def cabin():
    n = SR * 4; t = np.arange(n) / SR
    x = band(noise(n), 35, 140) * 1.0
    rattle = np.zeros(n); idx = rng.integers(0, n, 160); rattle[idx] = rng.standard_normal(160)
    x += band(rattle, 1500, 3200) * 1.5
    x += np.sin(2 * np.pi * 50 * t) * 0.08                                # electrical hum
    return x
save("Cabin_Ambience.wav", cabin())
print("done →", OUT)
