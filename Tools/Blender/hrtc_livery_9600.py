"""
B4.2: original Himsuta-style livery artwork for the Volvo-9600-inspired coach.

Run with system Python 3 (needs Pillow; macOS for the lettering tool):  python3 Tools/Blender/hrtc_livery_9600.py
Writes PNGs to Tools/Blender/livery/. build_hrtc_volvo.py projects them onto the body (side / front / rear planar
projections) and bakes them into HRTC_Body_Albedo.

Layout follows the user's Himsuta reference sheet (Reference/B4_Volvo9600_Himsuta/user_livery_reference.png;
mapping in Docs/B4_LIVERY_MAPPING.md): black upper body, dark-green lower body, mint feather sweep at the front
quarter, gold dividing line, English lettering on the driver side, Hindi on the door side.

Everything is redrawn here at the bus's real dimensions; no pixels are copied from the sheet.
- The roundel is an ORIGINAL placeholder (not the corporation's seal).
- There are no Volvo wordmarks and no website.
- Colours are APPROXIMATIONS.

Lettering: Noto Sans Devanagari (SIL OFL, Tools/Blender/fonts), rendered with correct Devanagari shaping by the
CoreText tool Tools/Blender/livery_text.swift (compiled to Tools/Blender/.build/ on first use).

Coordinates are metres in the generator's bus frame:
- front at y = -6.0, rear at y = +6.0;
- ground at z = 0;
- door side (bus left) at +x.
"""
import math, os, random, subprocess, tempfile
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "livery")
FONT = os.path.join(HERE, "fonts", "NotoSansDevanagari.ttf")
TOOL_SRC = os.path.join(HERE, "livery_text.swift")
TOOL = os.path.join(HERE, ".build", "livery_text")
os.makedirs(OUT, exist_ok=True)

# ---- palette (APPROXIMATION; see Docs/B4_VOLVO9600_HIMSUTA.md)
DARK = (14, 50, 41)       # deep bottle green (lower body)
MINT = (100, 190, 163)    # mint / aqua green (front, sweep, feathers)
BLACK = (14, 15, 16)      # upper body (glasshouse), visor, mask
GOLD = (214, 162, 46)     # dividing line
WHITE = (240, 242, 240)
RED = (200, 28, 30)
YELLOW = (240, 200, 40)

PX = 220                  # pixels per metre
Y0, Y1 = -6.1, 6.1
ZMAX = 4.0
X0, X1 = -1.35, 1.35

# ------------------------------------------------------------------ lettering (CoreText + Noto Sans Devanagari)
def _tool():
    if not os.path.exists(TOOL) or os.path.getmtime(TOOL) < os.path.getmtime(TOOL_SRC):
        os.makedirs(os.path.dirname(TOOL), exist_ok=True)
        subprocess.run(["swiftc", "-O", TOOL_SRC, "-o", TOOL], check=True)
    return TOOL

def lettering(text, height_m, weight=700, color=WHITE):
    """Render text so the glyph block is `height_m` metres tall (uniform scale, never stretched); RGBA image."""
    hexcol = "%02X%02X%02X" % color
    with tempfile.TemporaryDirectory() as td:
        out = os.path.join(td, "t.png")
        subprocess.run([_tool(), text, FONT, "200", str(weight), hexcol, out], check=True, capture_output=True)
        im = Image.open(out).convert("RGBA")
    k = height_m * PX / im.height
    return im.resize((max(1, int(im.width * k)), max(1, int(im.height * k))), Image.LANCZOS)

def paste_center(im, letter, cx, cy, angle=0.0):
    if angle: letter = letter.rotate(angle, resample=Image.BICUBIC, expand=True)
    im.alpha_composite(letter, (int(cx - letter.width / 2), int(cy - letter.height / 2)))

# ------------------------------------------------------------------ side (canonical: front at the LEFT of the image)
def S(y, z, W, H):
    return ((y - Y0) / (Y1 - Y0) * W, H - z / ZMAX * H)

def feather(d, W, H, y0, z0, length, width, tilt, color):
    """Tapered brush stroke from (y0, z0) running rearward (+y): blunt at the front, sharp tail."""
    pts = []
    n = 14
    for i in range(n + 1):
        t = i / n; w = width * (1 - t) ** 0.8
        pts.append((y0 + t * length, z0 + t * tilt + w * 0.5))
    for i in range(n, -1, -1):
        t = i / n; w = width * (1 - t) ** 0.8
        pts.append((y0 + t * length, z0 + t * tilt - w * 0.5))
    d.polygon([S(y, z, W, H) for y, z in pts], fill=color)

# black upper body: level waist along the body, sweeping down the front corner to low on the nose
BLACK_EDGE = [(6.1, 1.98), (-3.6, 1.98), (-4.4, 1.88), (-5.0, 1.62), (-5.5, 1.28), (-5.85, 0.98), (-6.1, 0.84)]

