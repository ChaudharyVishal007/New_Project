"""
Dharamshala cricket stadium, modelled by us from the OSM outline (ODbL) and studied photos (never shipped).
  Blender -b -t 2 -P Tools/Blender/build_hpca_stadium.py -- <fbx out> <texture dir> [<render dir>]
Axes: X east, Y north, Z up, metres; origin = pitch centre 32.19758 N 76.32591 E, z 0 = playing field.
REAL_DATA: ground, stand and roof outlines (OSM way 227317898, 609838426, 609838428, relation 9084016).
DERIVED: pavilion heights (scaled from photos on the known roof width), NE/SE/NW light towers (from panoramas).
APPROXIMATION: light tower height, SW tower, scoreboard size, inside rooms, row counts. No logos or sponsor boards.
"""
import bpy, bmesh, sys, os, math, random
import numpy as np
A = sys.argv[sys.argv.index("--") + 1:]; FBX, TEX = A[0], A[1]; REN = A[2] if len(A) > 2 else None
os.makedirs(TEX, exist_ok=True); os.makedirs(os.path.dirname(FBX), exist_ok=True)
CX, CY, RF = 1.9, 1.4, 72.0
OUT = [(-18.1,96.1),(-43.1,87.1),(-62.1,73.7),(-58.8,67.4),(-69.7,57.2),(-77.0,45.3),(-86.6,48.6),(-91.9,30.7),(-95.0,11.0),(-95.2,-7.1),(-90.8,-27.6),(-83.3,-45.8),(-76.2,-42.7),(-71.4,-48.9),(-63.7,-56.6),(-58.8,-61.6),(-51.2,-68.1),(-42.1,-74.9),(-32.1,-80.1),(-30.5,-91.6),(-9.2,-98.8),(13.0,-99.2),(33.3,-94.0),(36.6,-83.0),(47.9,-78.4),(57.3,-72.0),(68.9,-60.7),(82.2,-43.5),(92.7,-21.7),(94.1,4.6),(86.7,39.9),(70.6,62.8),(76.1,68.1),(54.1,85.4),(31.7,94.7),(11.6,96.0),(2.6,95.8),(-17.0,93.5)]
STRIPS = ["teal", "yellow", "blue", "rose", "sky", "pink", "concrete", "roof", "metal", "cream", "orange", "glass", "green", "dark", "lamps", "blush"]
UM = 8.0                                                        # metres of wall per texture width

