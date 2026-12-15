"""Broadleaf leaf-cluster card (P1-07): RGBA, alpha-tested. Procedural, project-owned, deterministic.

One 512 px card = a ~1.2 m spray of leaves (subtropical broadleaf: mango / toon / sal-like simple leaves), as seen in the
Kangra valley floor. Leaves: pointed ellipses 5-12 cm, three green tones with a lighter mid-rib, darker toward the cluster
centre (self-shadowing); a thin twig skeleton. Alpha 1 inside leaves, 0 elsewhere (alpha-clip 0.45).

    python3 Tools/Art/make_broadleaf_texture.py
"""
import math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

N, SS = 512, 2
rng = np.random.default_rng(1707)
img = Image.new("RGBA", (N * SS, N * SS), (0, 0, 0, 0))
d = ImageDraw.Draw(img)
cx, cy = N * SS / 2, N * SS * 0.55
# twigs from the bottom centre
tips = []
for k in range(9):
    a = math.radians(-90 + rng.uniform(-70, 70))
    L = rng.uniform(0.25, 0.45) * N * SS
    x1, y1 = N * SS / 2 + rng.normal(0, 10), N * SS * 0.98
    x2, y2 = cx + math.cos(a) * L, cy + math.sin(a) * L
    d.line([(x1, y1), ((x1 + x2) / 2 + rng.normal(0, 20), (y1 + y2) / 2), (x2, y2)], fill=(70, 55, 40, 255), width=3 * SS)
    tips.append((x2, y2))
greens = [(52, 92, 34), (70, 112, 42), (90, 128, 52), (44, 80, 32)]
for k in range(520):
    tx, ty = tips[rng.integers(len(tips))]
    r = rng.uniform(0, 1) ** 0.6 * N * SS * 0.36
    a = rng.uniform(0, 2 * math.pi)
    x, y = cx + (tx - cx) * 0.5 + math.cos(a) * r, cy + (ty - cy) * 0.5 + math.sin(a) * r * 0.85
    if not (20 < x < N * SS - 20 and 20 < y < N * SS - 20):
        continue
    length = rng.uniform(16, 34) * SS
    width = length * rng.uniform(0.32, 0.45)
    ang = rng.uniform(0, 2 * math.pi)
    dist = math.hypot(x - cx, y - cy) / (N * SS * 0.4)
    shade = 0.62 + 0.38 * min(1.0, dist) + rng.normal(0, 0.06)        # darker toward the centre
    g = greens[rng.integers(len(greens))]
    col = tuple(int(max(0, min(255, c * shade))) for c in g) + (255,)
    pts = []
    for t in np.linspace(0, 2 * math.pi, 14, endpoint=False):
        px = math.cos(t) * length / 2
        py = math.sin(t) * width / 2 * (1 - 0.55 * (px / (length / 2)) ** 2 if px > 0 else 1)   # pointed tip
        pts.append((x + px * math.cos(ang) - py * math.sin(ang), y + px * math.sin(ang) + py * math.cos(ang)))
    d.polygon(pts, fill=col)
    rib = tuple(min(255, int(c * 1.25)) for c in col[:3]) + (255,)
    d.line([(x - math.cos(ang) * length * 0.45, y - math.sin(ang) * length * 0.45), (x + math.cos(ang) * length * 0.45, y + math.sin(ang) * length * 0.45)], fill=rib, width=SS)
out = img.resize((N, N), Image.LANCZOS)
a = np.asarray(out).copy()
# dilate colour into transparent texels so mip-mapped edges do not go black
rgb = Image.fromarray(a[..., :3]).filter(ImageFilter.MaxFilter(5))
a[..., :3] = np.where(a[..., 3:4] > 8, a[..., :3], np.asarray(rgb))
Image.fromarray(a).save("Assets/BharatBus/Art/Trees/broadleaf_cluster.png")
print("broadleaf_cluster.png", N, "px, alpha coverage", round(float((a[..., 3] > 115).mean()), 3))
