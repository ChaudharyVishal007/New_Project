"""Wet variants of the road PBR masks (P1-05), derived from masks already in the project (CC0 Poly Haven sources).

URP Lit reads smoothness as  _Smoothness x mask alpha.  Dry asphalt alpha averages ~0.23, so no _Smoothness value can
make a wet road glossy. The wet mask keeps R (metal), G (AO) and B (height) and raises A: water first fills the low
parts of the surface (B = height proxy), so crevices go near-mirror while the tops of the aggregate stay a little rough.
DayNightWeather swaps these in while it rains and blends _Smoothness from the dry look up to 1.

    python3 Tools/Art/make_wet_masks.py
"""
import numpy as np
from PIL import Image

TEX = "Assets/BharatBus/Art/Textures"
# (source mask, output, base smoothness of water film, extra smoothness in low areas)
JOBS = [
    ("asphalt_02_mask_2k.png", "asphalt_02_mask_wet_2k.png", 0.62, 0.33),
    ("gravel_mask_2k.png", "gravel_mask_wet_2k.png", 0.40, 0.35),
]

for src, dst, base, low in JOBS:
    a = np.asarray(Image.open(f"{TEX}/{src}").convert("RGBA")).astype(np.float32) / 255.0
    h = a[..., 2]
    hn = (h - np.percentile(h, 5)) / max(1e-3, np.percentile(h, 95) - np.percentile(h, 5))
    hn = np.clip(hn, 0, 1)
    wet = np.clip(base + low * (1.0 - hn) + 0.25 * (a[..., 3] - a[..., 3].mean()), 0, 0.97)
    out = a.copy(); out[..., 3] = wet
    Image.fromarray((out * 255 + 0.5).astype(np.uint8)).save(f"{TEX}/{dst}")
    print(f"{dst}: dry alpha mean {a[..., 3].mean():.3f} -> wet {wet.mean():.3f}")
