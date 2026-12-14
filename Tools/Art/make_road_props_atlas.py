"""Road furniture atlas (2048², 8×8 cells) + lane-marking and asphalt-wear textures. Project-owned, Noto Sans (OFL).
Cells: row0 speed40, speed30, curveL, curveR, hairpinL, hairpinR, bus stop, sign back; row1 chevron→, chevron←,
milestone body, concrete, parapet white, parapet striped, galvanised, rock; row2 concrete pole, wood, delineator,
shelter roof, shelter wall, bench, black, drain; rows3-6 NH503 milestones 'KANGRA 0..31'."""
import sys, random, math
sys.path.insert(0, "Tools/Art")
from fonts import font
from PIL import Image, ImageDraw, ImageFilter
random.seed(7)
OUT = "Assets/BharatBus/Art/Road/"
C = 256; A = Image.new("RGB", (C * 8, C * 8), (128, 128, 128)); S = C * 2
def noise(img, amt=12, blur=0):
    px = img.load(); w, h = img.size
    for y in range(h):
        for x in range(w):
            r, g, b = px[x, y][:3]; n = random.randint(-amt, amt)
            px[x, y] = (max(0, min(255, r + n)), max(0, min(255, g + n)), max(0, min(255, b + n)))
    return img.filter(ImageFilter.GaussianBlur(blur)) if blur else img
def cell(c, r, img): A.paste(img.resize((C, C)), (c * C, r * C))
def canvas(col=(255, 255, 255)): return Image.new("RGB", (S, S), col)
def circle_sign(txt):
    im = canvas((150, 150, 150)); d = ImageDraw.Draw(im)
    d.ellipse([10, 10, S - 10, S - 10], fill=(200, 20, 20)); d.ellipse([60, 60, S - 60, S - 60], fill=(250, 250, 250))
    f = font(190); w = d.textlength(txt, font=f); d.text(((S - w) / 2, S / 2 - 125), txt, font=f, fill=(10, 10, 10)); return im
def tri_sign(fn):
    im = canvas((150, 150, 150)); d = ImageDraw.Draw(im)
    d.polygon([(S / 2, 14), (S - 12, S - 40), (12, S - 40)], fill=(200, 20, 20)); d.polygon([(S / 2, 95), (S - 82, S - 80), (82, S - 80)], fill=(250, 250, 250))
    fn(d); return im
def curve(d, left):
    pts = []
    for i in range(30):
        t = i / 29; y = S - 110 - t * 230; x = S / 2 + (-1 if left else 1) * (math.sin(t * math.pi / 2) ** 2) * 60; pts.append((x, y))
    d.line(pts, fill=(10, 10, 10), width=26); ex, ey = pts[-1]; s = -1 if left else 1
    d.polygon([(ex + s * 45, ey + 10), (ex - s * 5, ey - 35), (ex - s * 15, ey + 40)], fill=(10, 10, 10))
def hairpin(d, left):
    s = -1 if left else 1; cx = S / 2
    d.line([(cx - s * 40, S - 110), (cx - s * 40, S - 260)], fill=(10, 10, 10), width=24)
    d.arc([min(cx - s * 40, cx + s * 40), S - 330, max(cx - s * 40, cx + s * 40), S - 250], 180, 360, fill=(10, 10, 10), width=24)
    d.line([(cx + s * 40, S - 290), (cx + s * 40, S - 200)], fill=(10, 10, 10), width=24)
    d.polygon([(cx + s * 40 - 32, S - 205), (cx + s * 40 + 32, S - 205), (cx + s * 40, S - 150)], fill=(10, 10, 10))
