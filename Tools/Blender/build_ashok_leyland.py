"""
HRTC ordinary bus on an Ashok Leyland short-wheelbase front-engine chassis - exterior master from photographs.
  blender -b -P Tools/Blender/build_ashok_leyland.py -- <out_dir> [--views a,b] [--save]
Frame: front -Y, door (left) side +X, ground z = 0, metres.

REFERENCES (private, production/references/vehicles/ashok_leyland/hrtc): HRTC_at_Shimla (HP72 0173: whole front, door side), ISBT_Shimla_1 (HP72 1274: front),
Pathankot_Bus (HP38A 3712: door side and rear of a sister HRTC body; its chassis maker is NOT visible).
MEASURED from HRTC_at_Shimla (camera solved on the body, width 2.50 m sets the scale, about +-5 %): every part of the front, front overhang 1.30 m, wheelbase 4.1-4.4 m.
ESTIMATED: chassis variant (4,200 mm is listed for a Leyland Cheetah), rear overhang, whole driver's side, rear, roof carrier, door positions to +-0.2 m.
Maker name and badge are NOT modelled: plain parts and Brand_* empties mark their places.
"""
import ast, bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix
from mathutils.geometry import delaunay_2d_cdt
from mathutils.kdtree import KDTree
from bisect import bisect_right
A = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; OUT = os.path.abspath(A[0]) if A else "/tmp/al"; os.makedirs(OUT, exist_ok=True)
HERE = os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("-P") + 1]))
def opt(k, d=None): return A[A.index(k) + 1] if k in A else d
WB, WR, ARCH = 4.20, 0.51, 0.60; YF, YR = -3.90, 3.95; AXF = YF + 1.30; AXR = AXF + WB; TRACK_F, TRACK_R = 1.95, 1.82
W = 2.5; HW = W / 2; DF, PF, DR, PR = 0.15, 2.2, 0.17, 2.6
bpy.ops.wm.read_factory_settings(use_empty=True); SC = bpy.context.scene
def borrow(path, want):      # function definitions only
    t = ast.parse(open(os.path.join(HERE, path)).read()); t.body = [n for n in t.body if isinstance(n, ast.FunctionDef) and n.name in want]; assert {n.name for n in t.body} == want, want - {n.name for n in t.body}
    exec(compile(t, path + " (functions)", "exec"), globals())
borrow("build_volvo_9600.py", {"lerp_tab", "smooth", "smooth_tab", "arc_table", "tab", "yside", "yrear", "qF", "qR", "S", "F", "R", "P", "N", "mat", "link", "dens", "rounded", "smoothed", "rect", "circle", "inset", "strip", "cdt_patch", "inside", "clip_half", "wall", "roof", "boxy", "tube", "catm", "revolve", "wheel", "disc_at"})
borrow("build_tata_1613.py", {"dF", "qS", "rod", "on", "text", "bb"})
round_circle = circle; ARCH_SHAPE = ((-.66, -.7), (-.62, .10), (-.33, .615), (.33, .615), (.62, .10), (.66, -.7))      # HRTC arches have cut corners, not a round lip
def circle(c, r, n=24): return round_circle(c, r, n) if n != 40 else [(c[0] + a * r / ARCH, c[1] + b * r / ARCH) for a, b in ARCH_SHAPE]

