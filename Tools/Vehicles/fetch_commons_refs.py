"""Saves named Wikimedia Commons photos to the private (git-ignored) reference library and records them in the catalogue.
  python3 Tools/Vehicles/fetch_commons_refs.py <maker/model folder> <contact sheet.png> "File one.jpg" "File two.jpg" ..."""
import csv, datetime, json, os, sys, time, urllib.parse, urllib.request
from concurrent.futures import ThreadPoolExecutor
from PIL import Image, ImageDraw, ImageOps
UA = {"User-Agent": "offline-game-reference/1.0"}; ROOT = "production/references/vehicles/"; sub, sheet, names = sys.argv[1], sys.argv[2], sys.argv[3:]; D = ROOT + sub + "/"; os.makedirs(D, exist_ok=True)
def load(u): return urllib.request.urlopen(urllib.request.Request(u, headers=UA), timeout=40).read()
u = "https://commons.wikimedia.org/w/api.php?" + urllib.parse.urlencode(dict(format="json", action="query", titles="|".join("File:" + t for t in names), prop="imageinfo", iiprop="url|size|extmetadata", iiurlwidth=1920))
def get(p):
    if "imageinfo" not in p: return p["title"], "", "MISSING"
    i = p["imageinfo"][0]; n = p["title"][5:].replace(" ", "_").replace(",", ""); err = ""
    for k in range(3):
        try: open(D + n, "wb").write(load(i.get("thumburl") or i["url"])); return n, i["descriptionurl"], i["extmetadata"].get("LicenseShortName", {}).get("value", "?")
        except Exception as e: err = str(e); time.sleep(4)
    return n, "", "FAILED " + err
with ThreadPoolExecutor(2) as ex: R = list(ex.map(get, json.loads(load(u))["query"]["pages"].values()))
known = open(ROOT + "catalogue.csv").read(); w = csv.writer(open(ROOT + "catalogue.csv", "a")); ok = [r for r in R if r[1]]
for r in R: print(r)
for r in ok:
    if sub + "/" + r[0] not in known: w.writerow([sub + "/" + r[0], r[1], datetime.date.today(), sub.split("/")[0], sub.split("/")[-1], "not stated", "see photo", r[2] + ", study only", "", "to assess"])
W = Image.new("RGB", (2000, 310 * ((len(ok) + 4) // 5)))
for k, r in enumerate(ok): W.paste(ImageOps.contain(Image.open(D + r[0]).convert("RGB"), (396, 290)), (400 * (k % 5), 310 * (k // 5))); ImageDraw.Draw(W).text((400 * (k % 5) + 4, 310 * (k // 5) + 292), r[0][:55], fill="white")
W.save(sheet)
