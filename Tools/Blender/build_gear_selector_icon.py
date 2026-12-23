"""Gear selector pictures for the driving screen: the gate plate and the lever (own design, no third-party art).
  Blender -b -t 2 -P Tools/Blender/build_gear_selector_icon.py -- <out folder>
Writes gear_gate.png, gear_lever.png and gear_light.png (the knob's ring, white, tinted by the game), same framing.
Units: 1 = plate width. The camera is orthographic and tilted, so the lever shows its side. The D / N / R letters are
drawn by the game (they light up); each sits in a round seat, and the knob shows the selected one."""
import bpy, math, sys, os
out = sys.argv[sys.argv.index("--") + 1]; os.makedirs(out, exist_ok=True)
TILT = math.radians(28); STEP = 1.04; W, H = 1.0, 3.62; K = 140      # K = pixels per unit; STEP = distance between positions on the plate
FOOT = -0.46*math.tan(TILT)       # the lever leans up the picture, so its foot sits lower and the knob covers its letter seat
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene

def mat(name, col, metal, rough, coat=0.0, emit=0):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*col, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    b.inputs["Coat Weight"].default_value = coat; b.inputs["Coat Roughness"].default_value = 0.08
    if emit: b.inputs["Emission Color"].default_value = (*col, 1); b.inputs["Emission Strength"].default_value = emit
    return m
plateM = mat("Plate", (0.022, 0.026, 0.028), 0.6, 0.42); rimM = mat("Rim", (0.62, 0.65, 0.66), 1, 0.22); dark = mat("Dark", (0.004, 0.005, 0.005), 0, 0.7)
arrowM = mat("Arrow", (0.55, 0.58, 0.58), 0, 0.5, 0, 0.5); lightM = mat("Light", (1, 1, 1), 0, 1, 0, 1)
chrome = mat("Chrome", (0.80, 0.82, 0.83), 1, 0.12); knobM = mat("Knob", (0.012, 0.013, 0.014), 0, 0.30, 0.7); boot = mat("Boot", (0.018, 0.019, 0.02), 0, 0.62)

def rbox(name, x, y, z, w, h, d, r, m, bevel=0.02):
    """rounded-corner slab: top face at z"""
    n = 12; pts = []
    for cx, cy, a0 in ((w/2-r, h/2-r, 0), (-w/2+r, h/2-r, 90), (-w/2+r, -h/2+r, 180), (w/2-r, -h/2+r, 270)):
        for i in range(n + 1):
            a = math.radians(a0 + 90*i/n); pts.append((cx + r*math.cos(a), cy + r*math.sin(a)))
    k = len(pts); v = [(px, py, -d) for px, py in pts] + [(px, py, 0) for px, py in pts]
    f = [tuple(range(k))[::-1], tuple(range(k, 2*k))] + [(i, (i+1) % k, k + (i+1) % k, k + i) for i in range(k)]
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); me.update(); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
    o.location = (x, y, z); me.materials.append(m)
    if bevel: b = o.modifiers.new("b", "BEVEL"); b.width = bevel; b.segments = 4; b.limit_method = "ANGLE"; b.angle_limit = math.radians(50)
    for p in me.polygons: p.use_smooth = True
    try: bpy.context.view_layer.objects.active = o; o.select_set(True); bpy.ops.object.shade_smooth_by_angle(angle=math.radians(35)); o.select_set(False)
    except Exception: pass
    return o
def cut(o, c): m = o.modifiers.new("cut", "BOOLEAN"); m.object = c; m.operation = "DIFFERENCE"; m.solver = "EXACT"; c.hide_render = True
def lathe(name, prof, m, seg=64):
    v = []; f = []
    for r, z in prof: v += [(r*math.cos(2*math.pi*i/seg), r*math.sin(2*math.pi*i/seg), z) for i in range(seg)]
    for j in range(len(prof)-1): f += [(j*seg+i, j*seg+(i+1) % seg, (j+1)*seg+(i+1) % seg, (j+1)*seg+i) for i in range(seg)]
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); me.update(); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    return o

# ---- gate: slim metal strip, a slot joining three round seats (the letters sit in them), arrows: up = forward, down = back
def arrow(y, s):
    v = [(-0.15, y - 0.075*s, 0), (0.15, y - 0.075*s, 0), (0, y + 0.10*s, 0)]; me = bpy.data.meshes.new("Arrow"); me.from_pydata([(x, yy, 0.045) for x, yy, _ in v], [], [(0, 1, 2) if s > 0 else (1, 0, 2)]); me.update()
    o = bpy.data.objects.new("Arrow", me); sc.collection.objects.link(o); me.materials.append(arrowM); m = o.modifiers.new("s", "SOLIDIFY"); m.thickness = 0.02; return o