FRONT = [(0.3, YF + .02), (0.7, YF), (1.72, YF), (1.9, YF + .015), (2.3, YF + .065), (2.7, YF + .13), (2.85, YF + .165), (3.05, YF + .26)]
REAR = [(0.3, YR), (1.8, YR), (2.5, YR - .03), (2.8, YR - .07), (3.05, YR - .16)]; WIDTH = [(0.3, 1.25), (1.72, 1.25), (2.3, 1.232), (2.8, 1.195), (3.05, 1.19)]
XF, LF = arc_table(DF, PF); XR, LR = arc_table(DR, PR); AF, AR = LF[-1], LR[-1]; Y0, Y1 = YF + DF, YR - DR; Q1 = AF + (Y1 - Y0); QE = Q1 + AR; YA, YB = Y0 + .4, Y1 - .4
MAT = {}
for n, c, me, r, k in (("Paint", (.78, .79, .77), 0, .40, .45), ("Green", (.045, .30, .10), 0, .42, .4), ("GreenLight", (.022, .24, .065), 0, .5, .15), ("Rail", (.50, .49, .43), .2, .5, .2), ("GlassBlack", (.040, .050, .054), 0, .04, .8), ("Screen", (.045, .058, .06), 0, .03, .8), ("Gloss", (.008, .008, .009), 0, .2, .6), ("Rubber", (.014, .014, .014), 0, .7, 0), ("Seam", (.02, .02, .02), 0, .8, 0),
                       ("Plastic", (.03, .03, .032), 0, .55, 0), ("Chrome", (.85, .86, .87), 1, .12, 0), ("Bulb", (.95, .95, .9), 0, .1, .5), ("LampGlass", (.30, .33, .35), .85, .07, 1), ("LampBowl", (.10, .11, .12), .9, .18, 0), ("LampWhite", (.82, .82, .80), .1, .12, .8), ("FogGlass", (.70, .50, .03), .3, .12, 1), ("Red", (.45, .012, .012), 0, .18, .8), ("GreenRefl", (.01, .22, .12), 0, .18, .8), ("Maroon", (.22, .025, .018), 0, .55, 0),
                       ("Amber", (.75, .20, .015), 0, .2, .6), ("Yellow", (.80, .36, .004), 0, .5, .1), ("Frame", (.014, .020, .017), 0, .5, .1), ("Tyre", (.02, .02, .02), 0, .88, 0), ("Rim", (.42, .42, .40), .2, .55, 0), ("Hub", (.10, .10, .10), .3, .6, 0), ("Text", (.02, .20, .08), 0, .5, 0), ("Board", (.36, .55, .48), 0, .5, 0), ("Tin", (.45, .46, .47), .6, .45, 0)): mat(n, c, me, r, k)
