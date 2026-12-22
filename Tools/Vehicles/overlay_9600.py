"""Overlay the 9600 right-side render on the official 12.2 m side photo and measure outline deviation.
   python3 Tools/Vehicles/overlay_9600.py <right.png> <out.png>   (orthographic render, 13.6 m across 1500 px, centre z 1.9)"""
import sys
from PIL import Image, ImageChops
ref = Image.open("production/references/vehicles/volvo/9600/side_right_12_2m.png").convert("RGB").resize((1900, 624)); r = Image.open(sys.argv[1]).convert("RGB"); k = r.width / 13.6
def Y(px): return (-3.455 - (px - 1447) * 2.645 / 357) if px > 1447 else (2.745 + (577 - px) * 3.355 / 453) if px < 577 else 2.745 - (px - 577) * 6.2 / 870
# photo column/row for each render pixel; right side seen from -X: +Y (rear) is on the left
inv = sorted((Y(p), p) for p in range(0, 1900)); out = Image.new("RGB", r.size, "white"); src = ref.load(); dst = out.load(); import bisect; ys = [a for a, _ in inv]
for x in range(r.width):
    y = -(x - r.width / 2) / k; i = min(len(inv) - 1, bisect.bisect(ys, y)); px = inv[i][1]
    if y < inv[0][0] or y > inv[-1][0]: continue
    for v in range(r.height):
        z = 1.9 - (v - r.height / 2) / k; py = 582 - z * 140.3
        if 0 <= py < 624: dst[x, v] = src[px, int(py)]
sheet = Image.new("RGB", (r.width, r.height * 3), "white"); sheet.paste(out, (0, 0)); sheet.paste(r, (0, r.height)); sheet.paste(Image.blend(out, r, .5), (0, r.height * 2)); sheet.save(sys.argv[2])
