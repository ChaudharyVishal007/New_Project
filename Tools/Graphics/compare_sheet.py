"""Before/after contact sheet from two capture folders (same file names, e.g. GraphicsBaseline output).

    python3 Tools/Graphics/compare_sheet.py <before dir> <after dir> <profile> <out.png>

One row per route view: before | after, each scaled to 640 px wide, labelled. Real captures only.
"""
import os
import sys
from PIL import Image, ImageDraw

before, after, profile, out = sys.argv[1:5]
names = sorted(f for f in os.listdir(before) if f.endswith(f"_{profile}.png") and os.path.exists(os.path.join(after, f)))
W, H, PAD = 640, 360, 24
sheet = Image.new("RGB", (W * 2 + 3 * 8, len(names) * (H + PAD) + 8), (24, 24, 24))
d = ImageDraw.Draw(sheet)
for i, n in enumerate(names):
    y = 8 + i * (H + PAD)
    for j, folder in enumerate((before, after)):
        im = Image.open(os.path.join(folder, n)).convert("RGB").resize((W, H), Image.LANCZOS)
        x = 8 + j * (W + 8)
        sheet.paste(im, (x, y + PAD - 4))
        d.text((x + 4, y + 4), f"{'BEFORE' if j == 0 else 'AFTER'}  {n}", fill=(235, 235, 235))
sheet.save(out)
print(f"{out}: {len(names)} views")