SILL, WAIST = .42, 1.76; D = lambda d: YF + d      # distance behind the front face
half = lambda p: [(-.05, p[0][1])] + p + [(-.05, p[-1][1])]
HOUSE = [(.80, 1.165), (1.145, 1.165), (1.145, .885), (.69, .895)]
def features(side):
    f = []; add = lambda n, p, m, d=0.0: f.append((n, p, m, d)); seam = lambda p, conv=S, w=.007: add("seam", strip(conv(p), w), "Seam")
    # thin green line and green skirt band
    add("line", [(qS(D(.16), 1.2), 1.185), (QE + .05, 1.185), (QE + .05, 1.235), (qS(D(.16), 1.2), 1.235)], "Green"); add("skirt", [(qS(AXF + .7, .5), .30), (QE + .05, .30), (QE + .05, .66), (qS(AXF + .7, .5), .66)], "Green")
    # ---- front
    ws = half(rounded([(0, 1.775), (1.205, 1.775), (1.13, 2.69), (0, 2.69)], [0, .12, .20, 0], 7)); add("seal", F(ws), "Rubber", .012); add("screen", F(inset(ws, .030)), "Screen", .002); add("divider", F([(-.05, 1.79), (.028, 1.79), (.028, 2.675), (-.05, 2.675)]), "Paint", .016)
    gr = half([(0, .885), (.565, .885), (.553, 1.455), (0, 1.455)]); add("grille", F(gr), "GreenLight", .014)
    for z in (1.39,): seam([(0, z), (.545, z)], F, .006)
    for z in (1.310, 1.222, 1.135, 1.050, .960): add("groove", F(rect(.03, z - .026, .515, z + .020)), "Green", .004); add("slot", F(rect(.075, z - .011, .43, z + .011)), "Gloss", -.018)
    for z in (1.18, 1.005): add("chev", F(strip([(.02, z), (.53, z)], .004)), "Seam")
    add("house", F(rounded(HOUSE, .015, 2)), "Paint", -.035); add("ind", F(rect(1.0, .905, 1.115, 1.15)), "Amber", .004)
    seam([(0, .775), (1.24, .775)], F, .014); add("apron", F([(-.05, .785), (1.16, .785), (1.16, .855), (-.05, .855)]), "Paint", .010)
    add("nameplate", F(half([(0, 1.56), (.435, 1.56), (.435, 1.632), (0, 1.632)])), "Plastic", .010); add("refl", F(round_circle((.51, 1.58), .024, 14)), "GreenRefl" if side > 0 else "Red", .012)
    add("bumper", F([(-.05, .475), (0, .475)]) + S([(D(.30), .475), (D(.30), .735)]) + F([(0, .735), (-.05, .735)]), "GreenLight", .075); add("bumperY", F(half([(0, .475), (.44, .475), (.44, .735), (0, .735)])), "Yellow", .077); add("towhole", F(half([(0, .575), (.165, .575), (.205, .695), (0, .695)])), "Gloss", .012)
    # ---- sides
    add("rail", S([(D(.17), 1.695), (YR - .20, 1.695), (YR - .20, 1.745), (D(.17), 1.745)]), "Rail", .016); add("glazing", S([(D(.19), WAIST), (YR - .24, WAIST), (YR - .24, 2.725), (D(.235), 2.725)]), "Frame", .003)
    def pane(a, b, z0=1.79, zm=2.32, z1=2.70):
        c = (a + b) / 2; add("pane", S(rect(a, zm + .02, b, z1)), "GlassBlack", -.006); [add("pane", S(q), "GlassBlack", d) for q, d in ((rect(a, z0, c - .008, zm - .02), -.010), (rect(c + .008, z0, b, zm - .02), -.004))]
    def door(a, b):
        seam([(a, SILL + .03), (a, 2.70), (b, 2.70), (b, SILL + .03)], S, .016); add("doorpane", S(rounded(rect(a + .08, 1.80, b - .08, 2.56), .03, 2)), "GlassBlack", -.006); add("grab", S(rounded(rect(a - .075, 1.27, a - .035, 1.70), .02, 3)), "Tin", .035)
    if side > 0:
        fd, rd = (D(2.90), D(3.60)), (AXR + .74, AXR + 1.46); [pane(a, b) for a, b in ((D(.30), D(1.53)), (D(1.60), D(2.80)))]; door(*fd); door(*rd); n = 3; a0, b0 = fd[1] + .07, rd[0] - .07; st = (b0 - a0) / n; [pane(a0 + st * k + .03, a0 + st * (k + 1) - .03) for k in range(n)]; pane(rd[1] + .08, YR - .30)
        for y in (fd[1] + .06, AXR - .82): seam([(y, .44), (y, 1.68)], S)
        add("hatch", S(rect(fd[1] + .10, .74, fd[1] + .50, 1.12)), "Paint", .006)
    else:
        a, b = D(.24), D(.72 + .18); add("ddoor", strip(S([(a, .80), (a, 2.70), (b, 2.70), (b, 1.10), (b - .22, .80), (a, .80)]), .014), "Seam"); add("dpane", S(rounded([(a + .06, 1.79), (b - .06, 1.79), (b - .06, 2.62), (a + .09, 2.62)], .03, 2)), "GlassBlack", -.006); add("dhandle", S(rect(b - .16, 1.50, b - .06, 1.53)), "Chrome", .02)
        n = 6; a0, b0 = b + .06, YR - .27; st = (b0 - a0) / n; [pane(a0 + st * k + .03, a0 + st * (k + 1) - .03) for k in range(n)]
        for y in (AXF + .82, AXF + 1.75, AXR - .82, AXR + .85): seam([(y, .44), (y, 1.68)], S)
    # ---- rear (sister body HP38A 3712)
    add("rearframe", R(half(rounded([(0, 1.80), (1.05, 1.80), (1.02, 2.66), (0, 2.66)], [0, .05, .10, 0], 4))), "Rubber", .006); add("rearpane", R(half(rounded([(0, 1.835), (1.015, 1.835), (.985, 2.625), (0, 2.625)], [0, .04, .08, 0], 4))), "GlassBlack", .0)
    add("rbead", R(half([(0, 1.245), (1.24, 1.245), (1.24, 1.262), (0, 1.262)])), "Paint", .010); add("tail", R(rect(.93, .98, 1.05, 1.11)), "Red", .020); add("tailamber", R(rect(.80, .98, .92, 1.11)), "Amber", .020); add("tailw", R(rect(.70, .98, .79, 1.11)), "LampWhite", .018); add("rrefl", R(round_circle((1.0, 1.40), .042, 18)), "Red", .012); seam([(.55, .74), (.55, 1.18)], R)
    add("rbumper", R([(-.05, .42), (0, .42)]) + S([(YR - .28, .42), (YR - .28, .70)][::1]) + R([(0, .70), (-.05, .70)]), "Maroon", .08)
    return f
