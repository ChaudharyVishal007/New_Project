"""
Converts third-party CC0 tevy vehicles (ThirdParty/tevy, see its LICENSE.md) into Bharat Bus Simulator traffic FBXs
(living traffic, step 1). Same conventions as build_traffic_vehicles.py (P2-01) so TrafficPrefabBuilder can wire them:

  Body        LOD0 = tevy's LOD2 file (3.5-8k tris). Material slot 0 "TrafficPaint" (the tevy 'paint' faces, tinted per
              vehicle in Unity), slot 1 "TrafficDetail" (every other face, UVs at a cell of the shared 64 px palette)
  Body_LOD1   decimated Body (35 %)
  Body_LOD2   Body + wheels joined and decimated (~12 %): one draw call at a distance
  Wheel_*     one object per wheel, origin at the hub, axle along X (TrafficVehicle spins them about X)
  Fork        two-wheelers: the front fork, origin at its top (steered with the front wheel)
  SteeringWheel + SteeringAxis (empty: SteeringWheel origin + the column axis) where the model has a steering wheel
  Lamps       head (slot 0), tail / brake (1), indicator left (2), indicator right (3); faces from tevy's light
              materials, indicators added where the model has none (amber, at the corners; DERIVED placement)
  Rider       two-wheelers: a simple rider from the project palette (the tevy bikes have none)
  Front / Size markers (front bumper; length, width, height)

Blender frame (as build_traffic_vehicles.py): front faces -Y, +X is the vehicle's left, ground at z = 0. tevy is
+Y up, +Z forward in glTF; Blender's importer turns that into +Z up, -Y forward, so only the ground offset changes.
Run headless:
  blender -b -P Tools/Blender/convert_tevy_traffic.py -- <out_dir> [slug ...]
"""
import bpy, bmesh, math, os, sys, json
from mathutils import Vector
from mathutils.bvhtree import BVHTree

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "."
ONLY = set(argv[1:])
SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "ThirdParty", "tevy")
os.makedirs(OUT, exist_ok=True)

# vehicle name in the game, two-wheeler?, decimation of LOD1 / LOD2
SPECS = {
    "hatchback": ("Hatchback2", False), "suv": ("SUV", False), "estate-car": ("Estate", False), "offroad-4x4": ("Offroad", False),
    "pickup-truck": ("Pickup", False), "kei-van": ("MiniVan", False), "delivery-van": ("DeliveryVan", False), "yellow-taxi": ("Taxi", False),
    "sport-motorcycle": ("SportBike", True), "cruiser-motorcycle": ("Cruiser", True), "motor-scooter": ("Scooter", True),
    "dump-truck": ("DumpTruck", False), "cement-mixer-truck": ("Mixer", False), "fuel-truck": ("Tanker", False),
    "city-bus": ("CityBus", False), "ambulance": ("Ambulance", False),
}

# the shared traffic palette (same cells as build_traffic_vehicles.py PAL; keep in sync)
PAL = {
    "glass": (0, 0, (28, 36, 44)), "trim": (1, 0, (30, 30, 32)), "tyre": (2, 0, (18, 18, 18)), "chrome": (3, 0, (170, 172, 176)),
    "head": (4, 0, (235, 235, 220)), "tail": (5, 0, (170, 20, 18)), "amber": (6, 0, (230, 140, 20)), "rim": (7, 0, (120, 122, 126)),
    "wood": (0, 1, (120, 82, 46)), "tarp": (1, 1, (40, 70, 120)), "tarp2": (2, 1, (150, 120, 40)), "seat": (3, 1, (35, 30, 28)),
    "skin": (4, 1, (150, 105, 80)), "shirt": (5, 1, (70, 90, 130)), "pants": (6, 1, (45, 45, 55)), "helmet": (7, 1, (180, 30, 30)),
    "plate": (0, 2, (225, 225, 210)), "under": (1, 2, (40, 38, 36)), "grille": (2, 2, (24, 24, 26)), "yellowplate": (3, 2, (230, 190, 30)),
}
VEHICLE_CELLS = ["glass", "trim", "tyre", "chrome", "head", "tail", "amber", "rim", "wood", "tarp", "tarp2", "seat", "plate", "under", "grille", "yellowplate"]
BY_NAME = [("mirror_glass", "chrome"), ("glass", "glass"), ("window", "glass"), ("tire", "tyre"), ("tyre", "tyre"), ("rubber", "tyre"),
           ("rim_machined", "chrome"), ("chrome", "chrome"), ("rim", "rim"), ("caliper", "rim"), ("panel_gap", "grille"), ("grille", "grille"),
           ("trim_matte", "trim"), ("trim_gloss", "trim"), ("trim", "trim"), ("interior", "seat"), ("leather", "seat"), ("seat", "seat"),
           ("plate", "plate"), ("under", "under"), ("chassis", "under"), ("frame", "under")]

