"""
District road and settlement inventory (offline, observations only) for Docs/ROAD_NETWORK_AUDIT.md section 3.
  python3 -I Tools/Audit/district_inventory.py MapData/district/tiles production/qa/evidence/<dir>/district_boundary.geojson out.json
Input: OSM tiles (Overpass, ODbL) covering the district bbox, and the district polygon (OSM relation, admin_level 5).
Reports, inside the polygon only:
  - drivable road km by highway class, by OSM lanes (four-lane = 4+ lanes two-way or 2+ lanes one-way pairs), by surface
  - national / state highway and MDR refs with km
  - settlements (OSM place=*) with position, and whether each lies inside the game world box
  - the brief's towns: found by OSM name, inside the polygon or not
  - share of district road km inside the game world box
  - connectivity: connected components of the drivable graph
Untagged values stay "unknown"; nothing is estimated.
"""
import sys, os, glob, json, math, collections
import xml.etree.ElementTree as ET

TILES, POLY, OUT = sys.argv[1], sys.argv[2], sys.argv[3]
BOX = (32.08, 76.24, 32.23, 76.36)   # game world (KangraWorldBuilder)
DRIVABLE = {"motorway", "trunk", "primary", "secondary", "tertiary", "unclassified", "residential", "living_street", "service",
            "track", "road", "motorway_link", "trunk_link", "primary_link", "secondary_link", "tertiary_link"}
BRIEF = ["Kangra", "Dharamshala", "McLeod Ganj", "Dehra Gopipur", "Dehra", "Jawalamukhi", "Nadaun", "Palampur", "Baijnath", "Bir",
         "Jaisinghpur", "Nurpur", "Indora", "Fatehpur", "Nagrota Bagwan", "Shahpur", "Jawali", "Nagrota Surian", "Rakkar", "Gaggal"]
ALT = {"Jawalamukhi": ["Jwalamukhi", "Jawala Mukhi", "Jwala Mukhi", "Jwalaji"], "McLeod Ganj": ["McLeodganj", "Mcleod Ganj"],
       "Dehra": ["Dehra Gopipur", "Dera Gopipur"], "Nagrota Bagwan": ["Nagrota Bhagwan", "Nagrota"], "Dharamshala": ["Dharmsala", "Dharamsala"],
       "Jawali": ["Jawali", "Jwali"], "Rakkar": ["Rakkar", "Rakkad"], "Baijnath": ["Baijnath Paprola"]}

g = json.load(open(POLY)); ring = [(p[1], p[0]) for p in g["features"][0]["geometry"]["coordinates"][0][0]]
lat_s = sorted(set(round(p[0], 3) for p in ring))
def inside(lat, lon):
    c = False
    for (a1, o1), (a2, o2) in zip(ring, ring[1:] + ring[:1]):
        if (a1 > lat) != (a2 > lat) and lon < (o2 - o1) * (lat - a1) / (a2 - a1) + o1: c = not c
    return c
memo = {}
def ins(nid, p):
    if nid not in memo: memo[nid] = inside(*p)
    return memo[nid]
def in_box(p): return BOX[0] <= p[0] <= BOX[2] and BOX[1] <= p[1] <= BOX[3]
def dist(a, b):
    la = math.radians((a[0] + b[0]) / 2)
    return math.hypot((a[0] - b[0]) * 110574.0, (a[1] - b[1]) * 111320.0 * math.cos(la))

nodes, ways, places, stations = {}, {}, {}, {}
for f in sorted(glob.glob(os.path.join(TILES, "*.osm"))):
    for ev, el in ET.iterparse(f, events=("end",)):
        if el.tag == "node":
            nodes[el.get("id")] = (float(el.get("lat")), float(el.get("lon")))
            t = {k.get("k"): k.get("v") for k in el.findall("tag")}
            if "place" in t: places[el.get("id")] = (t["place"], t.get("name:en") or t.get("name", "?"), t.get("name", ""), nodes[el.get("id")])
            if t.get("amenity") == "bus_station": stations[el.get("id")] = (t.get("name", "?"), nodes[el.get("id")])
            el.clear()
        elif el.tag == "way":
            t = {k.get("k"): k.get("v") for k in el.findall("tag")}
            if t.get("highway") in DRIVABLE or t.get("highway") == "construction" or t.get("amenity") == "bus_station":
                ways[el.get("id")] = (t, [nd.get("ref") for nd in el.findall("nd")])
            el.clear()

