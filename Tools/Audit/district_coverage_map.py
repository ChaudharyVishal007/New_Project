"""
Coverage map: the real Kangra district (OSM boundary, ODbL) against the present game world.
  python3 Tools/Audit/district_coverage_map.py MapData/district/tiles <district_boundary.geojson> MapData/kangra_dem_tile.tif out.png
Ground shading: Copernicus GLO-30 where the local tile covers it. Observations only.
"""
import sys, glob, json, math, xml.etree.ElementTree as ET
from PIL import Image, ImageDraw, ImageFont
import numpy as np
Image.MAX_IMAGE_PIXELS = None
TILES, POLY, DEM, OUT = sys.argv[1:5]; BOX = (32.08, 76.24, 32.23, 76.36)
polys = [[(q[1], q[0]) for q in p[0]] for p in json.load(open(POLY))["features"][0]["geometry"]["coordinates"]]; ring = max(polys, key=len)
la0, la1 = min(p[0] for p in ring) - 0.03, max(p[0] for p in ring) + 0.03; lo0, lo1 = min(p[1] for p in ring) - 0.03, max(p[1] for p in ring) + 0.03
W = 2400; k = math.cos(math.radians((la0 + la1) / 2)); sc = W / ((lo1 - lo0) * k); H = int((la1 - la0) * sc); xy = lambda p: ((p[1] - lo0) * k * sc, (la1 - p[0]) * sc)
im = np.full((H, W, 3), 236, np.uint8); d = np.asarray(Image.open(DEM)).astype(np.float32)          # tile N32 E76, 1 arc second
r = ((33.000139 - (la1 - np.arange(H) / sc)) * 3600).astype(int); c = ((lo0 + np.arange(W) / (k * sc) - 75.999861) * 3600).astype(int); ok = np.ix_((r >= 0) & (r < 3600), (c >= 0) & (c < 3600))
z = d[np.ix_(r[(r >= 0) & (r < 3600)], c[(c >= 0) & (c < 3600)])]; gy, gx = np.gradient(z); sh = np.clip(0.72 + (gx - gy) / 160, 0.35, 1.05)[..., None]; t = np.clip((z - 400) / 4000, 0, 1)[..., None]
im[ok] = np.clip((np.array([206, 220, 190]) * (1 - t) + np.array([240, 238, 235]) * t) * sh + 18, 0, 255); im = Image.fromarray(im)
m = Image.new("L", (W, H), 0); ImageDraw.Draw(m).polygon([xy(p) for p in ring], fill=255); im = Image.composite(im, Image.blend(im, Image.new("RGB", im.size, (255, 255, 255)), 0.65), m); g = ImageDraw.Draw(im)
STY = {"trunk": ((200, 40, 40), 6), "primary": ((220, 90, 30), 5), "secondary": ((215, 140, 30), 4), "tertiary": ((120, 90, 60), 2)}; low = {"unclassified", "residential", "track", "service", "living_street"}
nodes, roads, towns = {}, [], {}
for f in sorted(glob.glob(TILES + "/*.osm")):
    for _, e in ET.iterparse(f, events=("end",)):
        if e.tag not in ("node", "way"): continue
        T = {q.get("k"): q.get("v") for q in e.findall("tag")}
        if e.tag == "node":
            p = nodes[e.get("id")] = (float(e.get("lat")), float(e.get("lon")))
            if T.get("place") in ("town", "city"): towns[T.get("name:en") or T.get("name", "?")] = p
        elif T.get("highway") in STY or T.get("highway") in low: roads.append((T["highway"], [n.get("ref") for n in e.findall("nd")]))
        e.clear()
for lvl in (low, {"tertiary"}, {"secondary"}, {"primary"}, {"trunk"}):
    for h, nd in roads:
        if h in lvl: col, w = STY.get(h, ((150, 140, 130), 1)); pts = [xy(nodes[n]) for n in nd if n in nodes]; len(pts) > 1 and g.line(pts, fill=col, width=w)
F = lambda s: ImageFont.truetype("/System/Library/Fonts/Helvetica.ttc", s)
g.line([xy(p) for p in ring] + [xy(ring[0])], fill=(20, 20, 20), width=6)
a, b = xy((BOX[2], BOX[1])), xy((BOX[0], BOX[3])); hl = Image.new("RGBA", im.size, (0, 0, 0, 0)); ImageDraw.Draw(hl).rectangle((*a, *b), fill=(30, 100, 230, 80), outline=(20, 70, 210, 255), width=7); im = Image.alpha_composite(im.convert("RGBA"), hl).convert("RGB"); g = ImageDraw.Draw(im)
minside = np.asarray(m)
for n, p in towns.items():
    x, y = xy(p)
    if not (0 <= x < W and 0 <= y < H and minside[int(y), int(x)]): continue
    g.ellipse((x - 7, y - 7, x + 7, y + 7), fill=(20, 20, 20)); g.text((x + 11, y - 15), n, fill=(10, 10, 10), font=F(28), stroke_width=4, stroke_fill=(255, 255, 255))
g.text((40, 34), "Kangra district: real boundary (black) and the present game world (blue)", fill=(10, 10, 10), font=F(44), stroke_width=5, stroke_fill=(255, 255, 255))
g.text((40, H - 60), "Roads and boundary: OpenStreetMap contributors (ODbL). Ground: Copernicus GLO-30 (grey: not downloaded yet).", fill=(40, 40, 40), font=F(26), stroke_width=4, stroke_fill=(255, 255, 255)); im.save(OUT)
inbox = lambda p: BOX[0] <= p[0] <= BOX[2] and BOX[1] <= p[1] <= BOX[3]; print("size", im.size, "towns", len(towns))
