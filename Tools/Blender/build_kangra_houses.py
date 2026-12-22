"""Original Kangra pilot houses, modelled from documented dimensions and studied photographs (Docs/HIMACHALI_ARCHITECTURE_RESEARCH.md).
They are ORIGINAL designs of a regional type, not copies of a particular house.
  blender -b -P Tools/Blender/build_kangra_houses.py -- <A|B|C> <out_dir> [--bake 2048] [--samples 24]
Writes <out>/House_<id>.fbx (LOD0-2, one material), _col.png / _nor.png, review renders, and Tools/Buildings/blend/<id>.blend."""
import bpy, sys, os, math, json, time
import numpy as np
from mathutils import Vector
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import building_kit as K
argv = sys.argv[sys.argv.index("--") + 1:]; WHICH, OUT = argv[0], os.path.abspath(argv[1]); opt = {argv[i]: argv[i + 1] for i in range(2, len(argv) - 1, 2)}
RES, SAMP = int(opt.get("--bake", 2048)), int(opt.get("--samples", 24)); os.makedirs(OUT, exist_ok=True); T0 = time.time()
PITCH = math.tan(math.radians(22.5))            # documented Kangra roof pitch
FOOT = -1.2                                     # walls and plinths run this far below ground, for sloping sites

def roof(k, x0, x1, yf, yb, eave, over=0.9, side=0.55, ridge="redtin", name=""):
    """Gable roof along X over walls yf..yb whose tops are at `eave` (wall line). Returns ridge height."""
    ym = (yf + yb) / 2; h = eave + (ym - yf) * PITCH; ef, eb = (yf - over, eave - over * PITCH), (yb + over, eave - over * PITCH); t = 0.10
    k.slope("roof_front" + name, x0 - side, x1 + side, ef, (ym, h)); k.slope("roof_back" + name, x0 - side, x1 + side, eb, (ym, h))
    k.begin("soffit" + name, res=0.45)
    for (ye, ze), s in ((ef, 1), (eb, -1)):
        q = [(x0 - side, ym, h - t), (x1 + side, ym, h - t), (x1 + side, ye, ze - t), (x0 - side, ye, ze - t)]; q = q if s > 0 else q[::-1]
        k.face(q, "wood", uv=[(p[1], p[0]) for p in q])
        q = [(x0 - side, ye, ze - t), (x1 + side, ye, ze - t), (x1 + side, ye, ze - 0.03), (x0 - side, ye, ze - 0.03)]; k.face(q if s > 0 else q[::-1], "wood")
        for x, r in ((x0 - side, 1), (x1 + side, -1)):          # verge boards
            q = [(x, ym, h - t - 0.08), (x, ye, ze - t - 0.08), (x, ye, ze + 0.02), (x, ym, h + 0.02)]; k.face(q if r * s > 0 else q[::-1], "wood", uv=[(p[1], p[2]) for p in q])
    k.begin("rafters" + name, small=True); n = round((x1 - x0 + 2 * side) / 0.85)
    for i in range(n + 1):
        x = x0 - side + 0.1 + (x1 - x0 + 2 * side - 0.2) * i / n
        for (ye, ze), s in ((ef, 1), (eb, -1)):
            yi = ye + s * (over + 0.05); zi = ze + (over + 0.05) * PITCH; r = 0.045
            q = [(x - r, ye + s * 0.06, ze - t - 0.09), (x + r, ye + s * 0.06, ze - t - 0.09), (x + r, yi, zi - t - 0.09), (x - r, yi, zi - t - 0.09)]; k.face(q[::-1] if s > 0 else q, "wood")
            for a in (-r, r): q = [(x + a, ye + s * 0.06, ze - t - 0.09), (x + a, yi, zi - t - 0.09), (x + a, yi, zi - t), (x + a, ye + s * 0.06, ze - t)]; k.face(q if (a > 0) == (s > 0) else q[::-1], "wood")
            q = [(x - r, ye + s * 0.06, ze - t - 0.09), (x + r, ye + s * 0.06, ze - t - 0.09), (x + r, ye + s * 0.06, ze - t), (x - r, ye + s * 0.06, ze - t)]; k.face(q if s > 0 else q[::-1], "wood")
    k.begin("ridge" + name); w = 0.24
    for s in (-1, 1):
        q = [(x0 - side - 0.03, ym + s * w, h - w * PITCH + 0.07), (x1 + side + 0.03, ym + s * w, h - w * PITCH + 0.07), (x1 + side + 0.03, ym, h + 0.08), (x0 - side - 0.03, ym, h + 0.08)]; k.face(q if s < 0 else q[::-1], ridge)
    return h
