"""
Vehicle pipeline entry point (vehicle pipeline brief, 2026-12-22).

  blender -b -P Tools/Blender/build_vehicle.py -- <spec.json> <out_dir> [--render <dir>] [--views a,b] [--blend <path>]

1. reads the vehicle spec (Tools/Vehicles/specs/<id>.json): dimensions, wheels, body curves, glazing, lights, details,
   interior, LOD budgets, traffic and audio profiles
2. builds the model with the spec's builder (vehicle_car.py, ...) from the shared kit (vehicle_kit.py)
3. exports <out_dir>/Traffic_<unity_name>.fbx in the living-traffic contract: Body (LOD0), Body_LOD1, Body_LOD2, Lamps,
   Wheel_*, Front and Size markers; materials by slot name
4. saves the editable source .blend (default Tools/Vehicles/blend/<id>.blend; outside Assets/, which would import it)
5. prints triangle counts per LOD against the spec's budgets
6. optionally renders review views (vehicle_render.py): front, rear, left, right, front34, rear34, top, interior, night
"""
import bpy, sys, os, json, importlib
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import vehicle_kit as K

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
spec_path, OUT = argv[0], argv[1]
opt = {argv[i]: argv[i + 1] for i in range(2, len(argv) - 1, 2)}
spec = json.load(open(spec_path))
os.makedirs(OUT, exist_ok=True)

K.reset()
mats, lampmats = K.materials()
builder = importlib.import_module(spec.get("builder", "vehicle_car"))
r = builder.build(spec, mats, lampmats)

name = spec["unity_name"]
root = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(root)
parts = [r["body"], r["lod1"], r["lod2"], r["lamps"]] + r["wheels"] + r.get("extras", [])
for o in parts:
    mw = o.matrix_world.copy(); o.parent = root; o.matrix_world = mw
for child, par in r.get("parent", {}).items():          # e.g. a two-wheeler's front wheel rides on its fork
    c, p_ = bpy.data.objects[child], bpy.data.objects[par]; mw = c.matrix_world.copy(); c.parent = p_; c.matrix_world = mw
L, W, H = r["size"]
front = bpy.data.objects.new("Front", None); front.location = (0, r["yfront"], 0.5); front.parent = root
size = bpy.data.objects.new("Size", None); size.location = (L, W, H); size.parent = root
for e in (front, size): bpy.context.scene.collection.objects.link(e)

# Unity makes one submesh per material in the order the materials are first USED by the faces, not in slot order, so
# faces are sorted by slot: paint stays submesh 0 (TrafficPaint swaps slot 0) and lamps stay head/tail/indL/indR
# (VehiclePipelineTests P6/P7 caught a detail-first body and an indicator-before-tail lamp mesh).
import bmesh
for o in parts:
    if o.type != "MESH": continue
    bm_ = bmesh.new(); bm_.from_mesh(o.data); bm_.faces.sort(key=lambda f: f.material_index); bm_.to_mesh(o.data); bm_.free()

fbx = os.path.join(OUT, f"Traffic_{name}.fbx")
K.export_fbx(root, fbx)

# traffic sidecar for Unity (JsonUtility-friendly: flat fields, parallel arrays): read by LivingTrafficPrefabBuilder
T = spec["traffic"]
side = {"name": name, "id": spec["id"], "kind": T["kind"], "cruiseKmh": T["cruise_kmh"], "curveCaution": T["curve_caution"],
        "accel": T["accel"], "brake": T["brake"], "comfortBrake": T["comfort_brake"], "canOvertake": T["can_overtake"],
        "paintNames": [p[0] for p in T["paints"]], "paintWeights": [p[1] for p in T["paints"]],
        "length": spec["dimensions"]["length"], "width": spec["dimensions"]["width"], "height": spec["dimensions"]["height"],
        "wheelbase": spec["dimensions"]["wheelbase"], "wheelRadius": spec["wheels"]["radius"],
        "trackFront": spec["wheels"]["track_front"], "trackRear": spec["wheels"]["track_rear"],
        "lod0Budget": spec.get("lod_budget", {}).get("lod0", 8000), "lod1Budget": spec.get("lod_budget", {}).get("lod1", 3000),
        "lod2Budget": spec.get("lod_budget", {}).get("lod2", 900), "audioProfile": spec.get("audio", {}).get("profile", ""),
        # measured from the built wheels: Unity z of each axle (Blender front -Y -> Unity +Z), front first
        "wheelCount": len(r["wheels"]), "axleZ": sorted({round(-w.matrix_world.translation.y, 3) for w in r["wheels"]}, reverse=True)}
json.dump(side, open(os.path.join(OUT, f"Traffic_{name}.traffic.json"), "w"), indent=1)

blend = opt.get("--blend", os.path.join(HERE, "..", "Vehicles", "blend", f"{spec['id']}.blend"))
os.makedirs(os.path.dirname(blend), exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(blend), compress=True, copy=True)

t0 = K.tris(r["body"]) + sum(K.tris(w) for w in r["wheels"]) + K.tris(r["lamps"]) + sum(K.tris(e) for e in r.get("extras", []))
t1 = K.tris(r["lod1"]) + sum(K.tris(w) for w in r["wheels"])
t2 = K.tris(r["lod2"])
bud = spec.get("lod_budget", {})
def chk(v, k): return "" if k not in bud else (" ok" if v <= bud[k] else f" OVER budget {bud[k]}")
slots = sorted({m.name for o in parts for m in o.data.materials})
print(f"VEHICLE {spec['id']} -> {name}: {L:.2f} x {W:.2f} x {H:.2f} m; LOD0 {t0}{chk(t0, 'lod0')} (body {K.tris(r['body'])}, "
      f"wheels {sum(K.tris(w) for w in r['wheels'])}, lamps {K.tris(r['lamps'])}), LOD1 {t1}{chk(t1, 'lod1')}, LOD2 {t2}{chk(t2, 'lod2')}; "
      f"material slots {len(slots)}: {', '.join(slots)}; lamp slots {sorted({p.material_index for p in r['lamps'].data.polygons})}")
# sanity checks: head lamps face forward and sit in the front half, tail lamps face backward and sit in the rear half
# (a ray starting inside a long body once put a coach's lamps on the inside of the opposite end)
from mathutils import Vector
lp = r["lamps"].data; problems = []
for slot, want, label in ((0, -1, "head"), (1, 1, "tail")):
    fs = [f for f in lp.polygons if f.material_index == slot]
    if not fs: problems.append(f"no {label} lamp faces"); continue
    c = sum((f.center * f.area for f in fs), Vector()) / max(1e-9, sum(f.area for f in fs))
    outer = max(fs, key=lambda f: f.center.y * want)            # the outermost lamp face must look outward
    n = outer.normal
    if n.y * want <= 0: problems.append(f"{label} lamps face the wrong way (outermost face normal y {n.y:+.3f})")
    if c.y * want <= 0: problems.append(f"{label} lamps sit in the wrong half (centre y {c.y:+.2f})")
print("CHECK lamps: " + ("ok" if not problems else "FAIL " + "; ".join(problems)))
print(f"WROTE {fbx}\nWROTE {os.path.abspath(blend)}")

if "--render" in opt:
    import vehicle_render as VR
    views = opt.get("--views", "front,rear,left,right,front34,rear34,top,interior,night").split(",")
    VR.render(spec, r, opt["--render"], views)
    print("RENDERED", opt["--render"])
