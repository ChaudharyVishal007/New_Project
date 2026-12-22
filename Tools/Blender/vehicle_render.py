"""
Review renders for the vehicle pipeline (Cycles). Physical sky (multiple scattering) with a sun disc, asphalt ground,
preview PBR materials: metallic paint with a clear coat (spec["preview"]["paint"], linear RGB), transmissive glass, palette
plastics, rubber and chrome cells, emissive lamps at night. These show geometry, proportions and material zones; the game
uses Unity URP materials, so colours and reflections in the game differ and are checked separately in Unity captures.

Views: front, rear, left, right, front34, rear34, top, interior (driver's eye), night (front 3/4, lamps lit), wire (LOD0
wireframe over a clay body).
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

def materials(spec, night, clay=False, inside=False):
    pal = bpy.data.images.load(os.path.abspath(K.PALETTE_PNG), check_existing=True)
    paint = tuple(spec.get("preview", {}).get("paint", (0.6, 0.02, 0.02)))
    for m in bpy.data.materials:
        n = m.name
        if clay and not n.startswith("Wire"):
            nt, b = _nodes(m); _set(b, "Base Color", (0.32, 0.32, 0.32, 1)); _set(b, "Roughness", 0.6); continue
        if n.startswith("TrafficPaint"):
            nt, b = _nodes(m); _set(b, "Base Color", (*paint, 1)); _set(b, "Metallic", 0.5); _set(b, "Roughness", 0.30)
            _set(b, "Coat Weight", 1.0); _set(b, "Coat Roughness", 0.03)
        elif n.startswith("TrafficDetail"):
            # palette colour + per-cell metallic (R) and smoothness (A) from the palette mask (same mask as Unity's
            # M_TrafficDetail metallic map): chrome is metallic and glossy, tyres matte, plastics satin
            nt, b = _nodes(m); t = nt.nodes.new("ShaderNodeTexImage"); t.image = pal; t.interpolation = "Closest"
            nt.links.new(t.outputs[0], b.inputs["Base Color"])
            mk = nt.nodes.new("ShaderNodeTexImage"); mk.image = K.palette_mask_image(); mk.interpolation = "Closest"
            mk.image.colorspace_settings.name = "Non-Color"
            sep = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(mk.outputs[0], sep.inputs[0])
            nt.links.new(sep.outputs[0], b.inputs["Metallic"])
            inv = nt.nodes.new("ShaderNodeMath"); inv.operation = "SUBTRACT"; inv.inputs[0].default_value = 1.0
            nt.links.new(mk.outputs[1], inv.inputs[1]); nt.links.new(inv.outputs[0], b.inputs["Roughness"])
        elif n.startswith("TrafficGlass"):
            nt, b = _nodes(m); _set(b, "Base Color", (0.55, 0.62, 0.62, 1)); _set(b, "Transmission Weight", 1.0)
            _set(b, "Roughness", 0.02); _set(b, "IOR", 1.0 if inside else 1.5)   # single-sheet glass totally reflects when seen from inside
        elif n.startswith("TrafficLens"):                    # thin clear cover: see-through with a glossy Fresnel reflection
            nt, b = _nodes(m); out = next(x for x in nt.nodes if x.type == "OUTPUT_MATERIAL"); nt.nodes.remove(b)
            tr, gl, fr, mx = (nt.nodes.new("ShaderNode" + k) for k in ("BsdfTransparent", "BsdfGlossy", "Fresnel", "MixShader"))
            gl.inputs["Roughness"].default_value = 0.02; fr.inputs[0].default_value = 1.45
            nt.links.new(fr.outputs[0], mx.inputs[0]); nt.links.new(tr.outputs[0], mx.inputs[1]); nt.links.new(gl.outputs[0], mx.inputs[2]); nt.links.new(mx.outputs[0], out.inputs[0])
        elif n.startswith("Lamp"):
            col = {"LampHead": (1, 0.96, 0.85), "LampTail": (0.75, 0.02, 0.02), "LampIndL": (1, 0.42, 0.02), "LampIndR": (1, 0.42, 0.02)}.get(n[:8], (1, 1, 1))
            nt, b = _nodes(m); _set(b, "Base Color", (*col, 1)); _set(b, "Roughness", 0.15)
            if night:
                _set(b, "Emission Color", (*col, 1)); _set(b, "Emission Strength", 25.0 if n.startswith("LampHead") else 8.0)
        elif n == "GroundM":
            nt, b = _nodes(m); _set(b, "Base Color", (0.075, 0.075, 0.072, 1)); _set(b, "Roughness", 0.9)

def world(night):
    sc = bpy.context.scene
    w = bpy.data.worlds.get("Rev") or bpy.data.worlds.new("Rev"); sc.world = w; w.use_nodes = True; nt = w.node_tree
    for n in list(nt.nodes): nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputWorld"); bg = nt.nodes.new("ShaderNodeBackground"); nt.links.new(bg.outputs[0], out.inputs[0])
    if night:
        bg.inputs[0].default_value = (0.004, 0.006, 0.014, 1); bg.inputs[1].default_value = 1.0
    else:
        sky = nt.nodes.new("ShaderNodeTexSky"); sky.sky_type = "MULTIPLE_SCATTERING"
        sky.sun_elevation = math.radians(38); sky.sun_rotation = math.radians(145)
        nt.links.new(sky.outputs[0], bg.inputs[0]); bg.inputs[1].default_value = 0.22
    for o in [o for o in bpy.data.objects if o.type == "LIGHT"]: bpy.data.objects.remove(o, do_unlink=True)
    if night:
        moon = bpy.data.lights.new("Moon", "SUN"); moon.energy = 0.05; mo = bpy.data.objects.new("Moon", moon); sc.collection.objects.link(mo)
        mo.rotation_euler = (math.radians(60), 0, math.radians(40))

def render(spec, r, out_dir, views):
    os.makedirs(out_dir, exist_ok=True)
    sc = bpy.context.scene; sc.render.engine = "CYCLES"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences; prefs.compute_device_type = "METAL"; prefs.get_devices()
        for d in prefs.devices: d.use = True
        sc.cycles.device = "GPU"
    except Exception:
        pass
    sc.cycles.samples = int(os.environ.get('REVIEW_SAMPLES', 96)); sc.cycles.use_denoising = True
    sc.render.resolution_x, sc.render.resolution_y = 1400, 880
    # Khronos PBR Neutral: faithful product colours (AgX, the default, desaturates paint); the enum is dynamic, so set it
    for vt in ("Khronos PBR Neutral", "Standard", "AgX"):
        try: sc.view_settings.view_transform = vt; break
        except Exception: pass
    sc.view_settings.exposure = 0.0
    for o in (r["lod1"], r["lod2"]): o.hide_render = True
    if not bpy.data.objects.get("Ground"):
        bpy.ops.mesh.primitive_plane_add(size=120, location=(0, 0, 0)); g = bpy.context.active_object; g.name = "Ground"
        g.data.materials.append(bpy.data.materials.new("GroundM"))
    L, W, H = r["size"]; c = Vector((0, 0, H * 0.45))
    cam = bpy.data.cameras.new("RevCam"); co = bpy.data.objects.new("RevCam", cam); sc.collection.objects.link(co); sc.camera = co
    d = max(L, 3.0) * 1.55
    poses = {"front": (0, -d, H * 0.55), "rear": (0, d, H * 0.6), "left": (d * 1.05, 0, H * 0.5), "right": (-d * 1.05, 0, H * 0.5),
             "front34": (d * 0.70, -d * 0.80, H * 0.80), "rear34": (-d * 0.70, d * 0.80, H * 0.90), "top": (0.01, 0.0, d * 1.6),
             "night": (d * 0.70, -d * 0.80, H * 0.70), "wire": (d * 0.70, -d * 0.80, H * 0.80), "clay": (d * 0.70, -d * 0.80, H * 0.80)}
    for v in views:
        night = v == "night"; clay = v in ("wire", "clay")
        materials(spec, night, clay, v == "interior"); world(night)
        sc.view_settings.exposure = {"night": 0.0, "interior": 0.8, "clay": -2.0, "wire": -2.0}.get(v, -1.1)   # daylight sky is about a stop too bright at 0
        wire = None
        if v == "wire":
            wire = K.copy_obj(r["body"], "WireOverlay"); mod = wire.modifiers.new("w", "WIREFRAME"); mod.thickness = 0.0025; mod.use_replace = True
            wm = bpy.data.materials.new("WireM"); nt, b = _nodes(wm); _set(b, "Base Color", (0.02, 0.02, 0.025, 1))
            wire.data.materials.clear(); wire.data.materials.append(wm)
        if v == "interior":
            eye = Vector(spec["interior"]["eye"]); co.location = eye
            co.rotation_euler = (Vector((eye.x * 0.3, eye.y - 2.0, eye.z - 0.30)) - eye).to_track_quat("-Z", "Y").to_euler(); cam.lens = 18
        elif v in poses:
            co.location = Vector(poses[v]); co.rotation_euler = (c - co.location).to_track_quat("-Z", "Y").to_euler(); cam.lens = 45
        else:
            continue
        sc.render.filepath = os.path.join(out_dir, f"{spec['id']}_{v}.png")
        bpy.ops.render.render(write_still=True)
        if wire: bpy.data.objects.remove(wire, do_unlink=True)
