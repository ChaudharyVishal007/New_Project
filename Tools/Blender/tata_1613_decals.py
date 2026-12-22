"""Dial, switch and notice artwork for the Tata 1613 hill bus cockpit (own drawing, no maker names; the layout is ESTIMATED).
  python3 Tools/Blender/tata_1613_decals.py   -> Tools/Blender/livery_1613/Cockpit_Decals.png (2048 x 1024)"""
import math, os
REG = dict(cluster=(0, 0, 1200, 420), switches=(0, 440, 1000, 600), nosmoke=(0, 620, 700, 720), exit=(720, 620, 1200, 720), hrtc=(0, 740, 1200, 840), knob=(1300, 520, 1428, 648), lcd=(1300, 660, 1560, 740),
           IndL=(1440, 520, 1504, 584), IndR=(1510, 520, 1574, 584), Head=(1580, 520, 1644, 584), Park=(1720, 520, 1784, 584), Door=(1790, 520, 1854, 584), Engine=(1860, 520, 1924, 584), Air=(1650, 520, 1714, 584))
PXM = 1200 / 0.42
G = dict(rpm=(-.080, .004, .046, 215, -250, 30, 5), speed=(.080, .004, .046, 215, -250, 120, 20))      # centre, radius, angle at 0, sweep, full scale, step
SMALL = dict(oil=(-.172, .032), temp=(-.172, -.032), fuel=(.172, .032), air=(.172, -.032))
if __name__ == "__main__":
    from PIL import Image, ImageDraw, ImageFont
    here = os.path.dirname(os.path.abspath(__file__)); fnt = os.path.join(here, "../../Assets/BharatBus/Fonts/NotoSans.ttf")
    im = Image.new("RGB", (2048, 1024), (6, 6, 7)); d = ImageDraw.Draw(im); T = lambda s: ImageFont.truetype(fnt, s); W, RED, GRN, GREY, AMB = (226, 228, 226), (222, 40, 28), (60, 190, 90), (120, 124, 128), (240, 150, 20)
    txt = lambda x, y, s, z, c=W: d.text((x, y), s, font=T(z), fill=c, anchor="mm"); pol = lambda cx, cy, r, a: (cx + r * math.cos(math.radians(a)), cy - r * math.sin(math.radians(a))); cl = lambda a, b: (600 + a * PXM, 210 - b * PXM)
    d.rounded_rectangle((4, 4, 1196, 416), 30, fill=(13, 13, 14), outline=(40, 41, 44), width=5)
    for k, (a, b, r, a0, sw, full, step) in G.items():
        cx, cy = cl(a, b); R = r * PXM * 1.3; d.ellipse((cx - R - 14, cy - R - 14, cx + R + 14, cy + R + 14), fill=(4, 4, 5), outline=(96, 98, 102), width=6); n = 30 if k == "rpm" else 24
        for i in range(n + 1):
            v = full * i / n; an = a0 + sw * i / n; big = abs(v / step - round(v / step)) < 1e-6; c = RED if k == "rpm" and v >= 26 else GRN if k == "rpm" and 12 <= v <= 18 else W
            d.line((*pol(cx, cy, R - 4, an), *pol(cx, cy, R - (26 if big else 15), an)), fill=c, width=7 if big else 3)
            if big: txt(*pol(cx, cy, R - 50, an), str(int(v)), 30)
        txt(cx, cy + 62, "RPM x100" if k == "rpm" else "km/h", 20, GREY)
    for k, (a, b) in SMALL.items():
        cx, cy = cl(a, b); R = .024 * PXM; d.ellipse((cx - R - 8, cy - R - 8, cx + R + 8, cy + R + 8), fill=(4, 4, 5), outline=(96, 98, 102), width=4)
        for i in range(9): an = 160 - 140 * i / 8; hot = (k == "temp" and i > 6) or (k != "temp" and i < 2); d.line((*pol(cx, cy, R, an), *pol(cx, cy, R - (17 if i % 4 == 0 else 10), an)), fill=RED if hot else W, width=4)
        txt(cx, cy + 30, {"oil": "OIL", "temp": "TEMP", "fuel": "FUEL", "air": "AIR"}[k], 18, GREY)
    x, y = REG["switches"][:2]; d.rounded_rectangle((x + 4, y + 4, x + 996, y + 156), 12, fill=(20, 20, 22), outline=(50, 51, 54), width=4)
    for i, s in enumerate(("HEAD", "PARK", "CABIN", "SALOON", "WIPER", "FAN", "FOG", "HAZARD", "HORN", "SPARE")):
        a = x + 28 + i * 96; txt(a + 38, y + 28, s, 17); d.rounded_rectangle((a + 8, y + 46, a + 68, y + 142), 8, fill=(150, 20, 16) if s == "HAZARD" else (34, 35, 38), outline=(78, 80, 84), width=3); d.line((a + 12, y + 94, a + 64, y + 94), fill=(70, 72, 76), width=3); d.ellipse((a + 32, y + 110, a + 44, y + 122), fill=AMB if s == "PARK" else (90, 92, 96))
    for k, s, c, bg, z in (("nosmoke", "NO SMOKING", (180, 20, 16), (226, 226, 218), 66), ("exit", "EMERGENCY EXIT", (240, 240, 236), (170, 18, 14), 52), ("hrtc", "HIMACHAL ROAD TRANSPORT CORPORATION", (16, 92, 44), (226, 226, 218), 56)):
        x0, y0, x1, y1 = REG[k]; d.rectangle((x0, y0, x1 - 1, y1 - 1), fill=bg); txt((x0 + x1) / 2, (y0 + y1) / 2 - 3, s, z, c)
    x0, y0, x1, y1 = REG["lcd"]; d.rectangle((x0, y0, x1, y1), fill=(150, 160, 130))
    x0, y0, x1, y1 = REG["knob"]; d.ellipse((x0, y0, x1, y1), fill=(12, 12, 13)); m = (x0 + x1) // 2
    for i, (u, l) in enumerate((("R", "1"), ("2", "3"), ("4", "5"))): a = m - 34 + i * 34; d.line((a, y0 + 44, a, y1 - 44), fill=W, width=4); txt(a, y0 + 28, u, 24); txt(a, y1 - 32, l, 24)
    d.line((m - 34, y0 + 64, m + 34, y0 + 64), fill=W, width=4)
    for k, c in (("IndL", GRN), ("IndR", GRN), ("Head", (60, 120, 240)), ("Park", RED), ("Door", RED), ("Engine", AMB), ("Air", RED)):
        x0, y0, x1, y1 = REG[k]; cx, cy = (x0 + x1) / 2, (y0 + y1) / 2
        if k[:3] == "Ind": s = -1 if k == "IndL" else 1; d.polygon([(cx + s * 26, cy), (cx, cy - 24), (cx, cy - 10), (cx - s * 24, cy - 10), (cx - s * 24, cy + 10), (cx, cy + 10), (cx, cy + 24)], fill=c)
        else: d.ellipse((cx - 26, cy - 26, cx + 26, cy + 26), outline=c, width=5); txt(cx, cy - 2, {"Head": "D", "Park": "P", "Door": "DR", "Engine": "E", "Air": "A"}[k], 28, c)
    im.save(os.path.join(here, "livery_1613", "Cockpit_Decals.png"))