def gable(k, x, yf, yb, eave, mat, left):
    ym = (yf + yb) / 2; q = [(x, yb, eave), (x, yf, eave), (x, ym, eave + (ym - yf) * PITCH - 0.06)]; k.face(q if left else [q[1], q[0], q[2]], mat)

def pilot_a():
    """Two-level mud house of the Kangra lowland type: ochre earth plaster over a lime-white base, raised mud plinth seat, carved door,
    shuttered upper window. Proportions scaled from a photograph by assuming a 1.9 m door frame: APPROXIMATION."""
    k = K.Kit(7); L, D, P, E = 8.9, 4.8, 0.45, 4.75; x0, x1, y0, y1 = -L / 2, L / 2, 0.0, D; Z1 = P + 2.05
    k.begin("walls", wobble=0.035); B = [(P, "plinth"), (Z1, "white"), (9, "ochre")]
    dr, w1, w2, w3, w4 = (3.85, 5.25, P, P + 2.0), (3.45, 5.65, P + 2.55, P + 4.0), (2.2, 2.62, P + 2.45, P + 3.35), (0.8, 1.22, P + 2.55, P + 3.2), (2.0, 2.5, P + 1.45, P + 1.82)
    Pf = k.wall((x0, y0), (x1, y0), FOOT, E, B, [dr, w1, w2, w3, w4]); Pr = k.wall((x1, y0), (x1, y1), FOOT, E, B, [(1.9, 2.5, P + 2.7, P + 3.4)])
    r1, r2, r3 = (1.5, 2.3, P + 2.5, P + 3.5), (5.6, 6.4, P + 2.5, P + 3.5), (6.3, 7.25, P, P + 1.85)
    Pb = k.wall((x1, y1), (x0, y1), FOOT, E, B, [r1, r2, r3]); k.wall((x0, y1), (x0, y0), FOOT, E, B)
    gable(k, x0, y0, y1, E, "ochre", True); gable(k, x1, y0, y1, E, "ochre", False)
    k.begin("joinery"); K.door(k, Pf, dr, "greyblue", "greyblue", arch=True); K.window(k, Pf, w1, "greyblue", 0, shutters=0.5); K.window(k, Pf, w3, "greyblue", 3); K.window(k, Pf, w4, "white", 4)
    K.lattice(k, Pf, w2, "greyblue"); K.window(k, Pr, (1.9, 2.5, P + 2.7, P + 3.4), "wood", 3); K.window(k, Pb, r1, "wood", 3); K.window(k, Pb, r2, "wood", 3); K.door(k, Pb, r3, "wood", "wood")
    k.begin("plinth", wobble=0.05)                         # mud seat along the front, broken at the door
    for a, b in ((x0 - 0.35, x0 + 3.75), (x0 + 5.35, x1 + 0.3)): k.box(a, b, -0.75, 0.1, FOOT, P, "plinth", "b")
    k.box(x0 + 3.75, x0 + 5.35, -0.55, 0.1, FOOT, P - 0.2, "plinth", "b"); k.box(x0 - 0.35, x1 + 0.3, y1 - 0.1, y1 + 0.35, FOOT, 0.12, "stone", "f")
    k.begin("vents", small=True)                           # the row of round air holes beside the window
    for a, z in ((6.6, 3.55), (6.85, 3.5), (6.95, 3.35), (7.12, 3.55), (7.1, 3.3), (6.75, 3.38)): c = [Pf(a + 0.055 * math.cos(t * math.pi / 3), z + 0.055 * math.sin(t * math.pi / 3), -0.045) for t in range(6)]; k.face(c, "dark")
    roof(k, x0, x1, y0, y1, E); return k, "a_mud_house"

