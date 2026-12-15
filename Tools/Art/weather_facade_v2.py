"""Facade atlas v2 weathering (P1-08). Post-pass on Assets/BharatBus/Art/Buildings/facade_atlas.png, run AFTER
make_building_atlas.py and BEFORE make_pbr_masks.py. Procedural, project-owned, deterministic (fixed seed).

Only PLASTER pixels change (pixels close to the column's wall colour), so glass, frames, sunshades, sills, doors and
shutters keep the flat paint colours that make_pbr_masks.py classifies. Adds, per bay:
  - soft cast shadow under each chajja (sunshade) and sill
  - monsoon algae / dirt streaks running down from chajja and sill edges (grey-green, wide, fading)
  - damp plinth on ground-floor bays (row 2 door bays; rows 3-4 shop bays get a lighter dirt band)
  - low-frequency mottling of the plaster
  - a split AC outdoor unit beside the upper-floor window in two of the four colours (rows 0)

    python3 Tools/Art/make_building_atlas.py && python3 Tools/Art/weather_facade_v2.py && python3 Tools/Art/make_pbr_masks.py
"""
import numpy as np
from PIL import Image, ImageFilter

PATH = "Assets/BharatBus/Art/Buildings/facade_atlas.png"
CW, CH = 512, 341
WALLS = [(226, 214, 186), (232, 231, 224), (178, 204, 214), (226, 182, 166)]
CHAJJA, SILL = np.array((150, 148, 140), np.float32), np.array((170, 168, 160), np.float32)
rng = np.random.default_rng(1808)
img = np.asarray(Image.open(PATH).convert("RGB")).astype(np.float32)
H, W, _ = img.shape

def smooth_noise(h, w, cells_y, cells_x, seed):
    r = np.random.default_rng(seed).random((cells_y, cells_x)).astype(np.float32)
    return np.asarray(Image.fromarray((r * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255.0

for col, wall in enumerate(WALLS):
    wall = np.array(wall, np.float32)
    for row in range(6):
        y0, x0 = row * CH, col * CW
        cell = img[y0:y0 + CH, x0:x0 + CW]
        if row in (3, 4):
            # shop bays: lighter dirt band at the bottom only (the bay base colour is the sill grey)
            v = np.linspace(0, 1, CH)[:, None]
            dirt = np.clip((v - 0.86) / 0.14, 0, 1) * 0.16
            cell *= (1 - dirt[..., None] * np.array([1.0, 0.95, 1.05], np.float32))
            continue
        # the base atlas's thin scratch-like "rain streaks" (2-5 px vertical lines over everything): remove them by shape.
        # A pixel that differs from its left/right neighbours 6 px away, while those two agree, is on a thin vertical line.
        for _ in range(2):
            l, r = np.roll(cell, 6, 1), np.roll(cell, -6, 1)
            mid = (l + r) * 0.5
            line = (np.abs(cell - mid).sum(-1) > 24) & (np.abs(l - r).sum(-1) < 24) & (np.abs(mid - wall).sum(-1) < 50)   # on plaster only: grills stay
            cell[line] = mid[line]
        plaster = (np.abs(cell - wall).sum(-1) < 60)                         # wall pixels only
        ledge = (np.abs(cell - CHAJJA).sum(-1) < 30) | (np.abs(cell - SILL).sum(-1) < 30)
        # ledges: keep rows that are a wide horizontal run (chajjas/sills), not streak artefacts
        runs = ledge.sum(1) > 60
        ledge &= runs[:, None]
        shade = np.zeros((CH, CW), np.float32)
        ys, xs = np.nonzero(ledge)
        if len(ys):
            # cast shadow: up to 14 px below each ledge pixel column, strongest right under it
            bottom = {}
            for y, x in zip(ys, xs): bottom[x] = max(bottom.get(x, -1), y)
            for x, yb in bottom.items():
                for k in range(1, 22):
                    if yb + k < CH: shade[yb + k, x] = max(shade[yb + k, x], 0.42 * (1 - k / 22) ** 1.4)
            # streaks from random points along the ledges
            for _ in range(8):
                i = rng.integers(len(xs)); x, yb = xs[i], bottom[xs[i]]
                length = rng.uniform(50, 200); width = rng.uniform(7, 16); strength = rng.uniform(0.14, 0.26)
                yy = np.arange(CH)[:, None]; xx = np.arange(CW)[None, :]
                drift = (yy - yb) * rng.normal(0, 0.03)
                streak = np.exp(-((xx - x - drift) / width) ** 2) * np.clip(1 - (yy - yb) / length, 0, 1) * (yy > yb)
                shade = np.maximum(shade, streak * strength)
        # damp plinth on ground-floor door bays
        if row == 2:
            v = np.linspace(0, 1, CH)[:, None]
            edge = 0.84 + 0.04 * smooth_noise(CH, CW, 4, 24, 900 + col)
            shade = np.maximum(shade, np.clip((v - edge) / 0.06, 0, 1) * 0.34)
        mottle = (smooth_noise(CH, CW, 6, 8, 100 + col * 7 + row) - 0.5) * 0.10
        k = np.where(plaster, np.clip(shade, 0, 0.45), 0)[..., None]
        algae = np.array([0.80, 0.86, 0.80], np.float32)                     # grey-green monsoon staining
        out = cell * (1 - k) + cell * algae * k * 0.6
        out *= np.where(plaster, 1 + mottle, 1)[..., None]
        # AC outdoor unit beside the upper-floor window (rows 0, white and salmon columns): (400..490, 250..330) in 512 px
        if row == 0 and col in (1, 3):
            s = CH / 512
            ax0, ax1, ay0, ay1 = 398, 492, int(250 * s), int(330 * s)
            out[ay0:ay1, ax0:ax1] = (206, 203, 192)
            for gx in range(ax0 + 8, ax1 - 8, 7): out[ay0 + 6:ay1 - 6, gx:gx + 2] = (150, 148, 140)   # grille
            out[ay0 + 10:ay1 - 10, ax0 + 10:ax0 + 44] = (120, 118, 112)                                     # fan disc (square, dark)
            out[ay1:ay1 + 3, ax0:ax1] = (110, 108, 100)                                                     # bracket shadow
            dy = np.arange(ay1 + 3, min(CH, ay1 + 60))
            out[dy, ax0 + 30:ax0 + 34] *= 0.85                                                              # drip line
        img[y0:y0 + CH, x0:x0 + CW] = out

Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).save(PATH)
print("facade_atlas.png weathered (v2)")
