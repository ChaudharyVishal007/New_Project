"""Crack-free asphalt (road realism, 2026-12-24). The CC0 asphalt_02 set has one long crack that repeats every road width along every road.
Its cracked columns are covered with clean columns of the same texture (same shift for every map, so colour, bump and gloss still agree).
Cracks are then placed as decals (build_road_decals.py). Output: asphalt_clean_{diff,nor_gl,mask,mask_wet}. Deterministic.
    python3 Tools/Art/make_clean_asphalt.py
"""
import numpy as np
from PIL import Image
T = "Assets/BharatBus/Art/Textures/"
SRC = {"asphalt_02_diff_2k.jpg": "asphalt_clean_diff.jpg", "asphalt_02_nor_gl_2k.jpg": "asphalt_clean_nor_gl.jpg",
       "asphalt_02_mask_2k.png": "asphalt_clean_mask.png", "asphalt_02_mask_wet_2k.png": "asphalt_clean_mask_wet.png"}
N = 1024                                             # the size the game used already
COVER = [(0.075, 0.175, 0.13, 0.37), (0.485, 0.85, -0.33, 0.53)]   # from u, to u, shift u, shift v
FEATHER = 0.018
for src, out in SRC.items():
    im = Image.open(T + src); im = im.convert("RGBA" if im.mode == "RGBA" else "RGB").resize((N, N), Image.LANCZOS)
    a = np.asarray(im, np.float32); r = a.copy(); u = (np.arange(N) + 0.5) / N
    for u0, u1, du, dv in COVER:
        k = np.clip(np.minimum(u - u0, u1 - u) / FEATHER + 0.5, 0, 1)[None, :, None]
        r = r * (1 - k) + np.roll(np.roll(a, -round(du * N), 1), round(dv * N), 0) * k
    res = Image.fromarray(np.clip(r + 0.5, 0, 255).astype(np.uint8), im.mode)
    res.save(T + out, quality=93) if out.endswith("jpg") else res.save(T + out)
    print(out, res.size, "mean", r.mean((0, 1)).round(1), "was", a.mean((0, 1)).round(1))
