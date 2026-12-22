"""
HRTC ordinary hill bus: Tata LPO 1613 short-wheelbase chassis with the ACGL-built body - exterior master from photographs.
  blender -b -P Tools/Blender/build_tata_1613.py -- <out_dir> [--views a,b] [--save]
Frame: front -Y, door (left) side +X, ground z = 0, metres.

IDENTIFIED from photos: "1613" on the front panel, "TATA" and "ACGL" plates on the rear (private, production/references/vehicles/tata).
MEASURED by perspective from two photos (camera data known): wheelbase 4.02 and 4.06 m -> Tata's listed 4,225 mm option; overhang ratios; heights.
ESTIMATED: body width 2.50 m (sets the scale of the front), track, plan curvature, the whole left side (doors placed as on sister HRTC buses).
Maker badges are NOT modelled: empties Brand_* mark their places.
"""
import ast, bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix
from mathutils.geometry import delaunay_2d_cdt
from mathutils.kdtree import KDTree
from bisect import bisect_right
A = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []; OUT = os.path.abspath(A[0]) if A else "/tmp/t1613"; os.makedirs(OUT, exist_ok=True)
HERE = os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("-P") + 1]))
def opt(k, d=None): return A[A.index(k) + 1] if k in A else d
WB, WR, ARCH = 4.225, 0.51, 0.56; AXF, AXR = -2.624, 1.601; YF, YR = -3.81, 3.90; TRACK_F, TRACK_R = 1.93, 1.82
W = 2.5; HW = W / 2; DF, PF, DR, PR = 0.13, 2.3, 0.17, 2.6
bpy.ops.wm.read_factory_settings(use_empty=True); SC = bpy.context.scene

# shared modelling functions of the Volvo builder (definitions only; its shape data stays there)
WANT = {"lerp_tab", "smooth", "smooth_tab", "arc_table", "tab", "yside", "yrear", "qF", "qR", "S", "F", "R", "P", "N", "mat", "link", "dens", "rounded", "smoothed", "rect", "circle", "inset", "strip", "cdt_patch", "inside",
        "clip_half", "wall", "roof", "boxy", "tube", "catm", "revolve", "wheel", "disc_at"}
tree = ast.parse(open(os.path.join(HERE, "build_volvo_9600.py")).read()); tree.body = [n for n in tree.body if isinstance(n, ast.FunctionDef) and n.name in WANT]
assert {n.name for n in tree.body} == WANT, WANT - {n.name for n in tree.body}
exec(compile(tree, "build_volvo_9600.py (functions)", "exec"))

# ---------------------------------------------------------------- body surface
FRONT = [(0.3, YF + .015), (0.7, YF), (1.45, YF), (1.6, YF + .02), (2.1, YF + .065), (2.6, YF + .125), (2.8, YF + .16)]
REAR = [(0.3, YR), (1.8, YR), (2.5, YR - .03), (2.8, YR - .06)]; WIDTH = [(0.3, 1.25), (1.55, 1.25), (2.1, 1.225), (2.75, 1.185)]
XF, LF = arc_table(DF, PF); XR, LR = arc_table(DR, PR); AF, AR = LF[-1], LR[-1]; Y0, Y1 = YF + DF, YR - DR; Q1 = AF + (Y1 - Y0); QE = Q1 + AR; YA, YB = Y0 + .4, Y1 - .4
def dF(z): return DF
def qS(y, z):
    f, r = smooth_tab(FRONT, z), smooth_tab(REAR, z)
    if y < f + DF: t = min(1, max(0, (y - f) / DF)); return tab(XF, LF, HW * (1 - (1 - t) ** PF) ** (1 / PF))
    if y > r - DR: t = min(1, max(0, (r - y) / DR)); return QE - tab(XR, LR, HW * (1 - (1 - t) ** PR) ** (1 / PR))
    s, e = yside(z), yrear(z)
    return AF + (y - s) / (YA - s) * (YA - Y0) if y < YA else AF + (YB - Y0) + (y - YB) / (e - YB) * (Y1 - YB) if y > YB else AF + y - Y0
