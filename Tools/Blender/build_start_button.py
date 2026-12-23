"""The large engine start button of the driving screen (own design, no third-party art).
  Blender -b -t 4 -P Tools/Blender/build_start_button.py -- <out folder> [samples]
Writes start_button.png (turned metal bezel, black cap, lettering) and start_ring.png (the light ring with its
halo, white, tinted by the game), both 512 x 512 with the same framing. The camera looks straight down; the bezel's radius is 1."""
import bpy, math, sys, os
import numpy as np
a = sys.argv[sys.argv.index("--") + 1:]; out = a[0]; SAMPLES = int(a[1]) if len(a) > 1 else 96; PX = 512; VIEW = 2.5
FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../Assets/BharatBus/Fonts/BarlowCondensed-Bold.ttf")
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene
def mat(name, col, metal, rough, coat=0.0, emit=0.0):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*col, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough; b.inputs["Coat Weight"].default_value = coat; b.inputs["Coat Roughness"].default_value = 0.12
    if emit: b.inputs["Emission Color"].default_value = (*col, 1); b.inputs["Emission Strength"].default_value = emit
    return m
satin = mat("Satin", (0.17, 0.19, 0.205), 1, 0.34); black = mat("Black", (0.010, 0.013, 0.016), 0, 0.45); glass = mat("Glass", (0.016, 0.022, 0.028), 0, 0.42, 0.25)
ink = mat("Ink", (0.80, 0.82, 0.82), 0, 0.6, 0, 0.62); white = mat("White", (1, 1, 1), 0, 1, 0, 1)
def lathe(name, prof, m, seg=200):
    v = [(r*math.cos(2*math.pi*i/seg), r*math.sin(2*math.pi*i/seg), z) for r, z in prof for i in range(seg)]
    f = [(j*seg+i, j*seg+(i+1) % seg, (j+1)*seg+(i+1) % seg, (j+1)*seg+i) for j in range(len(prof)-1) for i in range(seg)]
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); me.update(); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); me.materials.append(m)
    for p in me.polygons: p.use_smooth = True
    return o
round_ = lambda r0, r1, z, h, n=10: [(r0+(r1-r0)*(0.5-0.5*math.cos(math.pi*i/n)), z+h*math.sin(math.pi*i/n)) for i in range(n+1)]      # a rounded ring profile
brushed = mat("Brushed", (0.62, 0.64, 0.66), 1, 0.30); bn = brushed.node_tree; pb = bn.nodes["Principled BSDF"]; tg = bn.nodes.new("ShaderNodeTangent"); tg.direction_type = "RADIAL"; tg.axis = "Z"; pb.inputs["Anisotropic"].default_value = 0.85; bn.links.new(tg.outputs[0], pb.inputs["Tangent"])      # turned metal: the light fans out round the rim
rubber = mat("Cap", (0.013, 0.015, 0.018), 0, 0.52, 0.12)
base = [lathe("Bezel", [(0.855, 0.0), (0.855, 0.075), (0.868, 0.092), (0.975, 0.080), (0.995, 0.060), (1.0, 0.03), (1.0, -0.06)], brushed),
        lathe("Channel", [(0.86, 0.02), (0.70, 0.02)], black),                                                             # dark channel with the light ring
        lathe("Cap", [(0.790, 0.0), (0.790, 0.075), (0.780, 0.092), (0.760, 0.098), (0.640, 0.094), (0.630, 0.084), (0.618, 0.084), (0.608, 0.090)] + [(0.608*(1-i/24), 0.090 - 0.030*(1-(1-i/24)**2)) for i in range(1, 25)], rubber)]      # outer ring, fine groove, hollow for the fingertip
ring = lathe("Ring", round_(0.802, 0.842, 0.030, 0.012), white)
font = bpy.data.fonts.load(os.path.abspath(FONT))
def text(s, y, size, space=1.0):
    cu = bpy.data.curves.new(s, "FONT"); cu.body = s; cu.font = font; cu.size = size; cu.align_x = "CENTER"; cu.align_y = "CENTER"; cu.space_character = space; cu.extrude = 0.004; o = bpy.data.objects.new(s, cu); sc.collection.objects.link(o); o.location = (0, y, 0.10); cu.materials.append(ink); base.append(o)
text("ENGINE", 0.250, 0.285, 1.10); text("START", -0.130, 0.330, 1.10); text("STOP", -0.390, 0.225, 1.14)
bpy.ops.mesh.primitive_cube_add(size=1, location=(0, 0.075, 0.10)); rule = bpy.context.object; rule.scale = (0.86, 0.016, 0.008); rule.data.materials.append(ink); base.append(rule)
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; nt = w.node_tree; bg = nt.nodes["Background"]      # studio: bright above and left, dark below
tc = nt.nodes.new("ShaderNodeTexCoord"); dp = nt.nodes.new("ShaderNodeVectorMath"); dp.operation = "DOT_PRODUCT"; dp.inputs[1].default_value = (-0.45, 0.72, 0.53); rp = nt.nodes.new("ShaderNodeValToRGB")
nt.links.new(tc.outputs["Generated"], dp.inputs[0]); nt.links.new(dp.outputs["Value"], rp.inputs[0]); nt.links.new(rp.outputs[0], bg.inputs[0]); e = rp.color_ramp.elements
e[0].position = 0.0; e[0].color = (0.03, 0.035, 0.04, 1); e[1].position = 1.0; e[1].color = (1, 1, 0.98, 1); m_ = e.new(0.52); m_.color = (0.27, 0.28, 0.29, 1); m_ = e.new(0.80); m_.color = (0.62, 0.63, 0.63, 1)
l = bpy.data.lights.new("s", "SUN"); l.energy = 3.0; l.angle = math.radians(14); o = bpy.data.objects.new("s", l); sc.collection.objects.link(o); o.rotation_euler = (math.radians(-38), math.radians(-24), 0)
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = "ORTHO"; cam.location = (0, 0, 10); cam.data.ortho_scale = VIEW
sc.render.engine = "CYCLES"; sc.cycles.samples = SAMPLES; sc.cycles.use_denoising = True; sc.render.film_transparent = True; sc.view_settings.view_transform = "Standard"; sc.render.image_settings.color_mode = "RGBA"; sc.render.resolution_x = sc.render.resolution_y = PX
def shot(name, show, hide):
    for o in show: o.hide_render = False
    for o in hide: o.hide_render = True
    sc.render.filepath = os.path.join(out, name); bpy.ops.render.render(write_still=True)
shot("start_button.png", base, [ring]); shot("start_ring.png", [ring], base)
im = bpy.data.images.load(os.path.join(out, "start_ring.png")); px = np.array(im.pixels[:]).reshape(PX, PX, 4)      # the glow: strong on the ring, soft on both sides
yy, xx = np.mgrid[0:PX, 0:PX]; q = np.hypot(xx-PX/2+0.5, yy-PX/2+0.5)*VIEW/PX; d = np.maximum(np.maximum(0.802-q, q-0.842), 0)
halo = np.where(q > 0.8, 0.42*np.exp(-(d/0.10)**1.3)*np.clip((1.24-q)/0.12, 0, 1), 0.34*np.exp(-(d/0.07)**1.4)); px[..., :3] = 1; px[..., 3] = np.maximum(px[..., 3], halo)
im.pixels[:] = px.ravel(); im.filepath_raw = os.path.join(out, "start_ring.png"); im.file_format = "PNG"; im.save()
