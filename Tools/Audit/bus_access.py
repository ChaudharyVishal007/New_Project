"""
Road repair R5 (Docs/ROAD_NETWORK_AUDIT.md): which built roads a 12 m, 2.6 m wide, ~3.6 m high coach should not use.
  python3 -I Tools/Audit/bus_access.py [MapData/kangra.osm] [MapData/derived/bus_access.csv]
Data only: no mesh or scene change. One row per drivable OSM way inside the world box:
  way_id, highway, name, ref, status (BUS_OK / BUS_RESTRICTED), reasons, width_m, width_source, min_bend_r_m
Rules (DERIVED from OSM tags and geometry; thresholds are tuning values, listed in the header of the CSV):
  RESTRICTED  - OSM says no: access/motor_vehicle/vehicle = no|private (bus/psv=yes overrides), maxwidth < 2.6 m,
                maxheight < 3.6 m
              - class not meant for coaches: track, living_street, service (except bus-station access, which keeps
                OSM width or the 7 m importer minimum and is listed as station_access)
              - carriageway narrower than 4.5 m (OSM width, else lanes x 3 m, else the importer's class estimate)
  OK + note   - tightest bend radius under 10 m on the OSM line (10 m arms): "tight_bend" (real hill buses take such
                hairpins slowly; coarse OSM geometry exaggerates them, so this is a warning, not a restriction)
OSM ways tagged bus=yes / psv=yes, or carrying an NH/SH/MDR ref, are never restricted by the class or width rules.
Ways of the validated main bus route (MapData/derived/main_route_way_ids.txt, exported from RoutePath) stay BUS_OK
with the note on_main_route: the real HRTC service uses them, whatever the class estimate says.
"""
import sys, csv, math, os
import xml.etree.ElementTree as ET

SRC = sys.argv[1] if len(sys.argv) > 1 else "MapData/kangra.osm"
OUT = sys.argv[2] if len(sys.argv) > 2 else "MapData/derived/bus_access.csv"
S, W, N, E = 32.08, 76.24, 32.23, 76.36
BUS_W, BUS_H, MIN_W, TIGHT_R = 2.6, 3.6, 4.5, 10.0
ROUTE_IDS = set(open("MapData/derived/main_route_way_ids.txt").read().split()) if os.path.exists("MapData/derived/main_route_way_ids.txt") else set()
CLASS_W = {"motorway": 14, "trunk": 9, "primary": 8, "secondary": 7, "tertiary": 6, "unclassified": 5, "residential": 5,
           "living_street": 4, "service": 3.5, "track": 3, "motorway_link": 6, "trunk_link": 6, "primary_link": 6,
           "secondary_link": 5.5, "tertiary_link": 5}
NOT_FOR_COACH = {"track", "living_street", "service"}

def num(v):
    try: return float(str(v).lower().replace("m", "").replace(",", ".").split(";")[0].strip())
    except ValueError: return None

root = ET.parse(SRC).getroot()
nodes = {n.get("id"): (float(n.get("lat")), float(n.get("lon"))) for n in root.iter("node")}
# bus stations: service ways touching an amenity=bus_station outline count as station access
station_nodes = set()
for w in root.iter("way"):
    t = {k.get("k"): k.get("v") for k in w.findall("tag")}
    if t.get("amenity") == "bus_station": station_nodes.update(nd.get("ref") for nd in w.findall("nd"))

lat0 = (S + N) / 2; KX = 111320 * math.cos(math.radians(lat0)); KZ = 110574
def xy(p): return ((p[1] - (W + E) / 2) * KX, (p[0] - lat0) * KZ)
def radius(a, b, c):
    ab, bc, ca = math.dist(a, b), math.dist(b, c), math.dist(c, a)
    cr = abs((b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0]))
    return 9999.0 if cr < 1e-6 else ab * bc * ca / (2 * cr)
