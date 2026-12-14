"""
Procedural HRTC Volvo/Himsuta-style 12 m intercity coach for Bharat Bus Simulator (B1 exterior realism).
Original, project-owned geometry and textures. Proportions follow published Volvo 9400/9600 (B9R/B11R)
12 m coach data (L 12.0 m, W 2.6 m, H ≈ 3.6 m, wheelbase 6.0 m, overhangs 2.7 / 3.3 m); no copied models,
logos or liveries (the livery is an original HRTC-style white / navy / red scheme).

Run headless:
  blender -b -P Tools/Blender/build_hrtc_volvo.py -- <out_dir> [preview_dir]

Writes into <out_dir>:
  HRTC_Volvo.fbx      root "HRTC_Volvo" with: HRTC_Volvo_Mesh (LOD0: exterior + glass + interior), HRTC_Volvo_LOD1,
                      HRTC_Volvo_LOD2, lamp objects (Lamp_Head, Lamp_Brake, Lamp_Reverse, Lamp_IndicatorL/R) for BusLights,
                      DoorLeaf for BusDoor, and marker empties (Origin, FrontMarker, UpMarker, DoorMarker, CabinEye, ...)
  HRTC_Wheel.fbx      front wheel (single tyre);  HRTC_WheelRear.fbx  rear dual-tyre wheel (inner tyre toward the bus)
  HRTC_Body_Albedo.png / HRTC_Body_Mask.png        2048² baked body atlas (colour × AO × light grime; R metal, A smooth)
  HRTC_Wheel_Albedo.png / HRTC_Wheel_Mask.png      1024² wheel atlas
  HRTC_Interior_Palette.png                         interior colour swatches (one material)
Materials in the FBX: Body, Lamp, Glass, Windscreen, Interior, Wheel (remapped to URP materials by HRTCBusBuilder.cs).
Blender frame: bus front faces -Y, door side (left in India) is +X, ground at z = 0.
"""
import bpy, bmesh, math, sys, os
from mathutils import Vector, Euler, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "."
PREVIEW = argv[1] if len(argv) > 1 else None
FAST = os.environ.get("BUS_FAST") == "1"          # quick geometry iteration: no bakes
_here = os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("-P") + 1])) if "-P" in sys.argv else os.getcwd()
LIVERY = os.path.join(_here, "livery")              # B4 artwork from hrtc_livery_9600.py (side / front / rear projections)

L2, W2 = 6.0, 1.30
ROOF = 3.62                      # B4: 9600-style taller body (B1 3.52); crown adds ≈ 6 cm; overall ≈ 3.84 m with the low AC pod
FLOOR = 1.15
FRONT_AXLE, REAR_AXLE, WHEEL_R, WHEEL_X = -3.3, 2.7, 0.52, 1.10
BODY_TEX, WHEEL_TEX = (1024, 512) if FAST else (2048, 1024)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
MATS = {}

# ------------------------------------------------------------------ materials (bake sources)
# (name, base colour, metallic, roughness, dirt factor). Dirt factor scales the baked grime.
def mat(name, color, metal=0.0, rough=0.5, dirt=1.0):
    if name in MATS: return MATS[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*color, 1)
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    m["dirt"] = dirt; m["base"] = list(color); m["rough"] = rough; m["metal"] = metal
    m.diffuse_color = (*color, 1)          # viewport/workbench colour (preview renders)
    m.metallic = metal; m.roughness = rough
    MATS[name] = m
    return m

M = dict(
    Paint=mat("Paint", (0.86, 0.87, 0.86), 0.0, 0.30),             # off-white automotive paint (not a mirror)
    LiveryBlue=mat("LiveryBlue", (0.025, 0.085, 0.33), 0.0, 0.30),
    LiveryRed=mat("LiveryRed", (0.55, 0.035, 0.045), 0.0, 0.30),
    Fascia=mat("Fascia", (0.018, 0.018, 0.02), 0.0, 0.16, 0.6),     # gloss black front panel
    Rubber=mat("Rubber", (0.022, 0.022, 0.022), 0.0, 0.86, 0.8),    # seals, flaps, wiper blades, arch liners
    Trim=mat("Trim", (0.075, 0.075, 0.08), 0.0, 0.55, 0.9),         # plastic trim, grille slats, mirror heads
    Alu=mat("Alu", (0.78, 0.78, 0.79), 1.0, 0.22, 0.5),             # handles, mirror glass, bright trim
    Frit=mat("Frit", (0.012, 0.012, 0.014), 0.0, 0.25, 0.2),        # black glazing border / pane joints
    Plate=mat("Plate", (0.92, 0.92, 0.9), 0.0, 0.4, 0.6),
    PlateText=mat("PlateText", (0.02, 0.02, 0.02), 0.0, 0.5, 0.6),
    TapeWhite=mat("TapeWhite", (0.88, 0.88, 0.86), 0.0, 0.42, 0.7),
    TapeYellow=mat("TapeYellow", (0.86, 0.68, 0.05), 0.0, 0.42, 0.7),
    TapeRed=mat("TapeRed", (0.62, 0.04, 0.04), 0.0, 0.42, 0.7),
    Marker=mat("Marker", (0.75, 0.36, 0.03), 0.0, 0.15, 0.4),      # static amber marker lenses
    Underbody=mat("Underbody", (0.05, 0.05, 0.05), 0.0, 0.9, 1.0),
    LED=mat("LED", (1.0, 0.5, 0.05), 0.0, 0.4, 0.0),                # route board text (also emissive in Unity via atlas? no: plain)
    # lamp lenses (separate objects, same atlas; BusLights drives their emission)
    LensClear=mat("LensClear", (0.78, 0.80, 0.83), 0.6, 0.08, 0.3),
    LensRed=mat("LensRed", (0.42, 0.015, 0.02), 0.0, 0.08, 0.3),
    LensAmber=mat("LensAmber", (0.80, 0.38, 0.02), 0.0, 0.08, 0.3),
    LensWhite=mat("LensWhite", (0.86, 0.87, 0.88), 0.0, 0.08, 0.3),
    # not baked
    Glass=mat("Glass", (0.02, 0.025, 0.03), 0.0, 0.03, 0.0),
    Windscreen=mat("Windscreen", (0.05, 0.07, 0.08), 0.0, 0.02, 0.0),
    Interior=mat("Interior", (0.62, 0.6, 0.56), 0.0, 0.7, 0.0),
    Floor=mat("Floor", (0.18, 0.17, 0.16), 0.0, 0.8, 0.0),
    Seat=mat("Seat", (0.08, 0.16, 0.38), 0.0, 0.9, 0.0),
    Dash=mat("Dash", (0.05, 0.05, 0.055), 0.0, 0.6, 0.0),
    Board=mat("Board", (0.01, 0.01, 0.01), 0.0, 0.5, 0.0),
    # wheel
    Tyre=mat("Tyre", (0.032, 0.032, 0.032), 0.0, 0.9, 0.45),
    Sidewall=mat("Sidewall", (0.045, 0.045, 0.045), 0.0, 0.8, 0.6),
    Rim=mat("Rim", (0.70, 0.71, 0.72), 0.85, 0.38, 0.9),            # painted silver steel disc
    Hub=mat("Hub", (0.30, 0.30, 0.31), 0.9, 0.45, 1.0),
    Nut=mat("Nut", (0.80, 0.80, 0.80), 1.0, 0.25, 0.6),
    Drum=mat("Drum", (0.10, 0.09, 0.085), 0.6, 0.7, 1.0),
)
INTERIOR_MATS = ["Interior", "Floor", "Seat", "Dash", "Board", "LED"]
LAMP_MATS = ["LensClear", "LensRed", "LensAmber", "LensWhite"]

def link(ob):
    scene.collection.objects.link(ob)
    return ob

def activate(ob):
    bpy.ops.object.select_all(action="DESELECT")
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)

def apply_all(ob):
    activate(ob)
    for mod in list(ob.modifiers):
        bpy.ops.object.modifier_apply(modifier=mod.name)

def box(name, lo, hi, m, bevel=0.0, seg=3):
    lo, hi = Vector(lo), Vector(hi)
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector(((v.co.x + 0.5) * (hi.x - lo.x) + lo.x, (v.co.y + 0.5) * (hi.y - lo.y) + lo.y, (v.co.z + 0.5) * (hi.z - lo.z) + lo.z))
    bm.to_mesh(me); bm.free()
    ob = link(bpy.data.objects.new(name, me)); ob.data.materials.append(m)
    if bevel > 0:
        mod = ob.modifiers.new("bevel", "BEVEL"); mod.width = bevel; mod.segments = seg; mod.limit_method = "ANGLE"
    return ob

def cylinder(name, r, depth, loc, axis="X", m=None, verts=32, cap=True, r2=None):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=cap, segments=verts, radius1=r, radius2=r if r2 is None else r2, depth=depth)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = link(bpy.data.objects.new(name, me))
    if axis == "X": ob.rotation_euler = Euler((0, math.radians(90), 0))
    if axis == "Y": ob.rotation_euler = Euler((math.radians(90), 0, 0))
    ob.location = loc
    if m: ob.data.materials.append(m)
    return ob

