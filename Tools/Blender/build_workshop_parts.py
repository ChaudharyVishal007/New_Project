"""Garage workshop parts: what owners add to their buses. ORIGINAL models for Bharat Bus Simulator, no make's product.
  blender -b -P Tools/Blender/build_workshop_parts.py -- <out_dir> [thumb_px]
Writes <out>/workshop_parts.fbx and <out>/thumbs/<part>.png. One object per part, origin at its mounting point.
Frames: wheel covers: outward = +X, wheel centre at the origin, rim plane at x = 0. Body parts: outward = -Y (bus front), up = +Z.
Materials are named W_*; the game's own materials with those names are put on at import (WorkshopBuilder.cs)."""
import bpy, bmesh, math, os, sys
from mathutils import Matrix, Vector
A = sys.argv[sys.argv.index("--") + 1:]; OUT = A[0]; PX = int(A[1]) if len(A) > 1 else 192
os.makedirs(OUT + "/thumbs", exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
def mat(n, c, metal=0, rough=.4, emit=0):
    m = bpy.data.materials.new("W_" + n); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Base Color"].default_value = (*c, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    if emit: b.inputs["Emission Color"].default_value = (*c, 1); b.inputs["Emission Strength"].default_value = emit
    m.diffuse_color = (*c, 1); return m
CHR = mat("Chrome", (.86, .87, .88), 1, .10); ALU = mat("Alloy", (.62, .64, .66), 1, .26); BLK = mat("Black", (.012, .012, .014), 0, .30); RUB = mat("Matte", (.02, .02, .022), 0, .75)
AMB = mat("Amber", (1, .36, .02), 0, .15, 1.2); WHT = mat("White", (.95, .97, 1), 0, .1, 1.2); YEL = mat("Yellow", (1, .74, .08), 0, .12, 1.2); RED = mat("Red", (.75, .02, .02), 0, .4)
MAR = mat("Marigold", (1, .36, .01), 0, .8); MAY = mat("MarigoldYellow", (1, .66, .03), 0, .8); LEA = mat("Leaf", (.05, .25, .04), 0, .6); LEM = mat("Lemon", (.92, .82, .08), 0, .35); GLD = mat("Brass", (.95, .66, .22), 1, .22); THR = mat("Thread", (.03, .03, .03), 0, .9)
parts = {}; cur = []
def add(bm, m, mw=Matrix(), smooth=True):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new("p"); bm.to_mesh(me); bm.free(); me.materials.append(m); me.transform(mw)
    for f in me.polygons: f.use_smooth = smooth
    o = bpy.data.objects.new("p", me); sc.collection.objects.link(o); cur.append(o); return o
def lathe(prof, m, n=40, axis="X", mw=Matrix()):
    """prof: (radius, height along the axis)."""
    bm = bmesh.new(); rows = [[bm.verts.new((h, r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n))) for i in range(n)] if r > 1e-6 else [bm.verts.new((h, 0, 0))] for r, h in prof]
    for a, b in zip(rows, rows[1:]):
        for i in range(n):
            k = (i + 1) % n
            if len(a) == 1 and len(b) > 1: bm.faces.new((a[0], b[i], b[k]))
            elif len(b) == 1 and len(a) > 1: bm.faces.new((a[i], a[k], b[0]))
            elif len(a) > 1: bm.faces.new((a[i], a[k], b[k], b[i]))
    R = {"X": Matrix(), "Z": Matrix.Rotation(-math.pi / 2, 4, "Y"), "-Y": Matrix.Rotation(-math.pi / 2, 4, "Z")}[axis]; return add(bm, m, mw @ R)
def box(x0, x1, y0, y1, z0, z1, m, bevel=0, mw=Matrix()):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1)
    for v in bm.verts: v.co = Vector(((x0 + x1) / 2 + v.co.x * (x1 - x0), (y0 + y1) / 2 + v.co.y * (y1 - y0), (z0 + z1) / 2 + v.co.z * (z1 - z0)))
    if bevel: bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, segments=2, affect="EDGES", profile=.5)
    return add(bm, m, mw, False)