# photo -> metres
def FP(p): return [(abs(925 - a) / 550, (1760 - b) / 550) for a, b in p]                       # HRTC_Bus_at_Parashar_01_large, grid crop
def SX(px): return -3.68 + 11160 / (px + 696) - 7.059                                            # Rohru_Transport, grid crop: distance along the driver's side
def SZ(px, py): return 1.31 + (905 - py) / (.33 * (px + 696))

# ---------------------------------------------------------------- materials
MAT = {}
for n, c, me, r, k in (("Paint", (.78, .79, .78), 0, .38, .5), ("Orange", (.86, .36, .02), 0, .4, .4), ("Green", (.050, .27, .075), 0, .4, .4), ("DarkGreen", (.012, .095, .040), 0, .42, .4), ("WhiteLine", (.80, .81, .80), 0, .4, .4), ("GlassBlack", (.040, .050, .054), 0, .04, .8),
                       ("Screen", (.045, .058, .06), 0, .03, .8), ("Gloss", (.008, .008, .009), 0, .2, .6), ("Rubber", (.014, .014, .014), 0, .7, 0), ("Seam", (.02, .02, .02), 0, .8, 0), ("Plastic", (.03, .03, .032), 0, .55, 0), ("LampGrey", (.10, .105, .11), 0, .42, .2), ("Chrome", (.85, .86, .87), 1, .12, 0),
                       ("Bulb", (.95, .95, .9), 0, .1, .5), ("LampWhite", (.82, .82, .80), .1, .12, .8), ("LampGlass", (.42, .44, .45), .75, .10, 1), ("Red", (.45, .012, .012), 0, .18, .8), ("Maroon", (.20, .012, .016), 0, .5, 0), ("Amber", (.75, .20, .015), 0, .2, .6), ("Yellow", (.85, .50, .01), 0, .45, 0), ("Frame", (.010, .010, .011), 0, .5, .1),
                       ("Tyre", (.02, .02, .02), 0, .88, 0), ("Rim", (.55, .55, .53), .2, .5, 0), ("Hub", (.10, .10, .10), .3, .6, 0), ("Text", (.02, .16, .08), 0, .5, 0), ("Tin", (.45, .46, .47), .6, .45, 0)): mat(n, c, me, r, k)