BOTTOM = [(0, .46), (qS(D(.25), .46), .46), (qS(AXF - .7, .46), .46), (qS(AXF + .7, SILL), SILL), (qS(AXR + .7, SILL), SILL), (qS(YR - .5, .42), .42), (QE, .42)]
def topz(q):
    x = tab(LF, XF, q) if q <= AF else tab(LR, XR, QE - q) if q >= Q1 else HW
    return 2.80 + (.20 if q <= AF else .12) * (1 - (x / HW) ** 2)
def roof_z(x, y): return 3.045 - .15 * (x / 1.2) ** 2 - .05 * smooth(2.9, 3.7, y)
wall(1); wall(-1); half_top = [(q, topz(q)) for q in sorted({round(v, 4) for v in [AF * k / 26 for k in range(27)] + [AF + (Q1 - AF) * k / 40 for k in range(41)] + [Q1 + AR * k / 18 for k in range(19)]})]
rf = roof(half_top); b_ = bmesh.new(); b_.from_mesh(rf.data); bmesh.ops.delete(b_, geom=[v for v in b_.verts if not v.link_faces], context="VERTS"); b_.to_mesh(rf.data); b_.free()

def decal(name, png, x0, x1, z0, z1, off):      # picture laid on the front surface (Hindi lettering is shaped outside Blender)
    im = bpy.data.images.load(os.path.join(HERE, "livery_al", png), check_existing=True); im.pack(); m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; t = nt.nodes.new("ShaderNodeTexImage"); t.image = im; b = nt.nodes["Principled BSDF"]; nt.links.new(t.outputs["Color"], b.inputs["Base Color"]); b.inputs["Roughness"].default_value = .12; MAT[name] = m
    bm = bmesh.new(); uv = bm.loops.layers.uv.new("UVMap"); nx, nz = 40, 8; lim = lambda z: 1.125 - .115 * max(0, (z - 2.53) / .125) ** 2      # follows the rounded corner of the screen
    def at(i, j): z = z0 + (z1 - z0) * j / nz; x = max(-lim(z), min(lim(z), x0 + (x1 - x0) * i / nx)); return on(qF(abs(x), z), z, off, 1 if x >= 0 else -1)[0]
    g = [[bm.verts.new(at(i, j)) for i in range(nx + 1)] for j in range(nz + 1)]
    for j in range(nz):
        for i in range(nx):
            if len({tuple(round(k, 5) for k in w.co) for w in (g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i])}) < 3: continue
            fc = bm.faces.new([g[j][i], g[j][i + 1], g[j + 1][i + 1], g[j + 1][i]]); fc.smooth = True
            for l, (u, v) in zip(fc.loops, ((i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1))): l[uv].uv = (u / nx, v / nz)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m); return link(me, name)
decal("SunStripL", "strip_left.png", -1.125, -.035, 2.485, 2.655, .006); decal("SunStripR", "strip_right.png", .035, 1.125, 2.485, 2.655, .006)