def tube(pts, r, m, n=8):
    bm = bmesh.new(); P = [Vector(p) for p in pts]; prev = None
    for i, p in enumerate(P):
        t = (P[min(i + 1, len(P) - 1)] - P[max(i - 1, 0)]).normalized(); u = t.cross(Vector((0, 0, 1)) if abs(t.z) < .9 else Vector((1, 0, 0))).normalized(); w = t.cross(u); rr = r[i] if isinstance(r, list) else r
        ring = [bm.verts.new(p + (u * math.cos(2 * math.pi * k / n) + w * math.sin(2 * math.pi * k / n)) * rr) for k in range(n)]
        if prev:
            for k in range(n): bm.faces.new((prev[k], prev[(k + 1) % n], ring[(k + 1) % n], ring[k]))
        prev = ring
    return add(bm, m)
def ball(p, r, m, sub=1, sz=1.0):
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r); return add(bm, m, Matrix.Translation(p) @ Matrix.Diagonal((1, 1, sz, 1)))
def done(name):
    bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in cur]; bpy.context.view_layer.objects.active = cur[0]
    if len(cur) > 1: bpy.ops.object.join()
    o = bpy.context.object; o.name = o.data.name = name; parts[name] = o; cur.clear(); o.select_set(False)
# ---------------------------------------------------------------- wheels (rim lip of every bus: 0.32 m radius)
def spoke_wheel(name, n, face, barrel, w0, w1, dish, split=False):
    lathe([(.318, -.012), (.322, .010), (.316, .022), (.300, .020), (.290, .004), (.282, -.030)], face, 56)           # polished lip
    lathe([(.284, -.028), (.10, -.036), (0, -.036)], barrel, 40)                                                       # dark back plate hides the steel rim
    for i in range(n):
        a = 2 * math.pi * i / n; mw = Matrix.Rotation(a, 4, "X")
        for off in ((-.030, .030) if split else (0,)):
            bm = bmesh.new(); sec = []
            for t in (0, .25, .55, .8, 1):
                r = .085 + (.292 - .085) * t; hw = (w0 + (w1 - w0) * t) / 2; x = dish + (.006 - dish) * t ** 1.6; o = off * (.45 + .55 * t)
                sec.append([bm.verts.new(p) for p in ((-.034, o - hw, r), (x - .007, o - hw, r), (x, o - hw * .62, r), (x, o + hw * .62, r), (x - .007, o + hw, r), (-.034, o + hw, r))])
            for p, q in zip(sec, sec[1:]):
                for k in range(5): bm.faces.new((p[k], p[k + 1], q[k + 1], q[k]))
            add(bm, face, mw, False)
    lathe([(.105, -.030), (.105, dish - .012), (.096, dish), (.070, dish + .004), (.066, dish + .034), (.056, dish + .044), (0, dish + .046)], face, 40)
    for i in range(10): a = 2 * math.pi * i / 10; lathe([(.0085, 0), (.0085, .016), (.005, .021), (0, .022)], CHR, 6, mw=Matrix.Translation((dish, .084 * math.cos(a), .084 * math.sin(a))))
    done(name)
spoke_wheel("Wheel_AlloyTen", 10, ALU, BLK, .060, .046, .030); spoke_wheel("Wheel_AlloyBlack", 6, BLK, RUB, .034, .030, .034, True)
lathe([(.322, -.012), (.324, .008), (.312, .024), (.296, .020), (.286, .006), (.262, .006), (.200, .030), (.150, .038), (.120, .038), (.112, .050), (.108, .072), (.094, .084), (0, .088)], CHR, 64)      # chrome cap with nut covers
for i in range(10): a = 2 * math.pi * i / 10; lathe([(.017, 0), (.017, .020), (.012, .034), (.006, .058), (0, .062)], CHR, 14, mw=Matrix.Translation((.028, .182 * math.cos(a), .182 * math.sin(a))))
for i in range(20): a = 2 * math.pi * (i + .5) / 20; lathe([(.011, 0), (.009, .004), (0, .005)], BLK, 10, mw=Matrix.Translation((.0125, .240 * math.cos(a), .240 * math.sin(a))))
lathe([(.300, .0215), (.306, .0245), (.311, .0215)], RED, 64); done("Wheel_ChromeCap")
# ---------------------------------------------------------------- tyre side walls: paint lying on the tyre (its outline was measured in the game, the same tyre on every bus)
TW, TY = mat("TyreWhite", (.82, .82, .78), 0, .6), mat("TyreYellow", (.90, .62, .04), 0, .6)
FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/BharatBus/Fonts/BarlowCondensed-Bold.ttf")      # the game's own UI font (OFL)
WALL = [(.355, .147), (.38, .149), (.40, .150), (.42, .151), (.44, .149), (.46, .144), (.48, .138)]
def wall(r): return next(xa + (xb - xa) * (r - ra) / (rb - ra) for (ra, xa), (rb, xb) in zip(WALL, WALL[1:]) if r <= rb)
def outward(o):
    for f in o.data.polygons:
        if f.normal.x < 0: f.flip()
