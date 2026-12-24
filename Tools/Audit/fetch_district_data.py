"""
Fetch the district source data, one request at a time (approved by the user 2026-12-24). Existing files are kept.
  python3 -I Tools/Audit/fetch_district_data.py dem|places
dem:    Copernicus DEM GLO-30 public bucket (Copernicus DEM licence).  places: OpenStreetMap via Overpass (ODbL).
"""
import sys, os, time, urllib.request, urllib.parse, urllib.error
UA = {"User-Agent": "map-data-fetch/1.0"}; ROOT = "MapData/district"
def get(url, data=None, timeout=300):
    with urllib.request.urlopen(urllib.request.Request(url, data=data, headers=UA), timeout=timeout) as r: return r.read()
def save(p, b):
    open(p + ".part", "wb").write(b); os.replace(p + ".part", p); print("ok", p, round(len(b) / 1e6, 1), "MB", flush=True)
bad = 0
if sys.argv[1] == "dem":
    for la, lo in ((31, 75), (31, 76), (32, 75), (32, 77)):
        n = f"Copernicus_DSM_COG_10_N{la}_00_E{lo:03d}_00_DEM"; p = f"{ROOT}/dem/{n}.tif"
        if os.path.exists(p): continue
        b = get(f"https://copernicus-dem-30m.s3.amazonaws.com/{n}/{n}.tif")
        if b[:2] not in (b"II", b"MM"): print("BAD not a TIFF", n); bad += 1; continue
        save(p, b)
else:
    S, W, N, E = 31.68, 75.59, 32.47, 77.08; R, C = 4, 6
    KEYS = "tourism|historic|amenity|leisure|aeroway|railway|natural|waterway|man_made|landuse|shop|office|craft|power|barrier|public_transport"
    KEYS = KEYS.replace("|power|barrier", "")
    for r in range(R):
        for c in range(C):
            p = f"{ROOT}/places/p_{r}_{c}.osm"
            if os.path.exists(p): continue
            bb = f"{S+(N-S)*r/R:.5f},{W+(E-W)*c/C:.5f},{S+(N-S)*(r+1)/R:.5f},{W+(E-W)*(c+1)/C:.5f}"
            q = f'[out:xml][timeout:180][bbox:{bb}];(nwr[~"^({KEYS})$"~"."];nwr[building][name];nwr[highway=bus_stop];);out body;>;out skel qt;'
            for t in range(4):
                try: b = get("https://overpass-api.de/api/interpreter", urllib.parse.urlencode({"data": q}).encode(), 240)
                except (urllib.error.URLError, TimeoutError) as e: print("wait", r, c, e, flush=True); time.sleep(60 * (t + 1)); continue
                if b.rstrip().endswith(b"</osm>") and b"runtime error" not in b[-600:]: save(p, b); break
                print("incomplete answer", r, c, flush=True); time.sleep(60 * (t + 1))
            else: bad += 1; print("FAILED", r, c, flush=True)
            time.sleep(10)
print("finished, missing", bad); sys.exit(bool(bad))