cell(0, 0, circle_sign("40")); cell(1, 0, circle_sign("30"))
cell(2, 0, tri_sign(lambda d: curve(d, True))); cell(3, 0, tri_sign(lambda d: curve(d, False)))
cell(4, 0, tri_sign(lambda d: hairpin(d, True))); cell(5, 0, tri_sign(lambda d: hairpin(d, False)))
im = canvas((20, 70, 160)); d = ImageDraw.Draw(im); d.rectangle([14, 14, S - 14, S - 14], outline=(255, 255, 255), width=10)
d.rounded_rectangle([110, 120, S - 110, 330], radius=30, fill=(255, 255, 255)); d.rectangle([150, 160, S - 150, 250], fill=(20, 70, 160))
for x in (175, S - 175): d.ellipse([x - 28, 300, x + 28, 356], fill=(20, 20, 20))
f = font(60); t = "BUS STOP"; d.text(((S - d.textlength(t, font=f)) / 2, 375), t, font=f, fill=(255, 255, 255)); cell(6, 0, im)
cell(7, 0, noise(canvas((150, 152, 155)), 10, 1))
def chevron(right):
    im = canvas((240, 190, 0)); d = ImageDraw.Draw(im); s = 1 if right else -1
    for k in (-1, 1):
        cx = S / 2 + k * 95; d.line([(cx - s * 70, 70), (cx + s * 70, S / 2), (cx - s * 70, S - 70)], fill=(10, 10, 10), width=60, joint="curve")
    return im
cell(0, 1, chevron(True)); cell(1, 1, chevron(False))
im = canvas((245, 245, 240)); d = ImageDraw.Draw(im); d.rectangle([0, 0, S, S * 0.33], fill=(240, 190, 0)); cell(2, 1, noise(im, 10, 1))
cell(3, 1, noise(canvas((150, 148, 140)), 22, 1)); cell(4, 1, noise(canvas((232, 230, 224)), 14, 1))
im = canvas((235, 235, 230)); d = ImageDraw.Draw(im)
for i in range(4): d.rectangle([i * S / 4, 0, i * S / 4 + S / 8, S], fill=(20, 20, 20))
cell(5, 1, noise(im, 10, 1))
im = canvas((170, 175, 178)); d = ImageDraw.Draw(im)
for y in range(0, S, 64): d.rectangle([0, y, S, y + 8], fill=(140, 145, 150))
cell(6, 1, noise(im, 14, 1)); cell(7, 1, noise(canvas((112, 106, 98)), 30, 2))
cell(0, 2, noise(canvas((185, 183, 178)), 12, 1)); cell(1, 2, noise(canvas((92, 70, 50)), 18, 1))
im = canvas((245, 245, 245)); d = ImageDraw.Draw(im); d.rectangle([0, S * 0.15, S, S * 0.32], fill=(15, 15, 15)); d.ellipse([S / 2 - 60, S * 0.42, S / 2 + 60, S * 0.42 + 120], fill=(255, 150, 0)); cell(2, 2, im)
cell(3, 2, noise(canvas((30, 110, 120)), 10, 1)); cell(4, 2, noise(canvas((222, 214, 190)), 14, 1)); cell(5, 2, noise(canvas((120, 85, 55)), 16, 1))
cell(6, 2, canvas((18, 18, 18))); cell(7, 2, noise(canvas((105, 104, 100)), 20, 2))
for n in range(32):
    im = canvas((245, 245, 240)); d = ImageDraw.Draw(im); d.rectangle([0, 0, S, S * 0.36], fill=(240, 190, 0))
    f = font(80); t = "NH 503"; d.text(((S - d.textlength(t, font=f)) / 2, 45), t, font=f, fill=(10, 10, 10))
    f = font(74, condensed=True); t = "KANGRA"; d.text(((S - d.textlength(t, font=f)) / 2, 205), t, font=f, fill=(10, 10, 10))
    f = font(120); t = str(n); d.text(((S - d.textlength(t, font=f)) / 2, 300), t, font=f, fill=(10, 10, 10))
    cell(n % 8, 3 + n // 8, noise(im, 6, 0.6))
A.save(OUT + "road_props_atlas.png")
print("road atlas written")