def pilot_b():
    """Gaddi house of the Khirku type: living floor over a store, deep verandahs on both levels, blue timber balcony, dry-slate gables,
    end stair, slate-paved angan with a low wall."""
    k = K.Kit(11); L, D, V, P = 12.0, 5.2, 2.0, 0.35; x0, x1 = -L / 2, L / 2; F = P + 2.35; E = F + 2.35 + V * PITCH; yb = D; yv = -V
    k.begin("walls", wobble=0.03); lo = [(P, "stone"), (9, "bluewash")]; up = [(9, "mudgrey")]
    d1, d2, w1, w2 = (2.6, 3.6, P, P + 1.95), (7.4, 8.4, P, P + 1.95), (0.7, 1.7, P + 0.8, P + 1.85), (9.2, 9.9, P + 0.9, P + 1.8)
    P1 = k.wall((x0, 0), (x1, 0), P, F, lo, [d1, d2, w1, w2], 0.45); u = [(1.1, 2.1, F + 0.7, F + 1.85), (3.2, 4.1, F, F + 1.9), (7.2, 8.1, F, F + 1.9), (9.3, 10.2, F + 0.7, F + 1.85)]
    P2 = k.wall((x0, 0), (x1, 0), F, E - V * PITCH + V * PITCH, up, u, 0.42)
    bw = [(2.0, 2.6, F + 0.9, F + 1.6), (6.0, 6.6, F + 0.9, F + 1.6), (9.6, 10.2, F + 0.9, F + 1.6)]
    span = D + V; top = F + 2.35                          # wall line at the verandah front carries the eave
    P3 = k.wall((x1, yb), (x0, yb), FOOT, top, [(F, "drystone"), (9, "mudgrey")], bw, 0.45)
    ym = (yv + yb) / 2; zr = top + (ym - yv) * PITCH - 0.08; zw = top + V * PITCH - 0.08
    for x, s in ((x0, 1), (x1, -1)):                      # gables: slate masonry behind, mud-plastered corner in front, verandah end below
        g = [(x, yb, FOOT), (x, 0, FOOT), (x, 0, zw), (x, ym, zr), (x, yb, top)]; k.face(g if s > 0 else g[::-1], "drystone")
        q = [(x - s * 0.03, 0.55, P), (x - s * 0.03, -0.02, P), (x - s * 0.03, -0.02, zw), (x - s * 0.03, 0.55, zw + 0.2)]; k.face(q if s > 0 else q[::-1], "mudgrey")
        k.box(min(x, x + s * 0.4), max(x, x + s * 0.4), yv, 0, FOOT, F - 0.2, "bluewash", "b")
    k.begin("plinth", wobble=0.03); k.box(x0 - 0.05, x1 + 0.05, yv - 0.25, 0, FOOT, P, "stone", "bt"); k.face([(x0 - 0.05, yv - 0.25, P), (x1 + 0.05, yv - 0.25, P), (x1 + 0.05, 0, P), (x0 - 0.05, 0, P)], "plinth")
    k.box(x0 - 0.3, x1 + 0.3, yb - 0.1, yb + 0.4, FOOT, 0.1, "stone", "f")
    k.begin("joinery"); K.door(k, P1, d1, "bluewood", "bluewood"); K.door(k, P1, d2, "bluewood", "bluewood"); K.window(k, P1, w1, "bluewood", 5); K.window(k, P1, w2, "bluewood", 4)
    K.door(k, P2, u[1], "bluewood", "bluewood"); K.door(k, P2, u[2], "bluewood", "bluewood"); K.window(k, P2, u[0], "bluewood", 5); K.window(k, P2, u[3], "bluewood", 5)
    for h in bw: K.window(k, P3, h, "wood", 3)
    k.begin("pillars", wobble=0.02)
    for x in (-2.9, 0.0, 2.9): k.box(x - 0.21, x + 0.21, yv, yv + 0.42, P, F - 0.2, "white", "td")
    k.begin("beams"); k.box(x0, x1, yv - 0.04, yv + 0.2, F - 0.2, F - 0.04, "wood"); k.face([(x0, 0, F - 0.1), (x1, 0, F - 0.1), (x1, yv, F - 0.1), (x0, yv, F - 0.1)], "wood"); k.box(x0 - 0.02, x1 + 0.02, yv - 0.3, 0, F - 0.04, F + 0.03, "wood")
    k.begin("joists", small=True)
    for i in range(13): x = x0 + 0.3 + i * (L - 0.6) / 12; k.box(x - 0.05, x + 0.05, yv - 0.42, yv - 0.04, F - 0.17, F - 0.05, "wood", "b")
    k.begin("balcony"); yp = yv - 0.12; N = 7; zt = top - 0.30
    for i in range(N + 1):
        x = x0 + 0.12 + i * (L - 0.24) / N; k.box(x - 0.065, x + 0.065, yp - 0.065, yp + 0.065, F, zt, "bluewood", "td", "z"); k.box(x - 0.17, x + 0.17, yp - 0.05, yp + 0.05, zt - 0.16, zt - 0.05, "bluewood", "t"); k.box(x - 0.09, x + 0.09, yp - 0.09, yp + 0.09, F + 0.85, F + 0.98, "bluewood")
    k.box(x0, x1, yp - 0.07, yp + 0.07, zt - 0.05, zt + 0.1, "bluewood")
    for z0, z1 in ((F + 0.78, F + 0.86), (F + 0.1, F + 0.17)):
        k.box(x0, x1, yp - 0.04, yp + 0.04, z0, z1, "bluewood")
        for x in (x0 + 0.06, x1 - 0.06): k.box(x - 0.03, x + 0.03, yp, 0, z0, z1, "bluewood", "fb")
    k.begin("balusters", small=True); n = 78
    for i in range(n): x = x0 + 0.2 + i * (L - 0.4) / (n - 1); k.box(x - 0.016, x + 0.016, yp - 0.016, yp + 0.016, F + 0.17, F + 0.78, "bluewood", "tdb")
    k.begin("stair", wobble=0.02); n = 10; tw = 0.3             # solid masonry stair against the right-hand end
    for i in range(n): zt2 = F * (i + 1) / n; k.box(x1 + 0.02, x1 + 1.05, yv - 0.2 - (n - 1 - i) * tw - tw, yv - 0.2 - (n - 1 - i) * tw, FOOT, zt2, "stone", "bd")
    k.box(x1 + 0.02, x1 + 1.05, yv - 0.2, 0.1, FOOT, F, "stone", "d")
    k.begin("angan", wobble=0.04, res=0.6); k.box(x0 - 0.5, x1 - 0.1, yv - 6.0, yv - 0.25, FOOT, 0.06, "paving", "b")
    k.begin("angan_wall", wobble=0.06); k.box(x0 - 0.95, x0 - 0.5, yv - 6.4, yv - 0.3, FOOT, 0.65, "drystone", "d"); k.box(x0 - 0.5, x1 - 3.4, yv - 6.4, yv - 5.95, FOOT, 0.6, "drystone", "d")
    roof(k, x0, x1, yv, yb, top, over=0.85, side=0.6, ridge="slate"); return k, "b_gaddi_house"