def cell_uv(name):
    cx, cy, _ = PAL[name]
    return ((cx + 0.5) / 8, 1 - (cy + 0.5) / 8)

def base_colour(m):
    if m and m.use_nodes:
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                c = n.inputs["Base Color"].default_value; return (c[0], c[1], c[2])
    return tuple(m.diffuse_color[:3]) if m else (0.5, 0.5, 0.5)

def srgb(c):   # linear -> sRGB 0..255 for the palette comparison
    return tuple(255 * (12.92 * x if x <= 0.0031308 else 1.055 * x ** (1 / 2.4) - 0.055) for x in c)

def part_for(m):
    n = (m.name if m else "").lower().split(".")[0]
    for key, part in BY_NAME:
        if key in n: return part
    c = srgb(base_colour(m))
    return min(VEHICLE_CELLS, key=lambda p: sum((a - b) ** 2 for a, b in zip(c, PAL[p][2])))

def is_paint(m):
    n = (m.name if m else "").lower()
    return n.startswith("paint") or ("paint" in n and "rim" not in n)

def is_lamp(m):
    n = (m.name if m else "").lower().split(".")[0]
    return "light" in n or "lamp" in n or "indicator" in n or n in ("red", "amber")

def mat(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1); return m

def tris_of(o):
    me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    return sum(len(p.vertices) - 2 for p in me.polygons)

def bake(o):
    """Bake the world transform into the mesh and unparent (keeps world placement)."""
    mw = o.matrix_world.copy(); o.parent = None; o.data = o.data.copy(); o.data.transform(mw); o.matrix_world.identity()

def set_origin(o, p):
    o.data.transform(__import__("mathutils").Matrix.Translation(-p)); o.location = p

def strip_ktx2(src, dst):
    """Copy of a GLB without its KTX2 (KHR_texture_basisu) textures, which Blender cannot read. tevy's vehicles use them
    only for an AO map and a tyre normal map; the converted vehicles use the shared palette instead."""
    import struct
    b = open(src, "rb").read()
    jl, _ = struct.unpack("<II", b[12:20]); j = json.loads(b[20:20 + jl]); rest = b[20 + jl:]
    for key in ("extensionsUsed", "extensionsRequired"):
        if key in j: j[key] = [e for e in j[key] if e != "KHR_texture_basisu"]
    j.pop("textures", None); j.pop("images", None); j.pop("samplers", None)
    for m in j.get("materials", []):
        for t in ("normalTexture", "occlusionTexture", "emissiveTexture"): m.pop(t, None)
        pbr = m.get("pbrMetallicRoughness", {})
        for t in ("baseColorTexture", "metallicRoughnessTexture"): pbr.pop(t, None)
        for ext in m.get("extensions", {}).values():
            if isinstance(ext, dict):
                for k in [k for k in ext if k.endswith("Texture")]: ext.pop(k)
    js = json.dumps(j, separators=(",", ":")).encode(); js += b" " * ((4 - len(js) % 4) % 4)
    body = struct.pack("<II", len(js), 0x4E4F534A) + js + rest
    open(dst, "wb").write(struct.pack("<III", 0x46546C67, 2, 12 + len(body)) + body)

