"""
Converts the project's own Hill Ordinary bus (Tools/Blender/build_hill_buses.py -> Resources/BuiltInVehicles/
hill_ordinary.bytes, an ORIGINAL, project-owned model) into a living-traffic FBX, Traffic_OrdinaryBus.fbx.

Fleet brief item 7 (2026-12-22): the CC0 tevy "CityBus" is a red European low-floor city bus; Himachal roads carry
state-transport ordinary buses (front engine, flat front, two doors, roof carrier). This bus is a generic APPROXIMATION
of that class with the generator's original white / sky / navy scheme: no operator name, logo or real livery.

Same conventions as convert_tevy_traffic.py, so LivingTrafficPrefabBuilder can wire it:
  Body        LOD0: the model's LOD0 (seats decimated to 30 %) + doors + reverse lamps. Slot 0 "TrafficPaint" = the
              steel parts (bumpers, roof carrier: one silver paint), slot 1 "TrafficDetail" = palette cells (glass,
              trim, seats ...), slot 2 "TrafficTex" = the livery faces with their own texture (Traffic_OrdinaryBus_Tex.png)
  Body_LOD1   the model's LOD1 + doors;  Body_LOD2  the model's block + the wheels (one draw call far away)
  Wheel_FL/FR/RL/RR  procedural wheels (palette tyre and rim), origin at the hub, axle along X; rear ones twin-width
  Lamps       head (slot 0), brake (1), indicator left (2), indicator right (3), from the model's lamp groups
  Front / Size markers
Blender frame: front faces -Y, +X is the vehicle's left, ground at z = 0 (the generator's frame; glTF round-trips it).
Run headless:
  blender -b -P Tools/Blender/convert_hill_traffic_bus.py -- <out_dir>
"""
import bpy, bmesh, math, os, sys, json, zipfile, tempfile
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "."
os.makedirs(OUT, exist_ok=True)
HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "..", "..", "Assets", "BharatBus", "Resources", "BuiltInVehicles", "hill_ordinary.bytes")
NAME = "OrdinaryBus"

# the shared traffic palette (same cells as convert_tevy_traffic.py / build_traffic_vehicles.py PAL; keep in sync)
PAL = {"glass": (0, 0), "trim": (1, 0), "tyre": (2, 0), "chrome": (3, 0), "head": (4, 0), "tail": (5, 0), "amber": (6, 0),
       "rim": (7, 0), "seat": (3, 1), "under": (1, 2), "grille": (2, 2)}
def cell_uv(name):
    cx, cy = PAL[name]; return ((cx + 0.5) / 8, 1 - (cy + 0.5) / 8)
# source material -> (slot, palette cell); slot 0 paint, 1 detail (cell), 2 texture (own UVs)
MAP = {"Body": (2, None), "Steel": (0, None), "Glass": (1, "glass"), "Trim": (1, "trim"), "DestBoard": (1, "trim"),
       "Floor": (1, "under"), "Interior": (1, "seat"), "Seat": (1, "seat"), "LampWhite": (1, "head"), "LampHead": (1, "head"),
       "LampRed": (1, "tail"), "LampAmber": (1, "amber")}

def mat(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name); m.diffuse_color = (*rgb, 1); return m

def tris_of(o):
    me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    return sum(len(p.vertices) - 2 for p in me.polygons)

def bake(o):
    """World transform into the mesh, unparented, single-user data."""
    mw = o.matrix_world.copy(); o.parent = None; o.data = o.data.copy(); o.data.transform(mw); o.matrix_world.identity()

def join(objs, name):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name; o.data.name = name; return o

bpy.ops.wm.read_factory_settings(use_empty=True)
PAINT, DETAIL, TEX = mat("TrafficPaint", (0.75, 0.76, 0.78)), mat("TrafficDetail", (0.3, 0.3, 0.3)), mat("TrafficTex", (1, 1, 1))
LAMPMATS = [mat("LampHead", (1, 1, 0.9)), mat("LampTail", (0.7, 0.05, 0.05)), mat("LampIndL", (0.9, 0.5, 0.1)), mat("LampIndR", (0.9, 0.5, 0.1))]