def pilot_c():
    """Modern two-storey reinforced-concrete family house: painted front, bare cement sides, slab edges, sun-shades over windows, steel balcony
    railing, stair head room, black water tank, columns left ready for another floor."""
    k = K.Kit(5); L, D, P, H = 9.6, 8.2, 0.55, 3.0; x0, x1 = -L / 2, L / 2; Z1, Z2 = P + H, P + 2 * H; S = 0.14; XP = x0 + 5.6; V = 1.7
    k.begin("walls"); f = [(P, "maroon"), (Z1 + 1.0, "cream"), (9, "cream")]; c = [(P, "cement"), (9, "cement")]
    g = [(1.0, 2.1, P, P + 2.15), (3.1, 4.7, P + 0.95, P + 2.2), (6.5, 8.4, P + 0.95, P + 2.2)]; u = [(0.9, 2.0, Z1 + S, Z1 + 2.2), (3.1, 4.7, Z1 + 0.95, Z1 + 2.2), (6.5, 8.4, Z1 + 0.95, Z1 + 2.2)]
    Pf = k.wall((x0, 0), (x1, 0), FOOT, Z2, f, g + u, 0.23); sr = [(1.3, 2.5, P + 0.95, P + 2.2), (5.2, 6.4, P + 0.95, P + 2.2), (1.3, 2.5, Z1 + 0.95, Z1 + 2.2), (5.2, 6.4, Z1 + 0.95, Z1 + 2.2)]
    Pr = k.wall((x1, 0), (x1, D), FOOT, Z2, c, sr, 0.23); br = [(1.2, 2.2, P + 0.95, P + 2.1), (4.2, 4.8, P + 1.5, P + 2.1), (6.6, 7.5, P, P + 2.1), (1.2, 2.2, Z1 + 0.95, Z1 + 2.1), (4.2, 4.8, Z1 + 1.5, Z1 + 2.1), (6.6, 7.6, Z1 + 0.95, Z1 + 2.1)]
    Pb = k.wall((x1, D), (x0, D), FOOT, Z2, c, br, 0.23); sl = [(2.2, 3.2, P + 0.95, P + 2.1), (5.0, 6.2, P + 0.95, P + 2.1), (2.2, 3.2, Z1 + 0.95, Z1 + 2.1), (5.0, 6.2, Z1 + 0.95, Z1 + 2.1)]; Pl = k.wall((x0, D), (x0, 0), FOOT, Z2, c, sl, 0.23)
    k.begin("joinery"); K.door(k, Pf, g[0], "maroon", "wood", w=0.09); K.door(k, Pf, u[0], "maroon", "wood", w=0.09); K.door(k, Pb, br[2], "steel", "steel", w=0.07)
    for w in g[1:] + u[1:]: K.window(k, Pf, w, "wood", 4, back="glass", vertical=False, grille="white"); m = (w[0] + w[1]) / 2; K.slab(k, Pf, m - 0.035, m + 0.035, w[2] + 0.05, w[3] - 0.08, 0.06, 0.16, "wood", "flr", "z")
    for Q, hs in ((Pr, sr), (Pb, [h for h in br if h is not br[2]]), (Pl, sl)):
        for w in hs: K.window(k, Q, w, "wood", 3, back="glass", vertical=False, grille="steel")
    k.begin("chajja")                                       # concrete sun-shades
    for Q, hs in ((Pf, g[2:] + u[1:]), (Pr, sr), (Pb, br), (Pl, sl)):
        for w in hs: K.slab(k, Q, w[0] - 0.2, w[1] + 0.2, w[3] + 0.1, w[3] + 0.18, -0.5, 0, "cement" if Q is not Pf else "coral")
    k.begin("slabs", res=0.7); k.box(x0 - 0.08, XP, -V, 0.0, Z1 - 0.06, Z1 + S, "coral", "b"); k.box(XP, x1 + 0.08, -0.1, 0, Z1 - 0.06, Z1 + S, "coral", "b"); o = 0.45
    k.box(x0 - o, x1 + o, -V - 0.15, D + o, Z2 - 0.02, Z2 + 0.13, "cement"); k.box(x0 - o - 0.01, x1 + o + 0.01, -V - 0.17, -V - 0.15, Z2 - 0.05, Z2 + 0.14, "coral")
    k.begin("porch"); k.box(x0 - 0.08, XP, -V, 0, FOOT, P, "maroon", "b"); n = 3
    for i in range(n): k.box(x0 + 0.8, x0 + 2.6, -V - 0.3 * (n - i), -V, FOOT, P * (i + 1) / (n + 1), "cement", "b")
    for x in (x0 + 0.12, XP - 0.17):
        k.box(x - 0.16, x + 0.16, -V + 0.03, -V + 0.35, P, Z1 - 0.06, "cream", "td"); k.box(x - 0.15, x + 0.15, -V + 0.04, -V + 0.34, Z1 + S, Z2 - 0.02, "cream", "td"); k.box(x - 0.2, x + 0.2, -V - 0.01, -V + 0.39, P, P + 0.3, "coral", "d"); k.box(x - 0.2, x + 0.2, -V - 0.01, -V + 0.39, Z1 - 0.3, Z1 - 0.06, "coral", "t")
    k.begin("railing"); zr = Z1 + S; a, b = x0 + 0.28, XP - 0.33; y = -V + 0.12
    for z in (0.95, 0.5, 0.12): k.box(a, b, y - 0.022, y + 0.022, zr + z - 0.022, zr + z + 0.022, "steel", "lr"); k.box(XP - 0.12, XP - 0.076, -V + 0.35, 0, zr + z - 0.022, zr + z + 0.022, "steel", "fb"); k.box(x0 + 0.02, x0 + 0.064, -V + 0.35, 0, zr + z - 0.022, zr + z + 0.022, "steel", "fb")
    k.begin("rails", small=True)
    for i in range(34): x = a + (b - a) * i / 33; k.box(x - 0.012, x + 0.012, y - 0.012, y + 0.012, zr, zr + 0.95, "steel", "tdb")
    for i in range(9): yy = -V + 0.4 + i * 0.155; k.box(XP - 0.11, XP - 0.086, yy, yy + 0.024, zr, zr + 0.95, "steel", "td"); k.box(x0 + 0.03, x0 + 0.054, yy, yy + 0.024, zr, zr + 0.95, "steel", "td")
    k.begin("parapet"); z0 = Z2 + 0.13; e = o - 0.02; ph = 0.75
    for q in ((x0 - e, x1 + e, -V - 0.13, -V + 0.0), (x0 - e, x1 + e, D + e - 0.12, D + e), (x0 - e, x0 - e + 0.12, -V, D + e - 0.12), (x1 + e - 0.12, x1 + e, -V, D + e - 0.12)): k.box(*q, z0, z0 + ph, "cream" if q[3] <= 0.01 else "cement", "d")
    k.begin("stairhead"); a, b, y0, y1 = x1 - 3.3, x1 - 0.4, D - 3.6, D - 0.3; dz = (0.5, 1.4, z0, z0 + 2.0)
    Ps = k.wall((a, y0), (b, y0), z0, z0 + 2.35, [(99, "cream")], [dz], 0.2); k.wall((b, y0), (b, y1), z0, z0 + 2.35, [(99, "cement")]); k.wall((b, y1), (a, y1), z0, z0 + 2.35, [(99, "cement")]); k.wall((a, y1), (a, y0), z0, z0 + 2.35, [(99, "cement")]); K.door(k, Ps, dz, "steel", "steel", w=0.06); k.box(a - 0.25, b + 0.25, y0 - 0.4, y1 + 0.25, z0 + 2.35, z0 + 2.48, "cement")
    k.begin("tank"); tx, ty, tz = x1 - 1.4, D - 1.6, z0 + 2.48; K.cylinder(k, tx, ty, tz, tz + 0.95, 0.52, "black", 16, False); K.cylinder(k, tx, ty, tz + 0.95, tz + 1.15, 0.52, "black", 16, False, 0.2); K.cylinder(k, tx, ty, tz + 1.15, tz + 1.22, 0.22, "black", 12)
    k.begin("starter_bars", small=True)                    # column steel left standing for a future floor
    for x, y in ((x0 + 0.2, 0.2), (x0 + 0.2, D - 0.2), (XP - 0.2, 0.2)):
        k.box(x - 0.14, x + 0.14, y - 0.14, y + 0.14, z0, z0 + 0.55, "cement", "d")
        for dx, dy in ((-0.09, -0.09), (0.09, -0.09), (0.09, 0.09), (-0.09, 0.09)): k.box(x + dx - 0.008, x + dx + 0.008, y + dy - 0.008, y + dy + 0.008, z0 + 0.55, z0 + 1.25, "maroon", "d")
    k.begin("pipes", small=True)
    for x, y in ((x1 + 0.07, 4.2), (x0 - 0.07, 4.3), (x0 + 3.4, D + 0.07)): K.cylinder(k, x, y, 0.1, Z2, 0.055, "pvc", 8, False)
    return k, "c_concrete_house"

