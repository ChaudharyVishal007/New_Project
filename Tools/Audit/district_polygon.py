"""
District boundary from the OSM relation in MapData/district/kangra_district.osm (Overpass, ODbL).
  python3 -I Tools/Audit/district_polygon.py MapData/district/kangra_district.osm out_dir
Writes out_dir/district_boundary.geojson (outer rings), district_poly_overpass.txt (simplified ring for an Overpass
poly filter) and prints area (km2, equal-area approximation), bbox and ring count. Observations only.
"""
import sys, json, math, xml.etree.ElementTree as ET
src, out = sys.argv[1], sys.argv[2]
root = ET.parse(src).getroot()
nodes = {n.get("id"): (float(n.get("lat")), float(n.get("lon"))) for n in root.iter("node")}
ways = {w.get("id"): [nd.get("ref") for nd in w.findall("nd")] for w in root.iter("way")}
rel = next(r for r in root.iter("relation") if any(t.get("k") == "admin_level" and t.get("v") == "5" for t in r.findall("tag")))
segs = [list(ways[m.get("ref")]) for m in rel.findall("member") if m.get("type") == "way" and m.get("role") in ("outer", "") and m.get("ref") in ways]
rings = []
while segs:
    ring = segs.pop(0)
    while ring[0] != ring[-1]:
        for i, s in enumerate(segs):
            if s[0] == ring[-1]: ring += s[1:]; segs.pop(i); break
            if s[-1] == ring[-1]: ring += s[::-1][1:]; segs.pop(i); break
        else: break
    rings.append([nodes[n] for n in ring if n in nodes])
def area(r):
    lat0 = sum(p[0] for p in r) / len(r); k = 111.32 * math.cos(math.radians(lat0))
    xy = [(p[1] * k, p[0] * 110.574) for p in r]
    return abs(sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(xy, xy[1:] + xy[:1]))) / 2
closed = [r for r in rings if len(r) > 3]
A = sum(area(r) for r in closed)
lats = [p[0] for r in closed for p in r]; lons = [p[1] for r in closed for p in r]
print(json.dumps({"rings": len(rings), "closed_rings": len(closed), "ring_sizes": [len(r) for r in rings], "area_km2": round(A, 1),
                  "bbox": [min(lats), min(lons), max(lats), max(lons)]}))
json.dump({"type": "FeatureCollection", "features": [{"type": "Feature", "properties": {"name": "Kangra", "source": "OSM relation (ODbL)"},
          "geometry": {"type": "MultiPolygon", "coordinates": [[[[p[1], p[0]] for p in r]] for r in closed]}}]}, open(f"{out}/district_boundary.geojson", "w"))
big = max(closed, key=len); step = max(1, len(big) // 400)
open(f"{out}/district_poly_overpass.txt", "w").write(" ".join(f"{p[0]:.5f} {p[1]:.5f}" for p in big[::step]))
