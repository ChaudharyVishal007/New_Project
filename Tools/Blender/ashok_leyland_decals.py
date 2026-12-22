"""Dial, switch and board artwork for the HRTC Ashok Leyland cockpit (own drawing, no maker names; the layout is ESTIMATED).
  python3 Tools/Blender/ashok_leyland_decals.py   -> Tools/Blender/livery_al/Cockpit_Decals.png (2048 x 1024)
Notices, tell-tales and the gear pattern are shared with the Tata sheet; dials, toggle labels and the route board are this bus's own."""
import importlib.util, math, os
HERE = os.path.dirname(os.path.abspath(__file__)); _s = importlib.util.spec_from_file_location("tata_1613_decals", os.path.join(HERE, "tata_1613_decals.py")); _t = importlib.util.module_from_spec(_s); _s.loader.exec_module(_t)
REG = dict(_t.REG, route=(0, 860, 1200, 990)); STRIPS = dict(SunStripL=(1240, 20, 2040, 145), SunStripR=(1240, 160, 2040, 285))      # the painted sun strips, for the game file
W_M, H_M = .56, .196; PXM = 1200 / W_M
G = dict(speed=(-.068, .012, .050, 225, -270, 120, 20), rpm=(.068, .012, .050, 225, -270, 30, 5))      # centre, needle, angle at 0, sweep, full scale, step
SMALL = dict(oil=(-.178, .034), temp=(-.236, -.034), air=(.178, .034), fuel=(.236, -.034)); RB, RS = .062, .029      # face radii of the separate round instruments
if __name__ == "__main__":
    from PIL import Image, ImageDraw, ImageFont
    fnt = os.path.join(HERE, "../../Assets/BharatBus/Fonts/NotoSans.ttf"); im = Image.open(os.path.join(HERE, "livery_1613", "Cockpit_Decals.png")).convert("RGB"); d = ImageDraw.Draw(im); T = lambda s: ImageFont.truetype(fnt, s); W, RED, GRN, GREY = (232, 228, 206), (214, 44, 30), (70, 170, 80), (150, 148, 134)
    txt = lambda x, y, s, z, c=W: d.text((x, y), s, font=T(z), fill=c, anchor="mm"); pol = lambda cx, cy, r, a: (cx + r * math.cos(math.radians(a)), cy - r * math.sin(math.radians(a))); cl = lambda a, b: (600 + a * PXM, 210 - b * PXM)
    d.rectangle((0, 0, 1200, 420), fill=(24, 25, 26))
    for k, (a, b, r, a0, sw, full, step) in G.items():
        cx, cy = cl(a, b); R = RB * PXM; d.ellipse((cx - R, cy - R, cx + R, cy + R), fill=(8, 8, 8)); n = 30 if k == "rpm" else 24
        for i in range(n + 1):
            v = full * i / n; an = a0 + sw * i / n; big = abs(v / step - round(v / step)) < 1e-6; c = RED if k == "rpm" and v >= 25 else GRN if k == "rpm" and 12 <= v <= 17 else W; d.line((*pol(cx, cy, R - 8, an), *pol(cx, cy, R - (28 if big else 18), an)), fill=c, width=6 if big else 3)
            if big: txt(*pol(cx, cy, R - 50, an), str(int(v)), 25)
        txt(cx, cy + 42, "rpm" if k == "rpm" else "km/h", 20, GREY); txt(cx, cy + 66, "x 100" if k == "rpm" else "", 17, GREY)
        if k == "speed": d.rectangle((cx - 46, cy + 60, cx + 46, cy + 86), fill=(2, 2, 2), outline=(90, 90, 84)); txt(cx, cy + 72, "214 806", 19)
    for k, (a, b) in SMALL.items():
        cx, cy = cl(a, b); R = RS * PXM; d.ellipse((cx - R, cy - R, cx + R, cy + R), fill=(8, 8, 8))
        for i in range(9): an = 160 - 140 * i / 8; hot = (k == "temp" and i > 6) or (k != "temp" and i < 2); d.line((*pol(cx, cy, R - 5, an), *pol(cx, cy, R - (20 if i % 4 == 0 else 13), an)), fill=RED if hot else W, width=4)
        txt(cx, cy + 30, {"oil": "OIL", "temp": "WATER", "fuel": "FUEL", "air": "AIR"}[k], 17, GREY)
    x, y = REG["switches"][:2]; d.rectangle((x, y, x + 1000, y + 160), fill=(24, 25, 26))
    for i, s in enumerate(("PANEL", "SIDE", "HEAD", "SALOON", "CABIN", "WIPER L", "WIPER R", "FOG", "HAZARD", "HORN")): txt(x + 50 + i * 100, y + 132, s, 19, RED if s == "HAZARD" else W)
    x0, y0, x1, y1 = REG["route"]; d.rectangle((x0, y0, x1 - 1, y1 - 1), fill=(226, 222, 206)); d.rectangle((x0 + 6, y0 + 6, x1 - 7, y1 - 7), outline=(150, 24, 18), width=5); txt((x0 + x1) / 2, (y0 + y1) / 2 - 4, "DHARAMSHALA  -  KANGRA", 80, (150, 24, 18))
    for n, f in (("SunStripL", "strip_left.png"), ("SunStripR", "strip_right.png")): x0, y0, x1, y1 = STRIPS[n]; im.paste(Image.open(os.path.join(HERE, "livery_al", f)).convert("RGB").resize((x1 - x0, y1 - y0), 3), (x0, y0))
    im.save(os.path.join(HERE, "livery_al", "Cockpit_Decals.png"))
