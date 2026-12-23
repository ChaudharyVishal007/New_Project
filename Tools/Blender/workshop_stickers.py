"""Sticker artwork for the garage workshop: original drawings (trident with damru, Om, lettering, hills), OFL font Noto Sans.
python3 Tools/Blender/workshop_stickers.py <out.png>     2048 x 1024 RGBA, drawn at double size
Cells (x, y, w, h in the 2048 x 1024 picture, from the top): see CELLS; the game reads the same numbers in WorkshopCatalogue.cs."""
import math, os, sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont
CELLS = dict(mahadev=(0, 0, 2048, 256), trishul=(0, 256, 512, 512), om=(512, 256, 512, 512), mata=(1024, 256, 1024, 256), devbhoomi=(1024, 512, 1024, 256), hills=(0, 768, 2048, 256))
F = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/BharatBus/Fonts/NotoSans.ttf"); K = 2
W, ORG, GOLD, RED, NAVY = (250, 250, 246, 255), (246, 128, 22, 255), (255, 196, 60, 255), (196, 26, 22, 255), (14, 26, 46, 255)
im = Image.new("RGBA", (2048 * K, 1024 * K), (0, 0, 0, 0))
def cell(n): x, y, w, h = CELLS[n]; c = Image.new("RGBA", (w * K, h * K), (0, 0, 0, 0)); return c, ImageDraw.Draw(c), w * K, h * K
def put(n, c): x, y, *_ = CELLS[n]; im.alpha_composite(c, (x * K, y * K))
def font(s):
    f = ImageFont.truetype(F, int(s))
    try: f.set_variation_by_axes([900, 100])
    except Exception: pass
    return f
def shaped(t):
    """The plain text layout draws the short-i sign after its letter; it belongs before it. Used only when Pillow has no raqm shaper."""
    from PIL import features
    if features.check("raqm"): return t
    o = []
    for ch in t: o.insert(len(o) - 1, ch) if ch == "ि" and o else o.append(ch)
    return "".join(o)