q9 = math.pi / 2
for s in (1, -1):
    p, n = on(qF(.855, 1.025), 1.025, -.030, s); disc_at("LampShade", p, n, .118, "Seam", .012); disc_at("LampRing", p, n, .108, "Chrome", .034, dish=.03); disc_at("LampBowl", p + n * .012, n, .094, "LampBowl", .012, dish=.02); disc_at("LampGlass", p + n * .014, n, .072, "LampGlass", .016, dish=-.012); disc_at("Bulb", p + n * .032, n, .022, "Bulb", .006, dish=-.003); [boxy("LensRib", (s * .855 + k - .002, YF - .012, 1.025 - .055), (s * .855 + k + .002, YF - .006, 1.025 + .055), "LampBowl") for k in (-.045, -.022, .022, .045)]
    boxy("GrabFront", (s * .62 - .065, YF - .035, 1.648), (s * .62 + .065, YF - .022, 1.664), "Tin", .005, 2); [boxy("GrabFoot", (s * .62 + k - .008, YF - .03, 1.648), (s * .62 + k + .008, YF + .005, 1.664), "Tin") for k in (-.055, .055)]
    X = s * 1.42; rod("MirrorArm", [(s * 1.20, YF + .12, 2.60), (s * 1.32, YF + .02, 2.60), (X, YF - .02, 2.50), (X, YF - .02, 1.98), (X, YF - .01, 1.84), (s * 1.24, YF + .12, 1.80)], .011, "Gloss", 8); boxy("MirrorHead", (X - .085, YF - .055, 2.05), (X + .085, YF - .005, 2.40), "Plastic", .02, 3); boxy("MirrorGlass", (X - .072, YF - .006, 2.07), (X + .072, YF - .001, 2.38), "Chrome", .002, 1)
    rod("Gutter", [(s * (smooth_tab(WIDTH, 2.76) + .014), y, 2.765) for y in (YF + .34, 0, YR - .26)], .015, "Rail", 6)
    # wipers hang from above the screen (both photographs)
    a = on(qF(.52, 2.725), 2.725, .02, s)[0]; e = on(qF(.20 if s < 0 else .16, 2.18), 2.18, .035, s)[0]; m_ = a.lerp(e, .5) + Vector((0, -.02, 0)); rod("WiperArm", [a, m_, e], .009, "Plastic", 6); d = (e - a).normalized() * .26; rod("WiperBlade", [e - d + Vector((0, .008, 0)), e + Vector((0, .008, 0)), e + d * .9 + Vector((0, .0, 0))], .009, "Rubber", 6); p, n = on(qF(.52, 2.735), 2.735, .006, s); disc_at("WiperPivot", p, n, .028, "Plastic", .03)
p, n = on(qF(.70, .935), .935, .02, -1); disc_at("FogBowl", p, n, .068, "Yellow", .04, dish=-.005); disc_at("FogGlass", p + n * .035, n, .058, "FogGlass", .015, dish=-.01); rod("FogStem", [p + Vector((0, .0, -.05)), p + Vector((0, .01, -.13))], .010, "Hub", 6)
p, n = on(0, 1.13, .016); disc_at("BadgeBlank", p, n, .085, "Chrome", .012, dish=.004)
boxy("DestBox", (-.42, YF + .115, 2.735), (.42, YF + .36, 2.95), "Tin", .01, 2); boxy("DestFace", (-.395, YF + .108, 2.757), (.395, YF + .116, 2.928), "Board", .002, 1); BOLD = "/System/Library/Fonts/Supplemental/Arial Bold.ttf"; BOLD = BOLD if os.path.exists(BOLD) else None; text("H. R. T. C.", (0, YF + .104, 2.842), (q9, 0, 0), .135, "Text", 0, BOLD)
boxy("PlateF", (-.845, YF - .098, .487), (-.515, YF - .08, .735), "Yellow", .004, 1); [text(t, (-.68, YF - .101, z), (q9, 0, 0), .105, "Gloss") for z, t in ((.668, "HP 72"), (.556, "4318"))]
boxy("PlateR", (-.72, YR + .004, .95), (-.42, YR + .016, 1.18), "Yellow", .004, 1); [text(t, (-.57, YR + .019, z), (q9, 0, math.pi), .095, "Gloss") for z, t in ((1.118, "HP 72"), (1.012, "4318"))]
SANS = "/System/Library/Fonts/Supplemental/Arial Narrow.ttf"; SANS = SANS if os.path.exists(SANS) else None
text("Himachal Road Transport Corporation", (-1.2525, AXF + 2.15, 1.45), (q9, 0, -q9), .26, "Text", 0, SANS); text("Himachal Road Transport", (1.2525, (D(3.60) + AXR + .74) / 2, 1.45), (q9, 0, q9), .20, "Text", 0, SANS)
# roof carrier: solid slotted boards in front, pipes behind (sister bodies)
c0, c1, cx, cz = D(1.75), YR - .30, .98, 3.27
for s in (1, -1):
    cm = c0 + (c1 - c0) * .58; bm = bmesh.new(); n = 4; L = (cm - c0) / n; ys = [c0]
    for k in range(n): ys += [c0 + L * (k + .22), c0 + L * (k + .78)]
    ys.append(cm); zs = (3.03, 3.105, 3.165, 3.25); v = {(i, j): bm.verts.new((s * cx, y, z)) for i, y in enumerate(ys) for j, z in enumerate(zs)}
    for i in range(len(ys) - 1):
        for j in range(3):
            if not (j == 1 and i % 2 == 1): bm.faces.new([v[i, j], v[i + 1, j], v[i + 1, j + 1], v[i, j + 1]])
    r = bmesh.ops.solidify(bm, geom=bm.faces[:], thickness=.012); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new("CarrierBoard"); bm.to_mesh(me); bm.free(); me.materials.append(MAT["Paint"]); link(me, "CarrierBoard")
    rod("CarrierRail", [(s * cx, c0, cz), (s * cx, c1, cz)], .014); rod("CarrierRail", [(s * cx, cm, 3.06), (s * cx, c1, 3.06)], .014)
    for k in range(8): y = c0 + (c1 - c0) * k / 7; rod("CarrierPost", [(s * cx, y, 2.90), (s * cx, y, cz)], .012)
