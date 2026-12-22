"""
Volvo 9600 12.2 m 4x2 coach (India) - exterior master, reconstructed from measured references.
  blender -b -P Tools/Blender/build_volvo_9600.py -- <out_dir> [--views a,b] [--paint white|teal] [--save]
Frame: front -Y, door (left) side +X, ground z = 0, metres.

VERIFIED (volvobuses.com/in specification page, 2026-12-22): 12.200 x 2.600 x 3.800 m, wheelbase 6.200, tyres 295/80 R22.5.
VERIFIED on the sister 9400 B8R 12 m chassis (Volvo India BS-VI datasheet): track 2.054 / 1.837, ground clearance 0.209.
MEASURED from photos (private, production/references): every outline below. ESTIMATED: overhangs 2.645 / 3.355 (photo ratio
scaled to the official length), plan curvature of front and rear, left-side window line (mirrored from the right side).
Maker badges and lettering are NOT modelled: empties Brand_* mark their places for a separate, licensed branding set.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix
from mathutils.geometry import delaunay_2d_cdt
from mathutils.kdtree import KDTree
from bisect import bisect_right

A = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = os.path.abspath(A[0]) if A else "/tmp/v9600"; os.makedirs(OUT, exist_ok=True)
def opt(k, d=None): return A[A.index(k) + 1] if k in A else d
L, W, H, WB = 12.2, 2.6, 3.8, 6.2
YF, YR, AXF, AXR = -6.1, 6.1, -3.455, 2.745
TRACK_F, TRACK_R, WR = 2.054, 1.837, 0.522
DF, PF, DR, PR, HW = 0.42, 2.6, 0.22, 3.0, W / 2      # plan curves: corner depth and exponent, half width

bpy.ops.wm.read_factory_settings(use_empty=True)
SC = bpy.context.scene
def lerp_tab(t, x):
    if x <= t[0][0]: return t[0][1]
    for (a, b), (c, d) in zip(t, t[1:]):
        if x <= c: return b + (d - b) * (x - a) / (c - a)
    return t[-1][1]
def smooth(a, b, x): t = min(1, max(0, (x - a) / (b - a))); return t * t * (3 - 2 * t)

# ---------------------------------------------------------------- photo -> metres
def SY(px): return (AXF - (px - 1447) * 2.645 / 357) if px > 1447 else (AXR + (577 - px) * 3.355 / 453) if px < 577 else AXR - (px - 577) * WB / 870
def SZ(py): return (582 - py) / 140.3
def side_pts(p): return [(SY(a), SZ(b)) for a, b in p]
def FZ(py): z = 0.32 + (2072 - py) / 540; return z if z < 1.5 else 1.5 + (z - 1.5) * 0.876      # the photographed 15 m has a 0.2 m taller screen
def front_pts(p): return [((a - 332) / 540, FZ(b)) for a, b in p]
def door_pts(p): return [(AXF - (408 - a) / 121.7, (563 - b) / 121) for a, b in p]

# ---------------------------------------------------------------- body surface
FRONT = sorted((SZ(b), SY(a)) for a, b in [(1790, 540), (1800, 528), (1804, 505), (1803, 470), (1800, 440), (1795, 412), (1788, 385), (1778, 350), (1766, 310), (1755, 270), (1745, 230), (1735, 190), (1727, 155), (1717, 125), (1700, 100)])
REAR = [(0.3, 6.03), (0.5, 6.09), (0.75, 6.10), (0.95, 6.095), (1.9, 6.085), (2.6, 6.06), (3.2, 6.03), (3.5, 6.0)]
WIDTH = [(0.25, 1.285), (0.5, 1.30), (1.7, 1.30), (2.4, 1.288), (3.3, 1.258)]
def smooth_tab(t, x, h=0.06): return (lerp_tab(t, x - h) + 2 * lerp_tab(t, x) + lerp_tab(t, x + h)) / 4
def arc_table(D, P, n=400):
    xs, ls = [0.0], [0.0]; py = 0.0; px = 0.0
    for i in range(1, n + 1):
        x = HW * math.sin(math.pi / 2 * i / n); y = D * (1 - (1 - (x / HW) ** P) ** (1 / P))
        ls.append(ls[-1] + math.hypot(x - px, y - py)); xs.append(x); px, py = x, y
    return xs, ls
XF, LF = arc_table(DF, PF); XR, LR = arc_table(DR, PR); AF, AR = LF[-1], LR[-1]
def tab(xs, ys, x):
    i = min(max(bisect_right(xs, x) - 1, 0), len(xs) - 2); return ys[i] + (ys[i + 1] - ys[i]) * (x - xs[i]) / (xs[i + 1] - xs[i])
Y0, Y1 = YF + DF, YR - DR; Q1 = AF + (Y1 - Y0); QE = Q1 + AR; YA, YB = -4.0, 5.0
def dF(z): return smooth_tab([(1.1, 0.42), (1.4, 0.39), (1.9, 0.30), (2.4, 0.24), (2.9, 0.20), (3.4, 0.20)], z, 0.15)      # corner depth read from the side photo
WS_EDGE = [(1.45, 1.292), (1.6, 1.284), (1.9, 1.272), (2.5, 1.25), (3.1, 1.225), (3.3, 1.215)]
def yside(z): return smooth_tab(FRONT, z) + dF(z)
def yrear(z): return smooth_tab(REAR, z) - DR
def qS(y, z):
    f, r = smooth_tab(FRONT, z), smooth_tab(REAR, z)
    if y < yside(z): t = min(1, max(0, (y - f) / dF(z))); return tab(XF, LF, HW * (1 - (1 - t) ** PF) ** (1 / PF)) if z < 1.45 else max(tab(XF, LF, HW * (1 - (1 - t) ** PF) ** (1 / PF)), qF(lerp_tab(WS_EDGE, z), z) + 0.035)      # on the curved front corner
    if y > r - DR: t = min(1, max(0, (r - y) / DR)); return min(QE - tab(XR, LR, HW * (1 - (1 - t) ** PR) ** (1 / PR)), Q1 + (0.17 if z < 2.0 else 0.06))
    if y < YA: s = yside(z); return AF + (y - s) / (YA - s) * (YA - Y0)
    if y > YB: e = yrear(z); return AF + (YB - Y0) + (y - YB) / (e - YB) * (Y1 - YB)
    return AF + y - Y0
def qF(x, z): return tab(XF, LF, min(HW, x / smooth_tab(WIDTH, z) * HW))
def qR(x, z): return QE - tab(XR, LR, min(HW, x / smooth_tab(WIDTH, z) * HW))
def S(p): return [(qS(y, z), z) for y, z in p]
def F(p): return [(qF(x, z), z) for x, z in p]
def R(p): return [(qR(x, z), z) for x, z in p]
def P(q, z):
    w = smooth_tab(WIDTH, z) / HW
    if q <= AF:
        x = tab(LF, XF, max(q, 0)); y = smooth_tab(FRONT, z) + dF(z) * (1 - max(0.0, 1 - (x / HW) ** PF) ** (1 / PF)); return Vector((x * w, y, z))
    if q >= Q1:
        x = tab(LR, XR, max(0, QE - q)); return Vector((x * w, smooth_tab(REAR, z) - DR * (1 - max(0.0, 1 - (x / HW) ** PR) ** (1 / PR)), z))
    y = q - AF + Y0
    if y < YA: s = yside(z); y = s + (y - Y0) / (YA - Y0) * (YA - s)
    elif y > YB: e = yrear(z); y = YB + (y - YB) / (Y1 - YB) * (e - YB)
    return Vector((HW * w, y, z))
def N(q, z, h=0.004):
    a = P(min(q + h, QE), z) - P(max(q - h, 0), z); b = P(q, z + h) - P(q, z - h)
    n = a.cross(b); return n.normalized() if n.length else Vector((1, 0, 0))

# ---------------------------------------------------------------- materials
MAT = {}
def mat(n, c, metal=0.0, rough=0.4, coat=0.0, emit=0.0, alpha=1.0):
    m = bpy.data.materials.new(n); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    b.inputs["Coat Weight"].default_value = coat; b.inputs["Coat Roughness"].default_value = 0.03
    if emit: b.inputs["Emission Color"].default_value = (*c, 1); b.inputs["Emission Strength"].default_value = emit
    if alpha < 1: b.inputs["Alpha"].default_value = alpha; m.surface_render_method = "BLENDED"
    m.diffuse_color = (*c, 1); MAT[n] = m
mat("Paint", {"white": (0.80, 0.81, 0.82), "teal": (0.13, 0.42, 0.45), "hrtc": (0.0044, 0.0319, 0.0222)}[opt("--paint", "white")], 0.0, 0.32, 1.0)
mat("GlassBlack", (0.008, 0.010, 0.011), 0.0, 0.05, 0.6); mat("Screen", (0.035, 0.045, 0.048), 0.0, 0.03, 0.8)
mat("Gloss", (0.006, 0.006, 0.007), 0.0, 0.10, 1.0); mat("Rubber", (0.014, 0.014, 0.014), 0.0, 0.7); mat("Seam", (0.012, 0.012, 0.012), 0.0, 0.8)
mat("Plastic", (0.03, 0.03, 0.032), 0.0, 0.5); mat("Chrome", (0.85, 0.86, 0.87), 1.0, 0.09); mat("Reflector", (0.16, 0.17, 0.18), 1.0, 0.22)
mat("Lens", (0.9, 0.93, 0.95), 0.0, 0.02, 0.5, 0, 0.07); mat("DRL", (0.95, 0.97, 1.0), 0.0, 0.3, 0, 1.6); mat("Bulb", (0.95, 0.95, 0.9), 0.0, 0.1, 0.5)
mat("Red", (0.42, 0.008, 0.012), 0.0, 0.10, 1.0); mat("RedStrip", (0.5, 0.02, 0.02), 0.0, 0.35); mat("Amber", (0.85, 0.26, 0.02), 0.0, 0.15, 0.6)
mat("LampWhite", (0.82, 0.82, 0.80), 0.1, 0.12, 0.8); mat("Tyre", (0.018, 0.018, 0.019), 0.0, 0.85); mat("Rim", (0.62, 0.63, 0.65), 0.75, 0.33); mat("Hub", (0.05, 0.05, 0.055), 0.4, 0.5)
if opt("--paint") == "hrtc":      # planar projection of the livery art by position; the normal picks side, front, rear or roof
    LIV = os.path.join(os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("-P") + 1])), "livery_122"); m = MAT["Paint"]; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; new = nt.nodes.new; ln = nt.links.new
    geo = new("ShaderNodeNewGeometry"); pos = new("ShaderNodeSeparateXYZ"); ln(geo.outputs["Position"], pos.inputs[0]); nor = new("ShaderNodeSeparateXYZ"); ln(geo.outputs["Normal"], nor.inputs[0])
    def mth(op, x, y=0.0):
        n = new("ShaderNodeMath"); n.operation = op
        for i, v in enumerate((x, y)): (ln(v, n.inputs[i]) if hasattr(v, "node") else setattr(n.inputs[i], "default_value", v))
        return n.outputs[0]
    def img(f, u):
        t = new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(LIV, f)); t.extension = "EXTEND"; c = new("ShaderNodeCombineXYZ"); ln(u, c.inputs[0]); ln(mth("DIVIDE", pos.outputs[2], 4.0), c.inputs[1]); ln(c.outputs[0], t.inputs[0]); return t.outputs[0]
    def mix(f, x, y):
        n = new("ShaderNodeMix"); n.data_type = "RGBA"; ln(f, n.inputs["Factor"])
        for k, v in (("A", x), ("B", y)): (ln(v, n.inputs[k]) if hasattr(v, "node") else setattr(n.inputs[k], "default_value", v))
        return n.outputs["Result"]
    X, Y = pos.outputs[0], pos.outputs[1]; ax, ay, az = (mth("ABSOLUTE", nor.outputs[i]) for i in range(3))
    side = mix(mth("GREATER_THAN", X), img("Livery_SideR.png", mth("DIVIDE", mth("SUBTRACT", 6.1, Y), 12.2)), img("Livery_SideL.png", mth("DIVIDE", mth("ADD", Y, 6.1), 12.2)))
    end = mix(mth("GREATER_THAN", Y), img("Livery_Front.png", mth("DIVIDE", mth("ADD", X, 1.35), 2.7)), img("Livery_Rear.png", mth("DIVIDE", mth("SUBTRACT", 1.35, X), 2.7)))
    col = mix(mth("GREATER_THAN", ay, mth("MULTIPLY", ax, 1.35)), side, end); ln(mix(mth("GREATER_THAN", pos.outputs[2], 3.0), col, (0.0045, 0.0050, 0.0052, 1)), b.inputs["Base Color"])
def link(me, name):
    o = bpy.data.objects.new(name, me); SC.collection.objects.link(o); return o

# ---------------------------------------------------------------- outlines -> regions
def dens(p, step=0.05, closed=True):
    out = []; n = len(p)
    for i in range(n if closed else n - 1):
        a, b = p[i], p[(i + 1) % n]; k = max(1, int(math.dist(a, b) / step + 0.5))
        out += [(a[0] + (b[0] - a[0]) * j / k, a[1] + (b[1] - a[1]) * j / k) for j in range(k)]
    if not closed: out.append(p[-1])
    return out
def rounded(p, r, n=4):
    out = []; m = len(p)
    for i in range(m):
        a, b, c = Vector(p[i - 1]), Vector(p[i]), Vector(p[(i + 1) % m]); rr = r[i] if isinstance(r, (list, tuple)) else r
        u, v = a - b, c - b; rr = min(rr, u.length * 0.48, v.length * 0.48)
        if rr < 1e-4: out.append(tuple(b)); continue
        s, e = b + u.normalized() * rr, b + v.normalized() * rr
        for k in range(n + 1): t = k / n; out.append(tuple(s * (1 - t) ** 2 + b * 2 * t * (1 - t) + e * t * t))
    return out
def smoothed(p, n=4):
    """Catmull-Rom through open points."""
    out = []; q = [p[0]] + list(p) + [p[-1]]
    for i in range(1, len(q) - 2):
        a, b, c, d = (Vector(v) for v in q[i - 1:i + 3])
        for k in range(n): t = k / n; out.append(tuple(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)))
    return out + [tuple(p[-1])]
def rect(x0, z0, x1, z1): return [(x0, z0), (x1, z0), (x1, z1), (x0, z1)]
def circle(c, r, n=24, sx=1): return [(c[0] + r * sx * math.cos(2 * math.pi * k / n), c[1] + r * math.sin(2 * math.pi * k / n)) for k in range(n)]
def inset(p, d):
    n = len(p); ar = sum(p[i][0] * p[(i + 1) % n][1] - p[(i + 1) % n][0] * p[i][1] for i in range(n)); s = 1 if ar > 0 else -1; out = []
    for i in range(n):
        a, b, c = Vector(p[i - 1]), Vector(p[i]), Vector(p[(i + 1) % n]); u, v = (b - a), (c - b)
        if u.length < 1e-6 or v.length < 1e-6: out.append(p[i]); continue
        u.normalize(); v.normalize(); nn = Vector((-u.y - v.y, u.x + v.x)) * s
        k = max(0.35, nn.length_squared / 2); out.append(tuple(b + nn / 2 / k * d) if nn.length > 1e-6 else p[i])
    return out
def strip(p, w):
    """Thin closed ribbon round an open line (panel gaps)."""
    a, b = [], []
    for i, c in enumerate(p):
        t = Vector(p[min(i + 1, len(p) - 1)]) - Vector(p[max(i - 1, 0)]); t.normalize(); n = Vector((-t.y, t.x)) * w / 2; a.append(tuple(Vector(c) + n)); b.append(tuple(Vector(c) - n))
    return a + b[::-1]
GAP = 0.007

def features(side):
    """(name, polygon in (q, z), material, depth): later entries win. side = +1 left/door, -1 right/driver."""
    f = []; add = lambda n, p, m, d=0.0: f.append((n, p, m, d))
    seam = lambda p, conv=S, w=GAP: add("seam", strip(conv(p), w), "Seam")
    # ---- front (measured on front_half_15m.png)
    ws = front_pts([(-60, 325)]) and [(-0.05, FZ(325))] + front_pts(smoothed([(332, 325), (520, 326), (600, 328), (642, 336), (680, 356), (718, 380), (752, 395), (790, 399), (870, 400), (945, 403), (975, 410), (990, 430)], 3)) \
        + front_pts([(1003, 700), (1013, 1000), (1021, 1200), (1028, 1365)]) + front_pts(smoothed([(1026, 1378), (1012, 1391), (960, 1405), (880, 1421), (780, 1435), (660, 1442), (500, 1445), (332, 1446)], 2)) + [(-0.05, FZ(1446))]
    mask = [(-0.05, FZ(1300))] + front_pts([(332, 1300), (1024, 1340)]) + front_pts(smoothed([(1016, 1392), (1010, 1435), (995, 1480), (975, 1520), (955, 1558), (937, 1587), (910, 1608), (860, 1640), (800, 1667), (740, 1684), (650, 1694), (500, 1697), (332, 1697)], 3)) + [(-0.05, FZ(1697))]
    add("mask", F(mask), "Gloss", -0.004); add("seal", F(ws), "Rubber", 0.004); add("screen", F(inset(ws, 0.034)), "Screen", -0.002)
    add("bar", F([(-0.05, FZ(1543))] + front_pts([(332, 1543), (560, 1541), (760, 1536), (850, 1527), (888, 1514), (890, 1507), (860, 1506), (760, 1511), (560, 1517), (332, 1518)]) + [(-0.05, FZ(1518))]), "Chrome", 0.012)
    seam(front_pts(smoothed([(922, 1600), (885, 1680), (850, 1750), (822, 1830), (795, 1920), (768, 2000), (742, 2078)], 3)), F)
    add("intake_lip", F(inset([(-0.05, FZ(1905))] + front_pts(smoothed([(332, 1905), (480, 1905), (560, 1905), (600, 1912), (640, 1935), (700, 1972), (758, 2009)], 3) + smoothed([(752, 2018), (700, 2028), (640, 2036), (500, 2042), (332, 2043)], 2)) + [(-0.05, FZ(2043))], -0.012)), "Paint", 0.010)
    add("intake", F([(-0.05, FZ(1905))] + front_pts(smoothed([(332, 1905), (480, 1905), (560, 1905), (600, 1912), (640, 1935), (700, 1972), (758, 2009)], 3) + smoothed([(752, 2018), (700, 2028), (640, 2036), (500, 2042), (332, 2043)], 2)) + [(-0.05, FZ(2043))]), "Plastic", -0.045)
    lamp = front_pts(rounded([(1008, 1702), (1003, 1790), (995, 1870), (985, 1915), (900, 1944), (820, 1965), (850, 1870), (868, 1800), (888, 1752), (940, 1725)], [6, 0, 0, 10, 0, 8, 0, 0, 18, 0]))
    add("lamp", F(lamp), "Gloss", -0.030)
    add("fogpocket", F(front_pts(rounded([(868, 2025), (905, 2006), (950, 1990), (988, 1985), (1003, 2003), (1016, 2047), (930, 2054), (900, 2042)], [4, 0, 0, 14, 0, 8, 0, 0]))), "Plastic", -0.035)
    add("marker_top", F(front_pts([(866, 370), (922, 370), (922, 392), (866, 392)])), "LampWhite", 0.006)
    # ---- side (measured on side_right_12_2m.png)
    low = [(1390, 260), (1430, 266), (1470, 280), (1530, 308), (1580, 336), (1617, 356)]
    band = side_pts([(172, 122), (172, 267), (700, 264), (1200, 261)] + smoothed(low, 3))
    top = side_pts([(1640, 107), (1200, 110), (700, 116)])
    if side < 0:
        band += side_pts([(1660, 379), (1700, 398), (1728, 404), (1741, 398), (1741, 330), (1733, 240), (1722, 178)] + smoothed([(1716, 158), (1700, 134), (1675, 115), (1640, 107)], 3)) + top[1:]
    else:
        band += door_pts([(255, 330), (146, 330), (146, 215)]) + side_pts([(1722, 178)] + smoothed([(1716, 158), (1700, 134), (1675, 115), (1640, 107)], 3)) + top[1:]
    add("band", S(band), "GlassBlack", -0.003)
    for px in (640, 875, 1105, 1330, 1500): seam(side_pts([(px, 116), (px, 262)]), w=0.010)
    seam(side_pts([(172, 122), (172, 525)])); seam(side_pts([(172, 359), (700, 357), (1200, 354), (1612, 351)]), w=0.010)
    for px in (312, 458, 730, 880, 1113, 1345, 1615): seam(side_pts([(px, 355), (px, 541)]))
    for a, b in ((458, 730), (1345, 1615)): seam(side_pts([(a, 379), (b, 376)]), w=0.005)
    if side < 0:
        seam(side_pts([(295, 116), (295, 357)]), w=0.012); seam(side_pts([(410, 116), (410, 357)]), w=0.012); seam(side_pts([(295, 357), (410, 357)]), w=0.012)
        add("latch", S(side_pts(rect(302, 347, 330, 328))), "Plastic", 0.006); seam(side_pts([(1743, 400), (1743, 540)])); seam(side_pts([(1617, 447), (1743, 447)]), w=0.005)
        add("drvframe", S(side_pts(rounded([(1624, 230), (1722, 232), (1737, 395), (1700, 394), (1624, 356)], 0.0))), "Rubber", 0.004)
        add("drvglass", S(inset(side_pts([(1630, 238), (1718, 240), (1729, 330), (1632, 330)]), 0.0)), "Screen", -0.006); add("drvlow", S(side_pts([(1632, 338), (1730, 338), (1733, 388), (1702, 388), (1632, 353)])), "Screen", -0.006)
        add("visor", S(side_pts(rect(1615, 231, 1722, 186))), "Plastic", 0.035); add("latch", S(side_pts(rect(1629, 432, 1652, 419))), "Plastic", 0.006)
    else:
        add("doorframe", S(door_pts([(136, 523), (257, 523), (257, 216), (149, 216), (145, 250), (140, 300), (137, 350), (136, 420)])), "Rubber", 0.002)
        add("doorskin", S(door_pts([(147, 511), (243, 511), (243, 361), (147, 399)])), "Paint", 0.004); add("doorglass", S(door_pts([(147, 395), (243, 357), (243, 226), (151, 226), (147, 300)])), "GlassBlack", -0.004)
        add("doorview", S(door_pts([(154, 345), (234, 345), (234, 258), (158, 258)])), "Screen", -0.010); add("doorlow", S(door_pts(rounded([(153, 486), (155, 452), (163, 440), (240, 396), (240, 418), (200, 472), (180, 480)], 0.05))), "Screen", -0.004)
        add("doorhandle", S(door_pts(rect(190, 399, 212, 385))), "Plastic", 0.012); add("step", S(door_pts(rect(147, 519, 243, 512))), "Chrome", 0.006); add("visor", S(door_pts(rect(146, 222, 255, 211))), "Plastic", 0.03)
        add("doorbutton", S(door_pts(circle((275, 405), 6, 14))), "Plastic", 0.004)
    for a, b, c, d in ((188, 483, 295, 457), (188, 515, 295, 488)): add("grille", S(side_pts(rect(a, b, c, d))), "Plastic", -0.02)
    for k in range(18):
        x = 190 + k * 5.9
        for a, b in ((482, 458), (514, 489)): add("slat", S(side_pts(rect(x, a, x + 3.0, b))), "Paint", 0.0)
    add("vent", S(side_pts([(136, 292), (153, 305), (153, 190), (136, 178)])), "Plastic", -0.02)
    for k in range(4): add("ventfin", S(side_pts([(137, 205 + k * 26), (152, 213 + k * 26), (152, 224 + k * 26), (137, 216 + k * 26)])), "Gloss", 0.0)
    for x, y in ((228, 522), (373, 504), (697, 502), (985, 502), (1217, 500), (1578, 489), (1578, 499)): add("sidemark", S(side_pts(rect(x, y, x + 23, y - 6))), "Amber", 0.010)
    for x, y in ((793, 523), (984, 522), (1217, 522)): add("latch", S(side_pts(rect(x, y, x + 24, y - 14))), "Plastic", 0.004)
    # ---- rear (yt_16E5U_rear + user_ref_17)
    add("rearglass", R([(-0.05, 2.86)] + rounded([(0.0, 2.86), (0.72, 2.89), (1.02, 3.10), (1.05, 3.40), (0.0, 3.42)], [0, .12, .12, .10, 0]) + [(-0.05, 3.42)]), "GlassBlack", -0.006)
    add("lidlip", R([(-0.05, 1.20)] + rounded([(0.0, 1.20), (0.62, 1.215), (0.80, 1.34), (0.93, 1.80), (0.97, 2.03), (0.0, 2.05)], [0, .12, .1, .05, .06, 0]) + [(-0.05, 2.05)]), "Paint", 0.032)
    for z0, z1, a, b in ((1.74, 1.93, 0.68, 0.79), (1.45, 1.63, 0.59, 0.69)):
        add("slot", R([(-0.05, z0)] + rounded([(0, z0), (a, z0), (b, z1), (0, z1)], [0, .04, .05, 0]) + [(-0.05, z1)]), "Gloss", -0.03); add("slotbar", R([(-0.05, z0 + .055)] + [(0, z0 + .055), (a - .02, z0 + .065), (a, z0 + .085), (0, z0 + .085)] + [(-0.05, z0 + .085)]), "Chrome", 0.006)
    for pts in ([(1.0, 2.35), (1.0, 0.88)], [(0.0, 0.88), (1.0, 0.88)], [(0.93, 2.35), (1.0, 2.35)]): seam(pts, R)
    seam([(0.0, 1.19), (0.62, 1.205), (0.80, 1.33), (0.94, 1.80), (0.98, 2.04), (0.0, 2.06)], R, 0.010); zt = 1.88; lampo = R(smoothed([(1.10, 0.94), (1.075, 1.2), (1.07, 1.5), (1.10, 1.68), (1.17, 1.80)], 3)) + S(smoothed([(5.99, zt), (5.945, 1.68), (5.925, 1.45), (5.93, 1.15), (5.955, 0.98)], 3))
    add("taillamp", lampo, "Red", 0.012)
    c0 = qR(1.215, 1.2)
    for z in (1.09, 1.235, 1.38): add("roundlamp", circle((c0, z), 0.064, 22, 1.25), "Amber" if z == 1.38 else "LampWhite", 0.008)
    add("rearstrip", R([(-0.05, 0.795), (0.0, 0.795), (1.20, 0.795), (1.20, 0.852), (0, 0.852), (-0.05, 0.852)]), "RedStrip", 0.004)
    add("bumperlow", R([(-0.05, 0.44), (0, 0.44), (0.90, 0.44), (0.80, 0.70), (0, 0.70), (-0.05, 0.70)]), "Plastic", -0.02); add("reflect", circle((qR(1.21, .68), 0.66), 0.045, 18), "Red", 0.006)
    return f
ARCH = 0.585
BOTTOM = [(0, 0.32), (qF(0.95, .32), 0.32), (qS(-5.3, .3), 0.30), (qS(-4.6, .29), 0.285), (qS(4.72, .285), 0.285), (qS(5.75, .4), 0.40), (qR(1.1, .46), 0.45), (QE, 0.46)]
def topz(q):
    """Upper edge of the wall skin (the roof starts here)."""
    if q < AF: x = tab(LF, XF, q); return 3.375 - 0.115 * smooth(0.55, 0.90, x)
    y = q - AF + Y0
    return lerp_tab([(-5.75, 3.26), (-5.35, 3.36), (-4.9, 3.42), (-4.4, 3.43), (-3.0, 3.43), (1.0, 3.41), (6.0, 3.37), (6.3, 3.44)], y)

def cdt_patch(outline, polys, gridpts, eps=1e-5):
    verts, edges, idx = [], [], {}
    def vid(p):
        k = (round(p[0], 5), round(p[1], 5))
        if k not in idx: idx[k] = len(verts); verts.append(Vector(p))
        return idx[k]
    for p in [outline] + polys:
        ids = [vid(c) for c in p]
        for a, b in zip(ids, ids[1:] + ids[:1]):
            if a != b: edges.append((a, b))
    kd = KDTree(len(verts)); [kd.insert((v.x, v.y, 0), i) for i, v in enumerate(verts)]; kd.balance()
    for g in gridpts:
        if kd.find((g[0], g[1], 0))[2] > 0.028: verts.append(Vector(g))
    r = delaunay_2d_cdt(verts, edges, [], 0, eps); return r[0], r[2]
def inside(p, c):
    r = False; j = len(p) - 1; x, y = c
    for i in range(len(p)):
        if (p[i][1] > y) != (p[j][1] > y) and x < (p[j][0] - p[i][0]) * (y - p[i][1]) / (p[j][1] - p[i][1]) + p[i][0]: r = not r
        j = i
    return r

def clip_half(p): return [(min(max(q, 0.0), QE), z) for q, z in p]
def wall(side):
    fs = [(n, dens(clip_half(p)), m, d) for n, p, m, d in features(side)]
    arches = [dens(circle((qS(a, .5), WR + 0.005), ARCH, 40), 0.1) for a in (AXF, AXR)]; lips = [dens(circle((qS(a, .5), WR + 0.005), ARCH + 0.045, 40), 0.1) for a in (AXF, AXR)]
    n = 150; tq = [QE * k / n for k in range(n + 1)]; extra = [AF * k / 26 for k in range(27)] + [Q1 + AR * k / 18 for k in range(19)]
    tq = sorted(set(round(t, 4) for t in tq if AF < t < Q1 and (int(t / 0.2) != int((t - QE / n) / 0.2))) | set(round(t, 4) for t in extra))
    top = [(q, topz(q)) for q in tq]; outline = dens(BOTTOM, 0.12, False) + [(p[0], p[1]) for p in top[::-1]]
    gq = [AF * k / 22 for k in range(23)] + [AF + (Q1 - AF) * k / 46 for k in range(1, 46)] + [Q1 + AR * k / 16 for k in range(17)]
    gz = [0.4 + 0.12 * k for k in range(26)]
    grid = [(q, z) for q in gq for z in gz if inside(outline, (min(max(q, .001), QE - .001), z))]
    V, T = cdt_patch(outline, [f[1] for f in fs] + arches + lips, grid)
    boxes = [(min(c[0] for c in f[1]), max(c[0] for c in f[1]), min(c[1] for c in f[1]), max(c[1] for c in f[1])) for f in fs]
    bm = bmesh.new(); reg = bm.faces.layers.int.new("reg"); nl = bm.verts.layers.float_vector.new("nrm"); bv = [bm.verts.new(P(v.x, v.y)) for v in V]
    for b, v in zip(bv, V): b[nl] = N(v.x, v.y)
    for t in T:
        c = (sum(V[i].x for i in t) / 3, sum(V[i].y for i in t) / 3)
        if not inside(outline, c) or any(inside(a, c) for a in arches): continue
        k = 0
        for i, (f, b) in enumerate(zip(fs, boxes)):
            if b[0] <= c[0] <= b[1] and b[2] <= c[1] <= b[3] and inside(f[1], c): k = i + 1
        lip = k == 0 and any(inside(a, c) for a in lips)
        try: fc = bm.faces.new([bv[i] for i in t])
        except ValueError: continue
        fc[reg] = 900 if lip else k
    slots = list(MAT); me_mats = [MAT[m] for m in slots]
    # raised and recessed regions: lift the faces, wall the edges
    for r in sorted({f[reg] for f in bm.faces}):
        d, m = (0.012, "Paint") if r == 900 else (0.0, "Paint") if r == 0 else (fs[r - 1][3], fs[r - 1][2])
        faces = [f for f in bm.faces if f[reg] == r]
        for f in faces: f.material_index = slots.index(m); f.smooth = True
        if abs(d) < 1e-6: continue
        own = set(faces); bound = [e for f in faces for e in f.edges if sum(1 for g in e.link_faces if g in own) == 1 and len(e.link_faces) > 1]; vs = {v for f in faces for v in f.verts}
        nv = {}
        for v in vs: w = bm.verts.new(v.co + v[nl] * d); w[nl] = v[nl]; nv[v] = w
        for f in faces:
            g = bm.faces.new([nv[v] for v in f.verts]); g.material_index = f.material_index; g.smooth = True; g[reg] = -1
        wm = slots.index("Paint" if r == 900 or m == "Paint" else "Rubber" if m in ("Rubber", "Screen", "GlassBlack", "Seam") else m)
        for e in set(bound):
            f = next(g for g in e.link_faces if g in own); a, b = [l for l in f.loops if l.edge == e][0].vert, None
            lo = [l for l in f.loops if l.edge == e][0]; a, b = lo.vert, lo.link_loop_next.vert
            g = bm.faces.new([a, b, nv[b], nv[a]]); g.material_index = wm; g.smooth = False; g[reg] = -2
        bmesh.ops.delete(bm, geom=faces, context="FACES_ONLY")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    if side < 0:
        for v in bm.verts: v.co.x *= -1; n = v[nl].copy(); n.x *= -1; v[nl] = n
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    me = bpy.data.meshes.new("wall"); bm.to_mesh(me); walls = [f[reg] == -2 for f in bm.faces]; bm.free()
    for m in me_mats: me.materials.append(m)
    nrm = [Vector(a.vector) for a in me.attributes["nrm"].data]
    ln = [None] * len(me.loops)
    for p in me.polygons:
        for li in p.loop_indices: ln[li] = p.normal.copy() if walls[p.index] else nrm[me.loops[li].vertex_index]
    me.normals_split_custom_set(ln)
    o = link(me, "Body_L" if side > 0 else "Body_R"); o["top"] = [c for p in top for c in p]
    return o, fs, top

# ---------------------------------------------------------------- roof with the front dome
CENTRE = sorted((SY(a), SZ(b)) for a, b in [(1735, 118), (1720, 113), (1700, 100), (1680, 88), (1660, 78), (1635, 68), (1610, 61), (1580, 56), (1545, 52), (1400, 50), (1268, 50)])
def roof_z(x, y):
    sh = lerp_tab([(-6.0, 3.30), (-5.4, 3.43), (-4.9, 3.53), (-4.2, 3.575), (-1, 3.57), (2, 3.555), (5.2, 3.52), (6.1, 3.47)], y) + 0.012 * (1 - (x / 1.3) ** 2)
    c = smooth_tab(CENTRE, y, 0.08); c = sh + (c - sh) * (1 - smooth(-2.18, -2.06, y)); b = 1 - smooth(0.64, 0.98, abs(x))
    return sh + max(0, c - sh) * b
def roof(top):
    half = [P(q, z) for q, z in top]; loop = half + [Vector((-p.x, p.y, p.z)) for p in half[::-1][1:-1]]
    out = [(p.x, p.y) for p in loop]; n = len(out); rings = [inset(out, d) for d in (0.012, 0.04, 0.085, 0.15, 0.23)]
    grid = [(-1.1 + 0.11 * i, y) for i in range(21) for y in [YF + 0.3 + 0.11 * k for k in range(37)] + [-1.7 + 0.45 * k for k in range(17)] if abs(-1.1 + .11 * i) < 1.04 and y < 5.7]
    V, T = cdt_patch(out, rings, grid); bm = bmesh.new(); bv = []
    for v in V:
        best, zb, yb = 9, 3.4, 0
        for i in range(n):
            a, b = Vector(out[i]), Vector(out[(i + 1) % n]); ab = b - a; t = max(0, min(1, (v - a).dot(ab) / max(ab.length_squared, 1e-9))); d = (v - (a + ab * t)).length
            if d < best: best, zb = d, loop[i].z + (loop[(i + 1) % n].z - loop[i].z) * t
        rc = 0.23; k = math.sqrt(max(0, 1 - (1 - min(1, best / rc)) ** 2)); bv.append(bm.verts.new((v.x, v.y, zb + (max(roof_z(v.x, v.y), zb) - zb) * k)))
    for t in T:
        c = (sum(V[i].x for i in t) / 3, sum(V[i].y for i in t) / 3)
        if inside(out, c):
            f = bm.faces.new([bv[i] for i in t]); f.smooth = True
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if sum(f.normal.z for f in bm.faces) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    me = bpy.data.meshes.new("roof"); bm.to_mesh(me); bm.free(); me.materials.append(MAT["Paint"]); return link(me, "Roof")

# ---------------------------------------------------------------- parts
def boxy(name, lo, hi, m, bev=0.0, seg=3, taper=None):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts:
        c = [lo[i] + (v.co[i] + .5) * (hi[i] - lo[i]) for i in range(3)]
        if taper and v.co.z > 0: c[0] *= taper[0]; mid = (lo[1] + hi[1]) / 2; c[1] = mid + (c[1] - mid) * taper[1]
        v.co = c
    if bev: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bev, segments=seg, profile=0.5, affect="EDGES")
    for f in bm.faces: f.smooth = True
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(MAT[m]); me.set_sharp_from_angle(angle=math.radians(40)); return link(me, name)
def tube(name, path, m, n=14):
    """path: (centre, rx, ry) stations; the section is an ellipse in the plane across the path."""
    bm = bmesh.new(); rings = []
    for i, (c, a, b) in enumerate(path):
        t = Vector(path[min(i + 1, len(path) - 1)][0]) - Vector(path[max(i - 1, 0)][0]); t.normalize(); u = t.cross(Vector((0, 1, 0))); u = u.normalized() if u.length > .2 else Vector((1, 0, 0)); w = t.cross(u)
        rings.append([bm.verts.new(Vector(c) + u * a * math.cos(2 * math.pi * k / n) + w * b * math.sin(2 * math.pi * k / n)) for k in range(n)])
    for r, s in zip(rings, rings[1:]):
        for k in range(n): bm.faces.new([r[k], r[(k + 1) % n], s[(k + 1) % n], s[k]]).smooth = True
    bm.faces.new(rings[0][::-1]); bm.faces.new(rings[-1]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(MAT[m]); return link(me, name)
def catm(p, n=5): 
    out = []; q = [p[0]] + p + [p[-1]]
    for i in range(1, len(q) - 2):
        for k in range(n):
            t = k / n; out.append([0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3) for a, b, c, d in zip(*q[i - 1:i + 3])])
    return out + [p[-1]]
def mirrors():
    for s in (1, -1):
        p = catm([[1.28, -5.60, 3.02, .055, .075], [1.40, -5.78, 3.045, .06, .085], [1.49, -6.02, 3.02, .062, .085], [1.525, -6.20, 2.93, .06, .08], [1.53, -6.31, 2.78, .055, .07], [1.515, -6.36, 2.62, .05, .06]])
        tube("MirrorArm", [((s * a[0], a[1], a[2]), a[3], a[4]) for a in p], "Paint"); boxy("MirrorMount", (min(s * 1.24, s * 1.33), -5.68, 2.92), (max(s * 1.24, s * 1.33), -5.42, 3.12), "Plastic", .02)
        boxy("MirrorHead", (s * 1.505 - .115, -6.45, 2.20), (s * 1.505 + .115, -6.29, 2.62), "Gloss", .045, 4); boxy("MirrorGlass", (s * 1.505 - .095, -6.292, 2.235), (s * 1.505 + .095, -6.283, 2.585), "Chrome", .003, 1)
        x = s * 1.55; boxy("MirrorInsert", (x - .025, -6.462, 2.27), (x + .025, -6.446, 2.53), "Reflector", .006, 2)
def revolve(name, prof, mats, seg=48, x0=0, sx=1):
    bm = bmesh.new(); rings = [[bm.verts.new((x0 + sx * x, r * math.cos(2 * math.pi * k / seg), r * math.sin(2 * math.pi * k / seg))) for k in range(seg)] for x, r in prof]
    for i, (a, b) in enumerate(zip(rings, rings[1:])):
        for k in range(seg): f = bm.faces.new([a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]]); f.smooth = True; f.material_index = mats[i]
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in ("Tyre", "Rim", "Hub"): me.materials.append(MAT[m])
    me.set_sharp_from_angle(angle=math.radians(35)); return link(me, name)
def wheel(x, y, s, rear):
    obs = []; w = 0.295
    tyre = [(-w / 2 + .03, .29), (-w / 2, .36), (-w / 2 - .004, .43), (-w / 2 + .012, .49), (-w / 2 + .04, WR - .006)] + [(-w / 2 + .055 + i * .0925 / 1 + e, WR - d) for i in range(2) for e, d in ((0, 0), (.036, 0), (.040, .012), (.048, .012), (.052, 0))] + [(w / 2 - .04, WR - .006), (w / 2 - .012, .49), (w / 2 + .004, .43), (w / 2, .36), (w / 2 - .03, .29)]
    obs.append(revolve("Tyre", tyre, [0] * 30))
    if rear: obs.append(revolve("TyreInner", tyre, [0] * 30, x0=-0.335))
    face = -0.075 if rear else 0.085       # front discs dish out, rear discs sit deep behind a drum hub
    rim = [(-.10, .275), (.10, .275), (.135, .297), (.142, .292), (.125, .268), (.05 if rear else .10, .258), (face, .222), (face + (.0 if rear else .012), .135), (face + .01, .118), (face + .012, 0.0001)]
    obs.append(revolve("Rim", rim, [1] * 8 + [2]))
    hub = [(face, .115), (face + (.17 if rear else .055), .105), (face + (.185 if rear else .07), .085), (face + (.19 if rear else .075), 0.0001)]; obs.append(revolve("Hub", hub, [2, 2, 2]))
    for k in range(10):
        a = 2 * math.pi * k / 10
        for r, rad, m, d, off in ((.168, .017, "Chrome", .035, .02), (.240, .024, "Hub", .008, .012)):
            b = a + (0 if m == "Chrome" else math.pi / 10); bm = bmesh.new(); bmesh.ops.create_cone(bm, cap_ends=True, segments=6 if m == "Chrome" else 14, radius1=rad, radius2=rad * .85 if m == "Chrome" else rad, depth=d); me = bpy.data.meshes.new("nut"); bm.to_mesh(me); bm.free(); me.materials.append(MAT[m])
            o = link(me, "nut"); o.matrix_world = Matrix.Translation((face + off if m == "Chrome" else face + (.018 if not rear else .010), r * math.cos(b), r * math.sin(b))) @ Matrix.Rotation(math.pi / 2, 4, "Y"); obs.append(o)
    for o in obs: o.matrix_world = Matrix.Translation((s * x, y, WR)) @ (Matrix.Scale(-1, 4, (1, 0, 0)) if s < 0 else Matrix()) @ o.matrix_world
def on_front(px, py, off=0.0, s=1):
    x, z = front_pts([(px, py)])[0]; q = qF(abs(x), z); p = P(q, z) + N(q, z) * off; n = N(q, z)
    if x < 0: p.x *= -1; n.x *= -1
    p.x *= s; n.x *= s; return p, n
def disc_at(name, p, n, r, m, depth=.01, seg=28, dish=0.0):
    bm = bmesh.new(); rings = [(r, 0), (r * .97, depth), (r * .6, depth - dish), (0.0001, depth - dish * 1.4)]; rs = [[bm.verts.new((a * math.cos(2 * math.pi * k / seg), a * math.sin(2 * math.pi * k / seg), h)) for k in range(seg)] for a, h in rings]
    for a, b in zip(rs, rs[1:]):
        for k in range(seg): bm.faces.new([a[k], a[(k + 1) % seg], b[(k + 1) % seg], b[k]]).smooth = True
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(MAT[m]); o = link(me, name); o.matrix_world = Matrix.Translation(p) @ n.to_track_quat("Z", "Y").to_matrix().to_4x4(); return o
def front_patch(name, pts, m, off, s):
    """A flat-cut piece laid on the front surface (lamp internals and lenses)."""
    p = dens(F(front_pts(pts)), .03); V, T = cdt_patch(p, [], [(a, b) for a in [min(c[0] for c in p) + .035 * i for i in range(14)] for b in [min(c[1] for c in p) + .035 * j for j in range(16)] if inside(p, (a, b))])
    bm = bmesh.new(); bv = [bm.verts.new(P(v.x, v.y) + N(v.x, v.y) * off) for v in V]
    for t in T:
        if inside(p, (sum(V[i].x for i in t) / 3, sum(V[i].y for i in t) / 3)): bm.faces.new([bv[i] for i in t]).smooth = True
    if s < 0:
        for v in bm.verts: v.co.x *= -1
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(MAT[m]); return link(me, name)
def lamps():
    for s in (1, -1):
        front_patch("LampUpper", [(996, 1722), (992, 1808), (880, 1822), (898, 1758), (945, 1737)], "Reflector", -.024, s); front_patch("LampLower", [(991, 1818), (978, 1886), (858, 1922), (877, 1832)], "Reflector", -.024, s)
        for px, py, r in ((940, 1778, .062), (930, 1862, .070)):
            p, n = on_front(px, py, -.022, s); disc_at("Bowl", p, n, r, "Chrome", .012, dish=.03); disc_at("Bulb", p + n * .004, n, r * .42, "Bulb", .014, dish=-.006)
        front_patch("DRL_In", [(893, 1758), (874, 1808), (853, 1880), (832, 1952), (852, 1946), (872, 1884), (892, 1812), (908, 1756)], "DRL", -.016, s); front_patch("DRL_Low", [(832, 1953), (900, 1934), (978, 1910), (982, 1892), (905, 1913), (848, 1930)], "DRL", -.015, s)
        front_patch("LampLens", [(1006, 1706), (1001, 1790), (993, 1870), (983, 1913), (900, 1942), (824, 1962), (852, 1870), (870, 1800), (890, 1755), (940, 1728)], "Lens", -.002, s)
        p, n = on_front(957, 2022, -.025, s); disc_at("FogRing", p, n, .058, "Chrome", .018, dish=.012); disc_at("Fog", p + n * .006, n, .046, "LampWhite", .016, dish=-.006)
def wipers():
    # both arms pivot at the mask and park across the screen (front_half_15m.png)
    for path, blade in (([(860, 1462), (800, 1440), (700, 1395), (600, 1360)], ((135, 1356), (725, 1357))), ([(-110, 1420), (-60, 1370), (0, 1325), (58, 1287)], ((-190, 1283), (495, 1289)))):
        pts = [on_front(a, b, .05 if i else .03)[0] for i, (a, b) in enumerate(path)]; tube("WiperArm", [(p, .014, .010) for p in pts], "Plastic", 8)
        n = 16; line = [on_front(blade[0][0] + (blade[1][0] - blade[0][0]) * k / n, blade[0][1] + (blade[1][1] - blade[0][1]) * k / n, .028)[0] for k in range(n + 1)]; tube("WiperBlade", [(p, .012, .016) for p in line], "Rubber", 6)
        p, nn = on_front(*path[0], .01); disc_at("WiperPivot", p, nn, .035, "Plastic", .03)
def roof_kit():
    y0, y1 = SY(1250), SY(722); boxy("ACPod", (-.93, y0, 3.50), (.93, y1, SZ(53)), "Paint", .07, 4, (.86, .955))
    for k in range(5):
        for s in (1, -1):
            a = SY(1185 - k * 32); o = boxy("ACVent", (s * .905 - .012, a - .10, 3.655), (s * .905 + .012, a + .07, 3.715), "Plastic", .004, 1); o.rotation_euler = (0, s * -.42, 0); o.location = (s * .905 - (s * .905) * math.cos(.42) - 3.685 * math.sin(s * -.42), 0, 3.685 - 3.685 * math.cos(.42) - (s * .905) * math.sin(s * .42) + .0)
    boxy("RoofHatch", (-.42, SY(600), 3.52), (.42, SY(447), 3.615), "Plastic", .02); boxy("RoofHatchF", (-.40, SY(1240) - .9, 3.70), (.40, SY(1240) - .25, 3.80), "Paint", .02)
def under():
    for a, b, w in ((-5.5, AXF - .62, 1.2), (AXF - .62, AXF + .62, .55), (AXF + .62, AXR - .62, 1.2), (AXR - .62, AXR + .62, .5), (AXR + .62, 5.6, 1.2)): boxy("Underbody", (-w, a, .36 if a < 3 else .50), (w, b, .66), "Plastic")
    for a in (AXF, AXR):
        for s in (1, -1):
            bm = bmesh.new(); n = 24; r = ARCH + .002; x0, x1 = s * 1.297, s * .55
            v = [[bm.verts.new((x, a + r * math.cos(math.pi * (k / n * 1.24 - .12)), WR + .005 + r * math.sin(math.pi * (k / n * 1.24 - .12)))) for k in range(n + 1)] for x in (x0, x1)]
            for k in range(n): bm.faces.new([v[0][k], v[0][k + 1], v[1][k + 1], v[1][k]]).smooth = True
            bm.faces.new(v[1]); me = bpy.data.meshes.new("Well"); bm.to_mesh(me); bm.free(); me.materials.append(MAT["Rubber"]); link(me, "WheelWell")
            boxy("Mudflap", (min(s * .86, s * 1.26), a + .60, .17), (max(s * .86, s * 1.26), a + .615, .50), "Rubber")

bL, feats, top = wall(1); bR, _, _ = wall(-1); roof(top); mirrors(); lamps(); wipers(); roof_kit(); under()
for s in (1, -1): wheel(TRACK_F / 2, AXF, s, False); wheel(TRACK_R / 2 + .1675, AXR, s, True)
for n, loc in (("Brand_Front", on_front(332, 1609, .01)[0]), ("Brand_Rear", P(QE, 2.25)), ("Brand_RearModel", P(qR(.6, 1.05), 1.05)), ("Origin", Vector((0, 0, 0)))):
    e = bpy.data.objects.new(n, None); e.location = loc; e.empty_display_size = .1; SC.collection.objects.link(e)
if "--interior" in A: exec(compile(open(os.path.join(os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("-P") + 1])), "volvo_9600_interior.py")).read(), "volvo_9600_interior.py", "exec"))
bpy.context.view_layer.update()
mesh = [o for o in SC.objects if o.type == "MESH"]
def bb(obs): 
    c = [o.matrix_world @ v.co for o in obs for v in o.data.vertices]; return [round(max(p[i] for p in c) - min(p[i] for p in c), 3) for i in range(3)]
body = [o for o in mesh if not o.name.startswith(("Mirror", "Wiper"))]
print("SIZE_NO_MIRRORS (W,L,H)", bb(body), "top", round(max((o.matrix_world @ v.co).z for o in body for v in o.data.vertices), 3)); print("TRIS", sum(len(p.vertices) - 2 for o in mesh for p in o.data.polygons))
if "--save" in A: bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "volvo_9600_12m.blend"))

if "--export" in A:
    exec(compile(open(os.path.join(os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("-P") + 1])), "export_volvo_9600.py")).read(), "export_volvo_9600.py", "exec")); sys.exit(0)

# ---------------------------------------------------------------- studio
SC.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in [e.identifier for e in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE_NEXT"
SC.eevee.taa_render_samples = 32; SC.view_settings.view_transform = "AgX"; SC.view_settings.look = "AgX - High Contrast"; SC.render.film_transparent = False
w = bpy.data.worlds.new("W"); SC.world = w; w.use_nodes = True; nt = w.node_tree; bg = nt.nodes["Background"]; g = nt.nodes.new("ShaderNodeTexGradient"); g.gradient_type = "EASING"; tc = nt.nodes.new("ShaderNodeTexCoord"); mp = nt.nodes.new("ShaderNodeMapping"); mp.inputs["Rotation"].default_value = (0, math.radians(90), 0); mp.inputs["Location"].default_value = (.35, 0, 0); cr = nt.nodes.new("ShaderNodeValToRGB"); cr.color_ramp.elements[0].color = (.16, .17, .18, 1); cr.color_ramp.elements[1].color = (.95, .97, 1, 1); cr.color_ramp.elements[1].position = .6
nt.links.new(tc.outputs["Generated"], mp.inputs[0]); nt.links.new(mp.outputs[0], g.inputs[0]); nt.links.new(g.outputs[0], cr.inputs[0]); nt.links.new(cr.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = .62
fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-60, -60, 0), (60, -60, 0), (60, 60, 0), (-60, 60, 0)], [], [(0, 1, 2, 3)]); mat("Floor", (.33, .34, .35), 0, .7); fl.materials.append(MAT["Floor"]); link(fl, "Floor")
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN")); sun.data.energy = 3.4; sun.data.angle = .15; sun.rotation_euler = (math.radians(48), math.radians(12), math.radians(-35)); SC.collection.objects.link(sun)
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); SC.collection.objects.link(cam); SC.camera = cam
VIEWS = {"front34": ((8.2, -13.2, 2.3), (0.2, -1.9, 1.75), 45), "front": ((0, -22, 1.75), (0, 0, 1.85), 85), "rear34": ((-7.6, 13.0, 2.4), (-.2, 2.2, 1.75), 45), "rear": ((0, 22, 1.8), (0, 0, 1.9), 85), "face": ((2.9, -10.0, 1.7), (.35, -5.7, 1.6), 55),
         "right": ((-30, 0, 1.9), (0, 0, 1.9), "O"), "left": ((30, 0, 1.9), (0, 0, 1.9), "O"), "top": ((0, 0, 30), (0, 0, 0), "O"), "doorzoom": ((6.0, -7.5, 1.7), (1.3, -4.6, 1.6), 75), "lamp": ((2.2, -8.2, 1.15), (.95, -5.9, .85), 80),
         "cockpit": ((-.68, -4.74, 2.08), (-.60, -5.60, 1.52), 17), "cockpit_ref": ((-.55, -4.72, 2.24), (-.50, -5.42, 1.42), 24), "cockpit_side": ((.10, -4.28, 2.42), (-.78, -5.12, 1.40), 21), "saloon": ((0, -3.9, 2.42), (0, 3, 2.1), 20), "saloon_rear": ((0, 4.6, 2.5), (0, -3, 1.95), 20)}
if "--interior" in A:      # from inside, the outer skin is seen from behind: cull it, as the game does
    for n in ("Paint", "GlassBlack", "Screen", "Gloss", "Rubber", "Seam"): MAT[n].use_backface_culling = True
for v in opt("--views", "front34,front,rear34,right,face,rear").split(","):
    loc, at, lens = VIEWS[v]; cam.location = loc; cam.data.clip_start = .03 if v.startswith(("cockpit", "saloon")) else .1; d = Vector(at) - Vector(loc); cam.rotation_euler = d.to_track_quat("-Z", "Y").to_euler() if v != "top" else (0, 0, math.radians(90))
    if lens == "O": cam.data.type = "ORTHO"; cam.data.ortho_scale = 13.6
    else: cam.data.type = "PERSP"; cam.data.lens = lens
    SC.render.resolution_x, SC.render.resolution_y = 1500, 620 if lens == "O" else 900; SC.render.filepath = os.path.join(OUT, v + ".png"); bpy.ops.render.render(write_still=True)
