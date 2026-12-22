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
parts = [r["body"], r["lod1"], r["lod2"], r["lamps"]] + r["wheels"]
for o in parts:
    mw = o.matrix_world.copy(); o.parent = root; o.matrix_world = mw
L, W, H = r["size"]
front = bpy.data.objects.new("Front", None); front.location = (0, r["yfront"], 0.5); front.parent = root
size = bpy.data.objects.new("Size", None); size.location = (L, W, H); size.parent = root
for e in (front, size): bpy.context.scene.collection.objects.link(e)

fbx = os.path.join(OUT, f"Traffic_{name}.fbx")
K.export_fbx(root, fbx)

blend = opt.get("--blend", os.path.join(HERE, "..", "Vehicles", "blend", f"{spec['id']}.blend"))
os.makedirs(os.path.dirname(blend), exist_ok=True)
bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(blend), compress=True, copy=True)

t0 = K.tris(r["body"]) + sum(K.tris(w) for w in r["wheels"]) + K.tris(r["lamps"])
t1 = K.tris(r["lod1"]) + sum(K.tris(w) for w in r["wheels"])
t2 = K.tris(r["lod2"])
bud = spec.get("lod_budget", {})
def chk(v, k): return "" if k not in bud else (" ok" if v <= bud[k] else f" OVER budget {bud[k]}")
slots = sorted({m.name for o in parts for m in o.data.materials})
print(f"VEHICLE {spec['id']} -> {name}: {L:.2f} x {W:.2f} x {H:.2f} m; LOD0 {t0}{chk(t0, 'lod0')} (body {K.tris(r['body'])}, "
      f"wheels {sum(K.tris(w) for w in r['wheels'])}, lamps {K.tris(r['lamps'])}), LOD1 {t1}{chk(t1, 'lod1')}, LOD2 {t2}{chk(t2, 'lod2')}; "
      f"material slots {len(slots)}: {', '.join(slots)}; lamp slots {sorted({p.material_index for p in r['lamps'].data.polygons})}")
print(f"WROTE {fbx}\nWROTE {os.path.abspath(blend)}")

if "--render" in opt:
    import vehicle_render as VR
    views = opt.get("--views", "front,rear,left,right,front34,rear34,top,interior,night").split(",")
    VR.render(spec, r, opt["--render"], views)
    print("RENDERED", opt["--render"])
