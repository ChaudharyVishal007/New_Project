"""
Extract Microsoft Global ML Building Footprints (ODbL) for the Kangra map area.
Source: https://minedbuildings.z5.web.core.windows.net/global-buildings/dataset-links.csv
        (Location=India, QuadKey=123103322)
Output: MapData/ms_buildings_kangra.txt  — one building per line: "lon lat lon lat ..." (outer ring, not closed)
Usage:  python3 Tools/Data/extract_ms_buildings.py MapData/ms_buildings_123103322.csv.gz
Attribution required: "Building footprints © Microsoft (ODbL)".
"""
import gzip, json, sys
S, W, N, E = 32.08, 76.24, 32.23, 76.36
src = sys.argv[1] if len(sys.argv) > 1 else "MapData/ms_buildings_123103322.csv.gz"
n = 0
with gzip.open(src, "rt") as f, open("MapData/ms_buildings_kangra.txt", "w") as out:
    for line in f:
        try:
            ring = json.loads(line)["geometry"]["coordinates"][0]
        except Exception:
            continue
        lon = sum(p[0] for p in ring) / len(ring); lat = sum(p[1] for p in ring) / len(ring)
        if not (S <= lat <= N and W <= lon <= E):
            continue
        if ring[0] == ring[-1]:
            ring = ring[:-1]
        out.write(" ".join(f"{p[0]:.7f} {p[1]:.7f}" for p in ring) + "\n")
        n += 1
print("buildings written:", n)
