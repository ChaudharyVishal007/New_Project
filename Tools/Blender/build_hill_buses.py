"""
Built-in vehicle profiles for Bharat Bus Simulator (P5-02): two ORIGINAL, project-owned buses in the .vehiclemod format.
  hill_midi      ~9 m front-engine midi bus for narrow hill roads (32 seats, 2x2), cream / forest-green scheme
  hill_ordinary  ~11 m front-engine ordinary 2x2 bus (50 seats), two doors, roof carrier and ladder, white / sky / navy scheme
Generic Indian body-builder proportions (front engine, door behind the front axle, flat front with a two-piece
windscreen, destination board, rabbit-ear mirrors). Dimensions and masses are APPROXIMATIONS of the class, not of any
make; no brand shapes, logos, lettering or real operator liveries.

Run headless:
  blender -b -P Tools/Blender/build_hill_buses.py -- <out_dir> [only_id]
Writes <out_dir>/<id>/{manifest.json, vehicle.json, model.glb, preview.png, LICENSE.txt} and <out_dir>/<id>.vehiclemod.
Blender frame (same as build_example_vehiclemod.py): front at -Y, vehicle LEFT (door side) at +X, ground at z = 0.
The glTF exporter turns this into glTF +Z forward, which the game reads as forward.
Model nodes: LOD0 (full: body, glass, trim, interior), LOD1 (body, glass, trim), LOD2 (textured block), lamp groups
Lamp_Head / Lamp_Brake / Lamp_Reverse / Lamp_IndicatorL / Lamp_IndicatorR, door leaves DoorFront (and DoorRear).
"""
import bpy, bmesh, sys, os, json, math, zipfile
import numpy as np
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "."
ONLY = argv[1] if len(argv) > 1 else None

# ---------------------------------------------------------------- the two buses (APPROXIMATION of each class)
# full-pedal service brake torque per wheel set (Nm), measured to ~6.5 m/s² from 40 km/h on the flat (PowertrainTests)
BRAKE_MIDI, BRAKE_ORDINARY = 13400, 19900
BUSES = [
    dict(id="hill_midi", name="Hill Midi", desc="Original 9 m front-engine midi bus for narrow hill roads: 32 seats, one door.",
         L=9.0, W=2.45, H=3.08, skirt=0.50, floor=0.98, front_axle=2.60, rear_axle=-2.00, track=1.96, wr=0.48,
         mass=8600, com=(0, 1.02, 0.15), seats=32, rows=8, rear_bench=True, doors=[(2.02, 1.08)],
         ride=(1.45, 1.55), damping=0.36, antiroll=(7000, 10000), steer=42,
         scheme="midi", carrier=False, ladder=False,
         # P5-04 powertrain (design/gdd/powertrain.md, APPROXIMATION): ~4 L class diesel, 5-speed automatic, exhaust brake only
         powertrain={"engine": {"torqueCurve": [[650, 350], [1000, 555], [1200, 640], [1800, 640], [2200, 575], [2600, 460], [2750, 0]],
                                "idleRpm": 650, "maxRpm": 2600, "engineBrakeNm": 300},
                     "gearbox": {"type": "automatic", "ratios": [3.49, 1.86, 1.41, 1.00, 0.75], "reverseRatio": 3.8, "finalDrive": 6.2, "shiftTime": 0.4},
                     "retarderNm": 0, "brakeTorque": BRAKE_MIDI, "maxSpeedKmh": 80}),
    dict(id="hill_ordinary", name="Hill Ordinary", desc="Original 11 m front-engine ordinary bus: 50 seats (2x2), front and rear doors, roof carrier.",
         L=11.0, W=2.55, H=3.22, skirt=0.52, floor=1.02, front_axle=3.45, rear_axle=-2.15, track=2.02, wr=0.52,
         mass=11800, com=(0, 1.10, 0.10), seats=50, rows=11, rear_bench=True, doors=[(2.86, 1.92), (-2.80, -3.66)],
         ride=(1.38, 1.48), damping=0.35, antiroll=(8500, 13000), steer=40,
         scheme="ordinary", carrier=True, ladder=True,
         # P5-04 powertrain: ~5.7 L class diesel, 5-speed automatic, exhaust brake only
         powertrain={"engine": {"torqueCurve": [[600, 450], [1000, 720], [1200, 820], [1600, 820], [2000, 740], [2500, 560], [2650, 0]],
                                "idleRpm": 600, "maxRpm": 2500, "engineBrakeNm": 380},
                     "gearbox": {"type": "automatic", "ratios": [3.49, 1.86, 1.41, 1.00, 0.75], "reverseRatio": 3.8, "finalDrive": 6.2, "shiftTime": 0.45},
                     "retarderNm": 0, "brakeTorque": BRAKE_ORDINARY, "maxSpeedKmh": 80}),
]

def mat(name, rgba, metal=0.0, rough=0.5, emit=None, alpha=None, tex=None):
    m = bpy.data.materials.new(name); m.use_nodes = True; m.diffuse_color = rgba   # viewport colour: the Workbench preview
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = rgba; b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    if emit: b.inputs["Emission Color"].default_value = emit; b.inputs["Emission Strength"].default_value = 1.0
    if alpha is not None:
        b.inputs["Alpha"].default_value = alpha; m.blend_method = "BLEND"
    if tex:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = tex
        m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
    return m

