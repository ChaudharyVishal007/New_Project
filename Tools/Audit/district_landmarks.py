"""
Landmark inventory from the local OSM data (ODbL). Observations only: an absent feature means "not in our download".
  python3 -I Tools/Audit/district_landmarks.py <district_boundary.geojson> out.csv file.osm [file.osm ...]
"""
import sys, csv, json, collections, xml.etree.ElementTree as ET
POLY, OUT, FILES = sys.argv[1], sys.argv[2], sys.argv[3:]
BOX = (32.08, 76.24, 32.23, 76.36)
rings = [[(q[1], q[0]) for q in p[0]] for p in json.load(open(POLY))["features"][0]["geometry"]["coordinates"]]; ring = max(rings, key=len)
def inside(la, lo):
    c = False
    for (a1, o1), (a2, o2) in zip(ring, ring[1:] + ring[:1]):
        if (a1 > la) != (a2 > la) and lo < (o2 - o1) * (la - a1) / (a2 - a1) + o1: c = not c
    return c
KEYS = ("tourism", "historic", "amenity", "leisure", "aeroway", "railway", "natural", "waterway", "man_made", "bridge", "tunnel", "building", "landuse", "place", "highway")
nodes, rows, per_file, seen = {}, [], {}, set()
for f in FILES:
    keys = collections.Counter()
    for _, e in ET.iterparse(f, events=("end",)):
        if e.tag not in ("node", "way"): continue
        t = {q.get("k"): q.get("v") for q in e.findall("tag")}
        if e.tag == "node": nodes[e.get("id")] = p = (float(e.get("lat")), float(e.get("lon")))
        else:
            ps = [nodes[n.get("ref")] for n in e.findall("nd") if n.get("ref") in nodes]
            p = (sum(x[0] for x in ps) / len(ps), sum(x[1] for x in ps) / len(ps)) if ps else None
        for k in KEYS:
            if k in t: keys[k] += 1
        uid = (e.tag, e.get("id")); name = t.get("name:en") or t.get("name")
        kind = next((f"{k}={t[k]}" for k in KEYS[:9] if k in t), None)
        if p and kind and name and uid not in seen and inside(*p):
            seen.add(uid); rows.append([kind, name, round(p[0], 5), round(p[1], 5), BOX[0] <= p[0] <= BOX[2] and BOX[1] <= p[1] <= BOX[3], f"{uid[0]}/{uid[1]}", f.split("/")[-1]])
        e.clear()
    per_file[f.split("/")[-1]] = dict(keys)
rows.sort()
with open(OUT, "w", newline="") as h: w = csv.writer(h); w.writerow(["kind", "name", "lat", "lon", "in_game_world", "osm_id", "source_file"]); w.writerows(rows)
for f, k in per_file.items(): print(f, k)
print("named features in district:", len(rows), "in game world:", sum(r[4] for r in rows)); print(collections.Counter(r[0] for r in rows).most_common(30))