rep = {"tiles": len(glob.glob(os.path.join(TILES, "*.osm"))), "nodes": len(nodes)}
by_cls = collections.Counter(); by_lane = collections.Counter(); by_surf = collections.Counter(); refs = collections.Counter()
box_km = collections.Counter(); constr = collections.Counter(); total = 0.0
adj = collections.defaultdict(set)
for wid, (t, nd) in ways.items():
    if t.get("amenity") == "bus_station" and "highway" not in t:
        p = [nodes[n] for n in nd if n in nodes]
        if p: stations["w" + wid] = (t.get("name", "?"), (sum(x[0] for x in p) / len(p), sum(x[1] for x in p) / len(p)))
        continue
    hw = t.get("highway"); L = 0.0; Lb = 0.0
    for a, b in zip(nd, nd[1:]):
        if a not in nodes or b not in nodes: continue
        pa, pb = nodes[a], nodes[b]
        if not (ins(a, pa) and ins(b, pb)): continue
        d = dist(pa, pb); L += d
        if in_box(pa) and in_box(pb): Lb += d
        if hw in DRIVABLE: adj[a].add(b); adj[b].add(a)
    if L == 0: continue
    if hw == "construction": constr[(t.get("construction", "?"), t.get("ref", ""))] += L; continue
    total += L; by_cls[hw] += L; box_km[hw] += Lb
    try: lanes = int(float(t.get("lanes", "").split(";")[0]))
    except ValueError: lanes = None
    ow = t.get("oneway") in ("yes", "1", "-1", "true")
    lc = "unknown" if lanes is None else ("four-lane+ (4+ lanes, two-way)" if (lanes >= 4 and not ow) else
          "dual carriageway side (2+ lanes one-way)" if (ow and lanes >= 2) else "single-lane" if lanes == 1 else "two/three-lane")
    by_lane[lc] += L; by_surf[t.get("surface", "unknown")] += L
    for r in t.get("ref", "").replace(" ", "").split(";"):
        if r: refs[r] += L
km = lambda c: {k: round(v / 1000, 1) for k, v in sorted(c.items(), key=lambda x: -x[1])}
rep["drivable_km"] = round(total / 1000, 1); rep["by_highway_km"] = km(by_cls); rep["by_lanes_km"] = km(by_lane)
rep["by_surface_km"] = km(by_surf); rep["refs_km"] = km(refs)
rep["under_construction_km"] = {f"{k[0]} {k[1]}".strip(): round(v / 1000, 1) for k, v in constr.items()}
rep["in_game_world_km"] = round(sum(box_km.values()) / 1000, 1); rep["in_game_world_share"] = round(sum(box_km.values()) / max(total, 1), 4)
rep["in_game_world_by_highway_km"] = km(box_km)

# connectivity
seen, comps = set(), []
for n in adj:
    if n in seen: continue
    st, c = [n], 0; seen.add(n)
    while st:
        u = st.pop(); c += 1
        for v in adj[u]:
            if v not in seen: seen.add(v); st.append(v)
    comps.append(c)
comps.sort(reverse=True)
rep["graph_components"] = len(comps); rep["largest_component_nodes_share"] = round(comps[0] / sum(comps), 3) if comps else 0

# settlements inside the polygon
pin = {k: v for k, v in places.items() if ins(k, v[3])}
rep["places_in_district"] = dict(collections.Counter(v[0] for v in pin.values()))
rep["places_in_game_world"] = dict(collections.Counter(v[0] for v in pin.values() if in_box(v[3])))
rep["towns_and_cities"] = sorted([{"name": v[1], "kind": v[0], "lat": round(v[3][0], 4), "lon": round(v[3][1], 4), "in_game_world": in_box(v[3])}
                                  for v in pin.values() if v[0] in ("city", "town")], key=lambda x: x["name"])
brief = {}
for name in BRIEF:
    names = {name.lower()} | {a.lower() for a in ALT.get(name, [])}
    hits = [(v, k) for k, v in places.items() if (v[1].lower() in names or v[2].lower() in names) and v[0] in ("city", "town", "village", "suburb", "neighbourhood", "hamlet")]
    if not hits: brief[name] = "NOT FOUND in OSM tiles (district bbox)"; continue
    # a place inside the district first (several villages share a name), then the larger kind
    v, k = sorted(hits, key=lambda h: (not ins(h[1], h[0][3]), ("city", "town", "suburb", "village", "neighbourhood", "hamlet").index(h[0][0])))[0]
    brief[name] = {"osm_place": v[0], "lat": round(v[3][0], 4), "lon": round(v[3][1], 4), "inside_district_polygon": ins(k, v[3]), "in_game_world": in_box(v[3])}
rep["brief_places"] = brief
rep["bus_stations_in_district"] = sorted(set(v[0] for k, v in stations.items() if inside(*v[1])))
json.dump(rep, open(OUT, "w"), indent=1, ensure_ascii=False)
print(json.dumps({k: rep[k] for k in rep if k not in ("towns_and_cities",)}, indent=1, ensure_ascii=False)[:6000])