gate = [rbox("Rim", 0, 0, 0.0, W, H, 0.10, 0.40, rimM, 0.03)]
plate = rbox("Plate", 0, 0, 0.025, W-0.08, H-0.08, 0.06, 0.36, plateM, 0.012); gate.append(plate)
c = rbox("cSlot", 0, 0, 0.2, 0.16, 2*STEP, 0.24, 0.07, dark, 0); cut(plate, c)
gate.append(rbox("Floor", 0, 0, 0.004, 0.8, 2*STEP+0.8, 0.01, 0.38, dark, 0))
for i in (1, 0, -1): c = rbox("cSeat", 0, i*STEP, 0.2, 0.70, 0.76, 0.24, 0.34, dark, 0); cut(plate, c)
for o in (plate,):
    for p in o.data.polygons: p.use_smooth = False      # smooth normals crease on the cut face
    o.modifiers.new("wn", "WEIGHTED_NORMAL")
gate += [arrow(H/2 - 0.27, 1), arrow(-H/2 + 0.27, -1)]

# ---- lever at N: boot and shaft lean out of the slot; the knob's flat face looks at the player and carries the letter
root = bpy.data.objects.new("Lever", None); sc.collection.objects.link(root); root.location = (0, FOOT, 0)
lever = [lathe("Boot", [(0.17, 0.03), (0.165, 0.07), (0.13, 0.09), (0.135, 0.12), (0.10, 0.14), (0.0, 0.14)], boot), lathe("Shaft", [(0.055, 0.10), (0.055, 0.40)], chrome)]
for o in lever: o.parent = root
kz = 0.46; ky = -FOOT + 0.0; face = bpy.data.objects.new("Face", None); sc.collection.objects.link(face); face.location = (0, FOOT, kz); face.rotation_euler = (TILT, 0, 0)
knob = [lathe("Knob", [(0.0, -0.17), (0.12, -0.165), (0.22, -0.13), (0.30, -0.06), (0.325, 0.0), (0.315, 0.045), (0.290, 0.066), (0.250, 0.070), (0.236, 0.055), (0.0, 0.052)], knobM, 96), lathe("KnobRim", [(0.327, -0.012), (0.337, 0.0), (0.335, 0.014), (0.325, 0.020)], chrome, 96)]
bpy.ops.mesh.primitive_torus_add(major_radius=0.272, minor_radius=0.017, major_segments=96, location=(0, 0, 0)); ring = bpy.context.object; ring.data.materials.append(lightM)
for p in ring.data.polygons: p.use_smooth = True
for o in knob + [ring]: o.parent = face
ring.location = (0, 0, 0.068); lever += knob
bpy.ops.mesh.primitive_plane_add(size=1, location=(0, 0, 0.026)); catcher = bpy.context.object; catcher.scale = (W-0.1, H-0.1, 1); catcher.is_shadow_catcher = True

# ---- light and camera
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.62, 0.68, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.35
def area(loc, size, e, col=(1, 1, 1)):
    l = bpy.data.lights.new("a", "AREA"); l.energy = e; l.size = size; l.color = col; o = bpy.data.objects.new("a", l); sc.collection.objects.link(o); o.location = loc
    from mathutils import Vector
    o.rotation_euler = (Vector((0, 0, 0.2)) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
area((-0.9, 1.1, 3.6), 1.6, 120); area((2.2, -0.5, 1.8), 0.8, 32, (0.8, 0.95, 1)); area((0, -2.4, 2.0), 2.0, 22)
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = "ORTHO"
cam.location = (0, -6*math.sin(TILT), 6*math.cos(TILT)); cam.rotation_euler = (TILT, 0, 0); cam.data.ortho_scale = 488/K
sc.render.engine = "CYCLES"; sc.cycles.samples = 96; sc.cycles.use_denoising = True; sc.render.film_transparent = True; sc.view_settings.view_transform = "AgX"; sc.view_settings.look = "AgX - Medium High Contrast"
sc.render.resolution_x, sc.render.resolution_y = 168, 488; sc.render.image_settings.color_mode = "RGBA"
def shot(name, show, hide):
    for o in show: o.hide_render = False
    for o in hide: o.hide_render = True
    sc.render.filepath = os.path.join(out, name); bpy.ops.render.render(write_still=True)
shot("gear_gate.png", gate, lever + [catcher, ring]); shot("gear_lever.png", lever + [catcher], gate + [ring])
sc.view_settings.view_transform = "Standard"; sc.view_settings.look = "None"; sc.cycles.samples = 32; shot("gear_light.png", [ring], gate + lever + [catcher])
import numpy as np
def edit(name, fn):
    im = bpy.data.images.load(os.path.join(out, name)); a = np.array(im.pixels[:]).reshape(488, 168, 4); fn(a); im.pixels[:] = a.ravel(); im.filepath_raw = os.path.join(out, name); im.file_format = "PNG"; im.save()
yy, xx = np.mgrid[0:488, 0:168]
def fade(a):       # the shadow fades out inside the strip, so it never shows a cut edge or leaves the plate
    d = np.hypot((xx-84)/62, (yy-244+0.10*K)/66); black = a[..., :3].max(-1) < 0.004
    a[..., 3] *= np.where(black & (a[..., 3] < 0.98), np.clip((1-d)/0.35, 0, 1), 1)
def white(a): a[..., :3] = 1      # tinted by the game: green D, white N, amber R
edit("gear_lever.png", fade); edit("gear_light.png", white)
print("STEP_PX", STEP*math.cos(TILT)*K, "PLATE", W*K, H*math.cos(TILT)*K)