SILL, WAIST = 0.39, 1.88
def features(side):
    f = []; add = lambda n, p, m, d=0.0: f.append((n, p, m, d)); seam = lambda p, conv=S, w=.007: add("seam", strip(conv(p), w), "Seam")
    half = lambda p: [(-.05, p[0][1])] + p + [(-.05, p[-1][1])]
    e = .02
    # painted bands along the side and round the rear (levels read from Rohru_Transport; front face stays white)
    q0 = qS(YF + DF, 1.0) - .02
    for z0, z1, m in ((0.30, .90, "DarkGreen"), (.90, .955, "WhiteLine"), (.955, 1.195, "Green"), (1.225, 1.275, "Orange")): add("band", [(q0, z0), (qR(1.02, 1.0) if m == "DarkGreen" else qR(1.24, 1.0) if m == "Orange" else QE + .05, z0), (qR(1.02, 1.0) if m == "DarkGreen" else qR(1.24, 1.0) if m == "Orange" else QE + .05, z1), (q0, z1)], m)
    ZS = (.42, 1.0, 1.45, 1.6, 1.85, 2.1, 2.35, 2.6, 2.70); seam([(yside(z) - .012, z) for z in ZS], S, .012)      # follows the lean of the front
    # ---- front face
    add("cowl", F(half([(0, 1.465), (1.17, 1.465), (1.235, 1.50), (1.235, 1.60), (0, 1.60)])), "Gloss", .004)
    ws = half(rounded([(0, 1.575), (1.212, 1.575), (1.168, 2.665), (0, 2.665)], [0, .10, .17, 0], 6)); add("seal", F(ws), "Rubber", .010); add("screen", F(inset(ws, .032)), "Screen", .002)
    add("shoulder", F(rounded([(.665, 1.43), (.95, 1.44), (1.20, 1.415), (1.20, 1.385), (.785, 1.165), (.785, .955), (.90, .85), (1.20, .82), (1.20, .68), (1.03, .66), (.70, .90), (.665, .93)], .03, 3)), "Paint", .014)
    hl = [(1.262, 1.345), (.855, 1.127), (.845, .985), (.925, .925), (1.235, .885)]; add("lamphouse", F(rounded(hl, [.02, .05, .04, .04, .02], 4)), "Seam", .010); add("lamphouse2", F(inset(rounded(hl, [.02, .05, .04, .04, .02], 4), .014)), "LampGrey", .006)
    seam([(0, .872), (.60, .872), (.60, 1.465)], F, .010)
    for r in range(6):
        z = 1.395 - r * .0365
        for k in range(-1, 5):
            a = k * .19 + (.095 if r % 2 else 0) - .075; b = a + .15
            if b > .02 and b < .59 and not (r in (1, 2, 4) and b > .50): add("slot", F([(max(a, -.04), z - .007), (b, z - .007), (b, z + .007), (max(a, -.04), z + .007)]), "Gloss", -.012)
    add("grilleframe", F(half(rounded([(0, .925), (.52, .925), (.52, 1.195), (0, 1.195)], [0, .035, .035, 0]))), "Paint", .018); add("grille", F(half(rounded([(0, .955), (.49, .955), (.49, 1.17), (0, 1.17)], [0, .02, .02, 0]))), "Gloss", -.004)
    add("lowgrille", F(half([(0, .645), (.945, .665), (.94, .735), (.68, .862), (0, .862)])), "Gloss", -.035)
    add("bumper", F(half([(0, .405), (1.10, .405)])[:-1] + F([])) if False else F([(-.05, .405), (0, .405)]) + S([(YF + DF + .03, .405), (YF + DF + .03, .615)]) + F([(0, .615), (-.05, .615)]), "Plastic", .075)
    add("bumperred", F([(.205, .405), (.37, .405), (.37, .615), (.205, .615)]), "Maroon", .077)
    # ---- side glazing: black frame band, then the panes
    y0, y1 = YF + DF + .03, YR - DR - .07; edge = lambda a, b: [(yside(a + (b - a) * k / 5) + .03, a + (b - a) * k / 5) for k in range(6)]; add("glazing", S([(y1, 2.665), (y1, WAIST - .02)][::-1] + [(y1, 2.665)] + edge(2.665, WAIST - .02)), "Frame", .003)
    def pane(a, b, z0=1.90, zm=2.40, z1=2.64, split=True):
        c = (a + b) / 2
        if split: add("pane", S(rounded([(a, zm + .02), (b, zm + .02), (b, z1), (a, z1)], .02, 2)), "GlassBlack", -.006); [add("pane", S(rounded(q, .02, 2)), "GlassBlack", d) for q, d in (([(a, z0), (c - .006, z0), (c - .006, zm - .015), (a, zm - .015)], -.010), ([(c + .006, z0), (b, z0), (b, zm - .015), (c + .006, zm - .015)], -.004))]
        else: add("pane", S(rounded([(a, z0), (b, z0), (b, z1), (a, z1)], .035, 3)), "GlassBlack", -.006)
    def door(a, b, m="Paint"):
        seam([(a, SILL + .05), (a, 2.66), (b, 2.66), (b, SILL + .05)], S, .014); add("doorpane", S(rounded([(a + .07, 1.72), (b - .07, 1.72), (b - .07, 2.56), (a + .07, 2.56)], .04, 3)), "GlassBlack", -.006)
        add("handle", S([(b - .13, 1.42), (b - .07, 1.42), (b - .07, 1.45), (b - .13, 1.45)]), "Chrome", .02)
    if side < 0:      # driver's side, pillar positions measured
        xs = [SX(p) for p in (655, 495, 370, 265, 176)]; dw0, dw1 = YF + DF + .07, xs[0] - .10
        add("driverdoor", S([(dw1 + .05, 1.60), (dw1 + .05, 1.90)] + edge(1.90, 1.60)), "Frame", .003); pane(dw0 + .14, dw1 - .02, 1.68, 0, 2.38, False); add("driverbar", S(rect((dw0 + dw1) / 2 + .02, 1.68, (dw0 + dw1) / 2 + .05, 2.38)), "Frame", .004)
        seam([(dw1 + .06, 1.02), (dw1 + .06, 1.88)], S, .010)
        for a, b in zip(xs, xs[1:]): pane(a + .035, b - .035)
        e0, e1 = SX(152), SX(110); door(e0, e1); pane(e1 + .05, y1 - .05) if y1 - e1 > .25 else None
        for p in (465, 385, 280): seam([(SX(p), .42), (SX(p), .90)], S)
        add("indicator", S(circle((YF + .36, 1.02), .045, 14)), "Amber", .012); add("indicator", S(rect(YF + .33, .885, YF + .42, .925)), "Amber", .012)
        for z in (.86, .50): add("hatch", S(rect(YF + .235, z, YF + .33, z + .10)), "Gloss", -.02)
    else:             # door side: arrangement of sister buses (Local_bus_stand_Shimla, Reckong_peo_bus_stand), positions ESTIMATED
        f0, f1 = AXF + .68, AXF + 1.42; r0, r1 = AXR + .70, AXR + 1.42; pane(y0 + .17, f0 - .08); door(f0, f1); door(r0, r1); n = 4; st = (r0 - f1) / n
        for k in range(n): pane(f1 + st * k + .045, f1 + st * (k + 1) - .035)
        pane(r1 + .05, y1 - .05)
        for y in (f1 + .35, f1 + 1.15): seam([(y, .42), (y, .90)], S)
        add("indicator", S(circle((YF + .36, 1.02), .045, 14)), "Amber", .012)
    # ---- rear (HRTC_Kullu)
    add("rearframe", R(half([(0, 1.835), (1.0, 1.835), (.985, 2.50), (0, 2.50)])), "Frame", .003)
    add("rearpane", R(rounded([(.035, 1.87), (.965, 1.87), (.95, 2.47), (.035, 2.47)], .08, 4)), "GlassBlack", -.006); add("dest", R(half(rounded([(0, 2.55), (.58, 2.55), (.58, 2.73), (0, 2.73)], [0, .085, .085, 0], 5))), "Rubber", .006); add("destglass", R(half(rounded([(0, 2.568), (.56, 2.568), (.56, 2.712), (0, 2.712)], [0, .07, .07, 0], 5))), "GlassBlack", .002)
    add("beadline", R(half([(0, 1.80), (1.24, 1.80), (1.24, 1.812), (0, 1.812)])), "Paint", .008)
    seam([(0, 1.20), (.54, 1.20), (.54, .60), (0, .60)], R, .010); add("redline", R(half([(0, .555), (.62, .555), (.62, .60), (0, .60)])), "Red", .002)
    add("tail", R(rect(.925, .775, 1.045, 1.10)), "Red", .022); add("tailamber", R(rect(.925, .985, 1.045, 1.10)), "Amber", .024); add("tailwhite", R(rect(.985, .875, 1.045, .93)), "LampWhite", .026)
    add("rbumper", R(rounded([(.68, .565), (1.13, .565), (1.13, .745), (.68, .745)], .01, 2)), "Plastic", .07); add("rbumperred", R(rect(.69, .625, 1.12, .695)), "Red", .072)
    return f
