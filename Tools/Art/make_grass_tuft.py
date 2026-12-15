"""Grass tuft card (P1-07 part 2): RGBA, alpha-tested. Procedural, project-owned, deterministic.

One 256x256 card = a ~0.5 m clump of blades rooted at the bottom centre. Colours follow the terrain's valley grass
(T_GrassGreen, mean ~ (106, 120, 49)) with drier yellow tips, so tufts sit on the ground layer without a colour jump.

    python3 Tools/Art/make_grass_tuft.py
"""
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

N, SS = 256, 4
rng = np.random.default_rng(1708)
img = Image.new("RGBA", (N * SS, N * SS), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
base = [(88, 104, 40), (104, 118, 48), (120, 128, 56), (96, 110, 44)]
for k in range(90):
    x0 = N * SS / 2 + rng.normal(0, N * SS * 0.09)
    h = rng.uniform(0.45, 0.95) * N * SS
    lean = rng.normal(0, 0.35)
    w = rng.uniform(4, 8) * SS
    pts_l, pts_r = [], []
    for t in np.linspace(0, 1, 9):
        x = x0 + lean * h * t * t
        y = N * SS - t * h
        ww = w * (1 - t) ** 0.8
        pts_l.append((x - ww / 2, y)); pts_r.append((x + ww / 2, y))
    c = base[rng.integers(len(base))]
    shade = rng.uniform(0.75, 1.1)
    col = tuple(int(min(255, v * shade)) for v in c) + (255,)
    d.polygon(pts_l + pts_r[::-1], fill=col)
    # dry tip
    tip = (int(min(255, c[0] * 1.45)), int(min(255, c[1] * 1.25)), int(c[2] * 1.1), 255)
    d.polygon(pts_l[-3:] + pts_r[-3:][::-1], fill=tip)
out = img.resize((N, N), Image.LANCZOS)
a = np.asarray(out).copy()
rgb = np.asarray(Image.fromarray(a[..., :3]).filter(ImageFilter.MaxFilter(5)))
a[..., :3] = np.where(a[..., 3:4] > 8, a[..., :3], rgb)
Image.fromarray(a).save("Assets/BharatBus/Art/Vegetation/grass_tuft.png")
print("grass_tuft.png", N, "px, alpha coverage", round(float((a[..., 3] > 115).mean()), 3))