def band(r0, r1, m): outward(lathe([(r0 + (r1 - r0) * i / 3, wall(r0 + (r1 - r0) * i / 3) + .004) for i in range(4)], m, 72))
def letters(text, r0, height, centre, m):
    cu = bpy.data.curves.new("t", "FONT"); cu.body = text; cu.font = bpy.data.fonts.load(FONT); cu.space_character = 1.3; cu.align_x = "CENTER"; cu.resolution_u = 2
    o = bpy.data.objects.new("t", cu); bpy.context.scene.collection.objects.link(o); bpy.context.view_layer.update()
    me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); bpy.data.objects.remove(o)
    top = max(v.co.y for v in me.vertices); k = height / top; bm = bmesh.new(); bm.from_mesh(me)
    for v in bm.verts: r = r0 + v.co.y * k; a = centre + v.co.x * k / (r0 + height / 2); v.co = (wall(r) + .004, r * math.sin(a), r * math.cos(a))
    outward(add(bm, m, smooth=False))
band(.400, .428, TW); done("Tyre_RingWhite")
band(.400, .428, RED); done("Tyre_RingRed")
band(.384, .396, TW); band(.402, .430, TY); done("Tyre_RingYellow")
for c in (0, math.pi): letters("HIMACHAL", .390, .056, c, TW)
for c in (math.pi / 2, -math.pi / 2): [outward(lathe([(.009, 0), (0, 0)], TW, 12, mw=Matrix.Translation((wall(.419) + .004, .419 * math.sin(c + d), .419 * math.cos(c + d))))) for d in (-.11, 0, .11)]
done("Tyre_Letters")
# ---------------------------------------------------------------- lamps. Body parts look along -Y
def lamp(x, z, r, lens, y=0, bar=True):
    mw = Matrix.Translation((x, y, z)); lathe([(0, -.075), (r * .55, -.070), (r * .92, -.035), (r, 0), (r * 1.06, .012), (r * 1.02, .020), (r * .93, .018)], CHR, 28, "-Y", mw); lathe([(r * .94, .012), (r * .7, .022), (r * .35, .027), (0, .028)], lens, 28, "-Y", mw)
for nm, lens in (("Lamp_FogYellow", YEL), ("Lamp_FogWhite", WHT)):
    lamp(0, .10, .085, lens, -.085); box(-.018, .018, -.10, -.02, -.01, .02, RUB, .004); box(-.045, .045, -.03, 0, -.02, .012, RUB, .004); done(nm)