BOTTOM = [(0, .40), (qS(YF + DF + .05, .4), .40), (qS(AXF - .6, .4), .40), (qS(AXR + .8, SILL), SILL), (qS(YR - .5, .42), .42), (QE, .45)]
def topz(q): return 2.70
def roof_z(x, y): return 2.862 + .02 * (1 - (x / 1.2) ** 2) - .05 * smooth(YF + .55, YF + .12, -(-y)) * 0 - .035 * smooth(3.2, 3.8, y)

bL, feats, top = wall(1); bR, _, _ = wall(-1); rf = roof(top); b_ = bmesh.new(); b_.from_mesh(rf.data); bmesh.ops.delete(b_, geom=[v for v in b_.verts if not v.link_faces], context="VERTS"); b_.to_mesh(rf.data); b_.free()
def rod(name, p, r=.012, m="Frame", n=7): return tube(name, [(Vector(c), r, r) for c in p], m, n)
def on(q, z, off, s=1): p = P(q, z) + N(q, z) * off; n = N(q, z).copy(); p.x *= s; n.x *= s; return p, n
# lamps: two round units and a small upper one in each grey housing
for s in (1, -1):
    for x, z, r in ((.945, 1.055, .070), (1.105, 1.055, .070)):
        p, n = on(qF(x, z), z, .010, s); disc_at("LampBowl", p, n, r, "Chrome", .010, dish=.022); disc_at("LampGlass", p + n * .004, n, r * .84, "LampGlass", .006, dish=-.010); disc_at("Bulb", p + n * .012, n, r * .30, "Bulb", .010, dish=-.005)
    p, n = on(qF(1.17, 1.215), 1.215, .010, s); o = disc_at("ParkLamp", p, n, .042, "LampWhite", .012, dish=-.006); o.scale = (1.25, .85, 1)
    # bars of the lower grille (plain bars: the flower ornaments on HP65-6122 are a one-off)
    for z in (.70, .745, .79, .83): x1 = .66 + (.862 - z) / (.862 - .735) * .26 if z > .735 else .93; rod("GrilleBar", [on(qF(x, z), z, -.006, s)[0] for x in (0, x1 * .5, x1)], .008, "DarkGreen", 6)
    for x in (.16, .42, .62): rod("GrillePost", [on(qF(x, z), z, -.008, s)[0] for z in (.655, .858)], .008, "DarkGreen", 6)
    for x in (.33, -.33): boxy("HoodHinge", (s * abs(x) - .035, YF - .022, 1.44), (s * abs(x) + .035, YF + .01, 1.50), "Tin", .006, 2)
    disc_at("RoofMarker", Vector((s * .73, YF + .33, 2.875)), Vector((0, 0, 1)), .045, "LampWhite", .05, 14)
    # mirrors on tube brackets (Parashar, Mandi)
    X = s * 1.40; rod("MirrorArm", [(s * 1.20, YF + .10, 2.62), (s * 1.30, YF - .06, 2.64), (X, YF - .13, 2.52), (X, YF - .14, 2.10), (X, YF - .13, 1.72), (s * 1.24, YF + .08, 1.58)], .012, "Gloss", 8)
    boxy("MirrorHead", (X - .085, YF - .185, 1.80), (X + .085, YF - .13, 2.18), "Plastic", .022, 3); boxy("MirrorGlass", (X - .072, YF - .131, 1.82), (X + .072, YF - .126, 2.16), "Chrome", .002, 1)
    # window guard rails; long sides only
    for z in (1.99, 2.10):
        a, b = (AXF + 1.50, AXR + .62) if s > 0 else (SX(655), SX(152)); xw = lambda z: smooth_tab(WIDTH, z) + .035; rod("GuardRail", [(s * xw(z), a, z), (s * xw(z), b, z)], .010); [rod("GuardStud", [(s * (xw(z) - .04), a + (b - a) * k / 4, z), (s * xw(z), a + (b - a) * k / 4, z)], .008) for k in range(5)]
    rod("GrabRail", [(s * 1.255, *c) for c in ((AXF + (.60 if s > 0 else .28), 1.35),)] + [(s * 1.31, AXF + (.60 if s > 0 else .28), 1.40), (s * 1.305, AXF + (.60 if s > 0 else .28), 1.95), (s * 1.235, AXF + (.60 if s > 0 else .28), 2.0)], .012, "Gloss", 7)
    if s < 0: boxy("Visor", (-1.36, YF + DF + .06, 2.44), (-1.19, SX(655) - .08, 2.47), "Gloss", .008, 2)
    # drip rail and side rub rail
    rod("Gutter", [(s * (smooth_tab(WIDTH, 2.7) + .012), y, 2.695) for y in (YF + .30, 0, YR - .25)], .014, "Paint", 6)
