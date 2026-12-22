"""Instrument, switch and radio artwork for the Volvo 9600 cockpit (own drawing, layout read from the brochure photo; no maker names).
  python3 Tools/Blender/volvo_9600_decals.py   -> Tools/Blender/livery_122/Cockpit_Decals.png (2048 x 1024)
Regions (pixels) are shared with volvo_9600_interior.py through REG."""
import math, os
REG = dict(cluster=(0, 0, 1200, 512), left=(1200, 0, 2048, 474), radio=(0, 520, 700, 960), right=(710, 520, 1290, 1000), knob=(1300, 520, 1428, 648),
           IndL=(1440, 520, 1504, 584), IndR=(1510, 520, 1574, 584), Head=(1580, 520, 1644, 584), Retarder=(1650, 520, 1714, 584), Park=(1720, 520, 1784, 584),
           Door=(1790, 520, 1854, 584), Engine=(1860, 520, 1924, 584), lcd=(1300, 660, 1660, 912), black=(1700, 700, 1740, 740))
PXM = 1200 / 0.375                       # cluster pixels per metre
G = dict(rpm=(-.090, .016, .046, 215, -210, 30, 5), speed=(.078, .016, .046, 212, -224, 120, 20))      # centre, radius, angle at 0, sweep, full scale, step
SMALL = dict(oil=(-.158, -.056), temp=(-.104, -.056), fuel=(.098, -.056), air=(.152, -.056))
if __name__ == "__main__":
    from PIL import Image, ImageDraw, ImageFont
    here = os.path.dirname(os.path.abspath(__file__)); fnt = os.path.join(here, "../../Assets/BharatBus/Fonts/NotoSans.ttf")
    im = Image.new("RGB", (2048, 1024), (5, 5, 6)); d = ImageDraw.Draw(im); T = lambda s: ImageFont.truetype(fnt, s)
    W = (232, 234, 236); RED = (225, 40, 28); GRN = (70, 200, 110); GREY = (120, 124, 130)
    def txt(x, y, s, size, c=W): d.text((x, y), s, font=T(size), fill=c, anchor="mm")
    def pol(cx, cy, r, a): return cx + r * math.cos(math.radians(a)), cy - r * math.sin(math.radians(a))
    def cl(a, b): return 600 + a * PXM, 256 - b * PXM
    # ---- cluster
    d.rounded_rectangle((4, 4, 1196, 508), 40, fill=(9, 9, 11), outline=(30, 31, 34), width=5)
    for k, (a, b, r, a0, sw, full, step) in G.items():
        cx, cy = cl(a, b); R = r * PXM * 1.18; n = 30 if k == "rpm" else 24
        d.arc((cx - R - 8, cy - R - 8, cx + R + 8, cy + R + 8), -a0, -(a0 + sw), fill=(44, 46, 50), width=3)
        for i in range(n + 1):
            v = full * i / n; an = a0 + sw * i / n; big = abs(v / step - round(v / step)) < 1e-6; c = RED if k == "rpm" and v >= 23 else GRN if k == "rpm" and 10 <= v <= 16 else W
            d.line((*pol(cx, cy, R, an), *pol(cx, cy, R - (22 if big else 12), an)), fill=c, width=6 if big else 3)
            if big: txt(*pol(cx, cy, R - 46, an), str(int(v)), 32, W)
        txt(cx, cy + 54, "r/min x100" if k == "rpm" else "km/h", 20, GREY)
    for k, (a, b) in SMALL.items():
        cx, cy = cl(a, b); R = .021 * PXM
        for i in range(9):
            an = 160 - 140 * i / 8; hot = (k == "temp" and i > 6) or (k in ("fuel", "air", "oil") and i < 2)
            d.line((*pol(cx, cy, R, an), *pol(cx, cy, R - (16 if i % 4 == 0 else 9), an)), fill=RED if hot else W, width=4)
        txt(cx, cy + 26, {"oil": "OIL", "temp": "TEMP", "fuel": "FUEL", "air": "AIR"}[k], 17, GREY)
    # ---- LCD picture (plain; the game writes gear and distance over it)
    x0, y0, x1, y1 = REG["lcd"]; d.rectangle((x0, y0, x1, y1), fill=(96, 158, 190)); d.line((x0, y0 + 40, x1, y0 + 40), fill=(20, 40, 56), width=3); d.line((x0, y1 - 44, x1, y1 - 44), fill=(20, 40, 56), width=3)
    # ---- left console: two rows of rockers, 7 inch screen, light knob, climate
    ox, oy = REG["left"][:2]; row1 = ["CABIN", "SPARE", "SPARE", "HATCH", "HATCH", "READING", "MASTER"]; row2 = ["TUBE", "READ L", "READ R", "CAMERA", "ROUTE", "ENT.", "DRIVER"]
    for r, row in enumerate((row1, row2)):
        for i, s in enumerate(row):
            x, y = ox + 22 + i * 56, oy + 120 + r * 150; txt(x + 22, y - 16, s, 12); d.rounded_rectangle((x, y, x + 44, y + 92), 5, fill=(26, 28, 33), outline=(58, 60, 66), width=2)
            d.line((x + 4, y + 46, x + 40, y + 46), fill=(60, 62, 68), width=2); d.ellipse((x + 11, y + 58, x + 33, y + 80), outline=(205, 208, 214), width=3); d.line((x + 22, y + 60, x + 22, y + 78), fill=(205, 208, 214), width=2)
    d.rounded_rectangle((ox + 424, oy + 90, ox + 676, oy + 300), 8, fill=(16, 17, 20), outline=(52, 54, 60), width=4); d.rectangle((ox + 440, oy + 106, ox + 660, oy + 262), fill=(24, 27, 33))
    for i in range(6): d.rectangle((ox + 452 + i * 34, oy + 274, ox + 470 + i * 34, oy + 284), fill=(80, 82, 88))
    d.rounded_rectangle((ox + 700, oy + 60, ox + 836, oy + 250), 30, fill=(28, 29, 33), outline=(58, 60, 66), width=3)
    cx, cy = ox + 768, oy + 128; d.ellipse((cx - 34, cy - 34, cx + 34, cy + 34), fill=(12, 12, 14), outline=(90, 92, 98), width=4); d.line((cx - 22, cy + 10, cx + 22, cy - 10), fill=(200, 200, 205), width=6)
    for a, s in ((200, "0"), (140, "P"), (90, "D"), (40, "F")): txt(*pol(cx, cy, 50, a), s, 16)
    d.polygon([(ox + 768, oy + 206), (ox + 750, oy + 236), (ox + 786, oy + 236)], outline=RED, width=4)
    d.rounded_rectangle((ox + 690, oy + 270, ox + 840, oy + 400), 8, fill=(18, 19, 22), outline=(52, 54, 60), width=3); d.rectangle((ox + 706, oy + 284, ox + 826, oy + 322), fill=(34, 8, 8)); txt(ox + 766, oy + 303, "24°C", 28, (235, 60, 40))
    for i in range(4): d.ellipse((ox + 704 + i * 34, oy + 342, ox + 728 + i * 34, oy + 366), outline=(205, 208, 214), width=3)
    # ---- radio / PA box
    ox, oy = REG["radio"][:2]; d.rounded_rectangle((ox + 210, oy + 60, ox + 640, oy + 190), 8, fill=(22, 23, 26), outline=(62, 64, 70), width=4); d.ellipse((ox + 236, oy + 96, ox + 292, oy + 152), fill=(12, 12, 13), outline=(110, 112, 118), width=4)
    d.rectangle((ox + 310, oy + 80, ox + 560, oy + 122), fill=(10, 26, 30)); txt(ox + 435, oy + 101, "FM 100.6", 28, (90, 190, 200)); d.line((ox + 310, oy + 150, ox + 610, oy + 150), fill=(70, 72, 78), width=6)
    d.rounded_rectangle((ox + 330, oy + 230, ox + 600, oy + 340), 8, fill=(16, 17, 19), outline=(52, 54, 60), width=3)
    for i, c in enumerate(((30, 32, 36), (30, 32, 36), (150, 18, 14))): d.rounded_rectangle((ox + 350 + i * 82, oy + 256, ox + 418 + i * 82, oy + 316), 6, fill=c, outline=(90, 92, 98), width=2)
    txt(ox + 384, oy + 244, "DOOR", 13); txt(ox + 466, oy + 244, "HATCH", 13); txt(ox + 548, oy + 244, "BATTERY", 13); d.ellipse((ox + 90, oy + 220, ox + 160, oy + 290), fill=(12, 12, 13), outline=(60, 62, 68), width=4)
    # ---- right console: rockers, mirror/kneel buttons, brake label
    ox, oy = REG["right"][:2]
    for i, s in enumerate(("RESET", "MIRROR", "USB", "SPARE", "SPARE")):
        x, y = ox + 300 + i * 54, oy + 70 + i * 12; txt(x + 20, y - 14, s, 12); d.rounded_rectangle((x, y, x + 42, y + 88), 5, fill=(26, 28, 33), outline=(58, 60, 66), width=2); d.ellipse((x + 10, y + 56, x + 32, y + 78), outline=(205, 208, 214), width=3)
    for i in range(4): d.rounded_rectangle((ox + 30 + i * 60, oy + 80, ox + 80 + i * 60, oy + 170), 5, fill=(24, 25, 29), outline=(58, 60, 66), width=2)
    for i, c in enumerate((RED, W, W, W)): d.ellipse((ox + 40 + i * 58, oy + 220, ox + 84 + i * 58, oy + 264), fill=c if i == 0 else (28, 29, 33), outline=W, width=3)
    for i, p in ((1, [(18, 0), (-10, -14), (-10, 14)]), (2, [(0, -16), (-14, 10), (14, 10)]), (3, [(0, 16), (-14, -10), (14, -10)])): d.polygon([(ox + 62 + i * 58 + a, oy + 242 + b) for a, b in p], fill=W)
    txt(ox + 480, oy + 300, "PARKING BRAKE", 17)
    # ---- gear knob: six forward gears and reverse
    x0, y0, x1, y1 = REG["knob"]; d.ellipse((x0, y0, x1, y1), fill=(16, 16, 18), outline=(120, 122, 128), width=3); gx = [x0 + 28, x0 + 52, x0 + 76, x0 + 100]
    for x in gx[1:]: d.line((x, y0 + 40, x, y0 + 88), fill=W, width=3)
    d.line((gx[0], y0 + 64, gx[3], y0 + 64), fill=W, width=3); d.line((gx[0], y0 + 64, gx[0], y0 + 88), fill=W, width=3)
    for i, (a, b) in enumerate((("1", "2"), ("3", "4"), ("5", "6"))): txt(gx[i + 1], y0 + 28, a, 18); txt(gx[i + 1], y0 + 100, b, 18)
    txt(gx[0], y0 + 100, "R", 18, RED)
    # ---- tell-tales (white; the game tints them)
    def tl(k): x0, y0, *_ = REG[k]; return x0, y0
    x, y = tl("IndL"); d.polygon([(x + 6, y + 32), (x + 34, y + 8), (x + 34, y + 22), (x + 58, y + 22), (x + 58, y + 42), (x + 34, y + 42), (x + 34, y + 56)], fill=W)
    x, y = tl("IndR"); d.polygon([(x + 58, y + 32), (x + 30, y + 8), (x + 30, y + 22), (x + 6, y + 22), (x + 6, y + 42), (x + 30, y + 42), (x + 30, y + 56)], fill=W)
    x, y = tl("Head"); d.chord((x + 26, y + 10, x + 62, y + 54), -90, 90, fill=W); [d.line((x + 6, y + 16 + i * 11, x + 38, y + 16 + i * 11), fill=W, width=4) for i in range(4)]
    x, y = tl("Retarder"); d.ellipse((x + 12, y + 12, x + 52, y + 52), outline=W, width=5); txt(x + 32, y + 31, "R", 26)
    x, y = tl("Park"); d.ellipse((x + 12, y + 12, x + 52, y + 52), outline=W, width=5); txt(x + 32, y + 31, "P", 26); d.arc((x + 3, y + 3, x + 61, y + 61), 130, 230, fill=W, width=4); d.arc((x + 3, y + 3, x + 61, y + 61), -50, 50, fill=W, width=4)
    x, y = tl("Door"); d.rectangle((x + 16, y + 8, x + 48, y + 56), outline=W, width=5); d.line((x + 32, y + 8, x + 32, y + 56), fill=W, width=4)
    x, y = tl("Engine"); d.rectangle((x + 8, y + 20, x + 56, y + 52), outline=W, width=5); txt(x + 20, y + 35, "+", 24); txt(x + 44, y + 35, "-", 24)
    out = os.path.join(here, "livery_122", "Cockpit_Decals.png"); im.save(out); print(out)