# ------------------------------------------------------------------------------------------------ build, bake, LODs, renders
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; sc.world = bpy.data.worlds.new("W"); sc.render.engine = "CYCLES"; sc.cycles.samples = SAMP
prefs = bpy.context.preferences.addons["cycles"].preferences
try: prefs.compute_device_type = "METAL"; prefs.get_devices(); [setattr(d, "use", True) for d in prefs.devices]; sc.cycles.device = "GPU"
except Exception as e: print("CPU render:", e)
k, NAME = {"A": pilot_a, "B": pilot_b, "C": pilot_c}[WHICH](); hi = k.object("LOD0"); me = hi.data; tris = lambda o: sum(len(p.vertices) - 2 for p in o.data.polygons)
def select(*os_): bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in os_]; bpy.context.view_layer.objects.active = os_[0]
me.uv_layers.active = me.uv_layers["atlas"]; select(hi); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.select_all(action="SELECT")
bpy.ops.uv.pack_islands(rotate=True, rotate_method="CARDINAL", margin_method="FRACTION", margin=1.5 / RES, shape_method="AABB"); bpy.ops.object.mode_set(mode="OBJECT")
part = np.empty(len(me.polygons), dtype=np.int32); me.attributes["part"].data.foreach_get("value", part)
uvs = me.uv_layers["atlas"].data; area3 = sum(p.area for p in me.polygons)
def uva(p): c = [uvs[i].uv for i in p.loop_indices]; return abs(sum(c[i].x * c[(i + 1) % len(c)].y - c[(i + 1) % len(c)].x * c[i].y for i in range(len(c)))) / 2
used = sum(uva(p) for p in me.polygons); print(f"HOUSE {NAME}: LOD0 {tris(hi)} tris, surface {area3:.0f} m2, atlas used {used:.0%}, {RES * math.sqrt(used / area3):.0f} px/m, {time.time() - T0:.0f} s")
K.SMALL_IDS = [i for i, n in enumerate(k.parts) if n in K.SMALL]
def sun(e=3.6, az=-35, el=48): 
    l = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN")); l.data.energy = e; l.data.angle = 0.01; l.rotation_euler = (math.radians(90 - el), 0, math.radians(az)); sc.collection.objects.link(l); return l