# wiper: one arm parked across the driver's half (Parashar)
pv = on(qF(.86, 1.50), 1.50, .02, -1)[0]; el = on(qF(.55, 1.83), 1.83, .05, -1)[0]; rod("WiperArm", [pv, el], .011, "Plastic", 6); rod("WiperBlade", [on(qF(abs(x), 1.80 + (x + .72) * .06), 1.80 + (x + .72) * .06, .022, -1 if x < 0 else 1)[0] for x in (-.72, -.5, -.3, -.1, .04)], .011, "Rubber", 6); p, n = on(qF(.86, 1.50), 1.50, .008, -1); disc_at("WiperPivot", p, n, .03, "Plastic", .03)
# number plates (made-up number, as on our other buses)
def text(body, loc, rot, size, m="Text", ext=0, font=None):
    c = bpy.data.curves.new("t", "FONT"); c.body = body; c.size = size; c.align_x, c.align_y = "CENTER", "CENTER"; c.extrude = 0; c.resolution_u = 2      # flat lettering: a few hundred triangles
    if font: c.font = bpy.data.fonts.load(font, check_existing=True)
    o = bpy.data.objects.new("Text", c); SC.collection.objects.link(o); o.location = loc; o.rotation_euler = rot; o.data.materials.append(MAT[m]); bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(dg)); r = link(me, "Text"); r.matrix_world = o.matrix_world.copy(); bpy.data.objects.remove(o); return r