def draw_side_graphics():
    W, H = int((Y1 - Y0) * PX), int(ZMAX * PX)
    im = Image.new("RGBA", (W, H), DARK + (255,)); d = ImageDraw.Draw(im)
    P = lambda pts: [S(y, z, W, H) for y, z in pts]
    # mint field at the front quarter (below the black), trailing edge leaning rearward going up
    edge = lambda z: -1.95 + 0.38 * (z - 0.40)
    d.polygon(P([(-6.1, 0.0), (edge(0.40), 0.0), (edge(0.40), 0.40), (edge(1.97), 1.97), (-6.1, 1.97)]), fill=MINT)
    rnd = random.Random(9600)
    for k, z in enumerate([0.46 + k * 0.118 for k in range(13)]):               # mint feathers sweeping rearward
        L = 1.5 + 2.3 * math.sin(k * 1.27 + 0.4) ** 2 + rnd.uniform(0.0, 0.4)
        feather(d, W, H, edge(z) - 0.25, z, L, 0.085, 0.05, MINT)
    for k, z in enumerate([0.52 + k * 0.118 for k in range(12)]):               # dark strokes cutting into the field
        start = edge(z) - 1.7 - 0.25 * math.sin(k * 0.8) ** 2 + rnd.uniform(-0.1, 0.1)
        feather(d, W, H, start, z, 1.3 + rnd.uniform(0.0, 0.4), 0.034, 0.02, DARK)
    # black upper body (whole glasshouse, roof edge) and its front sweep
    d.polygon(P(BLACK_EDGE + [(-6.1, ZMAX), (6.1, ZMAX)]), fill=BLACK)
    # gold dividing line along the black edge
    d.line(P([(y, z - 0.018) for y, z in BLACK_EDGE]), fill=GOLD, width=max(2, int(0.032 * PX)), joint="curve")
    # black lower skirt trim
    d.rectangle([S(-6.1, 0.44, W, H), S(6.1, 0.0, W, H)], fill=BLACK)
    return im

def roundel(im, y, z):
    """ORIGINAL placeholder roundel (not the corporation's seal): rings + stylised peaks over a road."""
    W, H = im.size; d = ImageDraw.Draw(im)
    cx, cy = S(y, z, W, H); R = 0.22 * PX
    d.ellipse([cx - R, cy - R, cx + R, cy + R], fill=DARK, outline=WHITE, width=max(2, int(R * 0.08)))
    d.ellipse([cx - R * 0.78, cy - R * 0.78, cx + R * 0.78, cy + R * 0.78], outline=WHITE, width=max(1, int(R * 0.04)))
    d.polygon([(cx + u * R, cy - v * R) for u, v in [(-0.62, -0.10), (-0.30, 0.38), (-0.08, 0.12), (0.18, 0.48), (0.62, -0.10)]], fill=WHITE)
    d.polygon([(cx - 0.10 * R, cy + 0.62 * R), (cx + 0.10 * R, cy + 0.62 * R), (cx + 0.03 * R, cy + 0.02 * R), (cx - 0.03 * R, cy + 0.02 * R)], fill=MINT)

def small_labels(im, front_left):
    W, H = im.size; d = ImageDraw.Draw(im)
    def pos(y, z):
        x, zz = S(y, z, W, H); return (x if front_left else W - x, zz)
    # emergency-exit label above the rearmost window
    ex, ez = pos(4.65, 3.44)
    lab = lettering("EMERGENCY EXIT", 0.045, 700, WHITE)
    d.rectangle([ex - lab.width / 2 - 8, ez - lab.height / 2 - 5, ex + lab.width / 2 + 8, ez + lab.height / 2 + 5], fill=RED)
    paste_center(im, lab, ex, ez)
    # fleet tag (fictional number) near the rear
    tx, tz = pos(5.55, 1.72)
    tag = lettering("HP 68  4021", 0.05, 700, (20, 20, 20))
    d.rectangle([tx - tag.width / 2 - 8, tz - tag.height / 2 - 6, tx + tag.width / 2 + 8, tz + tag.height / 2 + 6], fill=YELLOW)
    paste_center(im, tag, tx, tz)

def build_sides():
    g = draw_side_graphics()
    W, H = g.size
    # door side (+x, bus left): front on the LEFT of the image; Hindi lettering
    left = g.copy()
    roundel(left, -3.75, 1.55)
    x, z = S(-0.95, 1.16, W, H); paste_center(left, lettering("हिमसुता", 0.42, 700), x, z, angle=16)
    x, z = S(2.75, 1.60, W, H); paste_center(left, lettering("हिमाचल रोड ट्रांसपोर्ट कारपोरेशन", 0.22, 600), x, z)
    small_labels(left, True)
    # driver side (-x, bus right): front on the RIGHT (graphics mirrored, lettering drawn upright, not mirrored)
    right = g.transpose(Image.FLIP_LEFT_RIGHT)
    roundel(right, 3.75, 1.55)                       # symmetric span: mirrored position of y is -y
    x, z = S(0.95, 1.20, W, H); paste_center(right, lettering("HIMSUTA", 0.30, 800), x, z, angle=-16)
    x, z = S(-2.75, 1.60, W, H); paste_center(right, lettering("HIMACHAL ROAD TRANSPORT CORPORATION", 0.17, 700), x, z)
    small_labels(right, False)
    left.convert("RGB").save(os.path.join(OUT, "Livery_SideL.png")); right.convert("RGB").save(os.path.join(OUT, "Livery_SideR.png"))