def resample(pts, step=5.0):
    out = [pts[0]]
    for a, b in zip(pts, pts[1:]):
        L = math.dist(a, b); n = int(L // step)
        for i in range(1, n + 1): out.append((a[0] + (b[0] - a[0]) * i * step / L, a[1] + (b[1] - a[1]) * i * step / L))
        if out[-1] != b: out.append(b)
    return out

rows = []
for w in root.iter("way"):
    t = {k.get("k"): k.get("v") for k in w.findall("tag")}
    hw = t.get("highway")
    if hw not in CLASS_W or t.get("area") == "yes": continue
    refs = [nd.get("ref") for nd in w.findall("nd") if nd.get("ref") in nodes]
    pts = [nodes[r] for r in refs]
    if not any(S <= p[0] <= N and W <= p[1] <= E for p in pts): continue
    reasons = []
    bus_yes = t.get("bus") in ("yes", "designated") or t.get("psv") in ("yes", "designated")
    major_ref = any(t.get("ref", "").upper().replace(" ", "").startswith(x) for x in ("NH", "SH", "MDR"))
    for k in ("access", "motor_vehicle", "vehicle"):
        if t.get(k) in ("no", "private") and not bus_yes: reasons.append(f"{k}={t[k]}")
    if (mw := num(t.get("maxwidth"))) is not None and mw < BUS_W: reasons.append(f"maxwidth={mw}")
    if (mh := num(t.get("maxheight"))) is not None and mh < BUS_H: reasons.append(f"maxheight={mh}")
    # width as the importer builds it: OSM width -> lanes x 3 m (class estimate as floor) -> class estimate
    wsrc = "class_estimate"; width = CLASS_W[hw]
    if (wv := num(t.get("width"))) is not None and wv > 1.5: width, wsrc = wv, "osm_width"
    elif (ln := num(t.get("lanes"))) is not None and ln >= 1: width, wsrc = max(CLASS_W[hw], ln * 3.0), "osm_lanes"
    station = hw == "service" and any(r in station_nodes for r in refs)
    if station and wsrc == "class_estimate": width = max(width, 7.0)
    on_route = w.get("id") in ROUTE_IDS
    if not (bus_yes or major_ref or on_route):
        if hw in NOT_FOR_COACH and not station: reasons.append(f"class={hw}")
        if width < MIN_W: reasons.append(f"width={width:.1f}m({wsrc})")
    # tightest bend on the OSM line, inside the box
    q = resample([xy(p) for p in pts if S <= p[0] <= N and W <= p[1] <= E] or [xy(pts[0])])
    rmin = min((radius(q[i - 2], q[i], q[i + 2]) for i in range(2, len(q) - 2)), default=9999.0)
    notes = (["station_access"] if station else []) + (["on_main_route"] if on_route else [])
    if rmin < TIGHT_R: notes.append(f"tight_bend_r={rmin:.1f}m")
    rows.append([w.get("id"), hw, t.get("name", ""), t.get("ref", ""), "BUS_RESTRICTED" if reasons else "BUS_OK",
                 ";".join(reasons + notes), f"{width:.1f}", wsrc, f"{min(rmin, 9999):.1f}"])

os.makedirs(os.path.dirname(OUT), exist_ok=True)
with open(OUT, "w", newline="") as f:
    f.write(f"# DERIVED from {SRC} (OSM, ODbL) by Tools/Audit/bus_access.py. Coach {BUS_W} m wide, {BUS_H} m high; "
            f"restricted below {MIN_W} m carriageway, classes {sorted(NOT_FOR_COACH)} (station access excepted); "
            f"tight_bend note below {TIGHT_R} m radius.\n")
    cw = csv.writer(f); cw.writerow(["way_id", "highway", "name", "ref", "status", "reasons", "width_m", "width_source", "min_bend_r_m"])
    cw.writerows(rows)
ok = sum(1 for r in rows if r[4] == "BUS_OK")
from collections import Counter
print(f"{len(rows)} ways: {ok} BUS_OK, {len(rows) - ok} BUS_RESTRICTED")
print("restricted by class:", dict(Counter(r[1] for r in rows if r[4] != "BUS_OK")))
print("reasons:", dict(Counter(x.split("=")[0] for r in rows if r[4] != "BUS_OK" for x in r[5].split(";") if x and not x.startswith(("tight", "station")))))
print("tight-bend notes on BUS_OK ways:", sum(1 for r in rows if r[4] == "BUS_OK" and "tight_bend" in r[5]))