def decode_ktx2(src, dst, work):
    """Copy of a GLB with every KTX2 (KHR_texture_basisu) image decoded to PNG by Binomial's basisu (Apache-2.0,
    build-time only), so Blender can read the textures. Falls back to stripping them when basisu is missing."""
    import struct, subprocess, glob, shutil
    if not shutil.which("basisu"): strip_ktx2(src, dst); return
    b = open(src, "rb").read()
    jl, _ = struct.unpack("<II", b[12:20]); j = json.loads(b[20:20 + jl]); o = 20 + jl
    bl, _ = struct.unpack("<II", b[o:o + 8]); binc = bytearray(b[o + 8:o + 8 + bl])
    os.makedirs(work, exist_ok=True)
    pngs = []
    for i, im in enumerate(j.get("images", [])):
        bv = j["bufferViews"][im["bufferView"]]; off = bv.get("byteOffset", 0)
        k = os.path.join(work, f"img{i}.ktx2"); open(k, "wb").write(binc[off:off + bv["byteLength"]])
        for f in glob.glob(os.path.join(work, f"img{i}_unpacked*")): os.remove(f)
        subprocess.run(["basisu", "-unpack", k, "-no_ktx", "-output_path", work], capture_output=True)
        cand = sorted(glob.glob(os.path.join(work, f"img{i}_unpacked_rgb_RGBA32_level_0*.png")))
        pngs.append(open(cand[0], "rb").read() if cand else None)
    # rebuild the binary chunk: PNG images appended as new buffer views
    newbin = bytearray(binc)
    for i, data in enumerate(pngs):
        if data is None: continue
        while len(newbin) % 4: newbin.append(0)
        j["bufferViews"].append({"buffer": 0, "byteOffset": len(newbin), "byteLength": len(data)}); newbin += data
        j["images"][i] = {"bufferView": len(j["bufferViews"]) - 1, "mimeType": "image/png", "name": j["images"][i].get("name", f"img{i}")}
    for t in j.get("textures", []):
        ext = t.pop("extensions", {}).get("KHR_texture_basisu")
        if ext is not None: t["source"] = ext["source"]
    for key in ("extensionsUsed", "extensionsRequired"):
        if key in j: j[key] = [e for e in j[key] if e != "KHR_texture_basisu"]
    while len(newbin) % 4: newbin.append(0)
    j["buffers"][0]["byteLength"] = len(newbin)
    js = json.dumps(j, separators=(",", ":")).encode(); js += b" " * ((4 - len(js) % 4) % 4)
    body = struct.pack("<II", len(js), 0x4E4F534A) + js + struct.pack("<II", len(newbin), 0x004E4942) + bytes(newbin)
    open(dst, "wb").write(struct.pack("<III", 0x46546C67, 2, 12 + len(body)) + body)

def body_texture(m):
    """The base-colour image of a textured tevy body material (the '<slug>_body2' atlas), or None."""
    if not m or not m.use_nodes: return None
    for n in m.node_tree.nodes:
        if n.type == "BSDF_PRINCIPLED":
            for l in n.inputs["Base Color"].links:
                if l.from_node.type == "TEX_IMAGE" and l.from_node.image: return l.from_node.image
    return None