q9 = math.pi / 2; boxy("PlateF", (-.205, YF - .098, .405), (.205, YF - .08, .605), "Yellow", .004, 1); boxy("PlateR", (-.17, YR + .004, 1.24), (.17, YR + .016, 1.44), "Yellow", .004, 1); boxy("PlateLamp", (-.16, YR, 1.445), (.16, YR + .07, 1.495), "Plastic", .015, 2)
for z, t in ((.552, "HP 68"), (.458, "4823")): text(t, (0, YF - .100, z), (q9, 0, 0), .10, "Gloss")
for z, t in ((1.388, "HP 68"), (1.294, "4823")): text(t, (0, YR + .018, z), (q9, 0, math.pi), .10, "Gloss")
SANS = "/System/Library/Fonts/Supplemental/Arial Narrow.ttf"; SANS = SANS if os.path.exists(SANS) else None
text("Himachal Road Transport Corporation", (-1.2525, (SX(193) + SX(578)) / 2, 1.555), (q9, 0, -q9), .30, "Text", .001, SANS); text("Himachal Road Transport Corporation", (1.2525, .55, 1.555), (q9, 0, q9), .27, "Text", .001, SANS)
# roof: destination board, luggage carrier, spare wheel, rear ladder and window guard
boxy("DestBoard", (-.69, YF + .42, 2.89), (.69, YF + .47, 3.12), "Paint", .008, 2); [rod("BoardStay", [(x, YF + .47, 3.08), (x, YF + .80, 2.88)], .010) for x in (-.6, .6)]
c0, c1, cx, cz = YF + 1.55, YR - .22, .98, 3.14
for s in (1, -1):
    for z in (2.96, cz): rod("CarrierRail", [(s * cx, c0, z), (s * cx, c1, z)], .014)
    for k in range(7): y = c0 + (c1 - c0) * k / 6; rod("CarrierPost", [(s * cx, y, 2.86), (s * cx, y, cz)], .012)