# roof marker: small amber lens in a chrome boat, sits on a surface facing up / forward
box(-.055, .055, -.026, .026, 0, .012, CHR, .005); box(-.044, .044, -.019, .019, .010, .040, AMB, .009); done("Lamp_Marker")
# rotating beacon
lathe([(0, 0), (.078, 0), (.080, .022), (.070, .034)], RUB, 32, "Z"); lathe([(.066, .030), (.066, .112), (.058, .138), (.036, .152), (0, .156)], AMB, 32, "Z"); lathe([(.068, .030), (.0705, .034), (.0705, .044), (.066, .046)], CHR, 32, "Z"); done("Lamp_Beacon")
# LED roof bar, 1.10 m, ten cells, two feet
box(-.55, .55, -.045, .040, .045, .125, BLK, .012)
for i in range(10): x = -.495 + i * .11; box(x - .049, x + .049, -.050, -.040, .054, .116, CHR, .003); lathe([(.0285, 0), (.024, .006), (0, .008)], WHT, 16, "-Y", Matrix.Translation((x, -.050, .085)))
for x in (-.42, .42): box(x - .02, x + .02, -.03, .05, 0, .05, RUB, .004)
done("Lamp_RoofBar")
# front guard bar with uprights, 1.5 m
tube([(-.78, .07, .22), (-.76, -.02, .22), (-.70, -.06, .22), (.70, -.06, .22), (.76, -.02, .22), (.78, .07, .22)], .024, CHR, 12); tube([(-.74, .05, .02), (-.70, -.03, .02), (.70, -.03, .02), (.74, .05, .02)], .020, CHR, 12)
for x in (-.55, -.22, .22, .55): tube([(x, -.035, .02), (x, -.062, .22)], .013, CHR, 10); tube([(x, .06, .02), (x, -.03, .02)], .011, CHR, 8)
done("Guard_Chrome")
# ---------------------------------------------------------------- decoration
import random; random.seed(7)
def flower(p, m, r=.030):
    for k, (rr, h) in enumerate(((1, 0), (.72, .010), (.42, .018))):
        n = 9 - 2 * k; bm = bmesh.new()
        for i in range(n): a = 2 * math.pi * (i + k * .5) / n; c = Vector((math.cos(a), 0, math.sin(a))); s = Vector((-c.z, 0, c.x)); q = c * r * rr; w = s * r * rr * .40; bm.faces.new([bm.verts.new(v) for v in (Vector((0, -h, 0)), q * .6 - w + Vector((0, -h - .004, 0)), q + Vector((0, -h + .004, 0)), q * .6 + w + Vector((0, -h - .004, 0)))])
        add(bm, m, Matrix.Translation(p), False)
    ball(p, r * .55, m, 1)
N = 46      # garland: 1.7 m wide swag with two hanging ends
def swag(t): x = -.85 + 1.7 * t; return Vector((x, -.018, -.24 * (1 - (2 * t - 1) ** 2)))
for i in range(N): flower(swag(i / (N - 1)), MAR if i % 4 < 2 else MAY)
for s in (-1, 1):
    for i in range(1, 10): flower(Vector((s * (.85 + .004 * i), -.018, -.043 * i)), MAR if i % 4 < 2 else MAY, .028)
    for a in (-.5, 0, .5): bm = bmesh.new(); q = Vector((s * .885, -.02, -.41)); d = Vector((math.sin(a), 0, -math.cos(a))); w = Vector((d.z, 0, -d.x)); bm.faces.new([bm.verts.new(v) for v in (q, q + d * .05 + w * .014, q + d * .11, q + d * .05 - w * .014)]); add(bm, LEA, smooth=False)
done("Decor_Garland")
# nazar battu: thread, lemon, seven chillies
tube([(0, -.02, 0), (0, -.02, -.24)], .0022, THR, 5); ball((0, -.02, -.25), .024, LEM, 2, 1.15)
for i in range(7):
    a = 2 * math.pi * i / 7; z = -.07 - .020 * i; c, s = math.cos(a), math.sin(a); tube([(0, -.02, z), (c * .022, -.02 + s * .010, z - .004), (c * .044, -.02 + s * .014, z - .020), (c * .056, -.02 + s * .016, z - .042)], [.0035, .0065, .0052, .0008], LEA if i % 3 else RED, 7)
done("Decor_NazarBattu")
# paranda: two bright tassels for the mirror arms
for x, m in ((-.028, RED), (.028, MAR)):
    tube([(x * .2, -.012, 0), (x, -.012, -.10)], .003, THR, 5); ball((x, -.012, -.105), .013, GLD, 1); lathe([(.010, 0), (.018, .03), (.024, .16), (.021, .165), (0, .15)], m, 14, "Z", Matrix.Translation((x, -.012, -.112)) @ Matrix.Rotation(math.pi, 4, "X"))
    lathe([(.0145, .028), (.017, .032), (.0165, .040)], GLD, 14, "Z", Matrix.Translation((x, -.012, -.112)) @ Matrix.Rotation(math.pi, 4, "X"))
