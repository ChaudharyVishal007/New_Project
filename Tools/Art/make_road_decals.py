"""Finishes the Blender road decal bake for the game and draws the worn line paint (road realism, 2026-12-24). Deterministic, own work.
    python3 Tools/Art/make_road_decals.py <folder with raw_col.png and raw_nor.png>
Writes Art/Road/road_decals.png + road_decals_nor.png (2048) and road_paint_worn.png (256 x 1024: left half white, right half yellow; 16 m long).
"""
import sys
import numpy as np
from PIL import Image
D = sys.argv[1]; O = "Assets/BharatBus/Art/Road/"; rng = np.random.default_rng(24)
def noise(h, w, cy, cx):
    r = rng.random((cy, cx)).astype(np.float32); r = np.pad(r, 4, mode="wrap")
    im = np.asarray(Image.fromarray((r * 255).astype(np.uint8)).resize((round(r.shape[1] * w / cx), round(r.shape[0] * h / cy)), Image.BICUBIC), np.float32) / 255
    y, x = round(4 * h / cy), round(4 * w / cx); return im[y:y + h, x:x + w]
c = np.asarray(Image.open(D + "/raw_col.png").convert("RGBA"), np.float32) / 255; n = np.asarray(Image.open(D + "/raw_nor.png").convert("RGBA"), np.float32) / 255
H = W = 2048; q = 512
c[..., 3] *= 1.0; c[2 * q:3 * q, 2 * q:, 3] *= .86                      # cracks let a little of the asphalt through
yy, xx = np.mgrid[0:q, 0:q] / q - .5                                     # oil and coolant drips: soft dark stain
d = np.hypot(xx * 1.25, yy) + .16 * (noise(q, q, 7, 7) - .5) + .07 * (noise(q, q, 24, 24) - .5)
a = np.clip((.36 - d) / .22, 0, 1) ** 1.3 * .62
for _ in range(70):
    x, y, r = rng.normal(0, .17), rng.normal(0, .17), rng.uniform(.004, .016); a = np.maximum(a, np.clip((r - np.hypot(xx - x, yy - y)) / .006, 0, 1) * .6)
c[3 * q:, 2 * q:3 * q] = np.dstack([np.full((q, q), .035), np.full((q, q), .034), np.full((q, q), .034), a]); n[3 * q:, 2 * q:3 * q] = (.5, .5, 1, 0)
def blur(a, r):                                                         # box blur, both ways
    for ax in (0, 1):
        k = np.cumsum(np.pad(a, [(r + 1, r) if i == ax else (0, 0) for i in range(3)], mode="edge").astype(np.float64), ax)
        a = (np.take(k, range(2 * r + 1, k.shape[ax]), ax) - np.take(k, range(0, k.shape[ax] - 2 * r - 1), ax)) / (2 * r + 1)
    return a.astype(np.float32)
def fill(rgb, alpha):                                                   # spread colours under the transparent pixels so small mips do not go dark
    acc, wt = rgb * alpha[..., None], alpha.copy()
    for r in (2, 6, 18, 60):
        b = blur(np.dstack([acc, wt]), r)
        m = wt < .02; acc[m] = b[m][:, :3]; wt[m] = b[m][:, 3]
    return np.where(wt[..., None] > 1e-4, acc / np.maximum(wt, 1e-4)[..., None], rgb)
rgb = fill(c[..., :3], c[..., 3]); Image.fromarray((np.dstack([rgb, c[..., 3]]).clip(0, 1) * 255 + .5).astype(np.uint8)).save(O + "road_decals.png")
al = n[..., 3:]; nn = n[..., :3] * al + np.array([.5, .5, 1]) * (1 - al); Image.fromarray((nn.clip(0, 1) * 255 + .5).astype(np.uint8)).save(O + "road_decals_nor.png")
h, w = 1024, 256                                                        # worn thermoplastic paint
wear = .45 * noise(h, w, 9, 2) + .30 * noise(h, w, 60, 15) + .25 * noise(h, w, 256, 64); wear = (wear - wear.mean()) / wear.std()
grit = rng.random((h, w)); al = np.clip(1.25 - .42 * np.clip(wear + .55, 0, 3) - .35 * (grit > .86), .0, 1) * .93
x = (np.arange(w) + .5) / w; e = np.minimum(np.abs(x % .5 - .05), np.abs(x % .5 - .45)); inside = ((x % .5) > .05) & ((x % .5) < .45)
al *= np.where(inside, np.clip(e / .02 + .45 * (noise(h, w, 200, 50) - .1), 0, 1), 0)
t = .90 + .10 * noise(h, w, 30, 8) - .10 * np.clip(wear, 0, 2) / 2; col = np.where((x < .5)[None, :, None], np.array([.80, .79, .74]), np.array([.80, .58, .10])) * t[..., None]
Image.fromarray((np.dstack([col, al]).clip(0, 1) * 255 + .5).astype(np.uint8)).save(O + "road_paint_worn.png"); print("ok; paint cover", al[:, 20:108].mean().round(2))