def bake(kind, img, **kw):
    for m in me.materials:
        n = m.node_tree.nodes.get("BAKE") or m.node_tree.nodes.new("ShaderNodeTexImage"); n.name = "BAKE"; n.image = img; m.node_tree.nodes.active = n
    select(hi); bpy.ops.object.bake(type=kind, margin=6, use_clear=True, **kw)
def im(n, nc=False): i = bpy.data.images.new(n, RES, RES, alpha=False, float_buffer=False); i.colorspace_settings.name = "Non-Color" if nc else "sRGB"; return i
def px(i): a = np.empty(RES * RES * 4, dtype=np.float32); i.pixels.foreach_get(a); return a.reshape(-1, 4)
sc.world.light_settings.distance = 1.6
col, ao, nor = im("col"), im("ao", True), im("nor", True); sc.cycles.samples = 4; bake("DIFFUSE", col, pass_filter={"COLOR"}); sc.cycles.samples = SAMP * 4; bake("AO", ao); sc.cycles.samples = 4; bake("NORMAL", nor, normal_space="TANGENT")
c, a = px(col), px(ao); c[:, :3] *= (0.42 + 0.58 * np.clip(a[:, :1] * 1.1, 0, 1)); col.pixels.foreach_set(c.ravel()); col.update()
for i, s in ((col, "col"), (nor, "nor")): i.filepath_raw = os.path.join(OUT, f"House_{NAME}_{s}.png"); i.file_format = "PNG"; i.save()
print(f"BAKED {time.time() - T0:.0f} s")
# game material + LODs
gm = bpy.data.materials.new("House"); gm.use_nodes = True; T = gm.node_tree; b = T.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = 0.88
t = T.nodes.new("ShaderNodeTexImage"); t.image = col; T.links.new(t.outputs[0], b.inputs["Base Color"]); t2 = T.nodes.new("ShaderNodeTexImage"); t2.image = nor; nm = T.nodes.new("ShaderNodeNormalMap"); T.links.new(t2.outputs[0], nm.inputs["Color"]); T.links.new(nm.outputs[0], b.inputs["Normal"])
def game_copy(name, level):
    o = hi.copy(); o.data = me.copy(); o.name = o.data.name = name; sc.collection.objects.link(o); bm = K.bmesh.new(); bm.from_mesh(o.data); pl = bm.faces.layers.int["part"]; uv = bm.loops.layers.uv["atlas"]
    if level:
        small = {i for i, n in enumerate(k.parts) if n in K.SMALL}; slo = {i: k.slopes[n] for i, n in enumerate(k.parts) if n in k.slopes}
        for i, s in slo.items():                           # laid slates -> one flat slope that samples the same baked chart
            A, B = [], []; fs = [f for f in bm.faces if f[pl] == i]
            for f in fs:
                if f.normal.dot(s["n"]) > 0.9:
                    for l in f.loops:
                        r = l.vert.co - s["E"]; v = min(max(r.dot(s["d"]), 0), s["L"])
                        if s["L"] * 0.02 < v < s["L"] * 0.98: A.append((r.x * s["sg"], r.dot(s["d"]), 1)); B.append(tuple(l[uv].uv))
            M = np.linalg.lstsq(np.array(A), np.array(B), rcond=None)[0]; bmesh_del(bm, fs); q = [(s["x0"], 0), (s["x1"], 0), (s["x1"], s["L"]), (s["x0"], s["L"])]
            if s["sg"] < 0: q = [q[1], q[0], q[3], q[2]]
            f = bm.faces.new([bm.verts.new(Vector((x, 0, 0)) + s["E"] + s["d"] * v + s["n"] * 0.03) for x, v in q]); f[pl] = i
            for l, (x, v) in zip(f.loops, q): l[uv].uv = np.array([x * s["sg"], v, 1]) @ M
        bmesh_del(bm, [f for f in bm.faces if f[pl] in small])
        thin = {i for i, n in enumerate(k.parts) if n == "joinery"}; bmesh_del(bm, [f for f in bm.faces if f[pl] in thin and f.calc_area() < (0.02 if level == 1 else 0.3)])
        if level == 2: far = {i for i, n in enumerate(k.parts) if n in ("railing", "chajja", "balcony")}; bmesh_del(bm, [f for f in bm.faces if f[pl] in far and f.calc_area() < 0.35])
        if level == 2:
            gone = {i for i, n in enumerate(k.parts) if n in ("railing", "tank", "pipes", "chajja")}; bmesh_del(bm, [f for f in bm.faces if f[pl] in gone])
    K.bmesh.ops.delete(bm, geom=[e for e in bm.edges if not e.link_faces], context="EDGES"); K.bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4]); K.bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_edges], context="VERTS"); bm.to_mesh(o.data); bm.free()
    o.data.materials.clear(); o.data.materials.append(gm); [setattr(p, "material_index", 0) for p in o.data.polygons]
    if level == 2:
        select(o); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.mesh.dissolve_limited(angle_limit=math.radians(4), delimit={"UV"}); bpy.ops.mesh.quads_convert_to_tris(); bpy.ops.object.mode_set(mode="OBJECT")
    o.data.uv_layers.remove(o.data.uv_layers["tile"]); 
    for a in ("part", "var"): o.data.attributes.remove(o.data.attributes[a])
    return o