def prism_x(name, pts_yz, x0, x1, m, bevel=0.0):
    """Polygon in the YZ plane extruded along X (side-on shapes)."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    vs = [bm.verts.new((x0, y, z)) for y, z in pts_yz]
    f = bm.faces.new(vs)
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]: v.co.x = x1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    ob = link(bpy.data.objects.new(name, me)); ob.data.materials.append(m)
    if bevel > 0:
        mod = ob.modifiers.new("bevel", "BEVEL"); mod.width = bevel; mod.segments = 2; mod.limit_method = "ANGLE"
    return ob

def prism_y(name, pts_xz, y0, y1, m, bevel=0.0):
    """Polygon in the XZ plane extruded along Y (front/rear shapes)."""
    me = bpy.data.meshes.new(name); bm = bmesh.new()
    vs = [bm.verts.new((x, y0, z)) for x, z in pts_xz]
    f = bm.faces.new(vs)
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    for v in [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]: v.co.y = y1
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    ob = link(bpy.data.objects.new(name, me)); ob.data.materials.append(m)
    if bevel > 0:
        mod = ob.modifiers.new("bevel", "BEVEL"); mod.width = bevel; mod.segments = 2; mod.limit_method = "ANGLE"
    return ob

def text(name, body, size, loc, rot, m, extrude=0.003, res=3):
    cu = bpy.data.curves.new(name, "FONT"); cu.body = body; cu.size = size; cu.extrude = extrude
    cu.resolution_u = res                      # default 12 produced most of the interior triangles (dial numbers, lettering)
    cu.align_x = "CENTER"; cu.align_y = "CENTER"
    ob = link(bpy.data.objects.new(name, cu)); ob.location = loc; ob.rotation_euler = Euler(rot)
    ob.data.materials.append(m)
    return ob

def tube(name, pts, radius, m, res=2):
    cu = bpy.data.curves.new(name, "CURVE"); cu.dimensions = "3D"
    sp = cu.splines.new("NURBS"); sp.points.add(len(pts) - 1)
    for p, c in zip(sp.points, pts): p.co = (*c, 1)
    sp.use_endpoint_u = True; sp.order_u = min(3, len(pts))
    cu.bevel_depth = radius; cu.bevel_resolution = res
    ob = link(bpy.data.objects.new(name, cu)); ob.data.materials.append(m)
    return ob

def boolean(target, cutter, op="DIFFERENCE", solver="EXACT"):
    mod = target.modifiers.new("b_" + cutter.name, "BOOLEAN")
    mod.operation = op; mod.object = cutter; mod.solver = solver
    if solver == "EXACT": mod.use_hole_tolerant = True
    try: mod.material_mode = "TRANSFER"
    except Exception: pass
    return mod

def _bbox(ob):
    cb = [ob.matrix_world @ Vector(c) for c in ob.bound_box]
    return (Vector((min(v.x for v in cb), min(v.y for v in cb), min(v.z for v in cb))),
            Vector((max(v.x for v in cb), max(v.y for v in cb), max(v.z for v in cb))))

def slice_hole(target, cutter):
    """Boolean-free fallback for box-shaped openings: slice the shell on the cutter's bounding planes and delete every
    face inside (outer and inner skin). Square corners; the glass/door panel covers the opening."""
    lo, hi = _bbox(cutter)
    bm = bmesh.new(); bm.from_mesh(target.data)
    for axis, val in ((1, lo.y), (1, hi.y), (2, lo.z), (2, hi.z)):
        no = [0, 0, 0]; no[axis] = 1; co = [0, 0, 0]; co[axis] = val
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
    inside = [f for f in bm.faces if all(lo[i] - 1e-4 <= f.calc_center_median()[i] <= hi[i] + 1e-4 for i in range(3))]
    bmesh.ops.delete(bm, geom=inside, context="FACES")
    bm.to_mesh(target.data); bm.free()

def cut_checked(target, cutter, op="DIFFERENCE"):
    """Apply one boolean now. The exact solver sometimes returns an EMPTY mesh (seen on the driver-window cut), or
    (B4.2) silently pulls the cutter's own faces into the result (a slab standing out of the body). Detect both; retry
    with the float solver; for DIFFERENCE fall back to slicing the hole. Logged so it is visible in the build output."""
    before = target.data.copy()
    tlo, thi = Vector((min(v.co.x for v in before.vertices), min(v.co.y for v in before.vertices), min(v.co.z for v in before.vertices))), \
               Vector((max(v.co.x for v in before.vertices), max(v.co.y for v in before.vertices), max(v.co.z for v in before.vertices)))
    n0 = len(target.data.polygons)
    def broken():
        n1 = len(target.data.polygons)
        if n1 == 0 or (op == "DIFFERENCE" and n1 < n0 * 0.5): return f"{n1} faces"
        if op == "DIFFERENCE":
            out = sum(1 for v in target.data.vertices if any(v.co[i] < tlo[i] - 0.03 or v.co[i] > thi[i] + 0.03 for i in range(3)))
            if out: return f"{out} vertices outside the original body (cutter faces kept)"
        return None
    boolean(target, cutter, op); apply_all(target)
    why = broken()
    if why:
        target.data = before.copy()
        boolean(target, cutter, op, "FLOAT"); apply_all(target)
        why2 = broken()
        if why2 and op == "DIFFERENCE":
            target.data = before.copy(); slice_hole(target, cutter)
            print(f"BOOL {target.name} - {cutter.name}: exact ({why}) and float ({why2}) failed -> sliced hole")
        else:
            print(f"BOOL {target.name} - {cutter.name}: exact solver failed ({why}), float solver -> {len(target.data.polygons)}")
    bpy.data.meshes.remove(before)

def dup(ob, name):
    c = ob.copy(); c.data = ob.data.copy(); c.name = name; link(c)
    c.modifiers.clear()
    return c

def to_mesh(objs):
    """Convert curves/fonts, apply modifiers."""
    for o in objs:
        if o.type in ("CURVE", "FONT"):
            activate(o); bpy.ops.object.convert(target="MESH")
        if o.type == "MESH" and o.modifiers: apply_all(o)

def join(objs, name):
    objs = [o for o in objs if o and o.name in bpy.data.objects]
    to_mesh(objs)
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    ob = bpy.context.active_object; ob.name = name
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return ob

# ------------------------------------------------------------------ body shell
# side silhouette (y, z): raked wraparound windscreen into a roof dome, rounded rear, bumper lips
# B5 (JB3-inspired): strongly raked straight front (≈21° from 1.0 m), short roof cap with a small step up behind the
# front, square rear with a short rolled top
FRONT = [(-5.93, 0.36), (-6.0, 0.52), (-6.04, 0.70), (-6.03, 1.00), (-5.79, 1.62), (-5.52, 2.33), (-5.24, 3.05),
         (-5.10, 3.36), (-4.92, 3.50), (-4.40, 3.57), (-3.30, ROOF)]     # roof "step" as a gentle ramp; slopes must DECREASE rearward (a concave kink broke the shell n-gon)
REAR = [(5.55, ROOF), (5.88, 3.58), (6.01, 3.42), (6.02, 2.2), (6.02, 0.55), (5.94, 0.36)]
profile = FRONT + REAR

def nose_dy(x, y, z):
    """B4.1 plan-view nose rounding: push the front face back toward the corners. Corner set-back grows with height
    (bumper ≈ 0.10 m, windscreen ≈ 0.42 m → wraparound glass) and fades out by y = -5.2 so the sides stay straight."""
    # B5: faceted plan (JB3): straight 45°-ish chamfers on the vertical corners instead of a rounded nose
    if y > 5.4:
        t = max(0.0, min(1.0, (abs(x) - 1.12) / 0.18))
        return -0.12 * t * max(0.0, min(1.0, (y - 5.4) / 0.6))
    t = max(0.0, min(1.0, (abs(x) - 1.02) / 0.28))
    if t <= 0.0 or y > -5.2: return 0.0
    return 0.26 * t * max(0.0, min(1.0, (-5.2 - y) / 0.8))

def nose_mesh(ob, subdiv=0.0):
    """Apply nose_dy to a mesh (optionally subdividing long front edges first so flat faces can bend)."""
    bm = bmesh.new(); bm.from_mesh(ob.data)
    if subdiv > 0:
        long_ = [e for e in bm.edges if e.calc_length() > subdiv and (min(e.verts[0].co.y, e.verts[1].co.y) < -5.2 or max(e.verts[0].co.y, e.verts[1].co.y) > 5.4)
                 and max(abs(e.verts[0].co.x), abs(e.verts[1].co.x)) > 0.75]
        if long_: bmesh.ops.subdivide_edges(bm, edges=long_, cuts=4, use_grid_fill=True)
    for v in bm.verts: v.co.y += nose_dy(v.co.x, v.co.y, v.co.z)
    bm.to_mesh(ob.data); bm.free()

def front_y(z):
    """y of the front surface at height z (centre line)."""
    for (y0, z0), (y1, z1) in zip(FRONT, FRONT[1:]):
        if min(z0, z1) <= z <= max(z0, z1) and abs(z1 - z0) > 1e-6:
            return y0 + (y1 - y0) * (z - z0) / (z1 - z0)
    return -6.0

me = bpy.data.meshes.new("Body"); bm = bmesh.new()
vs = [bm.verts.new((-W2, y, z)) for y, z in profile]
face = bm.faces.new(vs)
ext = bmesh.ops.extrude_face_region(bm, geom=[face])
for v in [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]: v.co.x = W2
bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
# grid cuts so the shell can bend (tumblehome, crown) and booleans get clean edges
def _uniq(vals, gap=0.03):
    out = []
    for v in sorted(vals):
        if not out or v - out[-1] > gap: out.append(v)
    return out
for y in [i * 0.4 - 5.6 for i in range(29)]:
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, y, 0), plane_no=(0, 1, 0))
for x in [i * 0.26 - 1.04 for i in range(9)]:
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(x, 0, 0), plane_no=(1, 0, 0))
for z in (0.9, 1.5, 2.0, 2.6, 3.1, 3.36):
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, z), plane_no=(0, 0, 1))
bm.to_mesh(me); bm.free()
body = link(bpy.data.objects.new("Body", me))
body.data.materials.append(M["Paint"]); body.data.materials.append(M["Interior"])

bev = body.modifiers.new("bevel", "BEVEL")
bev.width = 0.22; bev.segments = 6; bev.limit_method = "ANGLE"; bev.angle_limit = math.radians(30)
apply_all(body)

# tumblehome above the waist + roof crown
for v in body.data.vertices:
    x, y, z = v.co
    t = max(0.0, min(1.0, (z - 2.0) / 1.5))
    v.co.x = x * (1.0 - 0.022 * t)
    if z > ROOF - 0.25:
        v.co.z = z + 0.06 * max(0.0, 1.0 - (x / W2) ** 2) * min(1.0, (z - (ROOF - 0.25)) / 0.25)
# B4.1: extra cuts near the nose AFTER the bevel (cuts before it made the bevel overlap → non-manifold → failed
# booleans), skipping planes that coincide with existing ones, then the rounded nose (before the shell thickness)
_bm = bmesh.new(); _bm.from_mesh(body.data)
for y in _uniq([-5.95 + i * 0.1 for i in range(8)] + [5.55 + i * 0.1 for i in range(5)], 0.03):     # nose + B4.2 tail (clear of the window cutter end at 5.42)
    if any(abs(y - (i * 0.4 - 5.6)) < 0.03 for i in range(29)): continue
    bmesh.ops.bisect_plane(_bm, geom=_bm.verts[:] + _bm.edges[:] + _bm.faces[:], plane_co=(0, y, 0), plane_no=(0, 1, 0))
for x in [sx * (0.83 + i * 0.07) for sx in (1, -1) for i in range(6)]:
    if any(abs(x - (i * 0.26 - 1.04)) < 0.04 for i in range(9)): continue
    bmesh.ops.bisect_plane(_bm, geom=_bm.verts[:] + _bm.edges[:] + _bm.faces[:], plane_co=(x, 0, 0), plane_no=(1, 0, 0))
_bm.to_mesh(body.data); _bm.free()
nose_mesh(body)

# B4.2: larger roof-edge radius (9600 roof): project the roof/side corner region onto a 0.36 m arc
_RR = float(os.environ.get("BUS_RR", "0.24"))   # 0.30+ makes the window-top and windscreen booleans fail (tested)
for v in body.data.vertices:
    cx, cz = W2 * (1.0 - 0.022) - _RR, ROOF - _RR
    dx, dz = abs(v.co.x) - cx, v.co.z - cz
    if dx > 0 and dz > 0:
        d = math.hypot(dx, dz)
        if d > _RR:
            v.co.x = math.copysign(cx + dx * _RR / d, v.co.x); v.co.z = cz + dz * _RR / d
# B5: clean slivers left by the chamfer / bisect cuts before thickening: an even-offset solidify on degenerate faces
# exploded the shell (vertices thrown hundreds of km away) on the faceted JB3 front
_bm = bmesh.new(); _bm.from_mesh(body.data)
bmesh.ops.remove_doubles(_bm, verts=_bm.verts, dist=1e-4)
bmesh.ops.dissolve_degenerate(_bm, dist=1e-4, edges=_bm.edges)
_bm.to_mesh(body.data); _bm.free()
sol = body.modifiers.new("shell", "SOLIDIFY")
sol.thickness = 0.04; sol.offset = -1; sol.material_offset = 1; sol.use_even_offset = False
apply_all(body)
_vs = [v.co for v in body.data.vertices]
assert all(-1.6 < c.x < 1.6 and -6.3 < c.y < 6.3 and 0.0 < c.z < 4.2 for c in _vs), "shell solidify produced vertices outside the body bounds"
surface = dup(body, "SurfaceRef")          # outer skin copy for glass / door panels (intersections)

# ------------------------------------------------------------------ openings
def cutter(name, lo, hi, bevel=0.07):
    c = box(name, lo, hi, M["Rubber"], bevel=bevel, seg=4); apply_all(c); c.hide_render = True
    return c

# B4: passenger glazing starts behind the front arch (panel with the roundel between door and first window),
# taller flush band (2.02-3.36 m); windscreen up to the visor
# B4.1: door and driver window moved 0.6 m back to where the side is flat behind the rounded nose
c_side = [cutter("cut_side_L", (W2 - 0.25, -3.60, 2.02), (W2 + 0.3, 5.42, 3.36)),
          cutter("cut_side_R", (-W2 - 0.3, -4.34, 2.02), (-W2 + 0.25, 5.42, 3.36))]   # driver side: glass right behind the driver window (visibility)
c_driver = cutter("cut_driver", (-W2 - 0.3, -5.14, 2.02), (-W2 + 0.25, -4.40, 3.36))
c_door = cutter("cut_door", (W2 - 0.3, -5.18, 0.46), (W2 + 0.3, -4.32, 3.36), bevel=0.05)   # edge kept off the y = -5.2 cut plane (coplanar faces broke the boolean)
c_rear = cutter("cut_rear", (-0.92, 5.7, 2.32), (0.92, 6.4, 3.24), bevel=0.1)
# B5: large near-rectangular screen on the raked face; cutter follows the face in side view and stops 5 cm short of
# the side walls (keeps a corner pillar), so it never merges with the door / driver openings
WS_Z0, WS_Z1 = 1.22, 3.30
def ws_bottom_z(x): return WS_Z0
WS_TOP = [(1.2, WS_Z1), (0.0, WS_Z1), (-1.2, WS_Z1)]
c_ws = prism_x("cut_ws", [(-6.8, WS_Z0), (front_y(WS_Z0) + 0.32, WS_Z0), (front_y(2.3) + 0.32, 2.3), (front_y(WS_Z1) + 0.32, WS_Z1), (-6.8, WS_Z1)],
               -1.25, 1.25, M["Rubber"], bevel=0.05); apply_all(c_ws); c_ws.hide_render = True
c_arch = []
for y in (FRONT_AXLE, REAR_AXLE):
    a = cylinder("cut_arch", 0.66, 3.2, (0, y, WHEEL_R), "X", M["Rubber"], 48); apply_all(a); c_arch.append(a)

def panel_from(ref, cut, name, inset):
    """The part of the outer skin inside `cut`'s bounding box, pushed `inset` inward (glass / door panels follow the
    curvature). B4.2: slice the skin with the box planes instead of a boolean INTERSECT — on the deformed skin the
    boolean failed silently (solid slabs). The body hole (bevelled cutter) hides the panel's square corners."""
    cb = [cut.matrix_world @ Vector(c) for c in cut.bound_box]
    lo = Vector((min(v.x for v in cb), min(v.y for v in cb), min(v.z for v in cb)))
    hi = Vector((max(v.x for v in cb), max(v.y for v in cb), max(v.z for v in cb)))
    p = dup(ref, name)
    bm = bmesh.new(); bm.from_mesh(p.data)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index != 0], context="FACES")    # outer skin only
    for axis, val in ((1, lo.y), (1, hi.y), (2, lo.z), (2, hi.z), (0, lo.x), (0, hi.x)):
        no = [0, 0, 0]; no[axis] = 1; co = [0, 0, 0]; co[axis] = val
        bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=co, plane_no=no)
    eps = 1e-4
    outside = [f for f in bm.faces if not all(lo[i] - eps <= f.calc_center_median()[i] <= hi[i] + eps for i in range(3))]
    bmesh.ops.delete(bm, geom=outside, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    bm.normal_update()
    for v in bm.verts: v.co -= v.normal * inset
    bm.to_mesh(p.data); bm.free()
    if len(p.data.polygons) == 0: print(f"PANEL {name}: EMPTY")
    return p

glass_side = [panel_from(surface, c, "SideGlass", 0.012) for c in c_side]
glass_driver = panel_from(surface, c_driver, "DriverGlass", 0.012)
if len(glass_driver.data.polygons) == 0:
    # both boolean solvers return nothing for this small cut: a thin pane in the (nearly flat) opening instead
    bpy.data.objects.remove(glass_driver)
    gx = -(W2 * (1.0 - 0.022 * 0.45)) + 0.012
    glass_driver = box("DriverGlass", (gx - 0.004, -5.70, 2.00), (gx + 0.004, -4.94, 3.24), M["Glass"])
    print("BOOL DriverGlass: pane fallback")
glass_ws = panel_from(surface, c_ws, "WindscreenGlass", 0.010)
door_panel = panel_from(surface, c_door, "DoorPanel", 0.004)
for g in glass_side + [glass_driver]: g.data.materials.clear(); g.data.materials.append(M["Glass"])
glass_ws.data.materials.clear(); glass_ws.data.materials.append(M["Windscreen"])

for c in c_side + [c_driver, c_door, c_ws] + c_arch: cut_checked(body, c)      # B4.2: no rear window cut

parts = [body]                 # exterior opaque (baked)
lamps = {k: [] for k in ("Lamp_Head", "Lamp_Brake", "Lamp_Reverse", "Lamp_IndicatorL", "Lamp_IndicatorR")}
interior = []
def P(ob):
    parts.extend(ob if isinstance(ob, list) else [ob]); return ob
def I(ob):
    interior.append(ob); return ob
def Lmp(key, ob):
    lamps[key].append(ob); return ob

# ------------------------------------------------------------------ door leaf (separate object for BusDoor)
# lower panel = paint, upper = glass; rubber frame round the leaf
bm = bmesh.new(); bm.from_mesh(door_panel.data)
for f in bm.faces:
    c = f.calc_center_median()
    f.material_index = 0
door_panel.data.materials.clear()
bm.to_mesh(door_panel.data); bm.free()
door_glass = dup(door_panel, "DoorGlass")
cut_low = box("dcut_low", (0, -7, 1.32), (2, -4, 4), M["Rubber"]); apply_all(cut_low)
cut_high = box("dcut_high", (0, -7, -1), (2, -4, 1.32), M["Rubber"]); apply_all(cut_high)
def keep_side(ob, z0, below):
    """Split at the plane z = z0 and keep one side (robust; the boolean split failed on the taller B4 door)."""
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, z0), plane_no=(0, 0, 1))
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if (v.co.z > z0 + 1e-4 if below else v.co.z < z0 - 1e-4)], context="VERTS")
    bm.to_mesh(ob.data); bm.free()