def convert(slug):
    name, two_wheeler = SPECS[slug]
    for o in list(bpy.data.objects): bpy.data.objects.remove(o, do_unlink=True)
    tmp = os.path.join(__import__("tempfile").gettempdir(), f"bbs_{slug}_png.glb"); decode_ktx2(os.path.join(SRC, slug, "lod2.glb"), tmp, os.path.join(__import__("tempfile").gettempdir(), "bbs_tevy_ktx"))
    bpy.ops.import_scene.gltf(filepath=tmp); os.remove(tmp)
    meshes = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    for o in meshes: bake(o)
    for o in [o for o in bpy.context.scene.objects if o.type != "MESH"]: bpy.data.objects.remove(o, do_unlink=True)

    def part_name(o): return o.name.lower().split(".")[0].replace("_mesh", "")
    # wheel_<id>_mesh and wheel_<id>_fittings (hub, brake disc) spin together: one object per wheel. spare_wheel is body.
    groups = {}
    for o in meshes:
        n = part_name(o)
        if n.startswith("wheel_"):
            groups.setdefault(n.replace("_fittings", ""), []).append(o)
    wheels = []
    for key, objs in sorted(groups.items()):
        if len(objs) > 1:
            bpy.ops.object.select_all(action="DESELECT")
            for o in objs: o.select_set(True)
            bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
            j = bpy.context.view_layer.objects.active; meshes = [m for m in meshes if m not in objs] + [j]; objs = [j]
        objs[0].name = key; wheels.append(objs[0])
    steer = next((o for o in meshes if part_name(o) == "steering_wheel"), None)
    fork = next((o for o in meshes if part_name(o) == "fork"), None) if two_wheeler else None
    rest = [o for o in meshes if o not in wheels and o is not steer and o is not fork]

    # ground and centre: lowest point z = 0, centred in x
    allv = [o.matrix_world @ v.co for o in meshes for v in o.data.vertices]
    zmin = min(v.z for v in allv); xmid = (min(v.x for v in allv) + max(v.x for v in allv)) / 2
    for o in meshes: o.data.transform(__import__("mathutils").Matrix.Translation((-xmid, 0, -zmin)))
    allv = [o.matrix_world @ v.co for o in meshes for v in o.data.vertices]
    L = max(v.y for v in allv) - min(v.y for v in allv); W = max(v.x for v in allv) - min(v.x for v in allv); H = max(v.z for v in allv)
    yfront = min(v.y for v in allv); yrear = max(v.y for v in allv)

    PAINT = mat("TrafficPaint", (0.9, 0.9, 0.9)); DETAIL = mat("TrafficDetail", (0.3, 0.3, 0.3)); TEX = mat("TrafficTex", (1, 1, 1))
    LAMPMATS = [mat("LampHead", (1, 1, 0.9)), mat("LampTail", (0.7, 0.05, 0.05)), mat("LampIndL", (0.9, 0.5, 0.1)), mat("LampIndR", (0.9, 0.5, 0.1))]

    # ---- body: join everything that is not a wheel / steering wheel / fork
    bpy.ops.object.select_all(action="DESELECT")
    for o in rest: o.select_set(True)
    bpy.context.view_layer.objects.active = rest[0]; bpy.ops.object.join(); body = bpy.context.view_layer.objects.active; body.name = "Body"
    src_mats = list(body.data.materials)
    bm = bmesh.new(); bm.from_mesh(body.data)
    uv = bm.loops.layers.uv.verify()
    lamp_faces = []; tex_img = [None]
    for f in bm.faces:
        m = src_mats[f.material_index] if f.material_index < len(src_mats) else None
        if m is not None and is_lamp(m):
            lamp_faces.append(f); continue
        if m is not None and body_texture(m) is not None and m.name.lower().split(".")[0].endswith("_body2"):
            f.material_index = 2; tex_img[0] = body_texture(m); continue     # baked atlas: keep its own UVs
        if m is not None and is_paint(m):
            f.material_index = 0
            for l in f.loops: l[uv].uv = (0.5, 0.5)
        else:
            f.material_index = 1; c = cell_uv(part_for(m))
            for l in f.loops: l[uv].uv = c
    # ---- lamps: classify tevy light faces by colour and position
    lb = bmesh.new(); luv = lb.loops.layers.uv.verify(); vmap = {}
    head_z, tail_z = [], []
    for f in lamp_faces:
        m = src_mats[f.material_index]; c = srgb(base_colour(m)); ctr = f.calc_center_median()
        red = c[0] > 120 and c[1] < 90 and c[2] < 90; amber = c[0] > 150 and 70 < c[1] < 190 and c[2] < 90
        if amber: slot = 2 if ctr.x > 0 else 3
        elif red or ctr.y > 0: slot = 1
        else: slot = 0
        (head_z if slot == 0 else tail_z if slot == 1 else []).append(ctr.z)
        vs = []
        for v in f.verts:
            if v.index not in vmap: vmap[v.index] = lb.verts.new(v.co)
            vs.append(vmap[v.index])
        try:
            nf = lb.faces.new(vs); nf.material_index = slot
            cell = cell_uv(["head", "tail", "amber", "amber"][slot])
            for l in nf.loops: l[luv].uv = cell
        except ValueError: pass
    bmesh.ops.delete(bm, geom=lamp_faces, context="FACES")
    # slots first: clearing a mesh's materials after writing it resets every face index to 0
    body.data.materials.clear(); body.data.materials.append(PAINT); body.data.materials.append(DETAIL); body.data.materials.append(TEX)
    bm.to_mesh(body.data); bm.free()
    if tex_img[0] is not None:   # the vehicle's own colour atlas, saved next to its FBX (PNG; Unity compresses it)
        img = tex_img[0]; img.filepath_raw = os.path.join(OUT, f"Traffic_{name}_Tex.png"); img.file_format = "PNG"; img.save()
    # tail / brake lamps where the model has none (red, rear corners) and indicators where it has none (amber, four
    # corners): small boxes at DERIVED positions, placed ON the body surface (fleet audit T2: placed on the bounding-box
    # corners they floated 8-109 cm in front of / behind curved bodywork). A ray from outside along the length axis finds
    # the body at (x, z); if it misses at the corner, x steps inward 5 cm at a time (up to 40 cm).
    bvh = BVHTree.FromPolygons([v.co.copy() for v in body.data.vertices], [list(pl.vertices) for pl in body.data.polygons])
    def on_surface(x, z, front, depth):
        sgn = 1.0 if x >= 0 else -1.0
        for k in range(9):
            xx = x - sgn * 0.05 * k
            o = Vector((xx, yfront - 1.0, z)) if front else Vector((xx, yrear + 1.0, z))
            d = Vector((0, 1, 0)) if front else Vector((0, -1, 0))
            hit, _, _, _ = bvh.ray_cast(o, d, (yrear - yfront) + 2.0)
            if hit is not None:
                return xx, hit.y + (-1 if front else 1) * (depth * 0.5 - 0.004)   # box face 4 mm proud of the surface
        return x, (yfront - 0.005) if front else (yrear + 0.005)
    has_tail = any(f.material_index == 1 for f in lb.faces)
    if not has_tail:
        tw = 0.08 if two_wheeler else 0.22
        tzz = min(0.85, H * 0.4) if not two_wheeler else 0.75
        for x in ((0.0,) if two_wheeler else (W / 2 - 0.35, -(W / 2 - 0.35))):
            x, yy = on_surface(x, tzz, False, 0.03)
            r = bmesh.ops.create_cube(lb, size=1.0)
            for v in r["verts"]: v.co = Vector((x + v.co.x * tw, yy + v.co.y * 0.03, tzz + v.co.z * 0.08))
            for f in {f for v in r["verts"] for f in v.link_faces}:
                f.material_index = 1
                for l in f.loops: l[luv].uv = cell_uv("tail")
        tail_z.append(tzz)
    has_ind = any(f.material_index >= 2 for f in lb.faces)
    hz = sum(head_z) / len(head_z) if head_z else min(0.75, H * 0.45)
    tz = sum(tail_z) / len(tail_z) if tail_z else min(0.85, H * 0.45)
    if not has_ind:
        iw = 0.07 if two_wheeler else 0.12
        for side, slot in ((1, 2), (-1, 3)):
            for front, z in ((True, hz), (False, tz)):
                x, y = on_surface(side * (W / 2 - (0.15 if not two_wheeler else 0.2)), z, front, 0.03)
                r = bmesh.ops.create_cube(lb, size=1.0)
                for v in r["verts"]: v.co = Vector((x + v.co.x * iw, y + v.co.y * 0.03, z + v.co.z * 0.06))
                for f in {f for v in r["verts"] for f in v.link_faces}:
                    f.material_index = slot
                    for l in f.loops: l[luv].uv = cell_uv("amber")
    lamps = bpy.data.objects.new("Lamps", bpy.data.meshes.new("Lamps")); bpy.context.scene.collection.objects.link(lamps)
    lb.to_mesh(lamps.data); lb.free()
    for m in LAMPMATS: lamps.data.materials.append(m)

    # ---- wheels: origin at the hub, detail palette, name by tevy part
    wobjs = []
    for o in wheels:
        o.name = "Wheel_" + part_name(o).split("_", 1)[1].upper()
        b2 = bmesh.new(); b2.from_mesh(o.data); u2 = b2.loops.layers.uv.verify(); ms = list(o.data.materials)
        for f in b2.faces:
            c = cell_uv(part_for(ms[f.material_index] if f.material_index < len(ms) else None))
            f.material_index = 0
            for l in f.loops: l[u2].uv = c
        b2.to_mesh(o.data); b2.free(); o.data.materials.clear(); o.data.materials.append(DETAIL)
        vs = [v.co for v in o.data.vertices]
        hub = Vector(((min(v.x for v in vs) + max(v.x for v in vs)) / 2, (min(v.y for v in vs) + max(v.y for v in vs)) / 2, (min(v.z for v in vs) + max(v.z for v in vs)) / 2))
        set_origin(o, hub); wobjs.append(o)
    # the fork (two-wheelers) is steered with the front wheel
    if fork:
        fork.name = "Fork"
        b2 = bmesh.new(); b2.from_mesh(fork.data); u2 = b2.loops.layers.uv.verify(); ms = list(fork.data.materials)
        for f in b2.faces:
            m = ms[f.material_index] if f.material_index < len(ms) else None
            if body_texture(m) is not None and m.name.lower().split(".")[0].endswith("_body2"): f.material_index = 2; continue
            f.material_index = 0 if is_paint(m) else 1; c = (0.5, 0.5) if is_paint(m) else cell_uv(part_for(m))
            for l in f.loops: l[u2].uv = c
        fork.data.materials.clear(); fork.data.materials.append(PAINT); fork.data.materials.append(DETAIL); fork.data.materials.append(TEX); b2.to_mesh(fork.data); b2.free()
        vs = [v.co for v in fork.data.vertices]
        set_origin(fork, Vector((0, min(v.y for v in vs) + 0.5 * (max(v.y for v in vs) - min(v.y for v in vs)), max(v.z for v in vs))))
    # steering wheel: origin at its centre; SteeringAxis empty marks the column axis (smallest spread of its vertices)
    axis_empty = None
    if steer:
        steer.name = "SteeringWheel"
        b2 = bmesh.new(); b2.from_mesh(steer.data); u2 = b2.loops.layers.uv.verify(); ms = list(steer.data.materials)
        for f in b2.faces:
            c = cell_uv(part_for(ms[f.material_index] if f.material_index < len(ms) else None)); f.material_index = 0
            for l in f.loops: l[u2].uv = c
        b2.to_mesh(steer.data); b2.free(); steer.data.materials.clear(); steer.data.materials.append(DETAIL)
        vs = [v.co.copy() for v in steer.data.vertices]
        c = sum(vs, Vector()) / len(vs); set_origin(steer, c)
        cov = [[sum((v - c)[i] * (v - c)[j] for v in vs) for j in range(3)] for i in range(3)]
        import numpy as np
        w, vec = np.linalg.eigh(np.array(cov)); ax = Vector(vec[:, 0]).normalized()
        if ax.y > 0: ax = -ax   # towards the driver (rear)
        axis_empty = bpy.data.objects.new("SteeringAxis", None); bpy.context.scene.collection.objects.link(axis_empty)
        axis_empty.location = c + ax * 0.2

    # ---- rider for two-wheelers (project palette; APPROXIMATION of a seated rider with a helmet)
    # Fleet audit T3 (2026-12-22): the rider was 12 boxes and rendered black: its UVs were written to the rider mesh's own
    # UV layer, which the join dropped (the body's layer has another name), so every face sampled the palette corner.
    # Now: the body's UV layer name, and a shaped figure (tapered torso, round helmet with visor, jointed arms to the
    # handlebar, bent legs to the foot rests, hands, shoes), 524 triangles (the old boxes: 96). Original geometry, project palette.
    rider = None
    if two_wheeler:
        from mathutils import Matrix
        rb = bmesh.new(); uvname = body.data.uv_layers.active.name if body.data.uv_layers.active else "UVMap"
        ruv = rb.loops.layers.uv.get(uvname) or rb.loops.layers.uv.new(uvname)
        seat_z = 0.78 if slug != "motor-scooter" else 0.74
        lean = 0.35 if slug == "sport-motorcycle" else 0.08
        def paint(geom_verts, part):
            for f in {f for v in geom_verts for f in v.link_faces}:
                f.material_index = 1
                for l in f.loops: l[ruv].uv = cell_uv(part)
        def limb(a, b, r1, r2, part, seg=8):
            a, b = Vector(a), Vector(b); d = b - a
            rot = d.to_track_quat("Z", "Y").to_matrix().to_4x4()
            m = Matrix.Translation((a + b) / 2) @ rot
            res = bmesh.ops.create_cone(rb, cap_ends=True, segments=seg, radius1=r1, radius2=r2, depth=d.length, matrix=m)
            paint(res["verts"], part)
        def ball(c, r, part, sx=1.0, sy=1.0, sz=1.0, u=10, v=6):
            m = Matrix.Translation(Vector(c)) @ Matrix.Diagonal((sx, sy, sz, 1.0))
            res = bmesh.ops.create_uvsphere(rb, u_segments=u, v_segments=v, radius=r, matrix=m)
            paint(res["verts"], part)
        def block(c, sz, part):
            res = bmesh.ops.create_cube(rb, size=1.0)
            for v in res["verts"]: v.co = Vector((c[0] + v.co.x * sz[0], c[1] + v.co.y * sz[1], c[2] + v.co.z * sz[2]))
            paint(res["verts"], part)
        yc = (yfront + yrear) / 2 + 0.12                        # seat (front is -Y)
        hip = (0.0, yc + 0.02, seat_z + 0.06)
        sh = (0.0, yc - 0.10 - lean * 0.55, seat_z + 0.62 - lean * 0.12)   # shoulders
        bar_y, bar_z = yfront + (0.42 if slug != "motor-scooter" else 0.38), seat_z + 0.24 + (0.0 if slug != "sport-motorcycle" else -0.08)
        bar_x = 0.29
        if fork:   # grips: the outermost fork vertices near its top (the handlebar is part of the fork), if they look like one
            bpy.context.view_layer.update(); fv = [fork.matrix_world @ v.co for v in fork.data.vertices]; ftop = max(v.z for v in fv)
            grips = [v for v in fv if v.z > ftop - 0.12 and abs(v.x) > 0.18]
            if grips:
                gx = sum(abs(v.x) for v in grips) / len(grips); gy = sum(v.y for v in grips) / len(grips); gz = sum(v.z for v in grips) / len(grips)
                print(f"RIDER {slug}: grips x {gx:.2f} y {gy - yfront:.2f} from front z {gz:.2f} (default 0.29 / {bar_y - yfront:.2f} / {bar_z:.2f})")
                if 0.18 < gx < 0.45 and seat_z < gz < seat_z + 0.5: bar_x, bar_y, bar_z = gx - 0.02, gy, gz
        limb(hip, sh, 0.15, 0.19, "shirt", seg=10)                     # torso, wider at the shoulders
        head = (0.0, sh[1] - 0.05 - lean * 0.25, sh[2] + 0.20)
        limb(sh, (0.0, head[1], head[2] - 0.12), 0.05, 0.05, "skin", seg=6)   # neck
        ball(head, 0.14, "helmet", 0.95, 1.05, 1.0)                    # helmet
        ball((0.0, head[1] - 0.118, head[2] - 0.01), 0.075, "glass", 1.2, 0.5, 0.75, u=8, v=4)   # visor, proud of the helmet front (0.147)
        for s in (1, -1):
            shoulder = (s * 0.19, sh[1], sh[2] - 0.03); hand = (s * bar_x, bar_y, bar_z)
            elbow = ((shoulder[0] + hand[0]) / 2 + s * 0.04, (shoulder[1] + hand[1]) / 2, (shoulder[2] + hand[2]) / 2 - 0.07)
            limb(shoulder, elbow, 0.055, 0.05, "shirt"); limb(elbow, hand, 0.045, 0.04, "shirt")
            ball(hand, 0.045, "skin", u=6, v=4)
            hipj = (s * 0.11, hip[1], hip[2]); knee = (s * 0.17, yc - 0.34, seat_z + 0.04)
            foot = (s * 0.15, yc - 0.38 + (0.06 if slug == "motor-scooter" else 0.0), 0.30 if slug != "motor-scooter" else 0.26)
            limb(hipj, knee, 0.075, 0.06, "pants"); limb(knee, foot, 0.055, 0.045, "pants")
            block((foot[0], foot[1] - 0.06, foot[2] - 0.04), (0.09, 0.22, 0.08), "seat")   # shoe
        rider = bpy.data.objects.new("Rider", bpy.data.meshes.new("Rider")); bpy.context.scene.collection.objects.link(rider)
        rider.data.materials.append(PAINT); rider.data.materials.append(DETAIL); rider.data.materials.append(TEX); rb.to_mesh(rider.data); rb.free()

    # the rider never moves on its own (lean rotates the whole model): one mesh with the body saves a draw call per bike
    if rider:
        bpy.ops.object.select_all(action="DESELECT"); body.select_set(True); rider.select_set(True)
        bpy.context.view_layer.objects.active = body; bpy.ops.object.join(); body = bpy.context.view_layer.objects.active; body.name = "Body"
        rider = None

    # ---- LODs
    def lod_copy(src, nm, ratio, extra=()):
        o = src.copy(); o.data = src.data.copy(); o.name = nm; bpy.context.scene.collection.objects.link(o)
        if extra:
            parts = [o]
            for e in extra:
                c = e.copy(); c.data = e.data.copy(); bpy.context.scene.collection.objects.link(c)
                c.data.transform(c.matrix_world); c.matrix_world.identity(); c.parent = None
                if e.data.materials[0].name == "TrafficDetail":   # wheels / steering wheel: single detail slot -> slot 1
                    c.data.materials.clear(); c.data.materials.append(PAINT); c.data.materials.append(DETAIL); c.data.materials.append(TEX)
                    for p in c.data.polygons: p.material_index = 1
                parts.append(c)
            bpy.ops.object.select_all(action="DESELECT")
            for p in parts: p.select_set(True)
            bpy.context.view_layer.objects.active = o; bpy.ops.object.join(); o = bpy.context.view_layer.objects.active; o.name = nm
        d = o.modifiers.new("dec", "DECIMATE"); d.ratio = ratio
        return o
    lod1 = lod_copy(body, "Body_LOD1", 0.35)
    lod2 = lod_copy(body, "Body_LOD2", 0.12, extra=wobjs + ([rider] if rider else []) + ([fork] if fork else []))

    root = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(root)
    kids = [body, lod1, lod2, lamps] + wobjs + [o for o in (steer, axis_empty, fork, rider) if o]
    for o in kids:
        mw = o.matrix_world.copy(); o.parent = root; o.matrix_world = mw
    # the front wheel of a two-wheeler is steered with the fork: parent it to the fork
    if fork:
        fw = next((w for w in wobjs if w.name in ("Wheel_F",)), None)
        if fw: mw = fw.matrix_world.copy(); fw.parent = fork; fw.matrix_world = mw
    front = bpy.data.objects.new("Front", None); front.location = (0, yfront, 0.5); front.parent = root
    size = bpy.data.objects.new("Size", None); size.location = (L, W, H); size.parent = root
    for e in (front, size): bpy.context.scene.collection.objects.link(e)

    bpy.ops.object.select_all(action="DESELECT")
    for o in [root] + list(root.children_recursive): o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"Traffic_{name}.fbx"), use_selection=True, object_types={"EMPTY", "MESH"},
                             apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", mesh_smooth_type="OFF",
                             use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False)
    lamp_slots = sorted({p.material_index for p in lamps.data.polygons})
    print(f"TEVY {slug} -> {name}: {L:.2f} x {W:.2f} x {H:.2f} m, body {tris_of(body)} / {tris_of(lod1)} / {tris_of(lod2)} tris, "
          f"{len(wobjs)} wheels ({sum(tris_of(w) for w in wobjs)} tris), lamps {len(lamps.data.polygons)} faces slots {lamp_slots}, "
          f"steering {'yes' if steer else 'no'}, fork {'yes' if fork else 'no'}, rider {'yes' if rider else 'no'}")

bpy.ops.wm.read_factory_settings(use_empty=True)
for slug in SPECS:
    if ONLY and slug not in ONLY: continue
    convert(slug)
print("done")
