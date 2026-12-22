"""HRTC Himsuta livery art for the measured 12.2 m Volvo 9600 body (window line 2.29 m, engine lid, bumper lettering).
python3 Tools/Blender/hrtc_livery_9600_122.py -> Tools/Blender/livery_122/. Colours are APPROXIMATIONS from photographs; the
roundel is an original placeholder, not the corporation's seal; no maker badges. Lettering tool and palette: hrtc_livery_9600.py."""
import math, os, random
import hrtc_livery_9600 as L
from PIL import Image, ImageDraw
L.PX = 440
OUT = os.path.join(L.HERE, "livery_122"); os.makedirs(OUT, exist_ok=True)
EDGE = [(6.1, 2.27), (-3.03, 2.29), (-3.5, 2.22), (-4.0, 2.03), (-4.45, 1.78), (-4.72, 1.61), (-5.3, 1.38), (-5.66, 1.30), (-6.1, 1.30)]
TOP = 2.28
def sides():
    W, H = int((L.Y1 - L.Y0) * L.PX), int(L.ZMAX * L.PX); im = Image.new("RGBA", (W, H), L.DARK + (255,)); d = ImageDraw.Draw(im); P = lambda p: [L.S(y, z, W, H) for y, z in p]
    edge = lambda z: -1.95 + 0.38 * (z - 0.40)
    d.polygon(P([(-6.1, 0), (edge(.4), 0), (edge(.4), .4), (edge(TOP), TOP), (-6.1, TOP)]), fill=L.MINT); rnd = random.Random(9600)
    for k in range(16): z = .44 + k * .118; L.feather(d, W, H, edge(z) - .25, z, 1.5 + 2.3 * math.sin(k * 1.27 + .4) ** 2 + rnd.uniform(0, .4), .085, .05, L.MINT)
    for k in range(15): z = .50 + k * .118; L.feather(d, W, H, edge(z) - 1.7 - .25 * math.sin(k * .8) ** 2 + rnd.uniform(-.1, .1), z, 1.3 + rnd.uniform(0, .4), .034, .02, L.DARK)
    d.polygon(P(EDGE + [(-6.1, L.ZMAX), (6.1, L.ZMAX)]), fill=L.BLACK); d.line(P([(y, z - .022) for y, z in EDGE]), fill=L.GOLD, width=max(2, int(.036 * L.PX)), joint="curve")
    def tag(im, y):
        dd = ImageDraw.Draw(im); t = L.lettering("HP 68  4021", .05, 700, (20, 20, 20)); x, z = L.S(y, 1.98, W, H); dd.rectangle([x - t.width / 2 - 8, z - t.height / 2 - 6, x + t.width / 2 + 8, z + t.height / 2 + 6], fill=L.YELLOW); L.paste_center(im, t, x, z)
    a = im.copy(); L.roundel(a, -3.05, 1.83); x, z = L.S(-.95, 1.42, W, H); L.paste_center(a, L.lettering("हिमसुता", .46, 700), x, z, angle=16); x, z = L.S(2.6, 1.94, W, H); L.paste_center(a, L.lettering("हिमाचल रोड ट्रांसपोर्ट कारपोरेशन", .23, 600), x, z); tag(a, 5.45)
    b = im.transpose(Image.FLIP_LEFT_RIGHT); L.roundel(b, 3.05, 1.83); x, z = L.S(.95, 1.45, W, H); L.paste_center(b, L.lettering("HIMSUTA", .33, 800), x, z, angle=-16); x, z = L.S(-2.35, 2.02, W, H); L.paste_center(b, L.lettering("HIMACHAL ROAD TRANSPORT CORPORATION", .145, 700), x, z); tag(b, -5.45)
    a.convert("RGB").save(os.path.join(OUT, "Livery_SideL.png")); b.convert("RGB").save(os.path.join(OUT, "Livery_SideR.png"))
def ends():
    W, H = int((L.X1 - L.X0) * L.PX), int(L.ZMAX * L.PX); f = Image.new("RGBA", (W, H), L.MINT + (255,)); d = ImageDraw.Draw(f)
    d.rectangle([L.F(L.X0, L.ZMAX, W, H), L.F(L.X1, 1.62, W, H)], fill=L.BLACK); x, z = L.F(0, .80, W, H); L.paste_center(f, L.lettering("GOVT. VEHICLE", .105, 700), x, z); f.convert("RGB").save(os.path.join(OUT, "Livery_Front.png"))
    r = Image.new("RGBA", (W, H), L.DARK + (255,)); d = ImageDraw.Draw(r); d.rectangle([L.F(L.X0, L.ZMAX, W, H), L.F(L.X1, 2.27, W, H)], fill=L.BLACK); d.rectangle([L.F(L.X0, 2.27, W, H), L.F(L.X1, 2.235, W, H)], fill=L.GOLD)
    x, z = L.F(0, 2.62, W, H); L.paste_center(r, L.lettering("HRTC", .24, 800), x, z); x, z = L.F(0, 2.14, W, H); L.paste_center(r, L.lettering("Himachal Parivahan", .085, 600), x, z); r.convert("RGB").save(os.path.join(OUT, "Livery_Rear.png"))
sides(); ends()