keep_side(door_panel, 1.32, True)     # keep below 1.32 m
keep_side(door_glass, 1.32, False)    # keep above 1.32 m
door_panel.data.materials.clear(); door_panel.data.materials.append(M["Paint"])
door_glass.data.materials.clear(); door_glass.data.materials.append(M["Glass"])
sol = door_panel.modifiers.new("t", "SOLIDIFY"); sol.thickness = 0.035; sol.offset = -1; apply_all(door_panel)
door_parts = [door_panel, door_glass]
dx = W2 + 0.006
door_parts.append(box("DoorFrameV1", (dx - 0.01, -5.19, 0.47), (dx + 0.012, -5.15, 3.35), M["Rubber"]))
door_parts.append(box("DoorFrameV2", (dx - 0.01, -4.37, 0.47), (dx + 0.012, -4.33, 3.35), M["Rubber"]))
door_parts.append(box("DoorFrameH", (dx - 0.01, -5.19, 1.30), (dx + 0.014, -4.33, 1.345), M["Rubber"]))
door_parts.append(box("DoorFrameTop", (dx - 0.01, -5.19, 3.31), (dx + 0.012, -4.33, 3.35), M["Rubber"]))
door_parts.append(box("DoorHandle", (dx + 0.008, -4.42, 1.12), (dx + 0.03, -4.39, 1.30), M["Alu"], bevel=0.008))
door_parts.append(box("DoorLowerSeal", (dx - 0.01, -5.19, 0.47), (dx + 0.012, -4.33, 0.50), M["Rubber"]))

