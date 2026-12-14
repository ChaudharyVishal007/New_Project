"""Project-owned procedural textures for Kangra-style buildings (no photos, no logos, no adverts).
facade_atlas.png: 4x4 cells, each = one 3.0 m x 3.1 m wall bay.
  columns: plaster colour (cream, white, pale blue, salmon)
  row 0: upper-floor window with iron grill and concrete chajja (sunshade)
  row 1: ground-floor door + small window
  row 2: shop bay: rolling shutter (half open) + blank sign band (colour varies, no text)
  row 3: plain wall
roof_atlas.png: 2x2 cells: concrete slab, teal sheet, blue sheet, black plastic (water tanks)."""
from PIL import Image, ImageDraw, ImageFilter
import random
random.seed(3)
C = 512
walls = [(226, 214, 186), (232, 231, 224), (178, 204, 214), (226, 182, 166)]
signs = [(180, 40, 40), (30, 70, 150), (220, 170, 30), (40, 120, 60)]
A = Image.new("RGB", (C * 4, C * 4))

def weather(im, base):
    px = im.load(); w, h = im.size
    for y in range(h):
        k = max(0.0, (y - h * 0.72) / (h * 0.28))            # dirt near the ground
        for x in range(w):
            r, g, b = px[x, y]
            n = random.randint(-7, 7)
            f = 1 - 0.22 * k
            px[x, y] = (int(max(0, min(255, r * f + n))), int(max(0, min(255, g * f + n))), int(max(0, min(255, b * f * 0.97 + n))))
    d = ImageDraw.Draw(im)
    for _ in range(6):                                       # faint rain streaks
        x = random.randint(0, w); y0 = random.randint(0, h // 3)
        d.line([(x, y0), (x + random.randint(-3, 3), y0 + random.randint(60, 200))], fill=tuple(int(c * 0.8) for c in base), width=random.randint(2, 5))
    return im.filter(ImageFilter.GaussianBlur(0.6))

def window(d, x0, y0, x1, y1):
    d.rectangle([x0 - 10, y0 - 10, x1 + 10, y1 + 10], fill=(200, 200, 196))   # frame
    d.rectangle([x0, y0, x1, y1], fill=(38, 48, 56))                          # glass
    for i in range(1, 6):                                                     # iron grill
        x = x0 + (x1 - x0) * i / 6; d.line([(x, y0), (x, y1)], fill=(70, 70, 72), width=5)
    for j in range(1, 3):
        y = y0 + (y1 - y0) * j / 3; d.line([(x0, y), (x1, y)], fill=(70, 70, 72), width=5)
    d.rectangle([x0 - 30, y0 - 46, x1 + 30, y0 - 24], fill=(150, 148, 140))   # chajja (sunshade)
    d.rectangle([x0 - 20, y1 + 10, x1 + 20, y1 + 20], fill=(170, 168, 160))   # sill

CW, CH = 512, 341            # 4 columns × 6 rows in 2048²  (one cell = one 3.0 m × 3.1 m bay)
A = Image.new("RGB", (CW * 4, CH * 6))
def bay(base): return Image.new("RGB", (CW, 512), base)
def put(img, c, r): A.paste(img.resize((CW, CH)), (c * CW, r * CH))

def window2(d, x0, y0, x1, y1):
    """sliding aluminium window, no grill, with a balcony-style door beside it"""
    d.rectangle([x0 - 8, y0 - 8, x1 + 8, y1 + 8], fill=(190, 192, 194)); d.rectangle([x0, y0, x1, y1], fill=(60, 80, 92))
    d.line([((x0 + x1) / 2, y0), ((x0 + x1) / 2, y1)], fill=(190, 192, 194), width=6)
    d.rectangle([x0 - 28, y0 - 40, x1 + 28, y0 - 20], fill=(150, 148, 140))

for c, base in enumerate(walls):
    im = bay(base); d = ImageDraw.Draw(im); window(d, 140, 170, 372, 360); put(weather(im, base), c, 0)            # 0 window with grill
    im = bay(base); d = ImageDraw.Draw(im); window2(d, 60, 190, 250, 360)
    d.rectangle([300, 120, 440, 500], fill=(120, 90, 60)); d.rectangle([312, 132, 428, 300], fill=(60, 80, 92)); put(weather(im, base), c, 1)  # 1 window + balcony door
    im = bay(base); d = ImageDraw.Draw(im)
    d.rectangle([70, 170, 210, 500], fill=(110, 70, 45)); d.rectangle([80, 180, 200, 490], outline=(80, 50, 30), width=6)
    window(d, 290, 210, 440, 340); d.rectangle([0, 500, CW, 512], fill=(150, 148, 142)); put(weather(im, base), c, 2)                    # 2 door
    # 3 shop open / 4 shop closed (sign band colour varies by column, no text)
    for row, open_ in ((3, True), (4, False)):
        im = Image.new("RGB", (CW, 512), (170, 168, 160)); d = ImageDraw.Draw(im)
        d.rectangle([0, 40, CW, 130], fill=signs[(c + row) % 4]); d.rectangle([0, 130, CW, 150], fill=(120, 118, 112))
        if open_:
            d.rectangle([40, 150, CW - 40, 512], fill=(30, 28, 26))
            for k in range(6): y = 260 + k * 40; d.line([(60, y), (CW - 60, y)], fill=(70, 60, 50), width=6)
            for y in range(150, 300, 10): d.rectangle([40, y, CW - 40, y + 7], fill=(150, 152, 156))
        else:
            tint = (135 + 10 * c, 138 + 6 * c, 142)
            for y in range(150, 505, 10): d.rectangle([40, y, CW - 40, y + 7], fill=tint); d.line([(40, y + 8), (CW - 40, y + 8)], fill=(95, 95, 98), width=2)
            d.rectangle([CW / 2 - 25, 470, CW / 2 + 25, 490], fill=(60, 60, 60))   # lock
        put(weather(im, (170, 168, 160)), c, row)
    put(weather(bay(base), base), c, 5)                                                                                                  # 5 plain
A.save("Assets/BharatBus/Art/Buildings/facade_atlas.png")

# roof / small-parts atlas, 3×3 cells
R = Image.new("RGB", (1024, 1024)); RC = 341
def sheet(col):
    im = Image.new("RGB", (512, 512), col); d = ImageDraw.Draw(im)
    for x in range(0, 512, 24): d.line([(x, 0), (x, 512)], fill=tuple(int(v * 0.8) for v in col), width=6)
    return weather(im, col)
def rput(img, c, r): R.paste(img.resize((RC, RC)), (c * RC, r * RC))
conc = Image.new("RGB", (512, 512), (128, 126, 120)); d = ImageDraw.Draw(conc)
for _ in range(40):
    x, y = random.randint(0, 512), random.randint(0, 512); r = random.randint(10, 60)
    d.ellipse([x - r, y - r, x + r, y + r], fill=(random.randint(95, 125),) * 3)
rput(conc.filter(ImageFilter.GaussianBlur(4)), 0, 0)          # concrete slab
rput(sheet((40, 140, 140)), 1, 0)                              # teal sheet
rput(sheet((50, 90, 160)), 2, 0)                               # blue sheet
rput(Image.new("RGB", (512, 512), (22, 22, 24)), 0, 1)         # black plastic (water tanks)
rail = Image.new("RGB", (512, 512), (70, 72, 76)); d = ImageDraw.Draw(rail)
d.rectangle([0, 0, 512, 40], fill=(110, 112, 116))
for x in range(0, 512, 40): d.rectangle([x, 40, x + 10, 512], fill=(110, 112, 116))
rput(rail, 1, 1)                                               # balcony railing (painted metal)
rput(sheet((128, 40, 40)), 2, 1)                               # maroon sheet
rput(sheet((60, 120, 70)), 0, 2)                               # green sheet
rput(Image.new("RGB", (512, 512), (150, 150, 146)), 1, 2)      # grey PVC / metal (pipes)
rput(sheet((92, 110, 128)), 2, 2)                              # blue-grey sheet (Dharamshala ISBT sheds, from imagery)
R.save("Assets/BharatBus/Art/Buildings/roof_atlas.png")
print("atlases written")