def bmesh_del(bm, fs): K.bmesh.ops.delete(bm, geom=fs, context="FACES_ONLY")
lods = [game_copy(f"House_{NAME}_LOD{i}", i) for i in range(3)]; stats = {o.name: tris(o) for o in lods}
if opt.get("--renders") == "0": print("PARTS", {n: sum(1 for x in part if x == i) for i, n in enumerate(k.parts)})
root = bpy.data.objects.new(f"House_{NAME}", None); sc.collection.objects.link(root); [setattr(o, "parent", root) for o in lods]
select(root, *lods); bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"House_{NAME}.fbx"), use_selection=True, object_types={"EMPTY", "MESH"}, axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_tspace=True, mesh_smooth_type="FACE", path_mode="STRIP")
bb = [hi.matrix_world @ Vector(c) for c in hi.bound_box]; size = [max(p[i] for p in bb) - min(p[i] for p in bb) for i in range(3)]
json.dump(dict(name=NAME, lods=stats, size=size, atlas=RES, px_per_m=RES * math.sqrt(used / area3), foot=FOOT), open(os.path.join(OUT, f"House_{NAME}.json"), "w"), indent=1); print("LODS", stats, "size", [round(s, 2) for s in size])
if opt.get("--renders") == "0": print(f"DONE {time.time() - T0:.0f} s"); sys.stdout.flush(); os._exit(0)
# review renders of the GAME model (baked), and wireframe
hi.hide_render = True; [setattr(o, "hide_render", i > 0) for i, o in enumerate(lods)]; bpy.ops.mesh.primitive_plane_add(size=120, location=(0, 0, 0.0)); g = bpy.context.object; gmat = bpy.data.materials.new("G"); gmat.use_nodes = True; gmat.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.13, 0.15, 0.07, 1); gmat.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1; g.data.materials.append(gmat)
sun(); w = sc.world; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.50, 0.66, 0.95, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.75; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(cam); sc.camera = cam; sc.cycles.use_denoising = True; sc.cycles.samples = 32; sc.render.resolution_x, sc.render.resolution_y = 960, 640
R = max(size[0], size[1] * 0.9); mid = Vector((sum(p[0] for p in bb) / 8, (min(p[1] for p in bb) + max(p[1] for p in bb)) / 2 + (1.5 if WHICH == "B" else 0), size[2] * 0.33))
def shot(n, d, h, lens=40, dist=1.75, tgt=None):
    t = tgt or mid; cam.data.lens = lens; cam.location = t + Vector((d[0], d[1], 0)).normalized() * R * dist + Vector((0, 0, h)); cam.rotation_euler = (t - cam.location).to_track_quat("-Z", "Y").to_euler(); sc.render.filepath = os.path.join(OUT, f"{NAME}_{n}.png"); bpy.ops.render.render(write_still=True)