# ------------------------------------------------------------------ glazing details
GX = W2 - 0.035                     # approximate glass x after tumblehome at window height
for s in (1, -1):
    # pane joints (black frit) on the flush band, slightly outside the glass
    # B4: flush band — thin black joints only (no sliding sections: sealed AC coach glazing)
    for y in ((-3.95, -2.12, -0.28, 1.56, 3.40) if s < 0 else (-2.12, -0.28, 1.56, 3.40)):     # (door side starts at -3.60)
        P(box("PaneJoint", (s * (GX + 0.004) - 0.006, y - 0.02, 2.03), (s * (GX + 0.004) + 0.006, y + 0.02, 3.35), M["Frit"]))
# wipers parked on the lower windscreen (arm + blade)
for x0, x1 in ((-1.02, -0.18), (0.02, 0.86)):
    zb = 1.30
    yb = front_y(zb) - 0.035
    P(box("WiperBlade", (x0, yb - 0.012, zb - 0.012), (x1, yb + 0.012, zb + 0.012), M["Rubber"]))
    P(tube("WiperArm", [(x0 + 0.08, yb + 0.01, 1.36), ((x0 + x1) / 2, yb - 0.01, zb + 0.02), (x1 - 0.05, yb - 0.01, zb + 0.015)], 0.009, M["Trim"]))

# ------------------------------------------------------------------ livery (original HRTC-style scheme)
SX = W2 + 0.002
def band(name, y0, y1, z0, z1, m, sides=(1, -1), dz=0.0):
    out = []
    for s in sides:
        out.append(prism_x(name, [(y0, z0), (y1, z0 + dz), (y1, z1 + dz), (y0, z1)], s * (SX - 0.004), s * (SX + 0.002), m))
    return out
# B4: the body colours come from the projected livery artwork (Paint material, see grime_nodes); no geometry bands
M["Paint"]["livery"] = 1
M["Paint"]["base"] = [0.0044, 0.0319, 0.0222]     # #0E3229 in linear (fallback / roof)
M["Paint"].diffuse_color = (0.0044, 0.0319, 0.0222, 1)

# ------------------------------------------------------------------ luggage bays, panel gaps, handles
for s in (1, -1):
    xs = s * (W2 + 0.003)
    for y0, y1 in ((-2.55, -1.05), (-0.98, 0.52), (0.59, 1.98)):
        for (a, b, c0, c1) in ((y0, y0 + 0.008, 0.50, 1.58), (y1 - 0.008, y1, 0.50, 1.58), (y0, y1, 1.575, 1.585), (y0, y1, 0.50, 0.51)):
            P(box("BayGap", (xs - 0.004, a, c0), (xs + 0.002, b, c1), M["Frit"]))
        P(box("BayHandle", (xs - 0.002, (y0 + y1) / 2 - 0.10, 0.62), (xs + 0.012, (y0 + y1) / 2 + 0.10, 0.665), M["Alu"], bevel=0.006))
        P(box("BayHinge", (xs - 0.002, y0 + 0.05, 1.55), (xs + 0.008, y1 - 0.05, 1.565), M["Trim"]))
    # engine-bay / battery doors behind the rear axle
    for (a, b) in ((3.55, 3.56), (5.30, 5.31)):
        P(box("RearBayGap", (xs - 0.004, a, 0.50), (xs + 0.002, b, 1.58), M["Frit"]))
    for i in range(9):
        z = 0.72 + i * 0.085
        P(box("SideLouver", (xs - 0.002, 4.05, z), (xs + 0.008, 5.10, z + 0.035), M["Trim"]))
    # side marker lamps (static amber) and side repeaters (indicators, BusLights)
    for y in (-1.2, 1.2, 4.0, 5.7):
        P(box("SideMarker", (xs - 0.004, y - 0.05, 0.43), (xs + 0.012, y + 0.05, 0.48), M["Marker"], bevel=0.005))
    Lmp("Lamp_IndicatorL" if s > 0 else "Lamp_IndicatorR",
        box("SideRepeater", (xs - 0.004, -4.02, 1.72), (xs + 0.014, -3.88, 1.79), M["LensAmber"], bevel=0.008))
    # conspicuity tape (yellow, sides) in segments
    y = -4.6
    while y < 5.6:
        if not any(y < ya + 0.80 and y + 0.30 > ya - 0.80 for ya in (FRONT_AXLE, REAR_AXLE)):   # whole segment clear of the arches
            P(box("TapeY", (xs - 0.002, y, 0.40), (xs + 0.004, y + 0.30, 0.44), M["TapeYellow"]))
        y += 0.55
    # arch lips (rubber flare round the wheel openings)
    for ya in (FRONT_AXLE, REAR_AXLE):
        lip = cylinder("ArchLip", 0.70, 0.05, (s * (W2 - 0.005), ya, WHEEL_R), "X", M["Rubber"], 48, cap=False)
        apply_all(lip); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        inner = cylinder("ArchLipIn", 0.66, 0.05, (s * (W2 - 0.005), ya, WHEEL_R), "X", M["Rubber"], 48, cap=False)
        apply_all(inner); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        lj = join([lip, inner], "ArchLipJ")
        bm = bmesh.new(); bm.from_mesh(lj.data)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < WHEEL_R - 0.12], context="VERTS")
        bm.to_mesh(lj.data); bm.free()
        P(lj)
    # mud flaps behind each wheel
    for ya, w in ((FRONT_AXLE, 0.30), (REAR_AXLE, 0.60)):
        x0, x1 = sorted((s * (WHEEL_X + 0.15), s * (WHEEL_X + 0.15 - w)))
        P(box("MudFlap", (x0, ya + 0.64, 0.12), (x1, ya + 0.655, 0.60), M["Rubber"]))

# arch liners (inward-facing half cylinders)
for y in (FRONT_AXLE, REAR_AXLE):
    ob = cylinder("ArchLiner", 0.68, 2.56, (0, y, WHEEL_R), "X", M["Rubber"], 40, cap=False)
    apply_all(ob); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < WHEEL_R - 0.05], context="VERTS")
    for f in bm.faces: f.normal_flip()
    bm.to_mesh(ob.data); bm.free()
    P(ob)
# underbody (hides the shell bottom; chassis rails)
P(box("Underbody", (-1.05, -5.6, 0.30), (1.05, 5.6, 0.37), M["Underbody"]))
for x in (-0.55, 0.55):
    P(box("ChassisRail", (x - 0.06, -5.0, 0.22), (x + 0.06, 5.2, 0.32), M["Underbody"]))

# ------------------------------------------------------------------ front
FY = -6.0
fy = lambda z: front_y(z)
# B4 (9600-inspired, brand-neutral): the black mask and mint fascia are in the livery artwork; geometry adds
# angular LED lamp clusters at the corners (snapped onto the curved skin), a recessed grille and the bumper.
from mathutils.bvhtree import BVHTree
_bvh = BVHTree.FromObject(surface, bpy.context.evaluated_depsgraph_get())
def skin_y(x, z):
    """y of the outer front skin at (x, z), found by a ray from in front of the bus."""
    hit = _bvh.ray_cast(Vector((x, -7.5, z)), Vector((0, 1, 0)))
    return hit[0].y if hit[0] is not None else front_y(z)
def on_skin(ob, proud=0.0):
    """Shift every vertex so the part's back plane (y = 0) sits on the skin; the part extends to -y (outward)."""
    for v in ob.data.vertices:
        v.co.y = skin_y(v.co.x, v.co.z) - proud + v.co.y
    return ob
def disc_pts(cx, cz, r, n=18): return [(cx + r * math.cos(2 * math.pi * k / n), cz + r * math.sin(2 * math.pi * k / n)) for k in range(n)]
def front_prism(name, pts_xz, depth, m, proud=0.0, bevel=0.0):
    ob = prism_y(name, pts_xz, -depth, 0.0, m)
    apply_all(ob)
    # subdivide long edges so the part bends with the corner radius
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.calc_length() > 0.12], cuts=6, use_grid_fill=True)
    bm.to_mesh(ob.data); bm.free()
    on_skin(ob, proud)
    if bevel > 0:
        mod = ob.modifiers.new("bevel", "BEVEL"); mod.width = bevel; mod.segments = 2; mod.limit_method = "ANGLE"
    return ob
def disc_pts(cx, cz, r, n=18): return [(cx + r * math.cos(2 * math.pi * k / n), cz + r * math.sin(2 * math.pi * k / n)) for k in range(n)]
# B5 JB3-inspired face (brand-neutral): large screen on the raked faceted front, plain bright bar under it, small
# low headlamp clusters at the corners, narrow bumper with small fog lamps. No badges.
P(front_prism("BrightBar", [(-0.95, 1.105), (0.95, 1.105), (0.95, 1.128), (-0.95, 1.128)], 0.008, M["Alu"], 0.012))
for s in (1, -1):
    def mx(pts): return pts if s > 0 else [(-x, z) for x, z in reversed(pts)]
    P(front_prism("LampHousing", mx([(0.74, 0.64), (1.19, 0.66), (1.22, 0.92), (0.80, 0.90)]), 0.03, M["Trim"], 0.0, 0.006))
    for x in (0.88, 1.03):
        P(front_prism("ProjectorBezel", disc_pts(s * x, 0.775, 0.058), 0.010, M["Alu"], 0.030))
        Lmp("Lamp_Head", front_prism("Projector", disc_pts(s * x, 0.775, 0.045), 0.008, M["LensClear"], 0.038))
    Lmp("Lamp_Head", front_prism("DRL", mx([(0.80, 0.875), (1.17, 0.89), (1.17, 0.905), (0.80, 0.892)]), 0.008, M["LensWhite"], 0.036))
    Lmp("Lamp_IndicatorL" if s > 0 else "Lamp_IndicatorR",
        front_prism("FrontIndicator", mx([(1.13, 0.68), (1.20, 0.685), (1.21, 0.86), (1.14, 0.855)]), 0.008, M["LensAmber"], 0.036))
    P(front_prism("FogBezel", disc_pts(s * 0.98, 0.47, 0.042), 0.010, M["Trim"], 0.044))
    P(front_prism("FogLens", disc_pts(s * 0.98, 0.47, 0.032), 0.008, M["LensClear"], 0.052))
    P(box("RoofMarker", (s * 0.95 - 0.06, -4.20, ROOF + 0.02), (s * 0.95 + 0.06, -4.08, ROOF + 0.06), M["Marker"], bevel=0.01))
