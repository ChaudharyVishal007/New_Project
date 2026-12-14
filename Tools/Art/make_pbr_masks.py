"""
PBR mask maps for the Unity URP shaders, built from textures already in the project (no new sources).

1) Poly Haven (CC0) ARM textures  ->  *_mask_2k.png
   ARM = R ambient occlusion, G roughness, B metal  (Poly Haven convention)
   URP mask = R metallic, G occlusion, B height/detail mask, A smoothness
   - URP Lit:          _MetallicGlossMap (R metal, A smoothness) + _OcclusionMap (G)  -> one texture for both
   - URP Terrain/Lit:  TerrainLayer.maskMapTexture (R metal, G AO, B height, A smoothness)
   B is filled with a height proxy from the AO channel (crevices low, tops high). It is only used if
   height-based terrain blending is switched on, which it is not.

2) Project-owned procedural facade atlas (Assets/BharatBus/Art/Buildings/facade_atlas.png)
   -> facade_atlas_mask.png (glass glossy, metal shutters/grills semi-metallic, plaster matte)
   -> facade_atlas_normal.png (frames, sills and sunshades stand out; glass and shop openings are recessed)
   Surfaces are classified from the atlas's own flat paint colours (see make_building_atlas.py).

    python3 Tools/Art/make_pbr_masks.py
"""
import os
import numpy as np
from PIL import Image, ImageFilter

TEX = "Assets/BharatBus/Art/Textures"
BLD = "Assets/BharatBus/Art/Buildings"


def arm_to_mask(arm_path, out_path, smooth_scale=1.0):
    a = np.asarray(Image.open(arm_path).convert("RGB")).astype(np.float32) / 255.0
    ao, rough, metal = a[..., 0], a[..., 1], a[..., 2]
    smooth = np.clip((1.0 - rough) * smooth_scale, 0, 1)
    height = np.clip(0.5 + (ao - ao.mean()) * 2.0, 0, 1)
    m = np.stack([metal, ao, height, smooth], -1)
    Image.fromarray((m * 255 + 0.5).astype(np.uint8), "RGBA").save(out_path)
    print(f"{os.path.basename(out_path):38s} smooth mean {smooth.mean():.3f}  ao mean {ao.mean():.3f}  metal mean {metal.mean():.3f}")


for name in ["asphalt_02", "gravel", "forest_ground_04", "leafy_grass", "aerial_rocks_02",
             "painted_plaster_wall", "worn_corrugated_iron"]:
    src = f"{TEX}/{name}_arm_2k.jpg"
    if os.path.exists(src):
        arm_to_mask(src, f"{TEX}/{name}_mask_2k.png")