for z in (2.96, cz): [rod("CarrierEnd", [(-cx, y, z), (cx, y, z)], .014) for y in (c0, c1)]
for k in range(19): x = -cx + 2 * cx * (k + .5) / 19; boxy("CarrierSlat", (x - .022, c0, 2.925), (x + .022, c1, 2.945), "Frame")
r = revolve("Spare", [(-.13, .28), (-.14, .36), (-.135, .45), (-.09, WR), (.09, WR), (.135, .45), (.14, .36), (.13, .28)], [0] * 7, 36); r.matrix_world = Matrix.Translation((-.28, c0 + 1.0, 3.09)) @ Matrix.Rotation(q9, 4, "Y")
for x in (.62, .97): rod("Ladder", [(x, YR - .24, cz), (x, YR + .02, cz), (x, YR + .115, 2.86), (x, YR + .125, 1.6), (x, YR + .115, .70), (x, YR + .03, .66)], .015)
for k in range(9): z = .84 + k * .245; rod("Rung", [(.62, YR + .122, z), (.97, YR + .122, z)], .011)
for z in (2.52, 1.95): rod("WindowGuard", [(-.92, YR + .075, z), (.58, YR + .075, z)], .012)
for k in range(10): x = -.92 + 1.5 * k / 9; rod("WindowBar", [(x, YR + .075, 1.95), (x, YR + .075, 2.52)], .009)
for x in (-.92, .58): rod("GuardLeg", [(x, YR + .075, 2.52), (x, YR + .06, 2.86), (x, YR - .22, cz)], .012); rod("GuardFoot", [(x, YR + .075, 1.95), (x, YR + .06, 1.74), (x, YR, 1.70)], .012)
# underside
for a, b, w in ((YF + .1, AXF - .6, 1.05), (AXF - .6, AXF + .6, .55), (AXF + .6, AXR - .6, 1.15), (AXR - .6, AXR + .6, .5), (AXR + .6, YR - .1, 1.15)): boxy("Underbody", (-w, a, .52), (w, b, .72), "Plastic")
for a, tr in ((AXF, TRACK_F), (AXR, TRACK_R)):
    boxy("AxleBeam", (-tr / 2, a - .06, WR - .09), (tr / 2, a + .06, WR + .05), "Hub", .02)
    for s in (1, -1):
        for d in range(4): boxy("LeafSpring", (s * .48 - .04, a - .62 + d * .09, WR + .06 - d * .014), (s * .48 + .04, a + .62 - d * .09, WR + .072 - d * .014), "Hub")
        bm = bmesh.new(); n = 24; rr = ARCH + .002; x0, x1 = s * 1.247, s * .55; v = [[bm.verts.new((x, a + rr * math.cos(math.pi * (k / n * 1.24 - .12)), WR + .005 + rr * math.sin(math.pi * (k / n * 1.24 - .12)))) for k in range(n + 1)] for x in (x0, x1)]
        for k in range(n): bm.faces.new([v[0][k], v[0][k + 1], v[1][k + 1], v[1][k]]).smooth = True
        bm.faces.new(v[1]); bm.normal_update(); hub = Vector((s * 1.6, a, WR))      # single-sided liner: every face must look at the wheel
        bmesh.ops.reverse_faces(bm, faces=[f for f in bm.faces if f.normal.dot(hub - f.calc_center_median()) < 0]); me = bpy.data.meshes.new("Well"); bm.to_mesh(me); bm.free(); me.materials.append(MAT["Rubber"]); link(me, "WheelWell"); boxy("Mudflap", (min(s * .82, s * 1.2), a + .60, .20), (max(s * .82, s * 1.2), a + .612, .52), "Rubber")