P(front_prism("Plate", [(-0.26, 0.58), (0.26, 0.58), (0.26, 0.695), (-0.26, 0.695)], 0.006, M["Plate"], 0.042))
_py = skin_y(0.0, 0.64)
P(text("PlateText", "HP 68 A 4021", 0.075, (0, _py - 0.05, 0.637), (math.radians(90), 0, 0), M["PlateText"], extrude=0.001))
# narrow bumper (body colour, livery) and rubber lip
P(front_prism("FrontBumper", [(-1.22, 0.39), (1.22, 0.39), (1.22, 0.56), (-1.22, 0.56)], 0.12, M["Paint"], 0.03, 0.02))
P(front_prism("BumperLip", [(-1.20, 0.345), (1.20, 0.345), (1.20, 0.395), (-1.20, 0.395)], 0.16, M["Rubber"], 0.035, 0.012))
# "HRTC" on the black band above the screen, lying on the raked face
_z0 = 3.42; _ya = skin_y(0.0, _z0 - 0.03); _yb = skin_y(0.0, _z0 + 0.03)
_tilt = math.atan2(_yb - _ya, 0.06)
P(text("VisorHRTC", "HRTC", 0.11, (0, skin_y(0.0, _z0) - 0.012, _z0), (math.radians(90) - _tilt, 0, 0), M["TapeWhite"], extrude=0.002))

# destination LED board behind the top of the windscreen
I(box("RouteBoard", (-0.98, fy(3.18) + 0.06, 3.02), (0.98, fy(3.18) + 0.10, 3.28), M["Board"]))
I(text("RouteText", "DHARAMSHALA  -  KANGRA", 0.11, (0, fy(3.18) + 0.055, 3.15), (math.radians(90) - 0.3, 0, 0), M["LED"], extrude=0.001))
# rabbit-ear mirrors
for s in (1, -1):
    P(tube("MirrorArm", [(s * 1.12, -4.75, 3.50), (s * 1.34, -5.35, 3.56), (s * 1.44, -6.08, 3.32), (s * 1.42, -6.32, 2.98)], 0.024, M["Trim"]))
    P(box("MirrorHead", (s * 1.42 - 0.14, -6.50, 2.40), (s * 1.42 + 0.14, -6.38, 2.99), M["Trim"], bevel=0.04, seg=4))
    P(box("MirrorGlass", (s * 1.42 - 0.115, -6.385, 2.44), (s * 1.42 + 0.115, -6.37, 2.95), M["Alu"]))

# ------------------------------------------------------------------ rear (B4.2: 9600-inspired rear face, brand-neutral)
# solid upper panel (no rear window), rounded corner pillars (tail_dy in nose_dy), tall LED tail clusters with round
# elements, engine hatch with two bright slots, wide low bumper with a red reflector strip. Parts snap onto the skin.
RY = 6.02
def rear_skin_y(x, z):
    hit = _bvh.ray_cast(Vector((x, 7.5, z)), Vector((0, -1, 0)))
    return hit[0].y if hit[0] is not None else RY
def rear_prism(name, pts_xz, depth, m, proud=0.0, bevel=0.0):
    ob = prism_y(name, pts_xz, 0.0, depth, m); apply_all(ob)
    bm = bmesh.new(); bm.from_mesh(ob.data)
    bmesh.ops.subdivide_edges(bm, edges=[e for e in bm.edges if e.calc_length() > 0.12], cuts=6, use_grid_fill=True)
    bm.to_mesh(ob.data); bm.free()
    for v in ob.data.vertices: v.co.y = rear_skin_y(v.co.x, v.co.z) + proud + v.co.y - depth
    if bevel > 0:
        mod = ob.modifiers.new("bevel", "BEVEL"); mod.width = bevel; mod.segments = 2; mod.limit_method = "ANGLE"
    return ob
def disc_pts(cx, cz, r, n=18): return [(cx + r * math.cos(2 * math.pi * k / n), cz + r * math.sin(2 * math.pi * k / n)) for k in range(n)]
# B5 JB3-inspired rear (brand-neutral): full-height curved C-shaped lamp blades at both corners (brake/tail), round
# indicator / static / reverse elements in their lower part, a plain oval bar, five horizontal slats on the engine
# hatch, and a solid dark band across the top with the high-mounted stop lamp.
for s in (1, -1):
    def mx(pts): return pts if s > 0 else [(-x, z) for x, z in reversed(pts)]
    Lmp("Lamp_Brake", rear_prism("TailBlade", mx([(1.14, 0.62), (1.30, 0.62), (1.30, 3.28), (1.22, 3.28), (1.10, 3.05), (1.02, 2.40),
                                                   (1.00, 1.60), (1.04, 0.95)]), 0.03, M["LensRed"], 0.0, 0.008))
    Lmp("Lamp_IndicatorL" if s > 0 else "Lamp_IndicatorR", rear_prism("TailRoundInd", disc_pts(s * 1.17, 1.15, 0.065), 0.012, M["LensAmber"], 0.032))
    P(rear_prism("TailRoundMid", disc_pts(s * 1.17, 0.97, 0.065), 0.012, M["LensClear"], 0.032))
    Lmp("Lamp_Reverse", rear_prism("TailRoundRev", disc_pts(s * 1.17, 0.79, 0.065), 0.012, M["LensWhite"], 0.032))
    for zc in (1.15, 0.97, 0.79):
        P(rear_prism("TailRoundBezel", disc_pts(s * 1.17, zc, 0.077), 0.010, M["Alu"], 0.026))
    P(box("RoofMarkerRear", (s * 0.95 - 0.06, 5.08, ROOF + 0.02), (s * 0.95 + 0.06, 5.20, ROOF + 0.06), M["LensRed"], bevel=0.01))
# engine hatch outline
for pts in ([(-0.92, 1.93), (0.92, 1.93), (0.92, 1.945), (-0.92, 1.945)], [(-0.92, 0.60), (0.92, 0.60), (0.92, 0.615), (-0.92, 0.615)],
            [(-0.935, 0.60), (-0.92, 0.60), (-0.92, 1.945), (-0.935, 1.945)], [(0.92, 0.60), (0.935, 0.60), (0.935, 1.945), (0.92, 1.945)]):
    P(rear_prism("HatchGap", pts, 0.004, M["Frit"], 0.002))
# five horizontal slats on a dark recess at the top of the hatch
P(rear_prism("SlatBack", [(-0.82, 1.40), (0.82, 1.40), (0.82, 1.90), (-0.82, 1.90)], 0.006, M["Frit"], 0.004, 0.01))
for k in range(5):
    zc = 1.46 + k * 0.10
    P(rear_prism("RearSlat", [(-0.78, zc - 0.017), (0.78, zc - 0.017), (0.78, zc + 0.017), (-0.78, zc + 0.017)], 0.010, M["Trim"], 0.010))
# plain oval bar (no badge) on the black upper panel
_ov = [(0.70 * math.cos(2 * math.pi * k / 28), 2.24 + 0.075 * math.sin(2 * math.pi * k / 28)) for k in range(28)]
P(rear_prism("OvalBar", _ov, 0.010, M["Alu"], 0.008))
# solid dark band across the top with the high-mounted stop lamp
P(rear_prism("RearTopBand", [(-0.95, 3.28), (0.95, 3.28), (0.95, 3.50), (-0.95, 3.50)], 0.006, M["Frit"], 0.004, 0.01))
Lmp("Lamp_Brake", rear_prism("HighStop", [(-0.35, 3.37), (0.35, 3.37), (0.35, 3.42), (-0.35, 3.42)], 0.008, M["LensRed"], 0.012))
# wide low bumper (body colour, livery), rubber lip, red reflector strip in segments
P(rear_prism("RearBumper", [(-1.22, 0.375), (1.22, 0.375), (1.22, 0.58), (-1.22, 0.58)], 0.14, M["Paint"], 0.04, 0.02))
P(rear_prism("RearBumperLip", [(-1.20, 0.34), (1.20, 0.34), (1.20, 0.385), (-1.20, 0.385)], 0.16, M["Rubber"], 0.045))
for x0 in (-1.05, -0.55, 0.05, 0.55):
    P(rear_prism("RearReflectorStrip", [(x0, 0.49), (x0 + 0.46, 0.49), (x0 + 0.46, 0.52), (x0, 0.52)], 0.004, M["TapeRed"], 0.044))
P(rear_prism("RearPlate", [(-0.26, 0.64), (0.26, 0.64), (0.26, 0.755), (-0.26, 0.755)], 0.006, M["Plate"], 0.004))
_ry = rear_skin_y(0.0, 0.70)
P(text("RearPlateText", "HP 68 A 4021", 0.075, (0, _ry + 0.012, 0.697), (math.radians(90), 0, math.radians(180)), M["PlateText"], extrude=0.001))
P(tube("Exhaust", [(-0.90, 5.2, 0.33), (-0.90, 5.9, 0.31), (-0.90, 6.0, 0.29)], 0.045, M["Hub"]))

# ------------------------------------------------------------------ roof
# B4: low, faired AC pod (overall height ≈ 3.84 m)
# B4.2: low faired AC unit blended into the roof line (tapered ends, 13 cm high)
P(prism_x("RoofAC", [(-1.3, ROOF + 0.03), (-0.5, ROOF + 0.15), (3.3, ROOF + 0.15), (4.2, ROOF + 0.03)], -0.90, 0.90, M["Paint"], bevel=0.05))
for y0 in (-0.35, 1.55):
    P(box("ACGrille", (-0.62, y0, ROOF + 0.148), (0.62, y0 + 1.6, ROOF + 0.156), M["Frit"]))
    for i in range(7):
        y = y0 + 0.1 + i * 0.21
        P(box("ACSlat", (-0.60, y, ROOF + 0.153), (0.60, y + 0.08, ROOF + 0.162), M["Trim"]))
for y in (-3.4, 4.6):
    P(box("RoofHatch", (-0.36, y - 0.32, ROOF + 0.02), (0.36, y + 0.32, ROOF + 0.09), M["Trim"], bevel=0.025))
P(box("Antenna", (0.4, -4.2, ROOF + 0.05), (0.43, -4.17, ROOF + 0.22), M["Trim"]))

# ------------------------------------------------------------------ interior (B2: Tools/Blender/hrtc_interior.py)
_here = os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("-P") + 1])) if "-P" in sys.argv else os.getcwd()
exec(open(os.path.join(_here, "hrtc_interior.py")).read())