for z in (3.06, cz): [rod("CarrierEnd", [(-cx, y, z), (cx, y, z)], .014) for y in (c0, c1)]
for k in range(19): x = -cx + 2 * cx * (k + .5) / 19; boxy("CarrierSlat", (x - .022, c0, 3.055), (x + .022, c1, 3.072), "Frame")
r = revolve("Spare", [(-.13, .28), (-.14, .36), (-.135, .45), (-.09, WR), (.09, WR), (.135, .45), (.14, .36), (.13, .28)], [0] * 7, 36); r.matrix_world = Matrix.Translation((-.28, c0 + 1.0, 3.21)) @ Matrix.Rotation(q9, 4, "Y")
for x in (.56, .92): rod("Ladder", [(x, YR - .30, cz), (x, YR + .02, cz), (x, YR + .13, 2.98), (x, YR + .14, 1.6), (x, YR + .13, .90), (x, YR + .02, .84)], .015)
for k in range(9): z = 1.0 + k * .245; rod("Rung", [(.56, YR + .137, z), (.92, YR + .137, z)], .011)
for z in (2.60, 1.78): rod("WindowGuard", [(-1.0, YR + .075, z), (1.0, YR + .075, z)], .013)
for k in range(15): x = -1.0 + 2.0 * k / 14; rod("WindowBar", [(x, YR + .075, 1.78), (x, YR + .075, 2.60)], .009)
for x in (-1.0, 1.0): rod("GuardFoot", [(x, YR + .075, 1.78), (x, YR + .0, 1.76)], .012); rod("GuardFoot", [(x, YR + .075, 2.60), (x, YR - .06, 2.66)], .012)
for k in range(11): x = -1.1 + 2.2 * k / 10; boxy("RearFlap", (x - .10, YR - .16, .20), (x + .10, YR - .15, .44), "Rubber")
for a, b, w in ((YF + .1, AXF - .66, 1.05), (AXF - .66, AXF + .66, .55), (AXF + .66, AXR - .66, 1.15), (AXR - .66, AXR + .66, .5), (AXR + .66, YR - .1, 1.15)): boxy("Underbody", (-w, a, .54), (w, b, .72), "Plastic")
for a, tr in ((AXF, TRACK_F), (AXR, TRACK_R)):
    boxy("AxleBeam", (-tr / 2, a - .06, WR - .09), (tr / 2, a + .06, WR + .05), "Hub", .02)
    for s in (1, -1):
        for d in range(4): boxy("LeafSpring", (s * .48 - .04, a - .62 + d * .09, WR + .06 - d * .014), (s * .48 + .04, a + .62 - d * .09, WR + .072 - d * .014), "Hub")
        pts = [(u * 1.003, max(w, -.12)) for u, w in ARCH_SHAPE]; bm = bmesh.new(); v = [[bm.verts.new((x, a + u, WR + .005 + w * 1.003)) for u, w in pts] for x in (s * 1.261, s * .55)]
        for k in range(len(pts) - 1): bm.faces.new([v[0][k], v[0][k + 1], v[1][k + 1], v[1][k]])
        bm.faces.new(v[1]); bm.normal_update(); hub = Vector((s * 1.6, a, WR)); bmesh.ops.reverse_faces(bm, faces=[f for f in bm.faces if f.normal.dot(hub - f.calc_center_median()) < 0]); me = bpy.data.meshes.new("Well"); bm.to_mesh(me); bm.free(); me.materials.append(MAT["Rubber"]); link(me, "WheelWell")
        boxy("Mudflap", (min(s * .82, s * 1.2), a + .64, .20), (max(s * .82, s * 1.2), a + .652, .52), "Rubber")