for s in (1, -1): wheel(TRACK_F / 2 + .06, AXF, s, False); wheel(TRACK_R / 2 + .1675, AXR, s, True)
for n, loc in (("Brand_Front", on(0, 1.065, .02)[0]), ("Brand_FrontModel", on(qF(.80, 1.36), 1.36, .02, -1)[0]), ("Brand_RearMaker", (-.83, YR, 1.55)), ("Brand_RearBody", (.75, YR, 1.55)), ("Origin", (0, 0, 0))): e = bpy.data.objects.new(n, None); e.location = loc; e.empty_display_size = .1; SC.collection.objects.link(e)
if "--interior" in A: exec(compile(open(os.path.join(HERE, "tata_1613_interior.py")).read(), "tata_1613_interior.py", "exec"))
bpy.context.view_layer.update(); mesh = [o for o in SC.objects if o.type == "MESH"]
def bb(obs): c = [o.matrix_world @ v.co for o in obs for v in o.data.vertices]; return [round(max(p[i] for p in c) - min(p[i] for p in c), 3) for i in range(3)]
print("SIZE_NO_MIRRORS (W,L,H with carrier)", bb([o for o in mesh if not o.name.startswith(("Mirror", "Grab", "Guard"))]), "TRIS", sum(len(p.vertices) - 2 for o in mesh for p in o.data.polygons))
if "--export" in A: exec(compile(open(os.path.join(HERE, "export_tata_1613.py")).read(), "export_tata_1613.py", "exec")); sys.exit(0)
if "--save" in A: bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, "tata_1613_acgl.blend"))
# ---------------------------------------------------------------- studio
SC.render.engine = "BLENDER_EEVEE"; SC.eevee.taa_render_samples = 32; SC.view_settings.view_transform = "AgX"; SC.view_settings.look = "AgX - High Contrast"
w = bpy.data.worlds.new("W"); SC.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.60, .66, .74, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .75
fl = bpy.data.meshes.new("floor"); fl.from_pydata([(-60, -60, 0), (60, -60, 0), (60, 60, 0), (-60, 60, 0)], [], [(0, 1, 2, 3)]); mat("Floor", (.30, .31, .31), 0, .75); fl.materials.append(MAT["Floor"]); link(fl, "Floor")
sun = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN")); sun.data.energy = 3.2; sun.data.angle = .1; sun.rotation_euler = (math.radians(48), math.radians(12), math.radians(-35)); SC.collection.objects.link(sun)
cam = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); SC.collection.objects.link(cam); SC.camera = cam
VIEWS = {"cockpit": ((-.72, -2.62, 2.20), (-.62, -3.36, 1.72), 18), "cockpit_side": ((.30, -2.25, 2.35), (-.62, -3.12, 1.50), 21), "saloon": ((0, -2.0, 2.35), (0, 2.5, 1.75), 19), "saloon_rear": ((0, 3.2, 2.35), (0, -2.5, 1.80), 20), "cabin_front": ((.1, -.9, 2.25), (-.1, -3.4, 1.65), 21),
         "front34": ((6.6, -9.4, 2.0), (.1, -1.0, 1.45), 45), "driver34": ((-5.4, -7.6, 1.7), (0, -.9, 1.45), 40), "front": ((0, -22, 1.6), (0, 0, 1.55), 105), "rear34": ((-5.2, 9.2, 1.5), (0, 1.2, 1.5), 45), "rear": ((0, 22, 1.5), (0, 0, 1.55), 105), "right": ((-30, 0, 1.55), (0, 0, 1.55), "O"), "left": ((30, 0, 1.55), (0, 0, 1.55), "O"), "top": ((0, 0, 30), (0, 0, 0), "O"),
         "ref_front": ((.9, -19, 1.45), (.1, -3.9, 1.6), 150), "ref_rohru": ((-4.40, -10.74, 1.31), (-4.40 + math.tan(math.radians(3.42)), -9.74, 1.31 + math.tan(math.radians(2.53))), 30.2)}
if "--interior" in A: SC.eevee.use_raytracing = True; SC.eevee.use_fast_gi = True; SC.eevee.fast_gi_distance = 3.0; w.node_tree.nodes["Background"].inputs[1].default_value = 1.25
if "--interior" in A:      # from inside, the outer skin is seen from behind: cull it, as the game does
    for n in ("Paint", "GlassBlack", "Screen", "Gloss", "Rubber", "Seam", "Frame"): MAT[n].use_backface_culling = True
for v in opt("--views", "front34,driver34,front,rear34,right,left").split(","):
    loc, at, lens = VIEWS[v]; cam.location = loc; cam.data.clip_start = .03 if v.startswith(("cockpit", "saloon", "cabin")) else .1; cam.rotation_euler = (Vector(at) - Vector(loc)).to_track_quat("-Z", "Y").to_euler() if v != "top" else (0, 0, q9)
    if lens == "O": cam.data.type = "ORTHO"; cam.data.ortho_scale = 9.2
    else: cam.data.type = "PERSP"; cam.data.lens = lens
    SC.render.resolution_x, SC.render.resolution_y = 1400, 1050 if v == "ref_rohru" else 620 if lens == "O" else 880; SC.render.filepath = os.path.join(OUT, v + ".png"); bpy.ops.render.render(write_still=True)
