"""Independent check of an exported bus: imports the FBX files into an empty scene with only the baked textures and renders them.
  blender -b -P Tools/Blender/check_game_fbx.py -- <game dir> <out dir>"""
import bpy, sys, os, math
from mathutils import Vector, Matrix
D, O = sys.argv[sys.argv.index("--") + 1:][:2]; os.makedirs(O, exist_ok=True); bpy.ops.wm.read_factory_settings(use_empty=True); S = bpy.context.scene
bpy.ops.import_scene.fbx(filepath=os.path.join(D, "HRTC_Volvo.fbx")); ob = {o.name: o for o in S.objects}
print("OBJECTS", sorted(ob)); W = {k: ob["Wheel" + k].matrix_world.translation.copy() for k in ("FL", "FR", "RL", "RR")}
for f, ks in (("HRTC_Wheel", ("FL", "FR")), ("HRTC_WheelRear", ("RL", "RR"))):
    b = set(S.objects); bpy.ops.import_scene.fbx(filepath=os.path.join(D, f + ".fbx")); m = next(o for o in S.objects if o not in b and o.type == "MESH")
    mw = m.matrix_world.copy()
    for k in ks: c = m.copy(); S.collection.objects.link(c); c.parent = None; c.matrix_world = Matrix.Translation(W[k]) @ (Matrix.Rotation(math.pi, 4, "Z") if k.endswith("R") else Matrix()) @ mw
    m.hide_render = True
def img(n, data=False):
    p = os.path.join(D, n + ".png"); i = bpy.data.images.load(p) if os.path.exists(p) else None
    if i and data: i.colorspace_settings.name = "Non-Color"
    return i
dec = os.path.join(os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("-P") + 1])), "livery_122", "Cockpit_Decals.png")
TX = {"Body": "HRTC_Body", "Lamp": "HRTC_Body", "Cockpit": "HRTC_Cockpit", "Tell": "HRTC_Cockpit", "Cabin": "HRTC_Cabin", "Wheel": "HRTC_Wheel"}
for m in bpy.data.materials:
    n = m.name.split(".")[0]; nt = m.node_tree; b = next((x for x in nt.nodes if x.type == "BSDF_PRINCIPLED"), None)
    if not b: continue
    if n in TX or n == "Decal":
        t = nt.nodes.new("ShaderNodeTexImage"); t.image = bpy.data.images.load(dec, check_existing=True) if n == "Decal" else img(TX[n] + "_Albedo"); nt.links.new(t.outputs[0], b.inputs["Base Color"])
        if n != "Decal": k = nt.nodes.new("ShaderNodeTexImage"); k.image = img(TX[n] + "_Mask", True); s = nt.nodes.new("ShaderNodeSeparateColor"); nt.links.new(k.outputs[0], s.inputs[0]); nt.links.new(s.outputs[0], b.inputs["Metallic"]); v = nt.nodes.new("ShaderNodeMath"); v.operation = "SUBTRACT"; v.inputs[0].default_value = 1; nt.links.new(k.outputs[1], v.inputs[1]); nt.links.new(v.outputs[0], b.inputs["Roughness"])
    else: b.inputs["Base Color"].default_value = (.02, .025, .03, 1); b.inputs["Roughness"].default_value = .06; b.inputs["Alpha"].default_value = .8 if n == "Glass" else .45; m.surface_render_method = "BLENDED"
    m.use_backface_culling = True
S.render.engine = "BLENDER_EEVEE"; S.eevee.taa_render_samples = 24; w = bpy.data.worlds.new("w"); S.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (.62, .70, .80, 1); w.node_tree.nodes["Background"].inputs[1].default_value = .8
sun = bpy.data.objects.new("s", bpy.data.lights.new("s", "SUN")); sun.data.energy = 3; sun.rotation_euler = (.8, .25, -.6); S.collection.objects.link(sun); cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); S.collection.objects.link(cam); S.camera = cam; cam.data.clip_start = .03; S.render.resolution_x, S.render.resolution_y = 1200, 675; S.view_settings.view_transform = "AgX"
E = ob["CabinEye"].matrix_world.translation; LOD = ("HRTC_Volvo_Mesh", "HRTC_Volvo_LOD1", "HRTC_Volvo_LOD2")
for v, loc, at, lens, l in (("front", (8.2, -13.2, 2.3), (.2, -1.9, 1.75), 42, 0), ("rear", (-7.6, 13, 2.4), (-.2, 2.2, 1.75), 42, 0), ("eye", E, E + Vector((0, -1, -.45)), 17, 0), ("saloon", (0, -3.9, 2.42), (0, 3, 2.1), 20, 0), ("lod1", (12, -20, 3), (0, 0, 1.8), 55, 1), ("lod2", (12, -20, 3), (0, 0, 1.8), 55, 2)):
    for i, n in enumerate(LOD): ob[n].hide_render = i != l
    cam.location = loc; cam.data.lens = lens; cam.rotation_euler = (Vector(at) - Vector(loc)).to_track_quat("-Z", "Y").to_euler(); S.render.filepath = os.path.join(O, "game_" + v + ".png"); bpy.ops.render.render(write_still=True)