# ------------------------------------------------------------------ front (viewer looking at the front: +x on the right)
def F(x, z, W, H):
    return ((x - X0) / (X1 - X0) * W, H - z / ZMAX * H)

WS_BOTTOM = [(-1.6, 1.72), (-1.22, 1.60), (-0.92, 1.44), (-0.46, 1.34), (0.0, 1.31), (0.46, 1.34), (0.92, 1.44), (1.22, 1.60), (1.6, 1.72)]
def ws_bottom_z(x):
    for (x0, z0), (x1, z1) in zip(WS_BOTTOM, WS_BOTTOM[1:]):
        if x0 <= x <= x1: return z0 + (z1 - z0) * (x - x0) / (x1 - x0)
    return WS_BOTTOM[-1][1]

def build_front():
    W, H = int((X1 - X0) * PX), int(ZMAX * PX)
    im = Image.new("RGBA", (W, H), MINT + (255,)); d = ImageDraw.Draw(im)
    P = lambda pts: [F(x, z, W, H) for x, z in pts]
    xs = [X0 + k * (X1 - X0) / 60 for k in range(61)]
    # black above the mask's lower edge in the centre; at the corners only above the screen base (mint "wings")
    def black_lo(x):
        # B5 (JB3 face): black band from 1.10 m under the flat screen, mint "wings" rising into the chamfered corners
        return 1.10 + 0.12 * max(0.0, min(1.0, (abs(x) - 0.95) / 0.25))
    d.polygon(P([(x, black_lo(x)) for x in xs] + [(X1, ZMAX), (X0, ZMAX)]), fill=BLACK)
    d.line(P([(x, black_lo(x) - 0.02) for x in xs]), fill=GOLD, width=max(2, int(0.025 * PX)))
    # "HRTC" on the visor is real geometry in the generator (the curved visor fades a flat projection)
    x, z = F(0.0, 1.00, W, H); paste_center(im, lettering("GOVT. VEHICLE", 0.055, 700), x, z)
    d.rectangle([F(X0, 0.40, W, H), F(X1, 0.0, W, H)], fill=BLACK)
    im.convert("RGB").save(os.path.join(OUT, "Livery_Front.png"))

# ------------------------------------------------------------------ rear (viewer looking at the rear: -x on the right)
def build_rear():
    W, H = int((X1 - X0) * PX), int(ZMAX * PX)
    im = Image.new("RGBA", (W, H), DARK + (255,)); d = ImageDraw.Draw(im)
    # solid black upper panel (no rear window), gold line under it
    d.rectangle([F(X0, ZMAX, W, H), F(X1, 1.98, W, H)], fill=BLACK)
    d.line([F(X0, 1.962, W, H), F(X1, 1.962, W, H)], fill=GOLD, width=max(2, int(0.032 * PX)))
    x, z = F(0.0, 2.88, W, H); paste_center(im, lettering("HRTC", 0.24, 800), x, z)
    x, z = F(0.0, 2.52, W, H); paste_center(im, lettering("Himachal Parivahan", 0.085, 600), x, z)
    # red / white conspicuity blocks up the rear corners
    for s in (-1, 1):
        for k in range(7):
            z0 = 2.12 + k * 0.17
            x0, x1 = sorted((s * 1.20, s * 1.33))
            d.rectangle([F(x0, z0 + 0.15, W, H), F(x1, z0, W, H)], fill=RED if k % 2 == 0 else WHITE)
    d.rectangle([F(X0, 0.66, W, H), F(X1, 0.40, W, H)], fill=MINT)
    d.rectangle([F(X0, 0.40, W, H), F(X1, 0.0, W, H)], fill=BLACK)
    im.convert("RGB").save(os.path.join(OUT, "Livery_Rear.png"))

if __name__ == "__main__":
    build_sides(); build_front(); build_rear()
    sl = Image.open(os.path.join(OUT, "Livery_SideL.png")); sr = Image.open(os.path.join(OUT, "Livery_SideR.png"))
    fr = Image.open(os.path.join(OUT, "Livery_Front.png")); rr = Image.open(os.path.join(OUT, "Livery_Rear.png"))
    sheet = Image.new("RGB", (sl.width + fr.width + rr.width + 40, sl.height * 2 + 20), (60, 60, 60))
    sheet.paste(sr, (0, 0)); sheet.paste(sl, (0, sl.height + 20)); sheet.paste(fr, (sl.width + 20, 0)); sheet.paste(rr, (sl.width + fr.width + 40, 0))
    sheet.thumbnail((2400, 2400)); sheet.save(os.path.join(OUT, "_preview.png"))
    print("livery written to", OUT)