# ---------------------------------------------------------------- facade atlas
def facade():
    img = np.asarray(Image.open(f"{BLD}/facade_atlas.png").convert("RGB")).astype(np.float32)
    H, W, _ = img.shape

    def near(col, tol):
        return np.sqrt(((img - np.array(col, np.float32)) ** 2).sum(-1)) < tol

    glass = near((38, 48, 56), 22) | near((60, 80, 92), 22)
    shop_dark = near((30, 28, 26), 18)                                   # open shop interior
    grill = near((70, 70, 72), 12)                                       # iron grill
    frame = near((200, 200, 196), 14) | near((190, 192, 194), 12)        # painted/aluminium frames
    shutter = near((150, 152, 156), 12) | near((95, 95, 98), 10)
    for c in range(4):
        shutter |= near((135 + 10 * c, 138 + 6 * c, 142), 10)
    sunshade = near((150, 148, 140), 18) | near((170, 168, 160), 16) | near((120, 118, 112), 14)
    wood = near((110, 70, 45), 22) | near((120, 90, 60), 22) | near((80, 50, 30), 18)

    # the atlas has painted rain streaks (thin lines) that can match frame/sunshade colours: drop thin features,
    # and only accept grill bars inside window openings
    def opening(m, size):
        im = Image.fromarray((m * 255).astype(np.uint8))
        return np.asarray(im.filter(ImageFilter.MinFilter(size)).filter(ImageFilter.MaxFilter(size))) > 127

    def dilate(m, size):
        return np.asarray(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(size))) > 127

    # shop rows (layout from make_building_atlas.py: 4 columns x 6 rows, cell 512 x 341 px, drawn at 512 x 512):
    # row 3 = open shop (slats in the top part, dark interior below), row 4 = closed rolling shutter
    CW, CH = W // 4, H // 6
    yy, xx = np.mgrid[0:H, 0:W]
    cx, cy = xx % CW, (yy % CH) * 512.0 / CH
    row = yy // CH
    in_bay = (cx >= 40 * CW / 512) & (cx <= CW - 40 * CW / 512)
    shutter = (row == 4) & in_bay & (cy >= 150) & (cy <= 505)
    shutter |= (row == 3) & in_bay & (cy >= 150) & (cy < 300)
    shop_dark = (row == 3) & in_bay & (cy >= 300)
    frame = opening(frame, 5)
    sunshade = opening(sunshade, 5) & dilate(glass | wood | shop_dark | shutter, 121)   # chajjas/sills sit next to openings
    wood = opening(wood, 7)
    shutter = opening(shutter, 5)
    grill = grill & dilate(glass, 9)

    # smoothness / metallic / AO
    smooth = np.full((H, W), 0.12, np.float32)                           # weathered plaster
    metal = np.zeros((H, W), np.float32)
    smooth[sunshade] = 0.18
    smooth[wood] = 0.32
    smooth[frame] = 0.45
    smooth[shutter] = 0.42; metal[shutter] = 0.55
    smooth[grill] = 0.35; metal[grill] = 0.6
    smooth[shop_dark] = 0.05
    smooth[glass] = 0.88                                                 # dusty window glass: reflects the sky
    noise = np.asarray(Image.effect_noise((W, H), 40).filter(ImageFilter.GaussianBlur(2))).astype(np.float32) / 255.0
    smooth = np.clip(smooth * (0.85 + 0.3 * noise), 0, 1)

    # height: recessed openings, raised frames/sills/sunshades/grills
    h = np.zeros((H, W), np.float32)
    h[glass] = -1.0; h[shop_dark] = -1.4
    h[frame] = 0.35; h[sunshade] = 0.8; h[grill] = 0.15; h[wood] = -0.2; h[shutter] = -0.3
    h[shutter] += np.where((cy[shutter] % 10) < 7, 0.18, 0.0)                # rolling-shutter slats
    h += (noise - 0.5) * 0.08                                            # plaster unevenness
    hb = np.asarray(Image.fromarray(((h + 2) * 60).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2))).astype(np.float32) / 60 - 2

    ao = np.asarray(Image.fromarray(((h + 2) * 60).astype(np.uint8)).filter(ImageFilter.GaussianBlur(10))).astype(np.float32) / 60 - 2
    occl = np.clip(1.0 - np.maximum(ao - hb, 0) * 0.45, 0.45, 1.0)      # darker where a surface sits below its surroundings

    mask = np.stack([metal, occl, np.full((H, W), 0.5, np.float32), smooth], -1)
    Image.fromarray((mask * 255 + 0.5).astype(np.uint8), "RGBA").save(f"{BLD}/facade_atlas_mask.png")

    # normal map (OpenGL convention, +Y up), strength tuned so features read at 3 m per cell
    gy, gx = np.gradient(hb)
    k = 6.0
    n = np.stack([-gx * k, gy * k, np.ones_like(hb)], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    Image.fromarray(((n * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8), "RGB").save(f"{BLD}/facade_atlas_normal.png")
    print(f"facade: glass {glass.mean() * 100:.1f}%  metal {(metal > 0).mean() * 100:.1f}%  frames {frame.mean() * 100:.1f}%")


facade()
print("done")