done("Decor_Paranda")
# dashboard trident on a small brass stand
lathe([(0, 0), (.050, 0), (.050, .008), (.040, .013), (.028, .016), (.016, .030), (.010, .040), (0, .040)], GLD, 28, "Z"); tube([(0, 0, .03), (0, 0, .15)], .0035, GLD, 8); tube([(0, 0, .14), (0, 0, .165), (0, 0, .19), (0, 0, .222)], [.003, .0062, .005, .0005], GLD, 8)
for m in (-1, 1): tube([(0, 0, .145), (m * .018, 0, .147), (m * .028, 0, .158), (m * .030, 0, .176), (m * .026, 0, .190), (m * .022, 0, .206)], [.003, .0034, .0036, .0044, .0040, .0005], GLD, 8)
lathe([(.0115, 0), (.003, .010), (.0115, .020)], RED, 14, "X", Matrix.Translation((-.010, 0, .115))); tube([(0, -.004, .115), (.010, -.006, .098), (.008, -.006, .080)], .0012, RED, 5); done("Decor_DashTrishul")
bpy.ops.object.select_all(action="DESELECT")
for o in parts.values(): o.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT + "/workshop_parts.fbx", use_selection=True, object_types={"MESH"}, apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE")
open(OUT + "/part_materials.txt", "w").write("".join(n + " " + " ".join(m.name for m in o.data.materials) + "\n" for n, o in parts.items()))
for n, o in parts.items(): print("PART", n, "tris", sum(len(p.vertices) - 2 for p in o.data.polygons), "size", [round(v, 3) for v in o.dimensions])
# ---------------------------------------------------------------- list pictures
for m, c in ((AMB, (.9, .25, .01)), (WHT, (.75, .78, .82)), (YEL, (.9, .5, .02))): b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Emission Strength"].default_value = .12; b.inputs["Base Color"].default_value = (*c, 1)
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.34, .38, .42, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 1.0
sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.use_denoising = True; sc.render.film_transparent = True; sc.render.resolution_x = sc.render.resolution_y = PX; sc.view_settings.view_transform = "Standard"
def area(loc, e, size): l = bpy.data.lights.new("a", "AREA"); l.energy = e; l.size = size; o = bpy.data.objects.new("a", l); sc.collection.objects.link(o); o.location = loc; o.rotation_euler = (-Vector(loc)).to_track_quat("-Z", "Y").to_euler()
area((-2, -3, 3.5), 260, 2); area((3, -2, 1), 90, 1.5); area((0, 2.5, 3), 120, 2)
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); cam.data.type = "ORTHO"; sc.collection.objects.link(cam); sc.camera = cam
tyre = lathe([(.30, .100), (.33, .134)] + WALL + [(.50, .122), (.515, .09), (.52, .03)], BLK, 72); cur.clear()          # shown under the tyre paint in its picture only
for n, o in parts.items():
    for q in parts.values(): q.hide_render = q is not o
    b_of = tyre if n.startswith("Tyre") else o
    d = Vector((-3, -1.3, .8)) * -1 if n.startswith(("Wheel", "Tyre")) else Vector((-1.0, -3, .9)); d = Vector((3, -1.3, .8)) if n.startswith(("Wheel", "Tyre")) else d
    c = sum((o.matrix_world @ Vector(b) for b in b_of.bound_box), Vector()) / 8; cam.location = c + d; cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler(); bpy.context.view_layer.update()
    inv = cam.matrix_world.inverted(); q = [inv @ (o.matrix_world @ Vector(b)) for b in b_of.bound_box]; cam.data.ortho_scale = max(max(v.x for v in q) - min(v.x for v in q), max(v.y for v in q) - min(v.y for v in q)) * 1.08
    tyre.hide_render = not n.startswith("Tyre")
    sc.render.filepath = f"{OUT}/thumbs/{n}.png"; bpy.ops.render.render(write_still=True)
