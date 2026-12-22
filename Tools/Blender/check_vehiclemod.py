"""Independent check of a built vehicle package: imports only model.glb into an empty scene, places it as vehicle.json says, renders it,
writes preview.png and zips the package.   blender -b -P Tools/Blender/check_vehiclemod.py -- <package dir> <render dir> [--zip <file>]"""
import bpy, sys, os, json, zipfile
from mathutils import Vector
A = sys.argv[sys.argv.index("--") + 1:]; D, O = A[:2]; os.makedirs(O, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True); S = bpy.context.scene; bpy.ops.import_scene.gltf(filepath=os.path.join(D, "model.glb")); ob = {o.name: o for o in S.objects}; C = json.load(open(os.path.join(D, "vehicle.json"))); bpy.context.view_layer.update()
need = ["LOD0", "LOD1", "LOD2"] + list(C["wheels"]["nodes"].values()) + [n for k, v in C["lights"].items() if k != "headlightBeams" for n in v] + [d["node"] for d in C["doors"]]; print("MISSING NODES", [n for n in need if n not in ob])
G = lambda v: Vector((-v[0], -v[2], v[1]))      # vehicle frame -> Blender
for a, ks in zip(C["axles"], (("FL", "FR"), ("RL", "RR"))):
    for k, s in zip(ks, (-1, 1)): p = ob[C["wheels"]["nodes"][k]].matrix_world.translation; e = (p - G((s * a["track"] / 2, a["wheelRadius"], a["z"]))).length; print("WHEEL", k, "offset from axle data", round(e, 4))
print("IMAGES", [(i.name, tuple(i.size)) for i in bpy.data.images if i.size[0]], "MATERIALS", len(bpy.data.materials))
S.render.engine = "BLENDER_EEVEE"; S.eevee.taa_render_samples = 24; S.view_settings.view_transform = "AgX"; S.view_settings.look = "AgX - Medium High Contrast"; w = bpy.data.worlds.new("w"); S.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.60, .68, .78, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .8
me = bpy.data.meshes.new("f"); me.from_pydata([(-60, -60, 0), (60, -60, 0), (60, 60, 0), (-60, 60, 0)], [], [(0, 1, 2, 3)]); m = bpy.data.materials.new("f"); m.use_nodes = True; m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (.27, .28, .28, 1); m.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = .8; me.materials.append(m); S.collection.objects.link(bpy.data.objects.new("f", me))
sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.energy = 3; sun.rotation_euler = (.8, .25, -.6); S.collection.objects.link(sun); cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); S.collection.objects.link(cam); S.camera = cam; cam.data.clip_start = .03
E = G(C["driverEye"]); L = C["dimensions"]["length"]; k = L / 8
for v, loc, at, lens, l, res in (("front", (6.6 * k, -9.4 * k, 2.0), (.1, -1, 1.45), 45, 0, (1200, 675)), ("rear", (-5.2 * k, 9.2 * k, 1.7), (0, 1.2, 1.5), 45, 0, (1200, 675)), ("eye", E, E + Vector((.1, -1, -.6)), 17, 0, (1200, 675)), ("saloon", (0, -2.0, 2.35), (0, 2.5, 1.75), 19, 0, (1200, 675)), ("lod1", (8, -14, 2.5), (0, 0, 1.6), 50, 1, (900, 506)), ("lod2", (8, -14, 2.5), (0, 0, 1.6), 50, 2, (900, 506)), ("preview", (6.8 * k, -8.6 * k, 2.3), (.2, -.8, 1.5), 42, 0, (640, 360))):
    for i in range(3):
        for c in ob[f"LOD{i}"].children_recursive: c.hide_render = i != l
    cam.location = loc; cam.data.lens = lens; cam.rotation_euler = (Vector(at) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); S.render.resolution_x, S.render.resolution_y = res; S.render.filepath = os.path.join(D if v == "preview" else O, v + ".png"); bpy.ops.render.render(write_still=True)
if "--zip" in A:
    z_ = A[A.index("--zip") + 1]
    with zipfile.ZipFile(z_, "w", zipfile.ZIP_DEFLATED) as z: [z.write(os.path.join(D, f), f) for f in ("manifest.json", "vehicle.json", "model.glb", "preview.png", "LICENSE.txt")]
    print("PACKAGE", os.path.getsize(z_) // 1024, "KB")