# ---------------------------------------------------------------- livery texture (u along the length, v up the side)
def livery(P, path):
    TW, TH = 1024, 512
    v = (np.arange(TH) + 0.5)[:, None] / TH * np.ones((1, TW))
    u = np.ones((TH, 1)) * (np.arange(TW) + 0.5)[None, :] / TW
    z = P["skirt"] + v * (P["H"] - P["skirt"])            # height above ground (m) for each texel row
    img = np.zeros((TH, TW, 3))
    def band(mask, c): img[mask] = c
    if P["scheme"] == "midi":
        cream, green, saff, dark = (0.90, 0.87, 0.76), (0.08, 0.30, 0.20), (0.93, 0.55, 0.12), (0.10, 0.12, 0.11)
        band(z >= 0, cream)
        sweep = 0.95 + 0.55 * np.clip((0.55 - u) * 2.2, 0, 1)          # green lower rising toward the rear (front at u = 0)
        band(z < sweep, green)
        band(np.abs(z - sweep - 0.06) < 0.025, saff)                 # saffron line over the green
        band(z < 0.62, dark)                                         # skirt
        band((z > P["H"] - 0.30), (0.94, 0.94, 0.92))                # roof edge
        band((z > 1.62) & (z < 1.68), green)                         # thin line under the windows
    else:
        white, sky, navy, dark = (0.93, 0.94, 0.95), (0.42, 0.66, 0.86), (0.07, 0.13, 0.32), (0.10, 0.11, 0.13)
        band(z >= 0, white)
        band(z < 1.55, sky)
        band((z > 1.10) & (z < 1.18), white)
        band(z < 1.10, navy)
        wave = 1.58 + 0.05 * np.sin(u * 2 * math.pi * 3.0)
        band(np.abs(z - wave) < 0.03, navy)                          # wavy navy line under the windows
        band(z < 0.62, dark)
    # light grime: darker toward the bottom, faint deterministic speckle
    rng = np.random.default_rng(7)
    grime = 1.0 - 0.22 * np.clip((1.1 - z) / 0.6, 0, 1)[..., None] - 0.035 * rng.random((TH, TW, 1))
    img = np.clip(img * grime, 0, 1)
    im = bpy.data.images.new(P["id"] + "_livery", TW, TH, alpha=False)
    rgba = np.concatenate([img, np.ones((TH, TW, 1))], axis=2)
    im.pixels.foreach_set(rgba.astype(np.float32).ravel())
    im.filepath_raw = path; im.file_format = "PNG"; im.save()
    return im

# ---------------------------------------------------------------- geometry helpers
scn = None
def link(o, parent=None):
    scn.collection.objects.link(o)
    if parent: o.parent = parent
    return o

def box(name, x0, x1, y0, y1, z0, z1, m, parent=None, bevel=0.0, seg=2):
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for vv in bm.verts: vv.co = Vector(((x0 + x1) / 2 + vv.co.x * (x1 - x0), (y0 + y1) / 2 + vv.co.y * (y1 - y0), (z0 + z1) / 2 + vv.co.z * (z1 - z0)))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m)
    o = link(bpy.data.objects.new(name, me), parent)
    if bevel > 0:
        md = o.modifiers.new("b", "BEVEL"); md.width = bevel; md.segments = seg; md.limit_method = "ANGLE"; apply(o)
    return o

def cyl(name, r, depth, loc, rot, m, parent=None, verts=16):
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=depth, location=loc, rotation=rot, vertices=verts)
    o = bpy.context.active_object; o.name = name; o.data.materials.append(m)
    if parent: o.parent = parent
    return o

def rod(name, p0, p1, r, m, parent=None):
    p0, p1 = Vector(p0), Vector(p1); d = p1 - p0
    bpy.ops.mesh.primitive_cylinder_add(radius=r, depth=d.length, location=(p0 + p1) / 2, vertices=8)
    o = bpy.context.active_object; o.name = name; o.data.materials.append(m)
    o.rotation_mode = "QUATERNION"; o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    if parent: o.parent = parent
    return o

def apply(o):
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    for md in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
    o.select_set(False)

def join(objs, name, parent):
    objs = [o for o in objs if o is not None]
    if not objs: return None
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
    o = bpy.context.active_object; o.name = name; o.parent = parent
    o.select_set(False)
    return o

def side_uv(o, P):
    """u along the length (front = 0), v up the side between skirt and roof: the livery is a side strip; front and
    rear faces take the bands as horizontal stripes."""
    me = o.data
    while me.uv_layers: me.uv_layers.remove(me.uv_layers[0])
    bm = bmesh.new(); bm.from_mesh(me); uv = bm.loops.layers.uv.new("UVMap")
    for f in bm.faces:
        for lp in f.loops:
            co = lp.vert.co
            lp[uv].uv = (min(0.999, max(0.001, (co.y + P["L"] / 2) / P["L"])), min(0.999, max(0.001, (co.z - P["skirt"]) / (P["H"] - P["skirt"]))))
    bm.to_mesh(me); bm.free()

