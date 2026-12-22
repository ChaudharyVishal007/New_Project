"""
Review renders for the vehicle pipeline (Cycles, realistic preview materials). The game's materials are Unity URP ones,
so these renders show geometry, proportions and material zones; colours and reflections differ in the game.

Views: front, rear, left, right, front34, rear34, top, interior (driver's eye), night (lamps lit), wire (LOD0 wireframe
over flat shading). Paint: spec["preview"]["paint"] (linear RGB), metallic with a clear coat.
"""
import bpy, math, os
from mathutils import Vector
import vehicle_kit as K

def _nodes(m):
    m.use_nodes = True; nt = m.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial"); bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    nt.links.new(bsdf.outputs[0], out.inputs[0]); return nt, bsdf

def _set(bsdf, name, value):
    for k in (name, name.replace(" ", "")):
        if k in bsdf.inputs: bsdf.inputs[k].default_value = value; return

def materials(spec, night):
    pal = bpy.data.images.load(os.path.abspath(K.PALETTE_PNG), check_existing=True)
    paint = tuple(spec.get("preview", {}).get("paint", (0.6, 0.02, 0.02)))
    for m in bpy.data.materials:
        n = m.name
        if n.startswith("TrafficPaint"):
            nt, b = _nodes(m); _set(b, "Base Color", (*paint, 1)); _set(b, "Metallic", 0.55); _set(b, "Roughness", 0.32)
            _set(b, "Coat Weight", 1.0); _set(b, "Coat Roughness", 0.04)
        elif n.startswith("TrafficDetail"):
            nt, b = _nodes(m); t = nt.nodes.new("ShaderNodeTexImage"); t.image = pal; t.interpolation = "Closest"
            nt.links.new(t.outputs[0], b.inputs["Base Color"]); _set(b, "Roughness", 0.45); _set(b, "Metallic", 0.0)
        elif n.startswith("TrafficGlass"):
            nt, b = _nodes(m); _set(b, "Base Color", (0.25, 0.30, 0.32, 1)); _set(b, "Transmission Weight", 0.85)
            _set(b, "Roughness", 0.03); _set(b, "IOR", 1.5)
        elif n.startswith("Lamp"):
            col = {"LampHead": (1, 0.97, 0.88), "LampTail": (0.9, 0.04, 0.03), "LampIndL": (1, 0.45, 0.02), "LampIndR": (1, 0.45, 0.02)}.get(n[:8], (1, 1, 1))
            nt, b = _nodes(m); _set(b, "Base Color", (*col, 1)); _set(b, "Roughness", 0.1)
            if night or n.startswith("LampTail"):
                _set(b, "Emission Color", (*col, 1)); _set(b, "Emission Strength", (14.0 if n.startswith("LampHead") else 6.0) if night else 0.6)

def world(night):
    sc = bpy.context.scene
    w = bpy.data.worlds.get("Rev") or bpy.data.worlds.new("Rev"); sc.world = w; w.use_nodes = True
    bg = w.node_tree.nodes.get("Background") or w.node_tree.nodes.new("ShaderNodeBackground")
    bg.inputs[0].default_value = (0.012, 0.016, 0.03, 1) if night else (0.55, 0.65, 0.80, 1)
    bg.inputs[1].default_value = 0.25 if night else 0.9
    for o in [o for o in bpy.data.objects if o.type == "LIGHT"]: bpy.data.objects.remove(o, do_unlink=True)
    sun = bpy.data.lights.new("Sun", "SUN"); sun.energy = 0.15 if night else 4.0; sun.angle = math.radians(3)
    so = bpy.data.objects.new("Sun", sun); sc.collection.objects.link(so); so.rotation_euler = (math.radians(50), math.radians(12), math.radians(-35))

def render(spec, r, out_dir, views):
    os.makedirs(out_dir, exist_ok=True)
    sc = bpy.context.scene; sc.render.engine = "CYCLES"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences; prefs.compute_device_type = "METAL"; prefs.get_devices()
        for d in prefs.devices: d.use = True
        sc.cycles.device = "GPU"
    except Exception:
        pass
    sc.cycles.samples = 64; sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 1200, 760
    sc.view_settings.view_transform = "AgX" if "AgX" in [i.identifier for i in sc.view_settings.bl_rna.properties["view_transform"].enum_items] else "Filmic"
    for o in (r["lod1"], r["lod2"]): o.hide_render = True
    if not bpy.data.objects.get("Ground"):
        bpy.ops.mesh.primitive_plane_add(size=80, location=(0, 0, 0)); g = bpy.context.active_object; g.name = "Ground"
        gm = bpy.data.materials.new("GroundM"); nt, b = _nodes(gm); _set(b, "Base Color", (0.16, 0.16, 0.155, 1)); _set(b, "Roughness", 0.85)
        g.data.materials.append(gm)
    L, W, H = r["size"]; c = Vector((0, 0, H * 0.45))
    cam = bpy.data.cameras.new("RevCam"); co = bpy.data.objects.new("RevCam", cam); sc.collection.objects.link(co); sc.camera = co
    d = max(L, 3.0) * 1.35
    poses = {"front": ((0, -d, H * 0.55), 40), "rear": ((0, d, H * 0.6), 40), "left": ((d * 1.05, 0, H * 0.5), 40),
             "right": ((-d * 1.05, 0, H * 0.5), 40), "front34": ((d * 0.72, -d * 0.82, H * 0.85), 40),
             "rear34": ((-d * 0.72, d * 0.82, H * 0.95), 40), "top": ((0.01, 0.0, d * 1.5), 40), "night": ((d * 0.72, -d * 0.82, H * 0.7), 40)}
    for v in views:
        night = v == "night"
        materials(spec, night); world(night)
        if v == "interior":
            eye = Vector(spec["interior"]["eye"]); co.location = eye
            co.rotation_euler = (Vector((eye.x * 0.4, eye.y - 2.0, eye.z - 0.25)) - eye).to_track_quat("-Z", "Y").to_euler(); cam.lens = 16
            r["body"].hide_render = False
        elif v in poses:
            loc, lens = poses[v]; co.location = Vector(loc)
            co.rotation_euler = (c - co.location).to_track_quat("-Z", "Y").to_euler(); cam.lens = lens
        else:
            continue
        sc.render.filepath = os.path.join(out_dir, f"{spec['id']}_{v}.png")
        bpy.ops.render.render(write_still=True)