for s in (1, -1): wheel(TRACK_F / 2 + .06, AXF, s, False); wheel(TRACK_R / 2 + .1675, AXR, s, True)
for n, loc in (("Brand_Front", on(0, 1.13, .03)[0]), ("Brand_FrontName", on(0, 1.596, .03)[0]), ("Origin", (0, 0, 0))): e = bpy.data.objects.new(n, None); e.location = loc; e.empty_display_size = .1; SC.collection.objects.link(e)
if "--interior" in A: exec(compile(open(os.path.join(HERE, "ashok_leyland_interior.py")).read(), "ashok_leyland_interior.py", "exec"))
bpy.context.view_layer.update(); mesh = [o for o in SC.objects if o.type == "MESH"]
print("SIZE_NO_MIRRORS (W,L,H with carrier)", bb([o for o in mesh if not o.name.startswith("Mirror")]), "TRIS", sum(len(p.vertices) - 2 for o in mesh for p in o.data.polygons))
if "--export" in A:      # torque and power: listing of the 160 hp Cheetah; gear ratios, final drive, top speed, mass: ESTIMATED
    EXPORT_CFG = dict(id="shimla_ordinary", name="Shimla Ordinary", version="1.0.0", root="ShimlaOrdinary", script="build_ashok_leyland.py", decals="livery_al", seats=29, mass=9400, brake=15600, ztop=2.70, beam=.855,
        head=("LampBowl", "LampGlass", "Bulb", "LensRib"), far=("DestBox", "DestFace", "Spare", "MirrorHead", "Underbody", "WheelWell", "PlateF", "PlateR", "Mudflap", "RearFlap", "CarrierBoard"), strips=DEC.STRIPS, doors={"DoorFront": WELL[0], "DoorRear": WELL[1]}, collider=([0, 1.72, -.025], [2.46, 2.52, 7.85]),
        engine={"torqueCurve": [[600, 330], [900, 450], [1200, 550], [1900, 550], [2400, 469], [2600, 0]], "idleRpm": 600, "maxRpm": 2400, "engineBrakeNm": 230}, ratios=[6.4, 3.6, 2.2, 1.45, 1.0], reverse=5.9, final=5.11, vmax=87,
        text="HRTC ordinary bus with a flat split-screen front, 4.2 m wheelbase, front engine, 29 seats, two doors, roof carrier. Modelled from photographs; some dimensions are estimated.")
    exec(compile(open(os.path.join(HERE, "export_hill_bus.py")).read(), "export_hill_bus.py", "exec")); sys.exit(0)
if "--save" in A: bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "ashok_leyland_hrtc.blend"))
EXTRA = {"cockpit": ((-.70, -2.70, 2.27), (-.60, -3.45, 1.80), 18), "cockpit_side": ((.34, -2.30, 2.40), (-.62, -3.25, 1.62), 21), "cabin_front": ((.1, -.9, 2.3), (-.1, -3.4, 1.75), 21), "saloon": ((0, -2.0, 2.45), (0, 2.5, 1.85), 19), "saloon_rear": ((0, 3.2, 2.45), (0, -2.5, 1.90), 20), "front_close": ((1.6, -8.4, 1.55), (.0, -3.9, 1.62), 48), "ref_shimla": ((3.105, YF - 8.17, 1.34), (3.105 - math.tan(.35), YF - 7.17, 1.34 + math.tan(.063) / math.cos(.35)), 48.8)}
src = open(os.path.join(HERE, "build_tata_1613.py")).read(); src = src[src.index("SC.render.engine = "):].replace("for v in opt(", "VIEWS.update(EXTRA)\nfor v in opt(").replace('v == "ref_rohru"', 'v == "ref_shimla"'); exec(compile(src, "build_tata_1613.py (studio)", "exec"))
