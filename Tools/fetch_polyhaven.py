"""Download CC0 texture sets from Poly Haven into Tools/Materials/polyhaven/<id>/ (source material, outside Assets) and
write Tools/Materials/polyhaven/index.json. Checks each file's published md5.  python3 Tools/fetch_polyhaven.py [1k|2k] id id ..."""
import hashlib, json, os, sys, urllib.request
from concurrent.futures import ThreadPoolExecutor
UA = {"User-Agent": "offline-game-reference/1.0"}; ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Materials", "polyhaven")
WANT = {"Diffuse": "col", "nor_gl": "nor", "Rough": "rough", "AO": "ao", "Displacement": "disp"}
def get(u): return urllib.request.urlopen(urllib.request.Request(u, headers=UA), timeout=60).read()
def one(a, res):
    f, info = json.loads(get(f"https://api.polyhaven.com/files/{a}")), json.loads(get(f"https://api.polyhaven.com/info/{a}")); got = {}
    os.makedirs(os.path.join(ROOT, a), exist_ok=True)
    for k, s in WANT.items():
        e = f.get(k, {}).get(res, {}).get("jpg")
        if not e: continue
        b = get(e["url"]); assert hashlib.md5(b).hexdigest() == e["md5"], (a, k, "md5 mismatch")
        open(os.path.join(ROOT, a, f"{a}_{s}_{res}.jpg"), "wb").write(b); got[s] = len(b)
    return a, dict(name=info.get("name"), authors=list(info.get("authors", {})), size_mm=info.get("dimensions"), licence="CC0", page=f"https://polyhaven.com/a/{a}", res=res, bytes=got)
if __name__ == "__main__":
    res, ids = sys.argv[1], sys.argv[2:]; p = os.path.join(ROOT, "index.json"); idx = json.load(open(p)) if os.path.exists(p) else {}
    with ThreadPoolExecutor(4) as ex: idx.update(dict(ex.map(lambda a: one(a, res), ids)))
    json.dump(idx, open(p, "w"), indent=1)
    for a in ids: print(a, idx[a]["authors"], idx[a]["size_mm"], round(sum(idx[a]["bytes"].values()) / 1e6, 1), "MB", list(idx[a]["bytes"]))
