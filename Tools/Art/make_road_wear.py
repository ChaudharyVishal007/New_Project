"""Asphalt wear v2 (P1-06): detail albedo for M_Road. Procedural, project-owned, deterministic (fixed seed).

Mapped across the full road width (u 0..1) and 20 road widths along it (M_Road detail tiling 1 x 0.05), tiled along v.
URP Lit _DETAIL_MULX2: albedo x (2 x sample), so 0.5 (128) is neutral; the mean stays ~0.47 like the old texture.
Left-hand traffic, two lanes. Art bible: lighter wheel tracks, darker oil band between them, patches, edge break-up.
  - wheel tracks at u 0.13/0.37 and 0.63/0.87: polished, lighter;   oil drip band at each lane centre: darker
  - edges (outer ~6 %): dust and crumbled asphalt with a ragged boundary toward the gravel shoulder
  - 7 repair patches: irregular, fresher (darker) asphalt with a dark sealed seam, mostly in the wheel tracks
  - sealed cracks (dark thin lines): longitudinal near the edges, a few transverse, two alligator zones
  - low-frequency mottling (+-3 %) to break the tiling

    python3 Tools/Art/make_road_wear.py
"""
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

W, H, SS = 256, 2048, 2                    # output size; supersampling for the line work
rng = np.random.default_rng(1606)
u = (np.arange(W) + 0.5) / W

def wrap_noise(h, w, cells_y, cells_x, seed):
    """Smooth value noise that tiles along y (bicubic upsample of a wrapped random grid)."""
    r = np.random.default_rng(seed).random((cells_y, cells_x)).astype(np.float32)
    big = Image.fromarray((r * 255).astype(np.uint8)).resize((cells_x * 8, cells_y * 8), Image.BICUBIC)
    a = np.asarray(big, np.float32) / 255.0
    a = np.vstack([a, a[:8]])                # wrap seam
    return np.asarray(Image.fromarray((a * 255).astype(np.uint8)).resize((w, h + h // cells_y), Image.BICUBIC), np.float32)[:h] / 255.0

base = np.full((H, W), 0.455, np.float32)
# lane structure (profile across u)
def band(c, w): return np.exp(-((u - c) / w) ** 2)
tracks = sum(band(c, 0.045) for c in (0.13, 0.37, 0.63, 0.87))
oil = band(0.25, 0.05) + band(0.75, 0.05)
base += 0.065 * tracks - 0.075 * oil
# edges: dust, ragged boundary
edge_n = wrap_noise(H, W, 64, 8, 11)
edge = np.maximum(0, 1 - np.minimum(u, 1 - u)[None, :] / (0.035 + 0.05 * edge_n))
base += 0.17 * np.clip(edge, 0, 1) ** 1.5
# mottling
base += 0.06 * (wrap_noise(H, W, 32, 4, 12) - 0.5) + 0.03 * (wrap_noise(H, W, 128, 16, 13) - 0.5)

# patches and cracks drawn at 2x, then downsampled
hi = Image.new("L", (W * SS, H * SS), 0)      # darkening amount x 255
d = ImageDraw.Draw(hi)
for k in range(7):
    cu = rng.choice([0.13, 0.37, 0.63, 0.87]) + rng.normal(0, 0.03)
    cv = rng.uniform(0, 1)
    pw, ph = rng.uniform(0.10, 0.22), rng.uniform(0.02, 0.06)     # fraction of width / length
    pts = []
    for a in np.linspace(0, 2 * np.pi, 14, endpoint=False):
        rr = 1 + rng.normal(0, 0.12)
        pts.append(((cu + np.cos(a) * pw / 2 * rr) * W * SS, (cv + np.sin(a) * ph / 2 * rr) * H * SS))   # unwrapped; drawn at 3 offsets
    for dy in (-H * SS, 0, H * SS):                                # wrap along v
        q = [(x, y + dy) for x, y in pts]
        d.polygon(q, fill=30)
        d.line(q + [q[0]], fill=48, width=2 * SS)                  # sealed seam

def crack(x, y, dx, dy, steps, jitter, width, dark):
    pts = [(x, y)]; a0 = np.arctan2(dy, dx); a = a0
    for _ in range(steps):
        a += rng.normal(0, jitter) + 0.15 * (a0 - a)          # wandering heading, pulled back toward the main direction
        x += np.cos(a) * 6 * SS; y += np.sin(a) * 6 * SS
        pts.append((x, y))
    for oy in (-H * SS, 0, H * SS):
        d.line([(px, py + oy) for px, py in pts], fill=dark, width=width)
for k in range(7):                                                  # longitudinal, near the edges and the centre joint
    x = rng.choice([0.08, 0.5, 0.92]) * W * SS + rng.normal(0, 6 * SS)
    crack(x, rng.uniform(0, H * SS), 0, 1, rng.integers(30, 110), 0.12, SS, 80)
for k in range(8):                                                  # transverse
    crack(rng.uniform(0.05, 0.3) * W * SS, rng.uniform(0, H * SS), 1, 0, rng.integers(8, 30), 0.3, SS, 95)
for k in range(2):                                                  # alligator zones in a wheel track
    cx, cy = rng.choice([0.37, 0.63]) * W * SS, rng.uniform(0, H * SS)
    for j in range(26):
        crack(cx + rng.normal(0, 9 * SS), cy + rng.normal(0, 40 * SS), rng.normal(0, 1), rng.normal(0, 1), rng.integers(2, 6), 0.9, SS, 90)
lines = np.asarray(hi.filter(ImageFilter.GaussianBlur(0.6 * SS)).resize((W, H), Image.LANCZOS), np.float32) / 255.0

img = np.clip(base * (1 - lines * 0.9), 0, 1)
Image.fromarray((img * 255 + 0.5).astype(np.uint8)).convert("RGB").save("Assets/BharatBus/Art/Road/road_wear_v2.png")
print(f"road_wear_v2.png {W}x{H}: mean {img.mean() * 255:.1f} (old texture 119.9), p5 {np.percentile(img, 5) * 255:.0f}, p95 {np.percentile(img, 95) * 255:.0f}")
