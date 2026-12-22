"""
Traced side silhouette (metres, Blender frame) -> mask and cut-out PNGs aligned with a rectified side image.
  python3 Tools/Vehicles/trace_mask.py <trace.json> <rectify_config.json> <rectified.png> <out_prefix>
Writes <out_prefix>_mask.png (white = vehicle) and <out_prefix>_cutout.png (the photo with the background transparent),
both in the rectified image's pixel grid; the cut-out is what the claude_blender bridge's set_reference expects.
"""
import json, sys
from PIL import Image, ImageDraw
t, c = json.load(open(sys.argv[1])), json.load(open(sys.argv[2])); img = Image.open(sys.argv[3]).convert("RGBA"); out = sys.argv[4]
ppm = c["px_per_m"]; y0 = c["y_range"][0]; z1 = c["z_range"][1]
P = lambda y, z: ((y - y0) * ppm, (z1 - z) * ppm)
mask = Image.new("L", img.size, 0); d = ImageDraw.Draw(mask)
d.polygon([P(y, z) for y, z in t["top"] + t["bottom"]], fill=255)
for y, z, r in t["wheels"]:
    cx, cy = P(y, z); d.ellipse([cx - r * ppm, cy - r * ppm, cx + r * ppm, cy + r * ppm], fill=255)
mask.save(out + "_mask.png"); cut = img.copy(); cut.putalpha(mask); cut.save(out + "_cutout.png")
bb = mask.getbbox(); print("mask bbox px", bb, "-> y", round(bb[0] / ppm + y0, 3), "..", round(bb[2] / ppm + y0, 3), "z", round(z1 - bb[3] / ppm, 3), "..", round(z1 - bb[1] / ppm, 3))