def textures():
    n, h = 1024, 64; rng = np.random.default_rng(7); img = np.zeros((n, n, 3))
    base = dict(teal=(.06,.42,.36), yellow=(.80,.58,.07), blue=(.08,.20,.55), rose=(.62,.24,.26), sky=(.42,.62,.72), pink=(.70,.48,.46), concrete=(.62,.60,.55), roof=(.52,.07,.09), metal=(.46,.46,.44),
                cream=(.80,.72,.50), orange=(.78,.30,.12), glass=(.10,.13,.15), green=(.05,.38,.24), dark=(.05,.05,.06), lamps=(.22,.23,.24), blush=(.74,.52,.52))
    x = np.arange(n)
    for i, k in enumerate(STRIPS):
        s = np.ones((h, n, 3)) * base[k]; y = np.arange(h)[:, None]
        big = np.repeat(rng.normal(0, .035, (1, n // 32)), 32, 1); big = np.convolve(np.tile(big[0], 3), np.ones(48) / 48, "same")[n:2 * n]
        s *= (1 + big)[None, :, None] * (1 + rng.normal(0, .02, (h, n)))[..., None]
        if k in ("teal", "yellow", "blue", "rose"):              # 16 seats: gaps, shaded pans, worn plastic
            u = x % 64; tone = np.repeat(rng.normal(1, .07, 16), 64); s *= tone[None, :, None]
            s[:, (u < 5) | (u > 58)] = np.array(base["concrete"]) * .62
            s[(y[:, 0] < 9)] = np.array(base["concrete"]) * .8; s[30:34] *= .55; s[34:] *= np.linspace(.85, 1.12, 30)[:, None, None]; s[10:30] *= .82
        elif k in ("sky", "pink"):
            wear = rng.random((h // 4, n // 8)).repeat(4, 0).repeat(8, 1) > .90; s[wear] = np.array(base["concrete"]) * 1.05; s[28:32] *= .75
        elif k == "roof":
            s[:, (x % 32) < 3] *= .72; s[:, (x % 32) == 4] *= 1.18; s[::32] *= .85
        elif k == "metal": s[:, (x % 64) < 2] *= .7; s[(np.arange(h) % 32) < 1] *= .7
        elif k in ("concrete", "cream", "blush", "orange"):
            s[:10] *= np.linspace(.78, 1, 10)[:, None, None]; st = rng.random(n) > .985; s[20:, st] *= .92
        elif k == "glass":
            s += np.linspace(0, .10, h)[:, None, None] * np.array([.7, .9, 1.0]); s[:, (x % 128) < 6] = (.55, .55, .52); s[:3] = s[-3:] = (.45, .45, .43)
        elif k == "green": s[:, (x % 128) < 2] *= .7
        elif k == "lamps":
            u = (x % 64) - 32; v = (y % 32) - 16; d = np.hypot(u * .5, v); m = d < 12; s[m] = (.86, .87, .84); s[(d >= 12) & (d < 14)] = (.1, .1, .1)
        img[i * h:(i + 1) * h] = s
    write("Stadium_Trim", np.clip(img, 0, 1))
    g = 1024; yy, xx = np.mgrid[0:g, 0:g] / g * 146 - 73; r = np.hypot(xx, yy); f = np.ones((g, g, 3)) * (.17, .27, .07)
    f *= (1 + .07 * np.sign(np.sin(yy * math.pi / 5)))[..., None] * (1 + rng.normal(0, .07, (g, g)))[..., None]
    lo = rng.normal(0, 1, (24, 24)).repeat(43, 0).repeat(43, 1)[:g, :g]
    for _ in range(3): lo = (lo + np.roll(lo, 14, 0) + np.roll(lo, -14, 0) + np.roll(lo, 14, 1) + np.roll(lo, -14, 1)) / 5
    f *= (1 + .10 * lo)[..., None]; sq = (abs(xx) < 17) & (abs(yy) < 12); f[sq] *= (1.12, 1.05, .95); p = (abs(xx) < 1.6) & (abs(yy) < 11); f[p] = np.array((.50, .42, .27)) * (1 + rng.normal(0, .05, (p.sum(), 1)))
    ln = np.clip(1.4 - abs(r - 66) / .13, 0, 1)[..., None] * .75; f = f * (1 - ln) + np.array((.8, .8, .78)) * ln; write("Stadium_Field", np.clip(f, 0, 1))

def write(name, a):                                             # linear in, sRGB PNG out, row 0 at the bottom
    a = np.where(a <= .0031308, a * 12.92, 1.055 * np.maximum(a, 1e-6) ** (1 / 2.4) - .055); im = bpy.data.images.new(name, a.shape[1], a.shape[0]); im.pixels.foreach_set(np.dstack([a, np.ones(a.shape[:2])]).astype(np.float32).ravel())
    im.filepath_raw = os.path.join(TEX, name + ".png"); im.file_format = "PNG"; im.save()

def pol(az, r, z): a = math.radians(az); return (CX + r * math.sin(a), CY + r * math.cos(a), z)
def ro(az):
    dx, dy = math.sin(math.radians(az)), math.cos(math.radians(az)); best = 0
    for (x1, y1), (x2, y2) in zip(OUT, OUT[1:] + OUT[:1]):
        x1, x2, y1, y2 = x1 - CX, x2 - CX, y1 - CY, y2 - CY; ex, ey = x2 - x1, y2 - y1; den = dx * ey - dy * ex
        if abs(den) < 1e-9: continue
        t = (x1 * ey - y1 * ex) / den; u = (x1 * dy - y1 * dx) / den
        if t > 0 and -1e-6 <= u <= 1 + 1e-6: best = max(best, t)
    return best

class M:
    def __init__(s, lod): s.v, s.f, s.uv, s.mi, s.lod = [], [], [], [], lod
    def quad(s, p, strip, u=None, v=(0, 1)):                    # p: 4 points, bottom edge first, counter-clockwise from the front
        i = len(s.v); s.v += p; s.f.append(tuple(range(i, i + len(p)))); k = STRIPS.index(strip); e = .06
        if u is None: u = (0, math.dist(p[0], p[1]) / UM)
        V = lambda t: (k + e + (1 - 2 * e) * t) / 16
        uv = [(u[0], V(v[0])), (u[1], V(v[0])), (u[1], V(v[1])), (u[0], V(v[1]))]; s.uv += uv[:len(p)]; s.mi.append(0)
    def arc(s, a0, a1, prof, step=None):                        # prof: (r, z, strip of the face ending here, v0, v1); r may be a function; faces look inward/up
        step = step or (3, 6, 12)[s.lod]; n = max(1, round((a1 - a0) / step)); u = 0
        for i in range(n):
            a, b = a0 + (a1 - a0) * i / n, a0 + (a1 - a0) * (i + 1) / n; du = math.radians(b - a) * 82 / UM
            for q0, q1 in zip(prof, prof[1:]):
                R = lambda q, t: q[0](t) if callable(q[0]) else q[0]
                s.quad([pol(a, R(q0, a), q0[1]), pol(b, R(q0, b), q0[1]), pol(b, R(q1, b), q1[1]), pol(a, R(q1, a), q1[1])], q1[2], (u, u + du), (q1[3], q1[4]) if len(q1) > 3 else (0, 1))
            u += du
    def box(s, T, x0, x1, y0, y1, z0, z1, strip, top=None, bottom=False, sides="nsew"):
        P = lambda x, y, z: T(x, y, z); h = z1 - z0
        F = dict(s=[P(x0,y0,z0),P(x1,y0,z0),P(x1,y0,z1),P(x0,y0,z1)], n=[P(x1,y1,z0),P(x0,y1,z0),P(x0,y1,z1),P(x1,y1,z1)], w=[P(x0,y1,z0),P(x0,y0,z0),P(x0,y0,z1),P(x0,y1,z1)], e=[P(x1,y0,z0),P(x1,y1,z0),P(x1,y1,z1),P(x1,y0,z1)])
        for k in sides: s.quad(F[k], strip)
        s.quad([P(x0,y0,z1),P(x1,y0,z1),P(x1,y1,z1),P(x0,y1,z1)], top or strip)
        if bottom: s.quad([P(x0,y1,z0),P(x1,y1,z0),P(x1,y0,z0),P(x0,y0,z0)], strip)
    def loft(s, T, rings, strip, n=4, close=False):             # rings: (cx, cy, half x, half y, z) rectangles, or n-gon radius when n > 4
        def ring(q):
            if n == 4: c, d, hx, hy, z = q; return [T(c-hx,d-hy,z),T(c+hx,d-hy,z),T(c+hx,d+hy,z),T(c-hx,d+hy,z)]
            c, d, r, _, z = q; return [T(c + r * math.cos(2*math.pi*i/n), d + r * math.sin(2*math.pi*i/n), z) for i in range(n)]
        for a, b in zip(rings, rings[1:]):
            A_, B_ = ring(a), ring(b)
            for i in range(n):
                j = (i + 1) % n; w = math.dist(A_[i], A_[j]) / UM; s.quad([A_[i], A_[j], B_[j], B_[i]], strip, (-w / 2, w / 2))
        if close: s.quad(ring(rings[-1])[:4], strip)
    def rail(s, a0, a1, r, z):
        if s.lod: return
        s.arc(a0, a1, [(r, z + .95), (r, z + 1.02, "metal")], 4); s.arc(a0, a1, [(r, z + .5), (r, z + .54, "metal")], 4)
        n = int((a1 - a0) / 1.5)
        for i in range(n + 1): a = a0 + (a1 - a0) * i / n; s.quad([pol(a, r, z), pol(a + .04, r, z), pol(a + .04, r, z + 1), pol(a, r, z + 1)], "metal")
    def obj(s, name, mats):
        me = bpy.data.meshes.new(name); me.from_pydata(s.v, [], s.f); L = me.uv_layers.new(name="UVMap"); L.data.foreach_set("uv", [c for p in s.uv for c in p])
        for m in mats: me.materials.append(m)
        me.polygons.foreach_set("material_index", s.mi); me.update(); o = bpy.data.objects.new(name, me); bpy.context.collection.objects.link(o); return o

def tier(m, a0, a1, r0, z0, r1, z1, rows, strip):               # stepped rows; one texture strip covers a riser (seat backs) and a tread
    rows = (rows, max(2, rows // 2), 1)[m.lod]; f0 = r0 if callable(r0) else (lambda a: r0); f1 = r1 if callable(r1) else (lambda a: r1); pr = [(f0, z0)]
    for i in range(rows):
        z = z0 + (z1 - z0) * (i + 1) / rows
        if m.lod < 2: pr.append(((lambda a, i=i: f0(a) + (f1(a) - f0(a)) * i / rows), z, strip, .5, 1))
        pr.append(((lambda a, i=i: f0(a) + (f1(a) - f0(a)) * (i + 1) / rows), z, strip, .0, .5) if m.lod < 2 else (f1, z, strip, .3, 1))
    m.arc(a0, a1, pr)

def tower(m, az, r, h=42, base=0):
    x, y, _ = pol(az, r, 0); a = math.radians(az); c, s_ = math.cos(a), math.sin(a)        # local -y looks at the pitch
    T = lambda lx, ly, z: (x + lx * c + ly * s_, y - lx * s_ + ly * c, z)
    m.loft(T, [(0, 0, .85, 0, base), (0, 0, .7, 0, h * .5), (0, 0, .45, 0, h - 5)], "metal", (10, 6, 4)[m.lod])
    P = lambda lx, z, d: T(lx, -(z - h + 4) * -.18 - d, z)
    lo, hi = h - 5, h + 3.5; f = [P(-3.4, lo, .3), P(3.4, lo, .3), P(3.4, hi, .3), P(-3.4, hi, .3)]
    for i in range(6 if m.lod < 2 else 1):                      # six rows of lamps with sky between them
        k = 6 if m.lod < 2 else 1; z0 = lo + (hi - lo) * i / k; z1 = z0 + (hi - lo) / k * (.62 if m.lod < 2 else 1)
        q = [P(-3.4, z0, .3), P(3.4, z0, .3), P(3.4, z1, .3), P(-3.4, z1, .3)]; m.quad(q, "lamps", (0, 1), (0, .5)); m.quad([q[1], q[0], q[3], q[2]], "dark")
    if m.lod < 2:
        for lx in (-3.3, 0, 3.3): m.quad([P(lx-.08, lo, 0), P(lx+.08, lo, 0), P(lx+.08, hi, 0), P(lx-.08, hi, 0)], "metal"); m.quad([P(lx+.08, lo, 0), P(lx-.08, lo, 0), P(lx-.08, hi, 0), P(lx+.08, hi, 0)], "metal")

def spire(m, T, x, y, b, t, z0, z1, steps=5, e=2):                   # concave pagoda spire
    n = steps if m.lod == 0 else 2; return [(x, y, t + (b - t) * (1 - i / n) ** e, t + (b - t) * (1 - i / n) ** e, z0 + (z1 - z0) * i / n) for i in range(n + 1)]

def north_pavilion(m):
    a = math.radians(-3.4); ox, oy = 7.0, 86.0; T = lambda x, y, z: (ox + x * math.cos(a) - y * math.sin(a), oy + x * math.sin(a) + y * math.cos(a), z)
    L = m.lod
    m.box(T, -20.5, 20.5, -4, 8.5, -3, 7, "cream", sides="nwe"); m.box(T, -20.5, 20.5, -3.9, 8, 0, 6.6, "dark", sides="s")
    m.box(T, -22, 22, -13, 8.5, 6.6, 7.3, "cream", "concrete", True)
    if L < 2:
        for i in range(9):
            for y in (-12.4, -5): m.box(T, -20 + 5 * i - .28, -20 + 5 * i + .28, y - .28, y + .28, 0, 6.6, "cream")
        for sx in (-6.2, 6.2): m.box(T, sx - 2.4, sx + 2.4, -13.6, -13.3, .2, 7.0, "concrete")            # sight screens
        m.box(T, -2.2, 2.2, -13.0, -10, 0, 1.6, "green")
    rows = 5 if L == 0 else 2                                    # terrace seats in front of the glass
    for i in range(rows):
        y0 = -13 + 6.5 * i / rows; y1 = -13 + 6.5 * (i + 1) / rows; z = 7.3 + 2.9 * (i + 1) / rows; zp = 7.3 + 2.9 * i / rows
        for x0, x1, c in ((-21, -11, "teal"), (-11, -1.5, "yellow"), (-1.5, 1.5, "concrete"), (1.5, 11, "yellow"), (11, 21, "teal")):
            m.quad([T(x0, y0, zp), T(x1, y0, zp), T(x1, y0, z), T(x0, y0, z)], c, None, (.5, 1)); m.quad([T(x0, y0, z), T(x1, y0, z), T(x1, y1, z), T(x0, y1, z)], c, None, (0, .5))
    for sx in (-1, 1): m.quad([T(sx * 21, -13 if sx > 0 else -6.5, 7.3), T(sx * 21, -6.5 if sx > 0 else -13, 7.3), T(sx * 21, -6.5 if sx > 0 else -13, 10.2 if sx > 0 else 7.4), T(sx * 21, -13 if sx > 0 else -6.5, 7.4 if sx > 0 else 10.2)], "cream")
    m.box(T, -21, 21, -6.5, 8.5, 7.3, 11.2, "blush"); m.box(T, -20.6, 20.6, -6.2, 8.2, 11.2, 15.6, "glass")
    if L < 2:
        for i in range(8): m.box(T, -21 + 6 * i - .16, -21 + 6 * i + .16, -7.2, -6.9, 10.2, 15.6, "metal")
        m.box(T, -24.2, -21.0, -9, 0, -2, 11.6, "orange")        # orange stair on the west side
        for sx, ex in ((-24.2, -23.8), (-21.4, -21.0)):
            for k in range(6): m.box(T, sx, ex, -13.4 + .75 * k, -12.6 + .75 * k, 6.2 + .75 * k, 7.6 + .75 * k, "orange")
        m.box(T, -24.0, -21.2, -13.4, -9, 5.9, 6.4, "cream")
    m.quad([T(-23.9, 9.6, 15.6), T(23.9, 9.6, 15.6), T(23.9, -9.6, 15.6), T(-23.9, -9.6, 15.6)], "dark")
    m.loft(T, [(0, 0, 23.9, 9.6, 15.6), (0, 0, 24.1, 9.8, 16.5)], "metal")
    m.loft(T, [(0, 0, 24.1, 9.8, 16.5), (0, 0, 20.4, 7.0, 17.5), (0, 0, 17.2, 4.8, 18.9), (0, 0, 14.5, 3.0, 20.2)], "roof", close=True)
    for sx in (-11.5, 11.5):
        m.loft(T, spire(m, T, sx, 0, 5.4, 2.0, 17.6, 24.6), "roof"); m.loft(T, [(sx, 0, 2.4, 2.4, 24.5), (sx, 0, 2.4, 2.4, 25.0), (sx, 0, 1.6, 1.6, 25.0), (sx, 0, 1.6, 1.6, 25.5)], "metal", close=True)
        k = 7 if L == 0 else 3; m.loft(T, [(sx, 0, max(.03, 2.0 * math.sin(math.pi * (.14 + .86 * i / k))), 0, 27.1 - 1.75 * math.cos(math.pi * (.14 + .86 * i / k))) for i in range(k + 1)], "metal", (16, 8, 5)[L])
        m.loft(T, [(sx, 0, .5, 0, 28.7), (sx, 0, .55, 0, 29.1), (sx, 0, .03, 0, 30.2)], "metal", 6)
    m.loft(T, spire(m, T, 0, 0, 6.8, 2.7, 17.6, 26.0), "roof"); m.loft(T, [(0, 0, 2.6, 2.6, 26.0), (0, 0, 2.6, 2.6, 29.2)], "metal"); m.loft(T, [(0, 0, 3.0, 3.0, 29.1), (0, 0, 1.4, 1.4, 30.8), (0, 0, .5, .5, 32.2)], "roof", close=True)

def south_pavilion(m):
    L = m.lod; ox, oy = 2.0, -84.0; T = lambda x, y, z: (ox - x, oy - y, z)                               # local -y looks at the pitch
    for i, (c, x0, x1) in enumerate((("teal", -27, -8), ("yellow", -8, 8), ("teal", 8, 27))):
        rows = (7, 3, 1)[L]
        for k in range(rows):
            y0, y1 = -10.5 + 7 * k / rows, -10.5 + 7 * (k + 1) / rows; zp, z = 2.2 + 3.6 * k / rows, 2.2 + 3.6 * (k + 1) / rows
            m.quad([T(x0, y0, zp), T(x1, y0, zp), T(x1, y0, z), T(x0, y0, z)], c, None, (.5, 1)); m.quad([T(x0, y0, z), T(x1, y0, z), T(x1, y1, z), T(x0, y1, z)], c, None, (0, .5))
    m.box(T, -27, 27, -10.7, -10.4, -1, 2.3, "cream"); m.box(T, -27, 27, -3.5, 13, -14, 7, "blush"); m.box(T, -28, 28, -7, 13, 7, 7.6, "blush", "concrete", True)
    m.box(T, -25, 25, -1, 12.6, 7.6, 10.9, "glass"); m.box(T, -28, 28, -7, 13, 10.9, 11.6, "blush", "concrete", True)
    rows = (4, 2, 1)[L]
    for k in range(rows):
        y0, y1 = -7 + 5 * k / rows, -7 + 5 * (k + 1) / rows; zp, z = 11.6 + 1.6 * k / rows, 11.6 + 1.6 * (k + 1) / rows
        m.quad([T(-26, y0, zp), T(26, y0, zp), T(26, y0, z), T(-26, y0, z)], "yellow", None, (.5, 1)); m.quad([T(-26, y0, z), T(26, y0, z), T(26, y1, z), T(-26, y1, z)], "yellow", None, (0, .5))
    m.box(T, -26, 26, -1.5, 12.6, 11.6, 16.0, "blush"); m.box(T, -25, 25, -1.7, 0, 13.0, 15.6, "glass")
    if L < 2:
        for i in range(8):
            for z0, z1 in ((7.6, 10.9), (11.6, 16)): m.box(T, -26.5 + 53 * i / 7 - .25, -26.5 + 53 * i / 7 + .25, -6.8, -6.3, z0, z1, "blush")
    m.quad([T(-30, 14.5, 16), T(30, 14.5, 16), T(30, -9, 16), T(-30, -9, 16)], "dark"); m.loft(T, [(0, 2.75, 30, 11.75, 16), (0, 2.75, 30, 11.75, 16.5)], "cream")
    m.loft(T, [(0, 2.75, 30, 11.75, 16.5), (0, 2.75, 21, 4.5, 18.8)], "roof", close=True)
    for sx in (-9, 9): m.loft(T, spire(m, T, sx, 2.75, 4.2, 1.7, 17.6, 25.2, 4, 1.25), "roof"); m.loft(T, [(sx, 2.75, 1.8, 1.8, 25.2), (sx, 2.75, 1.8, 1.8, 25.6), (sx, 2.75, .9, .9, 26.4)], "metal", close=True)
    for z in (-6, -2.5, 1, 4.5): m.quad([T(26, 13.05, z), T(-26, 13.05, z), T(-26, 13.05, z + 1.7), T(26, 13.05, z + 1.7)], "glass")   # back windows
    if L == 0:
        for x in (-25, -20, -15, -3, 0, 3, 15, 20, 25): m.loft(T, [(x, -5, .06, .06, 16.8), (x, -5, .04, .04, 20.4)], "metal")
    for a0, a1 in ((132, 159.5), (200.5, 228)):                      # curved side wings
        rin, rout = 77.0, lambda a: min(ro(a), 93.0); mid = lambda a: (rin + rout(a)) / 2
        m.arc(a0, a1, [(RF + 1.5, -1), (RF + 1.5, 2.2, "cream")]); tier(m, a0, a1, RF + 1.7, 2.2, 82, 6.0, 7, "yellow")
        m.arc(a0, a1, [(82, 6), (82, 9, "dark")]); m.arc(a0, a1, [(rin, 9), (rin, 9.6, "blush"), (rin + .02, 10.0, "blush"), (rin + .02, 12.2, "glass"), (rin, 12.6, "blush")]); m.arc(a0, a1, [(rout, 9), (rin, 9, "dark")])
        m.arc(a0, a1, [(rout, 12.6), (rout, -12, "blush")]); m.arc(a0, a1, [(lambda a: rout(a) + 1.2, 12.6), (rin - 1.4, 12.6, "dark"), (rin - 1.4, 13.0, "cream"), (mid, 15.4, "roof"), (lambda a: rout(a) + 1.2, 13.0, "roof"), (lambda a: rout(a) + 1.2, 12.6, "cream")])
        for a, s_ in ((a0, 1), (a1, -1)):
            p = [pol(a, rin - 1.4, 13), pol(a, rout(a) + 1.2, 13), pol(a, mid(a), 15.4)]; q = [pol(a, rin, 9), pol(a, rout(a), 9), pol(a, rout(a), 12.6), pol(a, rin, 12.6)]; w = [pol(a, 82, -12), pol(a, rout(a), -12), pol(a, rout(a), 9), pol(a, 82, 9)]
            for g in (p, q, w): m.quad(g, "blush"); m.quad(g[::-1], "blush")
        if L < 2:
            n = 6
            for i in range(n + 1): a = a0 + .6 + (a1 - a0 - 1.2) * i / n; m.arc(a - .22, a + .22, [(rin + .1, 2.2), (rin + .1, 9, "blush")], 1)

def stands(m):
    m.arc(0, 360, [(RF, -.5), (RF, .9, "green"), (RF + .25, .9, "green"), (RF + .25, 0, "green")]); m.arc(0, 360, [(RF + .25, 0), (RF + 1.5, 0, "concrete")])
    two = [(282, 292, "teal", "teal"), (292, 303, "yellow", "teal"), (303, 316, "teal", "yellow"), (316, 330, "yellow", "teal"), (330, 346.5, "yellow", "yellow"), (20.5, 32, "yellow", "yellow"), (32, 43, "teal", "teal"), (43, 53, "yellow", "yellow"), (53, 62, "teal", "teal"),
           (228, 240, "sky", "blue"), (240, 252, "pink", "rose"), (252, 264, "sky", "blue"), (264, 273, "pink", "rose"), (273, 282, "sky", "blue")]
    for a0, a1, lo, up in two:
        top = lambda a: ro(a) - 1.4
        m.arc(a0, a1, [(RF + 1.5, -1), (RF + 1.5, 2.2, "cream")]); tier(m, a0, a1, RF + 1.7, 2.2, 81.0, 5.2, 8, lo)
        m.arc(a0, a1, [(81, 5.2), (81.8, 5.2, "concrete"), (81.8, 6.3, "dark"), (81.8, 7.3, "sky")]); tier(m, a0, a1, 82, 7.3, top, 10.2, 8, up)
        m.arc(a0, a1, [(top, 10.2), (ro, 10.2, "concrete")]); m.rail(a0, a1, 81.75, 7.3); m.rail(a0, a1, RF + 1.6, 2.2)
        red = a0 >= 228 and a1 <= 316                             # yellow colonnade with a red band, seen from the west gate
        m.arc(a0, a1, [(ro, 10.4), (lambda a: ro(a) + 1.0, 8.6, "roof" if red else "cream"), (ro, 8.6, "cream")])
        if m.lod == 2: m.arc(a0, a1, [(ro, 8.6), (ro, -12, "cream")])
        else:
            m.arc(a0, a1, [(ro, 8.6), (83, 4.6, "cream")]); m.arc(a0, a1, [(lambda a: ro(a) - 3.5, 7.6), (lambda a: ro(a) - 3.5, 5.4, "cream"), (lambda a: ro(a) - 3.5, 2.8, "dark"), (lambda a: ro(a) - 3.5, .6, "cream"), (lambda a: ro(a) - 3.5, -2, "dark"), (lambda a: ro(a) - 3.5, -12, "cream")])
            n = max(1, round((a1 - a0) / 3))
            for i in range(n):                                    # square columns, 4 m apart
                a = a0 + (a1 - a0) * (i + .5) / n; r = ro(a); w = .33
                p = [pol(a - w / 2, r - .7, 0), pol(a + w / 2, r - .7, 0), pol(a + w / 2, r - .05, 0), pol(a - w / 2, r - .05, 0)]; z0, z1 = -12, 8.7
                for i0, i1 in ((3, 2), (2, 1), (0, 3)): m.quad([(*p[i1][:2], z0), (*p[i0][:2], z0), (*p[i0][:2], z1), (*p[i1][:2], z1)], "cream")
        if m.lod == 0:                                            # walkways between the blocks
            for r0, z0, r1, z1 in ((RF + 1.7, 2.25, 81, 5.25), (82, 7.35, top(a0), 10.25)): m.quad([pol(a0 - .45, r0, z0 + .1), pol(a0 + .45, r0, z0 + .1), pol(a0 + .45, r1, z1 + .1), pol(a0 - .45, r1, z1 + .1)], "concrete")
    for a0, a1, c in ((62, 76, "sky"), (76, 87, "blue"), (87, 98, "rose"), (98, 110, "blue"), (110, 121, "yellow"), (121, 132, "yellow")):
        back = lambda a: ro(a) - 1; m.arc(a0, a1, [(RF + 1.5, -1), (RF + 1.5, 1.8, "cream")]); tier(m, a0, a1, RF + 1.7, 1.8, back, 6.2, 11, c); m.arc(a0, a1, [(back, 6.2), (back, 7.2, "cream"), (ro, 7.2, "cream"), (ro, -14, "cream")]); m.rail(a0, a1, RF + 1.6, 1.8)
    for a in (62, 132, 282, 346.5, 20.5, 228):                   # close the ends of the stands
        top = 10.2 if a not in (132,) else 7.2; q = [pol(a, RF + 1.5, 0), pol(a, ro(a), -12), pol(a, ro(a), top), pol(a, 82, top - 3), pol(a, RF + 1.5, 2.2)]
        for g in (q[:3] + [q[4]], [q[4], q[2], q[3]]): m.quad(g, "cream"); m.quad(g[::-1], "cream")

def scoreboard(m):
    x, y, _ = pol(58.2, 93, 0); a = math.radians(58.2); T = lambda lx, ly, z: (x + lx * math.cos(a) + ly * math.sin(a), y - lx * math.sin(a) + ly * math.cos(a), z)
    m.box(T, -6, 6, -.6, .6, 11.5, 18.5, "dark", bottom=True)
    for lx in (-5, 0, 5): m.box(T, lx - .25, lx + .25, -.3, .3, 3, 11.5, "metal")

def build(lod, mats):
    m = M(lod); stands(m); north_pavilion(m); south_pavilion(m); scoreboard(m)
    for az in (48.8, 115.9, 232, 317.4): tower(m, az, 104.6 if az != 232 else 105, 42, -14)
    n = (48, 32, 24)[lod]; i = len(m.v); m.v += [pol(360 * k / n, RF + .1, .02) for k in range(n)]; m.f.append(tuple(reversed(range(i, i + n)))); m.uv += [((v[0] - CX) / 146 + .5, (v[1] - CY) / 146 + .5) for v in m.v[i:]]; m.mi.append(1)
    # polygons keep the uv order of their own vertices, so the reversed field face needs its uv reversed as well
    m.uv[-n:] = m.uv[-n:][::-1]; return m.obj(f"HPCA_Stadium_LOD{lod}", mats)

bpy.ops.wm.read_factory_settings(use_empty=True); textures(); mats = []
for n, r in (("Stadium_Trim", .75), ("Stadium_Field", .95)):
    mt = bpy.data.materials.new(n); mt.use_nodes = True; b = mt.node_tree.nodes["Principled BSDF"]; t = mt.node_tree.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images[n]; mt.node_tree.links.new(t.outputs[0], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = r; mt.use_backface_culling = True; mats.append(mt)
obs = [build(l, mats) for l in range(3)]
for o in obs: o.data.calc_loop_triangles(); print(o.name, "triangles", len(o.data.loop_triangles), "size", [round(x, 1) for x in o.dimensions])
bpy.ops.object.select_all(action="SELECT"); bpy.ops.export_scene.fbx(filepath=FBX, use_selection=True, apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, mesh_smooth_type="FACE", add_leaf_bones=False)
if REN:
    sc = bpy.context.scene; sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 1280, 720; sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.45, .62, .85, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .7
    su = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); su.data.energy = 3; su.rotation_euler = (math.radians(50), 0, math.radians(35)); sc.collection.objects.link(su)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam; from mathutils import Vector
    obs[1].hide_render = obs[2].hide_render = True
    for n, p, t, f in (("north", (-38, -20, 8), (8, 84, 12), 32), ("south", (-70, 30, 9), (2, -80, 8), 24), ("west", (-150, -40, 0), (-60, -10, 10), 24), ("air", (-150, -190, 130), (0, 0, 0), 30), ("wing", (-20, -10, 9), (-40, -80, 10), 28), ("back", (40, -190, 20), (0, -90, 5), 30)):
        cam.location = p; cam.data.lens = f; cam.data.clip_end = 2000; cam.rotation_euler = (Vector(t) - Vector(p)).to_track_quat("-Z", "Y").to_euler(); sc.render.filepath = os.path.join(REN, n + ".png"); bpy.ops.render.render(write_still=True)