# ---- import the model from the built-in vehicle package
tmp = os.path.join(tempfile.gettempdir(), "bbs_hill_ordinary.glb")
with zipfile.ZipFile(SRC) as z: open(tmp, "wb").write(z.read("model.glb"))
bpy.ops.import_scene.gltf(filepath=tmp); os.remove(tmp)
objs = {o.name.split(".")[0]: o for o in bpy.data.objects}
meshes = [o for o in bpy.data.objects if o.type == "MESH"]
for o in meshes: bake(o)

# the livery texture (the Body material's image) becomes the vehicle texture
img = next((n.image for m in bpy.data.materials if m.name.startswith("Body") and m.node_tree for n in m.node_tree.nodes
            if n.type == "TEX_IMAGE" and n.image), None)
if img:
    img.filepath_raw = os.path.join(OUT, f"Traffic_{NAME}_Tex.png"); img.file_format = "PNG"; img.save()

def remap(o):
    """Source materials -> paint / detail (palette cell) / texture slots."""
    src = [m.name.split(".")[0] if m else "" for m in o.data.materials]
    bm = bmesh.new(); bm.from_mesh(o.data); uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        slot, cell = MAP.get(src[f.material_index] if f.material_index < len(src) else "", (1, "trim"))
        f.material_index = slot
        if cell:
            for l in f.loops: l[uv].uv = cell_uv(cell)
    bm.to_mesh(o.data); bm.free()
    o.data.materials.clear()
    for m in (PAINT, DETAIL, TEX): o.data.materials.append(m)

def parts(prefix): return [o for n, o in objs.items() if n.startswith(prefix) and o.type == "MESH"]
# every part list is taken before any join (a join removes the objects it merges)
doors = parts("DoorFront_") + parts("DoorRear_")
SEATS, L0, L1, REV, BLK = parts("L0_Seat"), parts("L0_"), parts("L1_"), parts("Lamp_Reverse_"), parts("Block")
LAMPS = [parts(p) for p in ("Lamp_Head_", "Lamp_Brake_", "Lamp_IndicatorL_", "Lamp_IndicatorR_")]

# ---- LOD0 body: seats decimated (seen only through the windows), doors and reverse lamps merged in
for s in SEATS:
    d = s.modifiers.new("dec", "DECIMATE"); d.ratio = 0.3
    bpy.context.view_layer.objects.active = s; bpy.ops.object.modifier_apply(modifier="dec")
dcopies = []                                   # door copies for LOD1, made before LOD0 absorbs the doors
for d0 in doors:
    c = d0.copy(); c.data = d0.data.copy(); bpy.context.scene.collection.objects.link(c); dcopies.append(c)
l0 = L0 + doors + REV
for o in l0: remap(o)
body = join(l0, "Body")

# ---- LOD1: its own meshes + the door copies
l1 = L1 + dcopies
for o in l1: remap(o)
lod1 = join(l1, "Body_LOD1")

# ---- lamps: head 0, brake 1, indicator left (+X) 2, indicator right 3
lamp_objs = []
for slot, group in enumerate(LAMPS):
    for o in group:
        o.data.materials.clear()
        for m in LAMPMATS: o.data.materials.append(m)
        for p in o.data.polygons: p.material_index = slot
        lamp_objs.append(o)
lamps = join(lamp_objs, "Lamps")

