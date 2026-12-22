"""
Reference comparison sheet for one vehicle (vehicle pipeline, visual QA).

  python3 Tools/Vehicles/compare_sheet.py <vehicle_id> <render_dir> <out_png> [pairs.json]

Rows: reference photo next to our render of the matching view, then our wireframe, clay, night and interior renders.
Pairs come from Reference/<Vehicle>/pairs.json ({"side": "photos/05_....jpg", ...}) or the optional argument. The sheet
contains third-party reference photos (CC-licensed, study only), so it is written into the private Reference/ folder
and never committed or shipped. Our renders alone (without photos) can be committed as evidence.
"""
import json, os, sys
from PIL import Image, ImageDraw

def sheet(vid, render_dir, out_png, pairs):
    tw, th = 640, 400
    rows = [(view, ref) for view, ref in pairs.items()]
    extras = [v for v in ("wire", "clay", "night", "interior") if os.path.exists(os.path.join(render_dir, f"{vid}_{v}.png"))]
    n = len(rows) + (len(extras) + 1) // 2
    img = Image.new("RGB", (2 * tw, n * th), (24, 24, 24)); d = ImageDraw.Draw(img)
    def put(path, col, row, label):
        if not os.path.exists(path):
            d.text((col * tw + 8, row * th + 30), f"missing: {os.path.basename(path)}", fill=(255, 80, 80)); return
        im = Image.open(path).convert("RGB"); im.thumbnail((tw - 8, th - 26))
        img.paste(im, (col * tw + 4, row * th + 22)); d.text((col * tw + 8, row * th + 5), label, fill=(255, 230, 0))
    for r, (view, ref) in enumerate(rows):
        put(ref, 0, r, f"REFERENCE {view} (CC photo, private study)")
        put(os.path.join(render_dir, f"{vid}_{view}.png"), 1, r, f"OURS {view} (Blender Cycles)")
    for k, v in enumerate(extras):
        put(os.path.join(render_dir, f"{vid}_{v}.png"), k % 2, len(rows) + k // 2, f"OURS {v}")
    os.makedirs(os.path.dirname(out_png), exist_ok=True); img.save(out_png); return out_png

if __name__ == "__main__":
    vid, rdir, out = sys.argv[1], sys.argv[2], sys.argv[3]
    pairs = json.load(open(sys.argv[4])) if len(sys.argv) > 4 else {}
    print(sheet(vid, rdir, out, pairs))