shot("three_quarter", (0.62, -1), 2.2); shot("front", (0, -1), 0.6); shot("rear", (-0.5, 1), 2.0); shot("left", (-1, 0), 0.6); shot("right", (1, 0), 0.6); shot("top", (0.01, -0.35), R * 1.5); shot("roadside", (-0.75, -1), 0.4, 30, 1.0)
g.hide_render = True; wm = bpy.data.materials.new("Wire"); wm.use_nodes = True; wt = wm.node_tree; wf = wt.nodes.new("ShaderNodeWireframe"); wf.use_pixel_size = True; wf.inputs[0].default_value = 1.0; e = wt.nodes.new("ShaderNodeEmission"); mx = wt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"; wt.links.new(wf.outputs[0], mx.inputs[0]); mx.inputs[6].default_value = (0.75, 0.75, 0.75, 1); mx.inputs[7].default_value = (0, 0, 0, 1); wt.links.new(mx.outputs[2], e.inputs[0]); wt.links.new(e.outputs[0], wt.nodes["Material Output"].inputs[0])
sc.view_settings.view_transform = "Standard"; sc.view_settings.look = "None"
for i, o in enumerate(lods): o.hide_render = False; o.data.materials[0] = wm; [setattr(q, "hide_render", q is not o) for q in lods]; shot(f"wire_lod{i}", (0.62, -1), 2.2); o.data.materials[0] = gm
hi.hide_render = False; [setattr(o, "hide_viewport", True) for o in lods]; bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "..", "Buildings", "blend", f"{NAME}.blend"), compress=True, copy=True, relative_remap=True); print(f"DONE {time.time() - T0:.0f} s")
