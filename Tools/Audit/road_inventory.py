"""
Road-network audit, part 1 (offline, data only): inventory of the drivable OSM ways inside the game world.
  python3 Tools/Audit/road_inventory.py [MapData/kangra.osm] [out.json]
Reports, from the data actually in the project (no network):
  - ways and lengths by highway class, clipped to the world box (KangraWorldBuilder S/W/N/E)
  - lane classification from OSM lanes / oneway tags (four-lane, two-lane, single-lane, unknown)
  - width, surface, smoothness, tracktype, access, maxspeed tagging coverage; bridges, tunnels
  - connectivity: connected components of the drivable graph, dead ends (degree-1 nodes not at the world edge)
Every number comes from MapData/kangra.osm; untagged values are reported as unknown, never guessed.
"""
import sys, json, math, collections
import xml.etree.ElementTree as ET

SRC = sys.argv[1] if len(sys.argv) > 1 else "MapData/kangra.osm"
OUT = sys.argv[2] if len(sys.argv) > 2 else None
S, W, N, E = 32.08, 76.24, 32.23, 76.36           # KangraWorldBuilder world box (terrain + roads)
EDGE = 0.0015                                      # ~150 m: nodes this close to the box edge are not "dead ends"
DRIVABLE = ["motorway", "trunk", "primary", "secondary", "tertiary", "unclassified", "residential", "living_street",
            "service", "track", "motorway_link", "trunk_link", "primary_link", "secondary_link", "tertiary_link", "road"]

def dist(a, b):
    la = math.radians((a[0] + b[0]) / 2)
    return math.hypot((a[0] - b[0]) * 110574.0, (a[1] - b[1]) * 111320.0 * math.cos(la))
def inside(p): return S <= p[0] <= N and W <= p[1] <= E
def near_edge(p): return p[0] - S < EDGE or N - p[0] < EDGE or p[1] - W < EDGE or E - p[1] < EDGE

root = ET.parse(SRC).getroot()
nodes = {n.get("id"): (float(n.get("lat")), float(n.get("lon"))) for n in root.iter("node")}
ways = []
for w in root.iter("way"):
    t = {k.get("k"): k.get("v") for k in w.findall("tag")}
    h = t.get("highway")
    if h not in DRIVABLE: continue
    refs = [n.get("ref") for n in w.findall("nd") if n.get("ref") in nodes]
    # length inside the world box (segments with both ends inside)
    L = sum(dist(nodes[a], nodes[b]) for a, b in zip(refs, refs[1:]) if inside(nodes[a]) and inside(nodes[b]))
    if L <= 0: continue
    ways.append((w.get("id"), t, refs, L))

def lane_class(t):
    ow = t.get("oneway") in ("yes", "1", "true", "-1")
    try: lanes = int(float(t.get("lanes", "").split(";")[0]))
    except ValueError: lanes = None
    if lanes is None: return "unknown"
    per_dir = lanes if ow else lanes / 2
    if lanes >= 4 or (ow and lanes >= 2): return "four-lane (2+ per direction)" if not ow else "multi-lane one-way"
    if lanes == 1 or (ow and lanes == 1): return "single-lane"
    if lanes in (2, 3): return "two-lane"
    return "unknown"

rep = {"source": SRC, "box": [S, W, N, E]}
by_cls = collections.defaultdict(lambda: [0, 0.0]); by_lane = collections.defaultdict(lambda: [0, 0.0])
tagcov = collections.defaultdict(lambda: [0, 0.0]); surf = collections.defaultdict(lambda: [0, 0.0])
special = collections.defaultdict(lambda: [0, 0.0]); access = collections.defaultdict(lambda: [0, 0.0])
total = 0.0
for wid, t, refs, L in ways:
    total += L
    by_cls[t["highway"]][0] += 1; by_cls[t["highway"]][1] += L
    lc = lane_class(t); by_lane[lc][0] += 1; by_lane[lc][1] += L
    for k in ("lanes", "width", "surface", "smoothness", "tracktype", "maxspeed", "oneway", "name", "ref"):
        if k in t: tagcov[k][0] += 1; tagcov[k][1] += L
    s = t.get("surface", "unknown"); surf[s][0] += 1; surf[s][1] += L
    for k in ("bridge", "tunnel", "ford", "culvert"):
        if t.get(k) not in (None, "no"): special[k][0] += 1; special[k][1] += L
    if t.get("layer") not in (None, "0"): special["layer!=0"][0] += 1; special["layer!=0"][1] += L
    a = t.get("access") or t.get("motor_vehicle") or t.get("vehicle")
    if a: access[a][0] += 1; access[a][1] += L
km = lambda d: {k: {"ways": v[0], "km": round(v[1] / 1000, 2)} for k, v in sorted(d.items(), key=lambda x: -x[1][1])}
rep["drivable_ways"] = len(ways); rep["drivable_km"] = round(total / 1000, 1)
rep["by_highway"] = km(by_cls); rep["by_lane_class"] = km(by_lane); rep["tag_coverage"] = km(tagcov)
rep["by_surface"] = km(surf); rep["special"] = km(special); rep["access"] = km(access)

# ---- connectivity (undirected; inside the box)
adj = collections.defaultdict(set); deg = collections.Counter()
for wid, t, refs, L in ways:
    for a, b in zip(refs, refs[1:]):
        if inside(nodes[a]) and inside(nodes[b]): adj[a].add(b); adj[b].add(a)
seen, comps = set(), []
for n in adj:
    if n in seen: continue
    stack, comp = [n], []
    seen.add(n)
    while stack:
        u = stack.pop(); comp.append(u)
        for v in adj[u]:
            if v not in seen: seen.add(v); stack.append(v)
    comps.append(comp)
comps.sort(key=len, reverse=True)
def comp_len(c):
    cs = set(c); return sum(dist(nodes[a], nodes[b]) for a in c for b in adj[a] if b in cs) / 2
lens = [comp_len(c) for c in comps]
rep["components"] = {"count": len(comps), "largest_km": round(lens[0] / 1000, 1) if lens else 0,
                     "largest_share": round(lens[0] / max(1, sum(lens)), 3) if lens else 0,
                     "isolated_count": len(comps) - 1, "isolated_km": round((sum(lens) - (lens[0] if lens else 0)) / 1000, 2),
                     "isolated_examples": [{"nodes": len(c), "m": round(l), "at": nodes[c[0]]} for c, l in list(zip(comps, lens))[1:11]]}
dead = [n for n in adj if len(adj[n]) == 1 and not near_edge(nodes[n])]
rep["dead_ends_inside"] = len(dead)
rep["junctions"] = sum(1 for n in adj if len(adj[n]) >= 3)

# ---- one-way ways
rep["oneway_ways"] = sum(1 for _, t, _, _ in ways if t.get("oneway") in ("yes", "1", "true", "-1"))
if OUT: json.dump(rep, open(OUT, "w"), indent=1)
print(json.dumps(rep, indent=1))