# ------------------------------------------------------------------ assemble
for o in (surface, *c_side, c_driver, c_door, c_rear, c_ws, *c_arch, cut_low, cut_high): bpy.data.objects.remove(o)
exterior = join(parts, "Exterior")
lamp_obs = {k: join(v, k) for k, v in lamps.items()}
door = join(door_parts, "DoorLeaf")
glass = join(glass_side + [glass_driver, glass_ws], "Glazing")
# inner skin of the body shell (walls / ceiling lining) belongs to the cabin bake
_bm = bmesh.new(); _bm.from_mesh(exterior.data)
_ii = [i for i, sl in enumerate(exterior.material_slots) if sl.material and sl.material.name == "Interior"]
_shell = dup(exterior, "ShellInner")
_bm2 = bmesh.new(); _bm2.from_mesh(_shell.data)
bmesh.ops.delete(_bm2, geom=[f for f in _bm2.faces if f.material_index not in _ii], context="FACES"); _bm2.to_mesh(_shell.data); _bm2.free()
bmesh.ops.delete(_bm, geom=[f for f in _bm.faces if f.material_index in _ii], context="FACES"); _bm.to_mesh(exterior.data); _bm.free()
cabin_static = join([cabin_static, _shell], "Interior_Cabin")

# ------------------------------------------------------------------ UVs and bakes
def smart_uv(obs, margin):
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=margin, area_weight=0.0, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode="OBJECT")

def grime_nodes(m, axles, wheel=False):
    """Replace a material's surface with Emission(colour or value) for baking. Returns (albedo, rough, metal) sockets setter."""
    nt = m.node_tree
    base = tuple(m.get("base", (0.5, 0.5, 0.5)))[:3]          # stored at creation (a previous bake replaces the nodes)
    rough = float(m.get("rough", 0.5)); metal = float(m.get("metal", 0.0))
    dirt = float(m.get("dirt", 1.0))
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    geo = nt.nodes.new("ShaderNodeNewGeometry")
    sep = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Position"], sep.inputs[0])
    # height term: grime grows toward the road (below ≈ 1.3 m)
    h = nt.nodes.new("ShaderNodeMapRange"); h.inputs[1].default_value = 0.25 if not wheel else -0.6; h.inputs[2].default_value = 1.35 if not wheel else 0.6
    h.inputs[3].default_value = 1.0; h.inputs[4].default_value = 0.0; h.clamp = True
    nt.links.new(sep.outputs[2] if not wheel else sep.outputs[2], h.inputs[0])
    pw = nt.nodes.new("ShaderNodeMath"); pw.operation = "POWER"; pw.inputs[1].default_value = 1.6
    nt.links.new(h.outputs[0], pw.inputs[0])
    total = pw.outputs[0]
    # wheel-arch spray: distance (y, z) to each axle
    for ya in axles:
        comb = nt.nodes.new("ShaderNodeCombineXYZ"); comb.inputs[0].default_value = 0; comb.inputs[1].default_value = ya; comb.inputs[2].default_value = WHEEL_R
        sub = nt.nodes.new("ShaderNodeVectorMath"); sub.operation = "SUBTRACT"
        nt.links.new(geo.outputs["Position"], sub.inputs[0]); nt.links.new(comb.outputs[0], sub.inputs[1])
        msk = nt.nodes.new("ShaderNodeVectorMath"); msk.operation = "MULTIPLY"; msk.inputs[1].default_value = (0, 1, 1)
        nt.links.new(sub.outputs[0], msk.inputs[0])
        ln = nt.nodes.new("ShaderNodeVectorMath"); ln.operation = "LENGTH"; nt.links.new(msk.outputs[0], ln.inputs[0])
        mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs[1].default_value = 0.62; mr.inputs[2].default_value = 1.35
        mr.inputs[3].default_value = 0.7; mr.inputs[4].default_value = 0.0; mr.clamp = True
        nt.links.new(ln.outputs["Value"], mr.inputs[0])
        add = nt.nodes.new("ShaderNodeMath"); add.operation = "ADD"; add.use_clamp = True
        nt.links.new(total, add.inputs[0]); nt.links.new(mr.outputs[0], add.inputs[1]); total = add.outputs[0]
    # breakup noise so it is not a clean gradient
    noise = nt.nodes.new("ShaderNodeTexNoise"); noise.inputs["Scale"].default_value = 2.5 if not wheel else 9.0; noise.inputs["Detail"].default_value = 8.0
    nt.links.new(geo.outputs["Position"], noise.inputs["Vector"])
    nm = nt.nodes.new("ShaderNodeMapRange"); nm.inputs[1].default_value = 0.35; nm.inputs[2].default_value = 0.7; nm.inputs[3].default_value = 0.45; nm.inputs[4].default_value = 1.25
    nt.links.new(noise.outputs["Fac"], nm.inputs[0])
    mul = nt.nodes.new("ShaderNodeMath"); mul.operation = "MULTIPLY"; nt.links.new(total, mul.inputs[0]); nt.links.new(nm.outputs[0], mul.inputs[1])
    amt = nt.nodes.new("ShaderNodeMath"); amt.operation = "MULTIPLY"; amt.inputs[1].default_value = 0.42 * dirt; amt.use_clamp = True
    nt.links.new(mul.outputs[0], amt.inputs[0])
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    pat = None
    if float(m.get("pattern", 0)) > 0:
        # woven fabric / vinyl grain: fine noise + weave waves, ±12 %
        wv = nt.nodes.new("ShaderNodeTexWave"); wv.inputs["Scale"].default_value = 160.0; wv.inputs["Distortion"].default_value = 2.0
        nz = nt.nodes.new("ShaderNodeTexNoise"); nz.inputs["Scale"].default_value = 90.0; nz.inputs["Detail"].default_value = 4.0
        nt.links.new(geo.outputs["Position"], wv.inputs["Vector"]); nt.links.new(geo.outputs["Position"], nz.inputs["Vector"])
        mxp = nt.nodes.new("ShaderNodeMath"); mxp.operation = "MULTIPLY"
        nt.links.new(wv.outputs["Fac"], mxp.inputs[0]); nt.links.new(nz.outputs["Fac"], mxp.inputs[1])
        mrp = nt.nodes.new("ShaderNodeMapRange"); mrp.inputs[1].default_value = 0.0; mrp.inputs[2].default_value = 0.5
        k = 0.12 * float(m.get("pattern", 1)); mrp.inputs[3].default_value = 1.0 - k; mrp.inputs[4].default_value = 1.0 + k
        nt.links.new(mxp.outputs[0], mrp.inputs[0]); pat = mrp.outputs[0]
    liv = livery_nodes(nt, geo) if float(m.get("livery", 0)) > 0 else None
    return dict(nt=nt, em=em, amt=amt.outputs[0], base=base, rough=rough, metal=metal, pat=pat, liv=liv)

def livery_nodes(nt, geo):
    """B4: planar projections of the livery artwork. Side images map (y, z), front/rear map (x, z); the face normal
    picks (and at rounded corners blends) the projection. Roof faces take the base dark green."""
    def math_(op, a, b=None, clamp=False):
        n = nt.nodes.new("ShaderNodeMath"); n.operation = op; n.use_clamp = clamp
        for k, v in enumerate((a, b)):
            if v is None: continue
            if isinstance(v, (int, float)): n.inputs[k].default_value = v
            else: nt.links.new(v, n.inputs[k])
        return n.outputs[0]
    pos = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Position"], pos.inputs[0])
    nor = nt.nodes.new("ShaderNodeSeparateXYZ"); nt.links.new(geo.outputs["Normal"], nor.inputs[0])
    x, y, z = pos.outputs[0], pos.outputs[1], pos.outputs[2]
    nx, ny, nz = nor.outputs[0], nor.outputs[1], nor.outputs[2]
    v = math_("DIVIDE", z, 4.0)
    def img(fname, u):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(os.path.join(LIVERY, fname), check_existing=True)
        t.extension = "EXTEND"; t.interpolation = "Cubic"
        c = nt.nodes.new("ShaderNodeCombineXYZ"); nt.links.new(u, c.inputs[0]); nt.links.new(v, c.inputs[1])
        nt.links.new(c.outputs[0], t.inputs["Vector"]); return t.outputs["Color"]
    side_l = img("Livery_SideL.png", math_("DIVIDE", math_("ADD", y, 6.1), 12.2))          # +x side: front at u = 0
    side_r = img("Livery_SideR.png", math_("DIVIDE", math_("SUBTRACT", 6.1, y), 12.2))     # -x side: front at u = 1
    front = img("Livery_Front.png", math_("DIVIDE", math_("ADD", x, 1.35), 2.7))           # seen from the front: +x on the right
    rear = img("Livery_Rear.png", math_("DIVIDE", math_("SUBTRACT", 1.35, x), 2.7))        # seen from the rear: -x on the right
    def mix(fac, a, b):
        n = nt.nodes.new("ShaderNodeMix"); n.data_type = "RGBA"; nt.links.new(fac, n.inputs["Factor"])
        for k, val in (("A", a), ("B", b)):
            if isinstance(val, tuple): n.inputs[k].default_value = val
            else: nt.links.new(val, n.inputs[k])
        return n.outputs["Result"]
    side = mix(math_("GREATER_THAN", nx, 0.0), side_r, side_l)
    fr = mix(math_("GREATER_THAN", ny, 0.0), front, rear)       # ny < 0 → front
    # weights: sharpened |n| components (rounded corners blend over a few degrees, flat panels are pure)
    wx = math_("POWER", math_("ABSOLUTE", nx), 6.0); wy = math_("POWER", math_("ABSOLUTE", ny), 6.0); wz = math_("POWER", math_("ABSOLUTE", nz), 6.0)
    sxy = math_("ADD", wx, wy)
    col = mix(math_("DIVIDE", wy, math_("MAXIMUM", sxy, 1e-4)), side, fr)
    roof = (0.0044, 0.0319, 0.0222, 1.0)
    return mix(math_("DIVIDE", wz, math_("MAXIMUM", math_("ADD", sxy, wz), 1e-4)), col, roof)