def outlined(n, draw, w=10, col=NAVY):
    """Draws on a clean layer, then puts a cut-vinyl edge behind it."""
    c, _, a, b = cell(n); draw(ImageDraw.Draw(c), a, b); alpha = c.getchannel("A").filter(ImageFilter.MaxFilter(3)); e = alpha
    for _ in range(w // 2): e = e.filter(ImageFilter.MaxFilter(5))
    bg = Image.new("RGBA", c.size, col); bg.putalpha(e); bg.alpha_composite(c); put(n, bg)
def curve(pts, n=40):      # quadratic pieces through control points p0 c p1
    out = []
    for i in range(0, len(pts) - 2, 2):
        p, c, q = pts[i], pts[i + 1], pts[i + 2]; out += [((1 - t) ** 2 * p[0] + 2 * t * (1 - t) * c[0] + t * t * q[0], (1 - t) ** 2 * p[1] + 2 * t * (1 - t) * c[1] + t * t * q[1]) for t in (k / n for k in range(n + 1))]
    return out
def trishul(d, cx, top, h, col=W, cord=RED):
    s = h / 100; P = lambda q: [(cx + x * s, top + y * s) for x, y in q]
    d.rectangle([cx - 1.7 * s, top + 30 * s, cx + 1.7 * s, top + 98 * s], fill=col)
    d.polygon(P(curve([(0, 0), (4.2, 9), (3.4, 17), (2.4, 25), (1.7, 36)]) + curve([(-1.7, 36), (-2.4, 25), (-3.4, 17), (-4.2, 9), (0, 0)])), fill=col)      # middle blade
    for m in (-1, 1):      # side blades: a lyre curve ending in a leaf point
        d.polygon(P([(m * x, y) for x, y in curve([(0, 39.5), (17, 40), (18.6, 24), (19.6, 15), (14.6, 5), (11.4, 14), (14.4, 22), (14.2, 34), (0, 34)])]), fill=col)
    d.ellipse([cx - 3.4 * s, top + 33.4 * s, cx + 3.4 * s, top + 40.2 * s], fill=GOLD)
    y = 52; d.polygon(P([(-9, y - 6.5), (-9, y + 6.5), (0, y + 1.2), (9, y + 6.5), (9, y - 6.5), (0, y - 1.2)]), fill=ORG); d.rectangle([cx - 10.4 * s, top + (y - 7.2) * s, cx - 8.4 * s, top + (y + 7.2) * s], fill=GOLD); d.rectangle([cx + 8.4 * s, top + (y - 7.2) * s, cx + 10.4 * s, top + (y + 7.2) * s], fill=GOLD)      # damru
    for m, e in ((-1, 74), (1, 69)): d.line(P(curve([(0, y), (m * 8, y + 8), (m * 6, e)])), fill=cord, width=max(2, int(1.0 * s))); d.ellipse([cx + (m * 6 - 1.6) * s, top + (e - 1.6) * s, cx + (m * 6 + 1.6) * s, top + (e + 1.6) * s], fill=cord)
def moon(d, x, y, r, col=W): d.ellipse([x - r, y - r, x + r, y + r], fill=col); d.ellipse([x - r * .62, y - r * 1.18, x + r * 1.1, y + r * .54], fill=(0, 0, 0, 0))
# 1 windscreen band: saffron strip fading to the ends
c, d, w, h = cell("mahadev")
for x in range(w): t = min(1, min(x, w - 1 - x) / (w * .10)); g = abs(x / w - .5) * 2; d.line([(x, 0), (x, h)], fill=(int(226 - 70 * g), int(92 - 52 * g), 14, int(255 * t)))
d.rectangle([0, h - 14 * K, w, h - 9 * K], fill=GOLD); d.rectangle([0, 9 * K, w, 14 * K], fill=GOLD)
f = font(170 * K); t = "महादेव"; tw = d.textlength(t, font=f); d.text((w / 2, h * .53), t, font=f, fill=NAVY, anchor="mm", stroke_width=9 * K, stroke_fill=NAVY); d.text((w / 2, h * .53), t, font=f, fill=W, anchor="mm")
for m in (-1, 1): trishul(d, w / 2 + m * (tw / 2 + 120 * K), 26 * K, 206 * K)
put("mahadev", c)
# 2 trident, 3 Om in a sun ring, 4 / 5 lettering, 6 hill line
def tr(d, a, b): moon(d, a * .5, b * .26, b * .235, (255, 226, 150, 255)); trishul(d, a / 2, b * .03, b * .94)
outlined("trishul", tr, 12)
def om(d, a, b):
    for k in range(24): q = 2 * math.pi * k / 24; r0, r1, dq = a * .40, a * (.475 if k % 2 else .445), .085; d.polygon([(a / 2 + r0 * math.cos(q - dq), b / 2 + r0 * math.sin(q - dq)), (a / 2 + r1 * math.cos(q), b / 2 + r1 * math.sin(q)), (a / 2 + r0 * math.cos(q + dq), b / 2 + r0 * math.sin(q + dq))], fill=GOLD)
    d.ellipse([a * .10, b * .10, a * .90, b * .90], fill=GOLD); d.ellipse([a * .125, b * .125, a * .875, b * .875], fill=(214, 78, 14, 255)); bb = d.textbbox((0, 0), "ॐ", font=font(300 * K)); d.text((a / 2 - (bb[0] + bb[2]) / 2, b / 2 - (bb[1] + bb[3]) / 2), "ॐ", font=font(300 * K), fill=W)
outlined("om", om, 8)
def word(t, col, s):
    def f(d, a, b): d.text((a / 2, b * .52), shaped(t), font=font(s * K), fill=col, anchor="mm")
    return f
outlined("mata", word("जय माता दी", (255, 214, 70, 255), 170), 14, (150, 12, 16, 255)); outlined("devbhoomi", word("देवभूमि हिमाचल", W, 128), 14, (16, 84, 62, 255))
def hills(d, a, b):
    ridge = [(0, .95), (.07, .62), (.12, .72), (.20, .30), (.255, .52), (.31, .36), (.385, .70), (.45, .42), (.52, .10), (.585, .44), (.63, .34), (.70, .66), (.76, .40), (.82, .58), (.88, .34), (.95, .74), (1, .95)]
    d.polygon([(x * a, y * b) for x, y in ridge] + [(a, b * .97), (0, b * .97)], fill=(28, 74, 104, 255))
    for i, (x, y) in enumerate(ridge):      # snow caps, zigzag lower edge
        if 0 < i < len(ridge) - 1 and y < ridge[i - 1][1] and y < ridge[i + 1][1]:
            l, r = ridge[i - 1], ridge[i + 1]; k = .42; p = (x + (l[0] - x) * k, y + (l[1] - y) * k); q = (x + (r[0] - x) * k, y + (r[1] - y) * k); m = max(p[1], q[1])
            d.polygon([(u * a, v * b) for u, v in (p, (x, y), q, (x + (q[0] - x) * .5, m - .05), (x + .002, m + .05), (x + (p[0] - x) * .5, m - .06))], fill=W)
    d.rectangle([0, b * .90, a, b * .97], fill=ORG)
c, d, a, b = cell("hills"); hills(d, a, b); put("hills", c)
im.resize((2048, 1024), Image.LANCZOS).save(sys.argv[1])
# list pictures of the stickers and LED lights, and the soft light patch under the bus: python3 workshop_stickers.py <out.png> <thumb_dir> <glow.png>
if len(sys.argv) > 3:
    sh = im.resize((2048, 1024), Image.LANCZOS)
    for n, f in dict(mahadev="Mahadev", trishul="Trishul", om="Om", mata="Mata", devbhoomi="Devbhoomi", hills="Hills").items():
        x, y, a, b = CELLS[n]; c = sh.crop((x + 470, y, x + 1578, y + b) if n == "mahadev" else (x + 560, y, x + 1500, y + b) if n == "hills" else (x, y, x + a, y + b)); c.thumbnail((248, 248), Image.LANCZOS); t = Image.new("RGBA", (256, 256), (0, 0, 0, 0)); t.alpha_composite(c, ((256 - c.width) // 2, (256 - c.height) // 2)); t.save(f"{sys.argv[2]}/St_{f}.png")
    def led(name, col, lines, body):
        t = Image.new("RGBA", (512, 512), (0, 0, 0, 0)); d = ImageDraw.Draw(t); body(d); g = Image.new("RGBA", t.size, col + (0,)); q = ImageDraw.Draw(g)
        for l in lines: q.line(l, fill=col + (255,), width=26, joint="curve")
        t.alpha_composite(g.filter(ImageFilter.GaussianBlur(16))); q = ImageDraw.Draw(t)
        for l in lines: q.line(l, fill=(255, 255, 255, 255), width=9, joint="curve")
        t.resize((256, 256), Image.LANCZOS).save(f"{sys.argv[2]}/{name}.png")
    B, G = (62, 72, 78, 255), (24, 30, 34, 255)
    def side(d): d.rounded_rectangle([30, 150, 482, 340], 34, fill=B); d.rounded_rectangle([56, 176, 456, 238], 12, fill=G); [d.ellipse([x, 300, x + 76, 376], fill=(12, 14, 16, 255)) for x in (96, 336)]
    def face(d): d.rounded_rectangle([96, 70, 416, 420], 44, fill=B); d.rounded_rectangle([128, 110, 384, 270], 18, fill=G)
    def back(d): d.rounded_rectangle([96, 70, 416, 420], 30, fill=B); d.rounded_rectangle([140, 110, 372, 210], 14, fill=G); d.rectangle([110, 330, 150, 380], fill=(150, 24, 20, 255)); d.rectangle([362, 330, 402, 380], fill=(150, 24, 20, 255))
    led("Led_Side", (40, 120, 255), [[(180, 346), (330, 346)], [(40, 346), (90, 346)], [(420, 346), (472, 346)]], side); led("Led_Front", (60, 220, 255), [[(126, 108), (386, 108), (386, 272), (126, 272), (126, 104)]], face)
    led("Led_Rear", (255, 60, 150), [[(138, 108), (374, 108), (374, 212), (138, 212), (138, 104)]], back); led("Led_Under", (150, 60, 255), [[(70, 392), (442, 392)]], side)
    n = 128; g = Image.new("RGBA", (n, n)); px = g.load()
    for j in range(n):
        for i in range(n): u, v = abs(i / (n - 1) * 2 - 1), abs(j / (n - 1) * 2 - 1); e = max(0, 1 - max(0, (u - .45) / .55) ** 1.0) * max(0, 1 - max(0, (v - .80) / .20)); px[i, j] = (255, 255, 255, int(255 * (e * e * (3 - 2 * e))))
    g.save(sys.argv[3])
