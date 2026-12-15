"""Weathered parapet cells in road_props_atlas.png (P1-06). Procedural, project-owned, deterministic.

Patches ONLY cells (4,1) "parapet white" and (5,1) "parapet striped" (256 px each) of the atlas written by
make_road_props_atlas.py; run this after that script. On the blocks, cell x runs along the block (1.2 m) and cell y is its
height (0.64 m), image bottom = block bottom. Himachal roadside parapets: lime-white paint (some with black bands),
splash grime from the road at the bottom, rain streaks from the top edge, chipped paint showing grey concrete.

    python3 Tools/Art/patch_parapet_cells.py
"""
import numpy as np
from PIL import Image, ImageFilter

PATH, C = "Assets/BharatBus/Art/Road/road_props_atlas.png", 256
rng = np.random.default_rng(1606)
atlas = Image.open(PATH).convert("RGB")
yy, xx = np.mgrid[0:C, 0:C].astype(np.float32)
v = 1.0 - yy / (C - 1)                                 # 0 = bottom of the block, 1 = top

def smooth_noise(cells, seed):
    r = np.random.default_rng(seed).random((cells, cells)).astype(np.float32)
    return np.asarray(Image.fromarray((r * 255).astype(np.uint8)).resize((C, C), Image.BICUBIC), np.float32) / 255.0

def weather(paint, seed):
    """paint: HxWx3 float 0..1 base paint. Returns weathered RGB."""
    img = paint.copy()
    concrete = np.array([0.56, 0.55, 0.52], np.float32)
    # chipped paint: thresholded noise, more near the top corners and the bottom edge
    chips = smooth_noise(24, seed) * 0.7 + smooth_noise(64, seed + 1) * 0.3
    wear = chips + 0.18 * (np.abs(xx / C - 0.5) * 2) ** 3 + 0.15 * (1 - v) ** 6
    chip_mask = np.clip((wear - 0.83) * 14, 0, 1)[..., None]
    img = img * (1 - chip_mask) + concrete * chip_mask
    # splash grime from the road: bottom 30 %, brown-grey, noisy upper edge
    g_edge = 0.18 + 0.12 * smooth_noise(16, seed + 2)
    grime = np.clip((g_edge - v) / 0.12, 0, 1) ** 1.3 * 0.55
    img = img * (1 - grime[..., None]) + np.array([0.33, 0.30, 0.26], np.float32) * grime[..., None]
    # rain streaks from the top edge
    streak_x = rng.choice(C, 14, replace=False)
    streaks = np.zeros((C, C), np.float32)
    for x in streak_x:
        length = rng.uniform(0.2, 0.6)
        w = rng.uniform(1.0, 3.0)
        streaks += np.exp(-((xx - x) / w) ** 2) * np.clip((v - (1 - length)) / length, 0, 1) * rng.uniform(0.10, 0.25)
    img = img * (1 - np.clip(streaks, 0, 0.35)[..., None])
    # fine grain
    img *= (0.96 + 0.08 * smooth_noise(128, seed + 3))[..., None]
    return np.clip(img, 0, 1)

white = np.ones((C, C, 3), np.float32) * np.array([0.91, 0.90, 0.87], np.float32)
striped = white.copy()
band = ((xx // (C / 8)) % 2 == 1)                      # four black bands along the block
striped[band] = np.array([0.07, 0.07, 0.075], np.float32)
striped = np.asarray(Image.fromarray((striped * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(0.8)), np.float32) / 255.0

for col, paint, seed in ((4, white, 41), (5, striped, 51)):
    cell = weather(paint, seed)
    atlas.paste(Image.fromarray((cell * 255 + 0.5).astype(np.uint8)), (col * C, 1 * C))
atlas.save(PATH)
print("patched parapet cells (4,1) and (5,1) in", PATH)