def set_bake_output(info, mode):
    nt, em = info["nt"], info["em"]
    for l in list(em.inputs["Color"].links): nt.links.remove(l)
    if mode == "albedo":
        mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"
        mix.inputs["A"].default_value = (*info["base"], 1); mix.inputs["B"].default_value = (0.50, 0.45, 0.37, 1)   # road dust
        if info.get("liv") is not None: nt.links.new(info["liv"], mix.inputs["A"])          # B4 livery artwork
        if info.get("pat") is not None:
            mul = nt.nodes.new("ShaderNodeMix"); mul.data_type = "RGBA"; mul.blend_type = "MULTIPLY"
            mul.inputs["Factor"].default_value = 1.0; mul.inputs["A"].default_value = (*info["base"], 1)
            cmb = nt.nodes.new("ShaderNodeCombineColor"); nt.links.new(info["pat"], cmb.inputs[0]); nt.links.new(info["pat"], cmb.inputs[1]); nt.links.new(info["pat"], cmb.inputs[2])
            nt.links.new(cmb.outputs[0], mul.inputs["B"]); nt.links.new(mul.outputs["Result"], mix.inputs["A"])
        nt.links.new(info["amt"], mix.inputs["Factor"]); nt.links.new(mix.outputs["Result"], em.inputs["Color"])
    elif mode == "rough":
        mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs[1].default_value = 0; mr.inputs[2].default_value = 1
        mr.inputs[3].default_value = info["rough"]; mr.inputs[4].default_value = 0.92
        nt.links.new(info["amt"], mr.inputs[0]); nt.links.new(mr.outputs[0], em.inputs["Color"])
    elif mode == "metal":
        em.inputs["Color"].default_value = (info["metal"],) * 3 + (1,)

def bake(obs, mats, size, prefix, axles, wheel=False, ao_distance=1.0):
    """Bake albedo (colour + dust), roughness, metallic, AO for `obs` into one atlas; return image names."""
    scene.world = scene.world or bpy.data.worlds.new("W")
    scene.world.light_settings.distance = ao_distance     # interiors: short distance, else the enclosed cabin bakes almost black
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 1
    imgs = {}
    for kind in ("albedo", "rough", "metal", "ao"):
        imgs[kind] = bpy.data.images.new(f"{prefix}_{kind}", size, size, alpha=False, float_buffer=False)
        if kind != "albedo": imgs[kind].colorspace_settings.name = "Non-Color"
    infos = {m.name: grime_nodes(m, axles, wheel) for m in mats}
    def target(img):
        for m in mats:
            nt = m.node_tree
            n = nt.nodes.get("BakeTarget") or nt.nodes.new("ShaderNodeTexImage")
            n.name = "BakeTarget"; n.image = img; nt.nodes.active = n
    bpy.ops.object.select_all(action="DESELECT")
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[0]
    for kind in ("albedo", "rough", "metal"):
        for info in infos.values(): set_bake_output(info, kind)
        target(imgs[kind])
        bpy.ops.object.bake(type="EMIT", margin=6, use_clear=True)
    target(imgs["ao"])
    scene.cycles.samples = 16 if FAST else 48
    scene.world = scene.world or bpy.data.worlds.new("W")
    bpy.ops.object.bake(type="AO", margin=6, use_clear=True)
    return imgs

def save_combined(imgs, prefix, size):
    import numpy as np
    def arr(i): return np.array(i.pixels[:], dtype=np.float32).reshape(size, size, 4)
    alb, ro, me, ao = arr(imgs["albedo"]), arr(imgs["rough"]), arr(imgs["metal"]), arr(imgs["ao"])
    aov = np.clip(ao[..., :1], 0, 1) ** 0.55 * 0.75 + 0.25          # soft AO, never pitch black
    base = alb.copy(); base[..., :3] = np.clip(alb[..., :3] * aov, 0, 1); base[..., 3] = 1
    mask = np.zeros_like(alb); mask[..., 0] = me[..., 0]; mask[..., 1] = aov[..., 0]; mask[..., 2] = 0; mask[..., 3] = 1.0 - ro[..., 0]
    for name, data, cs in ((f"{prefix}_Albedo", base, "sRGB"), (f"{prefix}_Mask", mask, "Non-Color")):
        im = bpy.data.images.new(name, size, size, alpha=True)
        im.colorspace_settings.name = cs
        im.pixels[:] = data.ravel()
        im.filepath_raw = os.path.join(OUT, name + ".png"); im.file_format = "PNG"; im.save()

os.makedirs(OUT, exist_ok=True)
baked_body = [exterior, door] + list(lamp_obs.values())
smart_uv(baked_body, 0.0025)
body_mats = sorted({s.material for o in baked_body for s in o.material_slots if s.material and s.material.name not in ("Glass", "Windscreen")}, key=lambda m: m.name)
if not FAST:
    imgs = bake(baked_body, body_mats, BODY_TEX, "HRTC_Body", (FRONT_AXLE, REAR_AXLE))
    save_combined(imgs, "HRTC_Body", BODY_TEX)

# interior atlases (B2): cockpit (dials legible at 2048), cabin
INT_TEX = 1024 if FAST else 2048
cockpit_bake = [cockpit_static] + list(cockpit_parts.values())
smart_uv(cockpit_bake, 0.002)
cabin_bake = [cabin_static]
smart_uv(cabin_bake, 0.002)
if not FAST:
    imgs = bake(cockpit_bake, sorted({sl.material for o in cockpit_bake for sl in o.material_slots if sl.material}, key=lambda m: m.name), INT_TEX, "HRTC_Cockpit", (), ao_distance=0.3)
    save_combined(imgs, "HRTC_Cockpit", INT_TEX)
    imgs = bake(cabin_bake, sorted({sl.material for o in cabin_bake for sl in o.material_slots if sl.material}, key=lambda m: m.name), INT_TEX, "HRTC_Cabin", (), ao_distance=0.3)
    save_combined(imgs, "HRTC_Cabin", INT_TEX)

# collapse materials: opaque exterior → Body, lamp lenses → Lamp (same atlas), keep Glass/Windscreen
def final_mat(name):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    return m
FIN = {n: final_mat(n) for n in ("Body", "Lamp", "GlassF", "WindscreenF", "InteriorF", "Wheel", "Cockpit", "Cabin", "Tell")}
FIN["GlassF"].name = "Glass_"; FIN["WindscreenF"].name = "Windscreen_"; FIN["InteriorF"].name = "Interior_"

def remap(ob, rule):
    me = ob.data
    names = [s.material.name if s.material else "" for s in ob.material_slots]
    targets = [rule(n) for n in names]
    uniq = []
    for t in targets:
        if t not in uniq: uniq.append(t)
    idx = [uniq.index(t) for t in targets]
    old_idx = [p.material_index for p in me.polygons]
    me.materials.clear()                      # NB: Blender resets every face's material index here...
    for t in uniq: me.materials.append(t)
    for p, i in zip(me.polygons, old_idx): p.material_index = idx[i]     # ...so assign the new indices afterwards

def ext_rule(n):
    if n == "Glass": return FIN["GlassF"]
    if n == "Windscreen": return FIN["WindscreenF"]
    if n in INTERIOR_MATS: return FIN["InteriorF"]
    return FIN["Body"]
remap(exterior, ext_rule); remap(door, ext_rule)
for o in lamp_obs.values(): remap(o, lambda n: FIN["Lamp"])
for s in glass.material_slots: pass
remap(glass, lambda n: FIN["WindscreenF"] if n == "Windscreen" else FIN["GlassF"])

# interior: cockpit atlas (static + moving parts), emissive tell-tales / dial print / cabin lights, cabin atlas
EMISSIVE_PARTS = {"DialPrint", "CabinLights"} | {k for k in cockpit_parts if k.startswith("Tell_")}
remap(cockpit_static, lambda n: FIN["Cockpit"])
for k, o in cockpit_parts.items(): remap(o, lambda n, k=k: FIN["Tell"] if k in EMISSIVE_PARTS else FIN["Cockpit"])
remap(cabin_static, lambda n: FIN["Cabin"])
for g in [glass]:
    if not g.data.uv_layers: g.data.uv_layers.new(name="UVMap")

def textured(m, img_path, color=(0.8, 0.8, 0.8)):
    """Final material: baked atlas on the base colour (for FBX texture references and textured previews)."""
    m.use_nodes = True; nt = m.node_tree
    b = nt.nodes.get("Principled BSDF") or nt.nodes.new("ShaderNodeBsdfPrincipled")
    if img_path and os.path.exists(img_path):
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(img_path, check_existing=True)
        nt.links.new(t.outputs["Color"], b.inputs["Base Color"]); nt.nodes.active = t
    m.diffuse_color = (*color, 1)
textured(FIN["Body"], os.path.join(OUT, "HRTC_Body_Albedo.png"))
textured(FIN["Lamp"], os.path.join(OUT, "HRTC_Body_Albedo.png"))
textured(FIN["Cockpit"], os.path.join(OUT, "HRTC_Cockpit_Albedo.png"))
textured(FIN["Tell"], os.path.join(OUT, "HRTC_Cockpit_Albedo.png"))
textured(FIN["Cabin"], os.path.join(OUT, "HRTC_Cabin_Albedo.png"))
FIN["GlassF"].diffuse_color = (0.03, 0.04, 0.05, 1); FIN["WindscreenF"].diffuse_color = (0.08, 0.11, 0.13, 1)
lod0 = join([exterior, glass], "HRTC_Volvo_Mesh")
bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))

# ------------------------------------------------------------------ LODs (no interior)
def lod(ratio, name):
    o = dup(lod0, name)
    bm = bmesh.new(); bm.from_mesh(o.data)
    ii = [i for i, s in enumerate(o.material_slots) if s.material == FIN["InteriorF"]]
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.material_index in ii], context="FACES")
    bm.to_mesh(o.data); bm.free()
    d = o.modifiers.new("dec", "DECIMATE"); d.ratio = ratio; d.use_collapse_triangulate = True
    apply_all(o)
    return o
lod1 = lod(0.35, "HRTC_Volvo_LOD1")
lod2 = lod(0.10, "HRTC_Volvo_LOD2")

# ------------------------------------------------------------------ export body
root = link(bpy.data.objects.new("HRTC_Volvo", None))
for o in [lod0, lod1, lod2, door, cockpit_static, cabin_static] + list(lamp_obs.values()) + list(cockpit_parts.values()):
    o.parent = root