# ---- wheels (the vehicle package uses the game's built-in wheels): tyre + rim, palette cells
P = json.load(zipfile.ZipFile(SRC).open("vehicle.json"))
ax = P["axles"]; WR = ax[0]["wheelRadius"]
def wheel(name, x, y, width):
    bm = bmesh.new(); uv = bm.loops.layers.uv.verify(); side = 1 if x > 0 else -1
    rot = Matrix.Rotation(math.radians(90), 4, "Y")
    def cyl(r, w, cx, cell, seg):
        res = bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r, radius2=r, depth=w, matrix=Matrix.Translation((cx, 0, 0)) @ rot)
        for f in {f for v in res["verts"] for f in v.link_faces}:
            for l in f.loops: l[uv].uv = cell_uv(cell)
    cyl(WR, width, 0.0, "tyre", 16)
    cyl(WR * 0.58, 0.02, side * (width / 2 + 0.005), "rim", 12)       # rim on the outer face
    cyl(WR * 0.22, 0.05, side * (width / 2 + 0.02), "chrome", 8)       # hub
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    o.data.materials.append(DETAIL); o.location = (x, y, WR); return o
FA, RA = -ax[0]["z"], -ax[1]["z"]                                        # Blender y (front is -y)
tf, tr = ax[0]["track"] / 2, ax[1]["track"] / 2
wobjs = [wheel("Wheel_FL", tf, FA, 0.28), wheel("Wheel_FR", -tf, FA, 0.28),
         wheel("Wheel_RL", tr, RA, 0.50), wheel("Wheel_RR", -tr, RA, 0.50)]   # rear: twin tyres as one wide wheel

# ---- LOD2: the block + wheel copies, one mesh
blk = BLK
for o in blk: remap(o)
wc = []
for w in wobjs:
    c = w.copy(); c.data = w.data.copy(); bpy.context.scene.collection.objects.link(c); c.data.transform(c.matrix_world); c.matrix_world.identity()
    c.data.materials.clear()
    for m in (PAINT, DETAIL, TEX): c.data.materials.append(m)
    for p in c.data.polygons: p.material_index = 1
    wc.append(c)
lod2 = join(blk + wc, "Body_LOD2")

# ---- drop the empties and anything unused
for o in list(bpy.data.objects):
    if o not in [body, lod1, lod2, lamps] + wobjs: bpy.data.objects.remove(o, do_unlink=True)

allv = [body.matrix_world @ v.co for v in body.data.vertices] + [w.matrix_world @ v.co for w in wobjs for v in w.data.vertices]
# length and width below 1.6 m: the rabbit-ear mirror heads (down to 1.8 m, at ±1.75 m) would make the collider 0.9 m too wide
low = [v for v in allv if v.z < 1.6]
L = max(v.y for v in low) - min(v.y for v in low); W = max(v.x for v in low) - min(v.x for v in low); H = max(v.z for v in allv)
yfront = min(v.y for v in low)
root = bpy.data.objects.new(f"Traffic_{NAME}", None); bpy.context.scene.collection.objects.link(root)
for o in [body, lod1, lod2, lamps] + wobjs:
    mw = o.matrix_world.copy(); o.parent = root; o.matrix_world = mw
front = bpy.data.objects.new("Front", None); front.location = (0, yfront, 0.5); front.parent = root
size = bpy.data.objects.new("Size", None); size.location = (L, W, H); size.parent = root
for e in (front, size): bpy.context.scene.collection.objects.link(e)

bpy.ops.object.select_all(action="DESELECT")
for o in [root] + list(root.children_recursive): o.select_set(True)
bpy.context.view_layer.objects.active = root
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"Traffic_{NAME}.fbx"), use_selection=True, object_types={"EMPTY", "MESH"},
                         apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", mesh_smooth_type="OFF",
                         use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False)
wt = sum(tris_of(w) for w in wobjs)
print(f"HILL -> {NAME}: {L:.2f} x {W:.2f} x {H:.2f} m, body {tris_of(body)} / {tris_of(lod1)} / {tris_of(lod2)} tris, "
      f"4 wheels ({wt} tris), lamps {tris_of(lamps)} tris slots {sorted({p.material_index for p in lamps.data.polygons})}, "
      f"axles y {FA:.2f} / {RA:.2f}, texture {'yes' if img else 'NO'}")