# ---------------------------------------------------------------- the midi's own cockpit
def midi_cockpit(P, inner, M_TRIM, M_STEEL):
    """Compact one-piece dash of a light midi bus: pale moulded top, a low rounded hood over two dials with a warning-lamp row,
    air vents, dash-mounted gear lever, two-spoke wheel. ORIGINAL design for the class (APPROXIMATION), not any make's dashboard.
    Returns the moving parts (wheel, needles, pedals), each with its origin on its pivot."""
    W, FL, yF = P["W"], P["floor"], -P["L"] / 2; X = -W / 2 + 0.58
    pale = mat("DashPale", (0.36, 0.37, 0.36, 1), 0.0, 0.7); face = mat("DialFace", (0.012, 0.013, 0.016, 1), 0.0, 0.5)
    ink = mat("DialInk", (0.9, 0.92, 0.9, 1), 0.0, 0.5, emit=(0.42, 0.44, 0.42, 1)); hot = mat("DialNeedle", (0.95, 0.22, 0.04, 1), 0.0, 0.4, emit=(0.7, 0.12, 0.02, 1))
    red = mat("LampOff", (0.16, 0.03, 0.02, 1), 0.0, 0.4)
    inner.append(box("DashTop", -W / 2 + 0.06, W / 2 - 0.06, yF + 0.14, yF + 0.50, FL + 0.40, FL + 0.52, pale, bevel=0.05, seg=3))
    n = Vector((0, 0.872, 0.490)); u = Vector((-1, 0, 0)); v = n.cross(u); M = Matrix((u, v, n)).transposed().to_4x4(); M.translation = Vector((X, yF + 0.53, FL + 0.72))
    def slab(name, pts, z0, z1, m, bevel=0.0):
        bm = bmesh.new(); f = bm.faces.new([bm.verts.new((a, b, z0)) for a, b in pts]); e = bmesh.ops.extrude_face_region(bm, geom=[f])
        for g in e["geom"]:
            if isinstance(g, bmesh.types.BMVert): g.co.z = z1
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m); o = link(bpy.data.objects.new(name, me)); o.matrix_world = M
        if bevel: md = o.modifiers.new("b", "BEVEL"); md.width = bevel; md.segments = 3; md.limit_method = "ANGLE"; apply(o)
        return o
    ring = lambda r, k, a0=0.0, sx=1.0, sy=1.0: [(math.cos(a0 + 2 * math.pi * i / k) * r * sx, math.sin(a0 + 2 * math.pi * i / k) * r * sy) for i in range(k)]
    sup = lambda a, b, e, k=40: [(math.copysign(abs(math.cos(q)) ** e, math.cos(q)) * a, math.copysign(abs(math.sin(q)) ** e, math.sin(q)) * b) for q in (2 * math.pi * i / k for i in range(k))]
    # hood: a rounded shell around the panel, open towards the driver, standing on the dash
    outer, hole = sup(0.232, 0.128, 0.55), sup(0.206, 0.100, 0.55); bm = bmesh.new(); loops = [[bm.verts.new((a, b, z)) for a, b in pts] for pts, z in ((outer, -0.20), (outer, 0.050), (hole, 0.056), (hole, -0.004))]
    for l0, l1 in zip(loops, loops[1:]):
        for i in range(len(l0)): k = (i + 1) % len(l0); bm.faces.new((l0[i], l0[k], l1[k], l1[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new("Hood"); bm.to_mesh(me); bm.free(); me.materials.append(M_TRIM); hood = link(bpy.data.objects.new("Hood", me)); hood.matrix_world = M
    for q in me.polygons: q.use_smooth = True
    inner.append(hood); inner.append(slab("Panel", sup(0.208, 0.102, 0.55), -0.010, -0.003, face))
    fnt = bpy.data.fonts.load(os.path.abspath("Assets/BharatBus/Fonts/BarlowCondensed-SemiBold.ttf")) if os.path.exists("Assets/BharatBus/Fonts/BarlowCondensed-SemiBold.ttf") else None
    def text(s, a, b, size):
        cu = bpy.data.curves.new("T", "FONT"); cu.body = s; cu.size = size; cu.align_x = cu.align_y = "CENTER"; cu.resolution_u = 2
        if fnt: cu.font = fnt
        o = link(bpy.data.objects.new("T", cu)); o.matrix_world = M @ Matrix.Translation((a, b, 0.001)); bpy.context.view_layer.update()
        me = bpy.data.meshes.new_from_object(o.evaluated_get(bpy.context.evaluated_depsgraph_get())); mw = o.matrix_world.copy(); bpy.data.objects.remove(o); me.materials.clear(); me.materials.append(ink); q = link(bpy.data.objects.new("DialText", me)); q.matrix_world = mw; inner.append(q)
    moving = []; R = 0.078
    for name, cx, top, step, minor, unit, lab in (("SpeedNeedle", -0.098, 100, 20, 10, "km/h", 1), ("RpmNeedle", 0.098, 30, 5, 5, "rpm x100", 1)):
        rim = ring(R + 0.006, 48); inn = ring(R + 0.001, 48); bm = bmesh.new(); a = [bm.verts.new((x + cx, y - 0.004, 0.0005)) for x, y in rim]; b = [bm.verts.new((x + cx, y - 0.004, 0.006)) for x, y in inn]
        for i in range(48): k = (i + 1) % 48; bm.faces.new((a[i], a[k], b[k], b[i]))
        me = bpy.data.meshes.new("Rim"); bm.to_mesh(me); bm.free(); me.materials.append(M_STEEL); o = link(bpy.data.objects.new("Rim", me)); o.matrix_world = M; inner.append(o)
        val = 0
        while val <= top:
            q = math.radians(210 - 240 * val / top); big = val % step == 0; d = Vector((math.cos(q), math.sin(q))); s = Vector((-d.y, d.x)) * (0.0014 if big else 0.0008); r0 = R - (0.013 if big else 0.008); c = Vector((cx, -0.004))
            inner.append(slab("Tick", [tuple(c + d * r0 - s), tuple(c + d * r0 + s), tuple(c + d * R + s), tuple(c + d * R - s)][::-1], 0.0005, 0.001, ink))
            if big: t = c + d * (R - 0.026); text(str(val), t.x, t.y, 0.017)
            val += minor
        text(unit, cx, -0.050, 0.011)
        bm = bmesh.new(); vs = [bm.verts.new(p) for p in ((-0.0030, -0.016, 0.008), (0.0030, -0.016, 0.008), (0.0010, R - 0.010, 0.008), (-0.0010, R - 0.010, 0.008))]; bm.faces.new(vs); bmesh.ops.create_cone(bm, cap_ends=True, segments=16, radius1=0.010, radius2=0.008, depth=0.008, matrix=Matrix.Translation((0, 0, 0.008)))
        me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(hot); o = link(bpy.data.objects.new(name, me)); o.matrix_world = M @ Matrix.Translation((cx, -0.004, 0)); moving.append(o)
    for i in range(5): inner.append(slab("Lamp", [(x + (i - 2) * 0.022, y + 0.084) for x, y in ring(0.0055, 12)], 0, 0.0015, red))
    # vents and radio slot along the dash front, gear lever on the dash beside the driver
    for x in (X - 0.42, X + 0.36, 0.35, 0.95):
        inner.append(box("Vent", x - 0.07, x + 0.07, yF + 0.495, yF + 0.515, FL + 0.43, FL + 0.49, M_TRIM, bevel=0.008))
    gx, gy, gz = X + 0.34, yF + 0.60, FL + 0.50
    inner += [box("GearPod", gx - 0.07, gx + 0.07, yF + 0.44, gy + 0.05, FL + 0.36, gz, pale, bevel=0.03), rod("GearRod", (gx, gy, gz - 0.02), (gx - 0.02, gy + 0.09, gz + 0.17), 0.009, M_STEEL), cyl("GearKnob", 0.026, 0.05, (gx - 0.022, gy + 0.10, gz + 0.19), (math.radians(-25), 0, 0), M_TRIM)]
    # wheel: two broad spokes and a flat round pad
    wc = (X, yF + 0.88, FL + 0.76); rot = (math.radians(-40), 0, 0)
    bpy.ops.mesh.primitive_torus_add(major_radius=0.225, minor_radius=0.0155, location=wc, rotation=rot, major_segments=48, minor_segments=10)
    sw = bpy.context.active_object; sw.data.materials.append(M_TRIM); MW = sw.matrix_world.copy(); parts = [sw]
    for s in (-1, 1): o = box("Spoke", *sorted((s * 0.05, s * 0.218)), -0.045, -0.005, -0.016, -0.004, M_TRIM, bevel=0.005); o.matrix_world = MW; parts.append(o)
    o = cyl("Pad", 0.072, 0.034, (0, 0, 0), (0, 0, 0), M_TRIM, verts=32); o.matrix_world = MW @ Matrix.Translation((0, -0.012, -0.012)); parts.append(o)
    for o in parts:
        for q in o.data.polygons: q.use_smooth = o.name.startswith("Torus")
    sw = join(parts, "SteeringWheel", None); moving.append(sw)
    inner.append(rod("SteeringColumn", wc, (X, yF + 0.50, FL + 0.30), 0.032, M_TRIM))
    for name, dx, w, h in (("Pedal_Accel", -0.17, 0.036, 0.20), ("Pedal_Brake", -0.03, 0.045, 0.10), ("Pedal_Clutch", 0.13, 0.045, 0.10)):
        o = box(name, -w, w, -0.012, 0.0, 0.0, h, M_TRIM, bevel=0.005); o.location = (X + dx, yF + 0.70, FL + 0.03); o.rotation_euler = (math.radians(35), 0, 0); moving.append(o)
    return moving

# ---------------------------------------------------------------- one bus
def build(P):
    global scn
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scn = bpy.context.scene
    PKG = os.path.join(OUT, P["id"]); os.makedirs(PKG, exist_ok=True)
    L, W, H, SK, FL = P["L"], P["W"], P["H"], P["skirt"], P["floor"]
    FA, RA, WR = -P["front_axle"], -P["rear_axle"], P["wr"]          # Blender y of the axles (front is -y)
    yF, yR = -L / 2, L / 2
    tex = livery(P, os.path.join(PKG, "livery.png"))

    M_BODY = mat("Body", (1, 1, 1, 1), 0.15, 0.32, tex=tex)
    M_GLASS = mat("Glass", (0.04, 0.07, 0.08, 1), 0.0, 0.04, alpha=0.5)
    M_TRIM = mat("Trim", (0.05, 0.05, 0.055, 1), 0.0, 0.65)
    M_STEEL = mat("Steel", (0.62, 0.63, 0.65, 1), 0.9, 0.3)
    M_SEAT = mat("Seat", (0.30, 0.10, 0.08, 1) if P["scheme"] == "ordinary" else (0.12, 0.22, 0.30, 1), 0.0, 0.8)
    M_IN = mat("Interior", (0.62, 0.62, 0.58, 1), 0.0, 0.85)
    M_FLOOR = mat("Floor", (0.18, 0.18, 0.17, 1), 0.0, 0.9)
    M_BOARD = mat("DestBoard", (0.05, 0.04, 0.02, 1), 0.0, 0.4, emit=(0.55, 0.32, 0.05, 1))
    M_HEAD = mat("LampHead", (0.95, 0.95, 0.9, 1), 0.0, 0.08, emit=(0, 0, 0, 1))
    M_RED = mat("LampRed", (0.6, 0.02, 0.02, 1), 0.0, 0.2, emit=(0, 0, 0, 1))
    M_AMB = mat("LampAmber", (0.9, 0.45, 0.0, 1), 0.0, 0.2, emit=(0, 0, 0, 1))
    M_WHT = mat("LampWhite", (0.85, 0.85, 0.85, 1), 0.0, 0.2, emit=(0, 0, 0, 1))

    root = link(bpy.data.objects.new(P["id"], None))
    lod = [link(bpy.data.objects.new(f"LOD{i}", None), root) for i in range(3)]

    # ---- body shell: box with a raked windscreen top, rounded roof edges, real wall thickness, cut openings
    bm = bmesh.new(); bmesh.ops.create_cube(bm, size=1.0)
    for vv in bm.verts:
        x = vv.co.x * W; y = vv.co.y * L; z = SK + (vv.co.z + 0.5) * (H - SK)
        if vv.co.y < 0 and vv.co.z > 0: y += 0.16                   # windscreen rake: front-top edge set back
        vv.co = Vector((x, y, z))
    me = bpy.data.meshes.new("Shell"); bm.to_mesh(me); bm.free(); me.materials.append(M_BODY)
    shell = link(bpy.data.objects.new("Shell", me))
    md = shell.modifiers.new("b", "BEVEL"); md.width = 0.16; md.segments = 4; md.limit_method = "ANGLE"; apply(shell)
    md = shell.modifiers.new("wall", "SOLIDIFY"); md.thickness = 0.04; md.offset = -1; apply(shell)
    def cut(cutter):
        m2 = shell.modifiers.new("cut", "BOOLEAN"); m2.object = cutter; m2.operation = "DIFFERENCE"; m2.solver = "EXACT"
        apply(shell); bpy.data.objects.remove(cutter)
    for y in (FA, RA):
        bpy.ops.mesh.primitive_cylinder_add(radius=WR + 0.09, depth=W + 0.4, location=(0, y, WR + 0.02), rotation=(0, math.pi / 2, 0), vertices=40)
        cut(bpy.context.active_object)
    wz0, wz1 = FL + 0.80, H - 0.28                                   # side window band
    win_front = yF + 1.45 if P["scheme"] == "midi" else yF + 1.55
    openings = [
        (-W / 2 + 0.10, W / 2 - 0.10, yF - 0.4, yF + 0.45, FL + 0.18, H - 0.42),   # windscreen (both panes)
        (-W / 2 + 0.22, W / 2 - 0.22, yR - 0.3, yR + 0.3, wz0 + 0.1, wz1 - 0.05),  # rear window
        (-W / 2 - 0.3, -W / 2 + 0.3, yF + 0.30, yF + 1.30, FL + 0.55, wz1),        # driver's window (vehicle right = -X)
    ]
    for s in (-1, 1):
        openings.append((s * W / 2 - 0.3, s * W / 2 + 0.3, win_front, yR - 0.55, wz0, wz1))
    for (d0, d1) in P["doors"]:                                       # door openings, vehicle left (+X); d0 > d1 in vehicle z
        openings.append((W / 2 - 0.3, W / 2 + 0.3, -d0, -d1, SK + 0.05, H - 0.30))
    for o in openings: cut(box("cutter", *o, M_TRIM))
    side_uv(shell, P)
    for p in shell.data.polygons: p.use_smooth = False

    # ---- glass, pillars, trim (LOD0/LOD1 share these)
    e = 0.015
    glass = [box("Windscreen", -W / 2 + 0.10, W / 2 - 0.10, yF + 0.10, yF + 0.13, FL + 0.18, H - 0.42, M_GLASS),
             box("RearWindow", -W / 2 + 0.22, W / 2 - 0.22, yR - 0.02, yR, wz0 + 0.1, wz1 - 0.05, M_GLASS),
             box("DriverWindow", -W / 2 - e, -W / 2 + 0.01, yF + 0.30, yF + 1.30, FL + 0.55, wz1, M_GLASS)]
    for s in (-1, 1):
        glass.append(box("SideGlass", s * W / 2 - e, s * W / 2 + e, win_front, yR - 0.55, wz0, wz1, M_GLASS))
    # windscreen rake: tilt the windscreen pane to follow the shell (top set back 0.16)
    ws = glass[0]
    for vv in ws.data.vertices:
        if vv.co.z > (FL + H) / 2: vv.co.y += 0.16 * (vv.co.z - (FL + 0.18)) / (H - 0.42 - FL - 0.18)
    trim = []
    trim.append(box("WsPillar", -0.04, 0.04, yF + 0.08, yF + 0.16, FL + 0.18, H - 0.42, M_TRIM))   # centre pillar
    for vv in trim[-1].data.vertices:
        if vv.co.z > (FL + H) / 2: vv.co.y += 0.16
    pitch = 1.05 if P["scheme"] == "midi" else 1.0
    n = int((yR - 0.55 - win_front) / pitch)
    for s in (-1, 1):
        for i in range(n + 1):
            y = win_front + i * (yR - 0.55 - win_front) / n
            trim.append(box("Pillar", s * W / 2 - 0.025, s * W / 2 + 0.025, y - 0.04, y + 0.04, wz0, wz1, M_TRIM))
        # sliding-window split line and rub rail
        trim.append(box("WinRail", s * W / 2 - 0.022, s * W / 2 + 0.022, win_front, yR - 0.55, (wz0 + wz1) / 2 + 0.05, (wz0 + wz1) / 2 + 0.08, M_TRIM))
        trim.append(box("RubRail", s * W / 2 - 0.03, s * W / 2 + 0.03, yF + 0.2, yR - 0.2, FL + 0.08, FL + 0.14, M_STEEL))
        for y in (FA, RA):                                           # mud flaps behind the wheels
            trim.append(box("MudFlap", s * (P["track"] / 2) - 0.25, s * (P["track"] / 2) + 0.25, y + WR + 0.12, y + WR + 0.14, 0.18, 0.72, M_TRIM))
    # front: destination board, grille, bumpers; rear: bumper, number-plate panel
    board = box("DestBoard", -W / 2 + 0.25, W / 2 - 0.25, yF + 0.10, yF + 0.26, H - 0.38, H - 0.10, M_BOARD)
    for vv in board.data.vertices: vv.co.y += 0.16
    trim.append(board)
    trim.append(box("Grille", -0.55, 0.55, yF - 0.02, yF + 0.02, SK + 0.30, FL + 0.05, M_TRIM, bevel=0.02))
    for k in range(5):
        trim.append(box("GrilleBar", -0.52, 0.52, yF - 0.035, yF - 0.015, SK + 0.36 + k * 0.1, SK + 0.38 + k * 0.1, M_STEEL))
    trim.append(box("FrontBumper", -W / 2 + 0.01, W / 2 - 0.01, yF - 0.12, yF + 0.04, SK - 0.10, SK + 0.14, M_STEEL, bevel=0.03))
    trim.append(box("RearBumper", -W / 2 + 0.01, W / 2 - 0.01, yR - 0.04, yR + 0.12, SK - 0.10, SK + 0.14, M_STEEL, bevel=0.03))
    trim.append(box("PlateF", -0.26, 0.26, yF - 0.14, yF - 0.12, SK - 0.05, SK + 0.08, M_WHT))
    trim.append(box("PlateR", -0.26, 0.26, yR + 0.12, yR + 0.14, SK + 0.25, SK + 0.38, M_WHT))
    # rabbit-ear mirrors at both front corners
    for s in (-1, 1):
        x = s * (W / 2 - 0.02); a = (x, yF + 0.30, H - 0.45); b = (x + s * 0.30, yF - 0.30, H - 0.55); c = (x + s * 0.40, yF - 0.36, H - 1.05)
        trim += [rod("MirrorArm", a, b, 0.02, M_TRIM), rod("MirrorDrop", b, c, 0.02, M_TRIM),
                 box("MirrorHead", c[0] - 0.09, c[0] + 0.09, c[1] - 0.04, c[1] + 0.02, c[2] - 0.38, c[2] + 0.02, M_TRIM, bevel=0.02)]
    # roof: hatch (midi) or luggage carrier and rear ladder (ordinary)
    if P["carrier"]:
        cz = H + 0.10
        for s in (-1, 1):
            trim.append(box("CarrierRail", s * (W / 2 - 0.10) - 0.025, s * (W / 2 - 0.10) + 0.025, yF + 2.2, yR - 0.4, cz, cz + 0.12, M_STEEL))
        k = 0; y = yF + 2.2
        while y <= yR - 0.4:
            trim.append(box("CarrierBar", -W / 2 + 0.10, W / 2 - 0.10, y - 0.02, y + 0.02, cz - 0.08, cz, M_STEEL)); y += 0.6; k += 1
        for y in (yF + 2.3, (yF + yR) / 2, yR - 0.5):
            for s in (-1, 1): trim.append(box("CarrierPost", s * (W / 2 - 0.10) - 0.02, s * (W / 2 - 0.10) + 0.02, y - 0.02, y + 0.02, H - 0.02, cz + 0.02, M_STEEL))
    else:
        trim.append(box("RoofHatch", -0.40, 0.40, -0.35, 0.35, H - 0.02, H + 0.08, M_TRIM, bevel=0.02))
    if P["ladder"]:
        x0 = -W / 2 + 0.35
        for s in (0, 0.38):
            trim.append(box("LadderRail", x0 + s - 0.02, x0 + s + 0.02, yR + 0.02, yR + 0.06, FL + 0.2, H + 0.12, M_STEEL))
        z = FL + 0.35
        while z < H:
            trim.append(box("LadderRung", x0, x0 + 0.38, yR + 0.03, yR + 0.05, z, z + 0.025, M_STEEL)); z += 0.3

    # ---- interior (LOD0 only): floor, ceiling, seats 2x2, driver area with engine hump, grab rails
    inner = []
    inner.append(box("Floor", -W / 2 + 0.05, W / 2 - 0.05, yF + 0.2, yR - 0.1, FL - 0.04, FL, M_FLOOR))
    inner.append(box("Ceiling", -W / 2 + 0.05, W / 2 - 0.05, yF + 0.3, yR - 0.1, H - 0.10, H - 0.06, M_IN))
    inner.append(box("Dashboard", -W / 2 + 0.06, W / 2 - 0.06, yF + 0.14, yF + 0.62, FL, FL + 0.42, M_TRIM, bevel=0.03))
    inner.append(box("EngineHump", -0.30, 0.45, yF + 0.6, yF + 1.55, FL, FL + 0.48, M_TRIM, bevel=0.06))
    inner.append(box("DriverSeat", -W / 2 + 0.30, -W / 2 + 0.85, yF + 1.30, yF + 1.80, FL + 0.38, FL + 0.50, M_SEAT, bevel=0.03))
    inner.append(box("DriverBack", -W / 2 + 0.30, -W / 2 + 0.85, yF + 1.76, yF + 1.86, FL + 0.50, FL + 1.25, M_SEAT, bevel=0.03))
    moving = []
    if P["scheme"] == "midi": moving = midi_cockpit(P, inner, M_TRIM, M_STEEL)
    else:
        bpy.ops.mesh.primitive_torus_add(major_radius=0.24, minor_radius=0.022, location=(-W / 2 + 0.58, yF + 0.88, FL + 0.78), rotation=(math.radians(-62), 0, 0), major_segments=24, minor_segments=6)
        sw = bpy.context.active_object; sw.name = "SteeringWheel"; sw.data.materials.append(M_TRIM); inner.append(sw)
        inner.append(rod("SteeringColumn", (-W / 2 + 0.58, yF + 0.88, FL + 0.78), (-W / 2 + 0.58, yF + 0.55, FL + 0.42), 0.03, M_TRIM))
    # passenger seats: rows from behind the front door (or the driver) to the rear bench
    first = max(yF + 2.05, -P["doors"][0][1] + 0.25) if P["scheme"] == "ordinary" else -P["doors"][0][1] + 0.2
    last = yR - 1.05 if P["rear_bench"] else yR - 0.6
    rows = P["rows"]; pitch_s = (last - first) / max(1, rows - 1)
    seat_w, aisle = 0.44, 0.42
    def seat(x0, y):
        inner.append(box("Cushion", x0, x0 + seat_w * 2 - 0.04, y - 0.22, y + 0.22, FL + 0.40, FL + 0.50, M_SEAT, bevel=0.03))
        inner.append(box("Back", x0, x0 + seat_w * 2 - 0.04, y + 0.20, y + 0.28, FL + 0.48, FL + 1.18, M_SEAT, bevel=0.03))
        inner.append(box("Leg", x0 + seat_w - 0.04, x0 + seat_w + 0.0, y - 0.05, y + 0.05, FL, FL + 0.40, M_STEEL))
    rear_door = [(-d0, -d1) for (d0, d1) in P["doors"][1:]]
    for r in range(rows):
        y = first + r * pitch_s
        for side, x0 in (("R", -W / 2 + 0.08), ("L", aisle / 2)):
            if side == "L" and any(a - 0.35 < y < b + 0.35 for (a, b) in rear_door): continue   # rear door well
            seat(x0, y)
    if P["rear_bench"]:
        inner.append(box("RearBench", -W / 2 + 0.08, W / 2 - 0.08, yR - 0.75, yR - 0.30, FL + 0.48, FL + 0.58, M_SEAT, bevel=0.03))
        inner.append(box("RearBenchBack", -W / 2 + 0.08, W / 2 - 0.08, yR - 0.30, yR - 0.20, FL + 0.56, FL + 1.25, M_SEAT, bevel=0.03))
    for s in (-1, 1):
        inner.append(cyl("GrabRail", 0.016, yR - yF - 1.6, (s * aisle / 2, (yF + yR) / 2 + 0.6, H - 0.35), (math.pi / 2, 0, 0), M_STEEL, verts=8))
    for y in np.linspace(yF + 2.0, yR - 1.0, 4):
        inner.append(box("CeilingLight", -0.12, 0.12, y - 0.4, y + 0.4, H - 0.12, H - 0.10, M_WHT))

    # ---- door leaves (vehicle left, glass with a body-colour kick panel), outside the LOD groups
    door_nodes = []
    for i, (d0, d1) in enumerate(P["doors"]):
        nm = "DoorFront" if i == 0 else "DoorRear"
        leaf = link(bpy.data.objects.new(nm, None), root); door_nodes.append(nm)
        g = box(nm + "_Glass", W / 2 - 0.01, W / 2 + 0.02, -d0 + 0.05, -d1 - 0.05, SK + 0.75, H - 0.34, M_GLASS)
        k = box(nm + "_Panel", W / 2 - 0.01, W / 2 + 0.025, -d0 + 0.04, -d1 - 0.04, SK + 0.08, SK + 0.75, M_TRIM)
        f = box(nm + "_Frame", W / 2 + 0.02, W / 2 + 0.035, -d0 + 0.02, -d1 - 0.02, H - 0.36, H - 0.32, M_STEEL)
        for o in (g, k, f): o.parent = leaf

    # ---- lamps (named groups, outside the LOD groups)
    def lampgroup(name, parts):
        grp = link(bpy.data.objects.new(name, None), root)
        for i, (kind, a) in enumerate(parts):
            o = cyl(f"{name}_{i}", a[3], 0.05, (a[0], a[1], a[2]), (math.pi / 2, 0, 0), a[4], verts=20) if kind == "round" else box(f"{name}_{i}", *a)
            o.parent = grp
        return grp
    hz = SK + 0.55
    lampgroup("Lamp_Head", [("round", (s * hx, yF - 0.02, hz, 0.085, M_HEAD)) for s in (-1, 1) for hx in (W / 2 - 0.25, W / 2 - 0.47)])
    lampgroup("Lamp_IndicatorL", [("box", (W / 2 - 0.30, W / 2 - 0.08, yF - 0.03, yF, hz + 0.17, hz + 0.25, M_AMB)),
                                  ("box", (W / 2 - 0.22, W / 2 - 0.06, yR, yR + 0.03, FL + 0.55, FL + 0.70, M_AMB))])
    lampgroup("Lamp_IndicatorR", [("box", (-W / 2 + 0.08, -W / 2 + 0.30, yF - 0.03, yF, hz + 0.17, hz + 0.25, M_AMB)),
                                  ("box", (-W / 2 + 0.06, -W / 2 + 0.22, yR, yR + 0.03, FL + 0.55, FL + 0.70, M_AMB))])
    lampgroup("Lamp_Brake", [("box", (s * (W / 2 - 0.14) - 0.08, s * (W / 2 - 0.14) + 0.08, yR, yR + 0.03, FL + 0.05, FL + 0.50, M_RED)) for s in (-1, 1)]
                            + [("box", (-0.35, 0.35, yR, yR + 0.03, H - 0.22, H - 0.17, M_RED))])
    lampgroup("Lamp_Reverse", [("box", (s * (W / 2 - 0.36) - 0.07, s * (W / 2 - 0.36) + 0.07, yR, yR + 0.03, FL + 0.10, FL + 0.24, M_WHT)) for s in (-1, 1)])

    # ---- LOD groups (one mesh per material keeps the node and mesh counts low)
    def by_mat(objs, tag, parent):
        groups = {}
        for o in objs: groups.setdefault(o.data.materials[0].name, []).append(o)
        return [join(v, f"{tag}_{k}", parent) for k, v in groups.items()]
    import copy
    lod1 = []
    for o in [shell] + glass + trim:                                  # LOD1: exterior without the small trim pieces and interior
        if o.name.startswith(("Pillar", "GrilleBar", "Mirror", "Carrier", "Ladder", "MudFlap", "WinRail")): continue
        c = o.copy(); c.data = o.data.copy(); scn.collection.objects.link(c); lod1.append(c)
    by_mat([shell] + glass + trim + inner, "L0", lod[0])
    by_mat(lod1, "L1", lod[1])
    for o in moving: o.parent = lod[0]                               # separate nodes: the game turns them
    blk = box("Block", -W / 2, W / 2, yF, yR, SK, H, M_BODY, bevel=0.12, seg=1); side_uv(blk, P); blk.parent = lod[2]

    # ---- export GLB
    bpy.ops.object.select_all(action="SELECT")
    glb = os.path.join(PKG, "model.glb")
    bpy.ops.export_scene.gltf(filepath=glb, export_format="GLB", export_yup=True, export_apply=True, export_materials="EXPORT",
                              export_image_format="AUTO", export_animations=False, export_cameras=False, export_lights=False)
    tris = sum(len(p.vertices) - 2 for o in lod[0].children for p in o.data.polygons)

    # ---- preview (Workbench, 3/4 front, LOD0 only)
    M_TYRE = mat("PreviewTyre", (0.03, 0.03, 0.03, 1)); M_HUB = mat("PreviewHub", (0.55, 0.56, 0.58, 1))
    for y in (FA, RA):                                               # preview-only wheels (the game fits its own)
        for s in (-1, 1):
            cyl("PvTyre", WR, 0.30, (s * P["track"] / 2, y, WR), (0, math.pi / 2, 0), M_TYRE, verts=32)
            cyl("PvHub", WR * 0.55, 0.32, (s * P["track"] / 2, y, WR), (0, math.pi / 2, 0), M_HUB, verts=24)
    lod[1].hide_render = lod[2].hide_render = True
    for c in lod[1].children + lod[2].children: c.hide_render = True
    cam = link(bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))); scn.camera = cam
    cam.location = (8.5 * L / 11, -L * 0.95, 3.9); cam.data.lens = 38
    aim = link(bpy.data.objects.new("aim", None)); aim.location = (0, -L * 0.12, 1.5)
    tc = cam.constraints.new("TRACK_TO"); tc.target = aim; tc.track_axis = "TRACK_NEGATIVE_Z"; tc.up_axis = "UP_Y"
    scn.render.engine = "BLENDER_WORKBENCH"; scn.display.shading.color_type = "TEXTURE"; scn.display.shading.light = "STUDIO"
    scn.display.shading.show_cavity = True
    scn.render.resolution_x, scn.render.resolution_y = 640, 360
    scn.world = bpy.data.worlds.new("w"); scn.world.color = (0.55, 0.62, 0.70); scn.display.shading.background_type = "WORLD"
    scn.render.filepath = os.path.join(PKG, "preview.png"); bpy.ops.render.render(write_still=True)

    # ---- JSON + licence (vehicle frame: +X right, +Y up, +Z forward; origin on the ground at the centre)
    manifest = {"formatVersion": 1, "vehicleId": P["id"], "displayName": P["name"], "author": "Bharat Bus Simulator",
                "version": "1.0.0", "description": P["desc"] + " Built-in. Dimensions are approximations of the class.", "licence": "CC0 1.0",
                "model": "model.glb", "vehicleConfig": "vehicle.json", "preview": "preview.png"}
    vehicle = {
        "formatVersion": 1,
        "dimensions": {"length": round(L + 0.24, 2), "width": round(min(W + 0.05, 2.6), 2), "height": round(H + (0.24 if P["carrier"] else 0.08), 2)},
        "modelTransform": {"position": [0, 0, 0], "rotationEuler": [0, 0, 0], "scale": 1.0},
        "mass": P["mass"], "centreOfMass": list(P["com"]),
        "axles": [
            {"z": P["front_axle"], "track": P["track"], "wheelRadius": WR, "steering": True, "drive": False, "dual": False, "maxSteerDeg": P["steer"]},
            {"z": P["rear_axle"], "track": P["track"], "wheelRadius": WR, "steering": False, "drive": True, "dual": True}],
        "suspension": {"travel": 0.26, "rideFrequencyFront": P["ride"][0], "rideFrequencyRear": P["ride"][1], "dampingRatio": P["damping"],
                       "antiRollFront": P["antiroll"][0], "antiRollRear": P["antiroll"][1]},
        "bodyCollider": {"center": [0, round((SK + H) / 2, 2), 0], "size": [round(W - 0.05, 2), round(H - SK - 0.05, 2), round(L - 0.1, 2)]},
        "driverEye": [round(W / 2 - 0.58, 2), round(FL + 1.32, 2), round(L / 2 - 1.62, 2)],
        "seats": P["seats"],
        "powertrain": P["powertrain"],
        "wheels": {"useBuiltInWheels": True, "nodes": {}},
        "lights": {"headlights": ["Lamp_Head"], "brake": ["Lamp_Brake"], "reverse": ["Lamp_Reverse"],
                   "indicatorLeft": ["Lamp_IndicatorL"], "indicatorRight": ["Lamp_IndicatorR"],
                   "headlightBeams": [[-(W / 2 - 0.36), round(SK + 0.55, 2), round(L / 2 + 0.05, 2)], [W / 2 - 0.36, round(SK + 0.55, 2), round(L / 2 + 0.05, 2)]]},
        "doors": [{"node": nm, "openOffset": [-0.07, 0, -round(abs(d0 - d1) - 0.1, 2)], "openSeconds": 1.3} for nm, (d0, d1) in zip(door_nodes, P["doors"])],
    }
    json.dump(manifest, open(os.path.join(PKG, "manifest.json"), "w"), indent=2)
    json.dump(vehicle, open(os.path.join(PKG, "vehicle.json"), "w"), indent=2)
    open(os.path.join(PKG, "LICENSE.txt"), "w").write(f"{P['name']} - original built-in vehicle for Bharat Bus Simulator (procedural, Tools/Blender/build_hill_buses.py).\n"
                                                    "CC0 1.0 Universal: no rights reserved. https://creativecommons.org/publicdomain/zero/1.0/\n")
    os.remove(os.path.join(PKG, "livery.png"))                       # embedded in model.glb
    zp = os.path.join(OUT, P["id"] + ".vehiclemod")
    with zipfile.ZipFile(zp, "w", zipfile.ZIP_DEFLATED) as z:
        for f in ("manifest.json", "vehicle.json", "model.glb", "preview.png", "LICENSE.txt"): z.write(os.path.join(PKG, f), f)
    print(f"BUS {P['id']}: {os.path.getsize(glb) // 1024} KB glb, LOD0 {tris} triangles, package {os.path.getsize(zp) // 1024} KB")

for P in BUSES:
    if ONLY and P["id"] != ONLY: continue
    build(P)
