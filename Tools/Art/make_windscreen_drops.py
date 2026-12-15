"""Tileable rain-drop texture for the windscreen film (P1-05). Procedural, project-owned, deterministic (fixed seed).

512 px covers 0.4 m of glass (BusWipers tiles it at 2.5 per metre): drops of 2-9 mm, each a soft lens: a faint body,
a darker lower rim (the drop refracts the darker road/bonnet below) and a small bright highlight up-left (sky).

    python3 Tools/Art/make_windscreen_drops.py
"""
import numpy as np
from PIL import Image

N, SEED, COUNT = 512, 1205, 1300
rng = np.random.default_rng(SEED)
rgb = np.zeros((N, N, 3), np.float32)
alpha = np.zeros((N, N), np.float32)
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)

for _ in range(COUNT):
    cx, cy = rng.uniform(0, N, 2)
    r = rng.choice([1.6, 2.5, 3.5, 5.0, 7.0, 10.0], p=[0.25, 0.25, 0.2, 0.15, 0.1, 0.05])
    sx = r * rng.uniform(0.85, 1.15)
    for ox in (-N, 0, N):                      # wrap so the tile repeats seamlessly
        for oy in (-N, 0, N):
            dx, dy = (xx - cx - ox) / sx, (yy - cy - oy) / r
            d = np.sqrt(dx * dx + dy * dy)
            m = d < 1.0
            if not m.any():
                continue
            body = np.clip(1.0 - d, 0, 1) ** 0.4
            rim = np.clip((d - 0.55) / 0.45, 0, 1) * np.clip(dy, 0, 1)            # lower rim
            hi = np.exp(-(((dx + 0.35) ** 2 + (dy + 0.4) ** 2) / 0.04))             # highlight up-left
            a = np.where(m, 0.35 * body + 0.45 * rim + 0.6 * hi, 0)
            c = np.where(m[..., None], np.stack([0.75 - 0.5 * rim + 0.6 * hi] * 3, -1), 0)
            upd = a > alpha
            alpha = np.where(upd, a, alpha)
            rgb = np.where(upd[..., None], c, rgb)

img = np.dstack([np.clip(rgb, 0, 1), np.clip(alpha, 0, 1)])
Image.fromarray((img * 255 + 0.5).astype(np.uint8)).save("Assets/BharatBus/Art/Weather/windscreen_drops.png")
print("windscreen_drops.png", N, "px,", COUNT, "drops, alpha mean", round(float(alpha.mean()), 3))