# door pivot at its centre (BusDoor animates the transform)
c = sum((v.co for v in door.data.vertices), Vector()) / len(door.data.vertices)
door.data.transform(Matrix.Translation(-c)); door.location = c
def marker(name, loc, parent):
    e = link(bpy.data.objects.new(name, None)); e.location = loc; e.parent = parent; return e
marker("Origin", (0, 0, 0), root)
marker("FrontMarker", (0, -L2, 0), root)
marker("UpMarker", (0, 0, 3.0), root)
marker("DoorMarker", (W2, 0, 0), root)
for nm, loc in cockpit_markers.items(): marker(nm, tuple(loc), root)     # CabinEye, needle/steering/pedal axes, GearDisplay
marker("DoorOpenOffset", (0.07, 0.86, 0), root)      # plug door: 7 cm out, 0.86 m back along the body
for nm, loc in (("Headlamp_L", (0.95, -6.1, 0.78)), ("Headlamp_R", (-0.95, -6.1, 0.78))):   # B5 low corner headlamps
    marker(nm, loc, root)

def export(path, objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"EMPTY", "MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                             mesh_smooth_type="FACE", use_mesh_modifiers=True, add_leaf_bones=False,
                             bake_anim=False, path_mode="AUTO")
for n in ("Glass", "Windscreen"):     # free the names (else Blender exports "Glass.001" and Unity's remap misses it)
    if n in MATS: MATS[n].name = "src_" + n
FIN["GlassF"].name = "Glass"; FIN["WindscreenF"].name = "Windscreen"
assert FIN["GlassF"].name == "Glass" and FIN["WindscreenF"].name == "Windscreen", "material names"
export(os.path.join(OUT, "HRTC_Volvo.fbx"), [root] + list(root.children))
def tris(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
print("TRIS LOD0", tris(lod0), "LOD1", tris(lod1), "LOD2", tris(lod2), "door", tris(door), "lamps", sum(tris(o) for o in lamp_obs.values()))
print("TRIS cockpit", tris(cockpit_static), "cockpit parts", sum(tris(o) for o in cockpit_parts.values()), "cabin", tris(cabin_static))

# ------------------------------------------------------------------ wheels
def revolve(name, prof_xr, m, segs=64):
    """Revolve a (x, r) profile around the X axis."""
    bm = bmesh.new()
    verts = [bm.verts.new((x, 0, r)) for x, r in prof_xr]
    edges = [bm.edges.new((verts[i], verts[i + 1])) for i in range(len(verts) - 1)]
    bmesh.ops.spin(bm, geom=verts + edges, cent=(0, 0, 0), axis=(1, 0, 0), steps=segs, angle=2 * math.pi, use_merge=True)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    ob = link(bpy.data.objects.new(name, me)); ob.data.materials.append(m)
    return ob

def tyre(x0, name):
    # half-width 0.145, radius 0.52: rounded shoulders, bulged sidewall, 4 tread grooves
    g = 0.012
    tread = [(-0.12, 0.505), (-0.105, 0.52)]
    for gx in (-0.07, -0.024, 0.024, 0.07):
        tread += [(gx - 0.008, 0.52), (gx - 0.006, 0.52 - g), (gx + 0.006, 0.52 - g), (gx + 0.008, 0.52)]
    tread += [(0.105, 0.52), (0.12, 0.505)]
    side_o = [(0.138, 0.47), (0.146, 0.41), (0.142, 0.35), (0.128, 0.30), (0.115, 0.287)]
    side_i = [(-0.115, 0.287), (-0.128, 0.30), (-0.142, 0.35), (-0.146, 0.41), (-0.138, 0.47)]
    prof = [(x + x0, r) for x, r in side_i + tread + side_o]
    t = revolve(name, prof, M["Tyre"], 48)          # 48 segments: round at gameplay distance, mobile budget
    # sidewall faces get the sidewall material
    t.data.materials.append(M["Sidewall"])
    for p in t.data.polygons:
        cx = sum(t.data.vertices[v].co.x for v in p.vertices) / len(p.vertices)
        if abs(cx - x0) > 0.125: p.material_index = 1
    return t

def rim(x0, name, outward=1, nuts=True):
    s = outward
    prof = [(x0 - s * 0.115, 0.287), (x0 - s * 0.12, 0.295), (x0 - s * 0.10, 0.27), (x0 - s * 0.02, 0.255), (x0 + s * 0.04, 0.25),
            (x0 + s * 0.08, 0.262), (x0 + s * 0.112, 0.29), (x0 + s * 0.118, 0.283), (x0 + s * 0.095, 0.24), (x0 + s * 0.09, 0.12),
            (x0 + s * 0.10, 0.115)]
    r = revolve(name, prof, M["Rim"], 40)
    parts_ = [r]
    # 10 hand holes (dark recesses) in the disc
    for i in range(10):
        a = i * 2 * math.pi / 10 + math.pi / 10
        parts_.append(cylinder("HandHole", 0.032, 0.012, (x0 + s * 0.093, math.cos(a) * 0.20, math.sin(a) * 0.20), "X", M["Drum"], 10))
    parts_.append(cylinder("Hub", 0.105, 0.07, (x0 + s * 0.125, 0, 0), "X", M["Hub"], 24))
    parts_.append(cylinder("HubCap", 0.06, 0.03, (x0 + s * 0.17, 0, 0), "X", M["Hub"], 20, r2=0.045))
    if nuts:
        for i in range(10):
            a = i * 2 * math.pi / 10
            parts_.append(cylinder("Nut", 0.017, 0.035, (x0 + s * 0.11, math.cos(a) * 0.1675, math.sin(a) * 0.1675), "X", M["Nut"], 6))
    return parts_

def wheel_export(name, objs, path):
    wm = join(objs, name + "_Mesh")
    bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35))
    wroot = link(bpy.data.objects.new(name, None)); wm.parent = wroot
    marker("WOrigin", (0, 0, 0), wroot); marker("Outer", (0.2, 0, 0), wroot); marker("Top", (0, 0, 0.5), wroot)
    return wroot, wm

front_parts = [tyre(0.0, "Tyre")] + rim(0.0, "Rim", 1) + [cylinder("Drum", 0.21, 0.12, (-0.04, 0, 0), "X", M["Drum"], 24)]
fw_root, fw = wheel_export("HRTC_Wheel", front_parts, None)
# rear dual: outer wheel at the collider position, inner wheel 0.30 m toward the bus (-X)
rear_parts = [tyre(0.0, "TyreO"), tyre(-0.30, "TyreI")] + rim(0.0, "RimO", 1) + rim(-0.30, "RimI", 1, nuts=False) + \
             [cylinder("DrumR", 0.21, 0.18, (-0.42, 0, 0), "X", M["Drum"], 24)]
rw_root, rw = wheel_export("HRTC_WheelRear", rear_parts, None)
smart_uv([fw, rw], 0.004)
if not FAST:
    wimgs = bake([fw, rw], sorted({s.material for o in (fw, rw) for s in o.material_slots if s.material}, key=lambda m: m.name), WHEEL_TEX, "HRTC_Wheel", (), wheel=True)
    save_combined(wimgs, "HRTC_Wheel", WHEEL_TEX)
for o in (fw, rw): remap(o, lambda n: FIN["Wheel"])
textured(FIN["Wheel"], os.path.join(OUT, "HRTC_Wheel_Albedo.png"))
for o in (fw_root, rw_root):
    for ch in o.children: ch.name = ch.name.split(".")[0]
export(os.path.join(OUT, "HRTC_Wheel.fbx"), [fw_root] + list(fw_root.children))
export(os.path.join(OUT, "HRTC_WheelRear.fbx"), [rw_root] + list(rw_root.children))
print("TRIS wheel", tris(fw), "rear", tris(rw))

# ------------------------------------------------------------------ preview renders (workbench: geometry check)
if PREVIEW:
    os.makedirs(PREVIEW, exist_ok=True)
    for (x, y, src) in ((WHEEL_X, FRONT_AXLE, fw), (-WHEEL_X, FRONT_AXLE, fw), (WHEEL_X, REAR_AXLE, rw), (-WHEEL_X, REAR_AXLE, rw)):
        w = link(bpy.data.objects.new("WheelInst", src.data)); w.location = (x, y, WHEEL_R)
        if x < 0: w.rotation_euler = Euler((0, 0, math.pi))
    for o in (lod1, lod2): o.hide_render = True
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.display.shading.light = "STUDIO"; scene.display.shading.color_type = "TEXTURE"
    scene.display.shading.show_cavity = True; scene.display.shading.show_shadows = True
    w = bpy.data.worlds.new("PrevW"); scene.world = w; w.color = (0.45, 0.58, 0.75)
    scene.display.shading.background_type = "WORLD"
    gnd = box("Ground", (-30, -30, -0.02), (30, 30, 0), mat("GroundM", (0.32, 0.31, 0.28)))
    scene.render.resolution_x, scene.render.resolution_y = 1280, 720
    cam = bpy.data.cameras.new("Cam"); co = link(bpy.data.objects.new("Cam", cam)); scene.camera = co
    views = {"front34": ((9.0, -14.0, 3.0), (0, -1.5, 1.6)), "rear34": ((-9.0, 14.0, 4.0), (0, 1.0, 1.6)),
             "front": ((0, -16, 1.9), (0, 0, 1.7)), "side": ((15.0, 0.0, 1.9), (0, 0, 1.8)), "wheel": ((3.6, -4.8, 0.9), (1.2, -3.3, 0.5)),
             "rearwheel": ((3.6, 1.2, 0.9), (1.2, 2.7, 0.5)),
             "cockpit": ((-0.72, -4.40, 2.12), (-0.72, -5.6, 1.62)), "cockpit_wide": ((-0.1, -3.6, 2.3), (-0.6, -5.4, 1.4)),
             "cabin_fwd": ((0.0, 4.6, 2.3), (0.0, -3.0, 1.8)), "cabin_rear": ((0.0, -3.0, 2.3), (0.0, 4.0, 1.7))}
    for name, (loc, tgt) in views.items():
        co.location = loc
        co.rotation_euler = (Vector(tgt) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
        cam.lens = 18 if name.startswith(("cockpit", "cabin")) else 35; cam.clip_start = 0.02
        scene.display.shading.light = "FLAT" if name.startswith(("cockpit", "cabin")) else "STUDIO"
        scene.render.filepath = os.path.join(PREVIEW, name + ".png")
        bpy.ops.render.render(write_still=True)
print("DONE")
