# Builds the EXAMPLE .vehiclemod shipped with the docs: an original, deliberately simple 11 m two-axle coach.
# Shows every vehicle.json feature: textured body, glass, named lamp groups, a sliding door leaf, built-in wheels.
# Run: blender -b -P build_example_vehiclemod.py -- OUT_DIR
# Output: OUT_DIR/example_midi_coach/{model.glb, preview.png, manifest.json, vehicle.json, LICENSE.txt}
#         OUT_DIR/example_midi_coach.vehiclemod (ZIP)
# Blender convention used: front of the vehicle at -Y, +Z up, origin on the ground at the centre.
# The glTF exporter turns this into glTF +Z forward, which the game reads as forward (no modelTransform rotation).
import bpy, bmesh, sys, os, json, math, zipfile
from mathutils import Vector

OUT = sys.argv[sys.argv.index("--") + 1]
PKG = os.path.join(OUT, "example_midi_coach"); os.makedirs(PKG, exist_ok=True)
L, W, H = 11.0, 2.50, 3.30          # length, width, height (m)
AXLE_F, AXLE_R, TRACK, WR = 3.0, -2.6, 2.05, 0.52   # vehicle frame z (+ forward)
FLOOR = 0.42

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene

def mat(name, rgba, metal=0.0, rough=0.5, emit=None, alpha=None, tex=None):
    m = bpy.data.materials.new(name); m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = rgba; b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough
    if emit: b.inputs["Emission Color"].default_value = emit; b.inputs["Emission Strength"].default_value = 1.0
    if alpha is not None:
        b.inputs["Alpha"].default_value = alpha; m.blend_method = "BLEND"
    if tex:
        t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = tex
        m.node_tree.links.new(t.outputs["Color"], b.inputs["Base Color"])
    return m

# ---- livery texture (original: two-tone with a stripe; no logos, no text)
TW, TH = 1024, 256
img = bpy.data.images.new("ExampleLivery", TW, TH, alpha=False)
px = []
for y in range(TH):
    v = y / TH
    for x in range(TW):
        u = x / TW
        if v < 0.22: c = (0.10, 0.12, 0.16)                    # dark skirt
        elif v < 0.30: c = (0.95, 0.62, 0.10)                  # orange stripe
        elif abs(v - 0.30 - 0.04 * math.sin(u * 12.0)) < 0.012: c = (1.0, 1.0, 1.0)
        elif v < 0.58: c = (0.93, 0.94, 0.95)                  # white body
        else: c = (0.20, 0.36, 0.62)                           # blue upper
        px += [c[0], c[1], c[2], 1.0]
img.pixels = px
img.filepath_raw = os.path.join(OUT, "example_livery.png"); img.file_format = "PNG"; img.save()

M_BODY = mat("Body", (1, 1, 1, 1), 0.1, 0.35, tex=img)
M_GLASS = mat("Glass", (0.05, 0.08, 0.10, 1), 0.0, 0.05, alpha=0.55)
M_DARK = mat("Trim", (0.04, 0.04, 0.045, 1), 0.0, 0.6)
M_HEAD = mat("LampHead", (0.95, 0.95, 0.9, 1), 0.0, 0.1, emit=(0, 0, 0, 1))
M_RED = mat("LampRed", (0.6, 0.02, 0.02, 1), 0.0, 0.2, emit=(0, 0, 0, 1))
M_AMB = mat("LampAmber", (0.9, 0.45, 0.0, 1), 0.0, 0.2, emit=(0, 0, 0, 1))
M_WHT = mat("LampWhite", (0.85, 0.85, 0.85, 1), 0.0, 0.2, emit=(0, 0, 0, 1))

def box(name, x0, x1, y0, y1, z0, z1, m, bevel=0.0, parent=None):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts: v.co = Vector(((x0 + x1) / 2 + v.co.x * (x1 - x0), (y0 + y1) / 2 + v.co.y * (y1 - y0), (z0 + z1) / 2 + v.co.z * (z1 - z0)))
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); scn.collection.objects.link(o); me.materials.append(m)
    if bevel > 0:
        md = o.modifiers.new("b", "BEVEL"); md.width = bevel; md.segments = 3; md.limit_method = "ANGLE"
    if parent: o.parent = parent
    return o

def apply(o):
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    for md in list(o.modifiers): bpy.ops.object.modifier_apply(modifier=md.name)
    o.select_set(False)

root = bpy.data.objects.new("ExampleCoach", None); scn.collection.objects.link(root)

# ---- body shell (Blender: front at -Y)
body = box("BodyShell", -W / 2, W / 2, -L / 2, L / 2, FLOOR, H, M_BODY, bevel=0.18, parent=root)
apply(body)
sol = body.modifiers.new("wall", "SOLIDIFY"); sol.thickness = 0.04; sol.offset = -1   # real wall thickness: the cabin camera looks out through openings
apply(body)
def cut_with(cutter):
    md = body.modifiers.new("cut", "BOOLEAN"); md.object = cutter; md.operation = "DIFFERENCE"; md.solver = "EXACT"
    apply(body); bpy.data.objects.remove(cutter)
for y in (-AXLE_F, -AXLE_R):    # wheel arches (vehicle z -> Blender -y)
    bpy.ops.mesh.primitive_cylinder_add(radius=WR + 0.08, depth=W + 0.4, location=(0, y, WR), rotation=(0, math.pi / 2, 0), vertices=32)
    cut_with(bpy.context.active_object)
# openings (filled by the glass panels below); the cabin floor sits at 1.0 m
for (x0, x1, y0, y1, z0, z1) in [
        (-W / 2 + 0.12, W / 2 - 0.12, -L / 2 - 0.3, -L / 2 + 0.3, 1.25, H - 0.22),     # windscreen
        (-W / 2 + 0.25, W / 2 - 0.25, L / 2 - 0.3, L / 2 + 0.3, 2.0, H - 0.35),       # rear window
        (-W / 2 - 0.3, -W / 2 + 0.3, -L / 2 + 1.6, L / 2 - 0.5, 1.85, H - 0.35),       # side windows, vehicle right (Blender -X)
        (W / 2 - 0.3, W / 2 + 0.3, -L / 2 + 1.6, L / 2 - 0.5, 1.85, H - 0.35),         # side windows, vehicle left
        (-W / 2 - 0.3, -W / 2 + 0.3, -L / 2 + 0.25, -L / 2 + 1.45, 1.5, H - 0.35),     # driver's window
        (W / 2 - 0.3, W / 2 + 0.3, -L / 2 + 0.45, -L / 2 + 1.35, 0.45, H - 0.3)]:     # door
    cut_with(box("cutter", x0, x1, y0, y1, z0, z1, M_DARK))
# UVs: u along the length, v up the side (the livery is a side strip)
while body.data.uv_layers: body.data.uv_layers.remove(body.data.uv_layers[0])   # the boolean cutters bring their own UV maps
bm = bmesh.new(); bm.from_mesh(body.data); uv = bm.loops.layers.uv.new("UVMap")
for f in bm.faces:
    for lp in f.loops:
        co = lp.vert.co; lp[uv].uv = ((co.y + L / 2) / L, (co.z - FLOOR) / (H - FLOOR))
bm.to_mesh(body.data); bm.free()
for p in body.data.polygons: p.use_smooth = False

# ---- glass (thin panels just proud of the skin)
e = 0.012
box("Windscreen", -W / 2 + 0.12, W / 2 - 0.12, -L / 2 - e, -L / 2 + 0.01, 1.25, H - 0.22, M_GLASS, parent=root)
box("RearWindow", -W / 2 + 0.25, W / 2 - 0.25, L / 2 - 0.01, L / 2 + e, 2.0, H - 0.35, M_GLASS, parent=root)
for s in (-1, 1):
    box("SideWindows_" + ("R" if s < 0 else "L"), s * (W / 2) - e if s > 0 else -W / 2 - e, s * (W / 2) + e if s > 0 else -W / 2 + 0.01,
        -L / 2 + 1.6, L / 2 - 0.5, 1.85, H - 0.35, M_GLASS, parent=root)
box("DriverWindow", -W / 2 - e, -W / 2 + 0.01, -L / 2 + 0.25, -L / 2 + 1.45, 1.5, H - 0.35, M_GLASS, parent=root)
# simple cabin: floor, dashboard, driver seat, step well (vehicle right = Blender -X)
M_IN = mat("Interior", (0.32, 0.33, 0.34, 1), 0.0, 0.8)
box("CabinFloor", -W / 2 + 0.04, W / 2 - 0.04, -L / 2 + 0.3, L / 2 - 0.1, 0.96, 1.0, M_IN, parent=root)
box("Dashboard", -W / 2 + 0.05, W / 2 - 0.05, -L / 2 + 0.05, -L / 2 + 0.55, 1.0, 1.22, M_DARK, parent=root)
box("DriverSeat", -1.0, -0.45, -L / 2 + 1.25, -L / 2 + 1.75, 1.0, 1.95, M_DARK, parent=root)
box("CabinCeiling", -W / 2 + 0.04, W / 2 - 0.04, -L / 2 + 0.3, L / 2 - 0.1, H - 0.08, H - 0.05, M_IN, parent=root)
# door: vehicle left (+X in Blender is vehicle LEFT when front is -Y), front overhang
door = box("DoorLeaf", W / 2 - 0.01, W / 2 + 0.03, -L / 2 + 0.45, -L / 2 + 1.35, 0.45, H - 0.3, M_GLASS, parent=root)
box("DoorFrame", W / 2 + 0.03, W / 2 + 0.035, -L / 2 + 0.43, -L / 2 + 1.37, 0.43, 0.47, M_DARK, parent=door)

# ---- lamps (named groups referenced by vehicle.json)
def lampgroup(name, parts, m):
    g = bpy.data.objects.new(name, None); scn.collection.objects.link(g); g.parent = root
    for i, (x0, x1, y0, y1, z0, z1) in enumerate(parts): box(f"{name}_{i}", x0, x1, y0, y1, z0, z1, m, parent=g)
    return g
fy, ry = -L / 2 - 0.02, L / 2 + 0.02
lampgroup("Lamp_Head", [(-1.05, -0.65, fy, fy + 0.03, 0.72, 0.86), (0.65, 1.05, fy, fy + 0.03, 0.72, 0.86)], M_HEAD)
lampgroup("Lamp_Brake", [(-1.12, -0.92, ry - 0.03, ry, 0.95, 1.35), (0.92, 1.12, ry - 0.03, ry, 0.95, 1.35)], M_RED)
lampgroup("Lamp_Reverse", [(-0.86, -0.72, ry - 0.03, ry, 0.95, 1.05), (0.72, 0.86, ry - 0.03, ry, 0.95, 1.05)], M_WHT)
# vehicle-left indicators are at Blender +X (front -Y), vehicle-right at -X
lampgroup("Lamp_IndicatorL", [(0.65, 1.05, fy, fy + 0.03, 0.62, 0.68), (0.92, 1.12, ry - 0.03, ry, 1.38, 1.50)], M_AMB)
lampgroup("Lamp_IndicatorR", [(-1.05, -0.65, fy, fy + 0.03, 0.62, 0.68), (-1.12, -0.92, ry - 0.03, ry, 1.38, 1.50)], M_AMB)
box("FrontBumper", -W / 2 + 0.02, W / 2 - 0.02, -L / 2 - 0.06, -L / 2 + 0.05, 0.42, 0.58, M_DARK, parent=root)
box("RearBumper", -W / 2 + 0.02, W / 2 - 0.02, L / 2 - 0.05, L / 2 + 0.06, 0.42, 0.58, M_DARK, parent=root)

# ---- export GLB
for o in scn.objects: o.select_set(True)
glb = os.path.join(PKG, "model.glb")
bpy.ops.export_scene.gltf(filepath=glb, export_format="GLB", export_yup=True, export_apply=True, export_materials="EXPORT",
                          export_image_format="AUTO", export_animations=False, export_cameras=False, export_lights=False)

# ---- preview (Workbench, quick)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); scn.collection.objects.link(cam); scn.camera = cam
cam.location = (-11.0, -12.5, 4.6); cam.data.lens = 40
aim = bpy.data.objects.new("aim", None); scn.collection.objects.link(aim); aim.location = (0, -0.8, 1.6)
tc = cam.constraints.new("TRACK_TO"); tc.target = aim; tc.track_axis = "TRACK_NEGATIVE_Z"; tc.up_axis = "UP_Y"
scn.render.engine = "BLENDER_WORKBENCH"; scn.display.shading.color_type = "TEXTURE"; scn.display.shading.light = "STUDIO"
scn.render.resolution_x, scn.render.resolution_y = 640, 360; scn.render.film_transparent = False
scn.world = bpy.data.worlds.new("w"); scn.world.color = (0.55, 0.62, 0.70); scn.display.shading.background_type = "WORLD"
scn.render.filepath = os.path.join(PKG, "preview.png"); bpy.ops.render.render(write_still=True)

# ---- JSON + licence
manifest = {"formatVersion": 1, "vehicleId": "example_midi_coach", "displayName": "Example Midi Coach", "author": "Bharat Bus Simulator",
            "version": "1.0.0", "description": "Original example vehicle for the .vehiclemod format (11 m, 2 axles).", "licence": "CC0 1.0",
            "model": "model.glb", "vehicleConfig": "vehicle.json", "preview": "preview.png"}
vehicle = {
    "formatVersion": 1,
    "dimensions": {"length": L + 0.12, "width": W + 0.06, "height": H},
    "modelTransform": {"position": [0, 0, 0], "rotationEuler": [0, 0, 0], "scale": 1.0},
    "mass": 11500, "centreOfMass": [0, 0.95, -0.3],
    "axles": [
        {"z": AXLE_F, "track": TRACK, "wheelRadius": WR, "steering": True, "drive": False, "dual": False, "maxSteerDeg": 40},
        {"z": AXLE_R, "track": TRACK, "wheelRadius": WR, "steering": False, "drive": True, "dual": True}],
    "suspension": {"travel": 0.28, "rideFrequencyFront": 1.35, "rideFrequencyRear": 1.45, "dampingRatio": 0.35, "antiRollFront": 9000, "antiRollRear": 14000},
    "bodyCollider": {"center": [0, 1.86, 0], "size": [2.45, 2.86, 10.9]},
    "driverEye": [0.70, 1.95, 4.55],
    "wheels": {"useBuiltInWheels": True, "nodes": {}},
    "lights": {"headlights": ["Lamp_Head"], "brake": ["Lamp_Brake"], "reverse": ["Lamp_Reverse"],
               "indicatorLeft": ["Lamp_IndicatorL"], "indicatorRight": ["Lamp_IndicatorR"],
               "headlightBeams": [[-0.85, 0.8, 5.55], [0.85, 0.8, 5.55]]},
    "doors": [{"node": "DoorLeaf", "openOffset": [-0.06, 0, -0.85], "openSeconds": 1.2}],
}
json.dump(manifest, open(os.path.join(PKG, "manifest.json"), "w"), indent=2)
json.dump(vehicle, open(os.path.join(PKG, "vehicle.json"), "w"), indent=2)
open(os.path.join(PKG, "LICENSE.txt"), "w").write("Example Midi Coach - original example for Bharat Bus Simulator.\nCC0 1.0 Universal: no rights reserved. https://creativecommons.org/publicdomain/zero/1.0/\n")
zp = os.path.join(OUT, "example_midi_coach.vehiclemod")
with zipfile.ZipFile(zp, "w", zipfile.ZIP_DEFLATED) as z:
    for f in ("manifest.json", "vehicle.json", "model.glb", "preview.png", "LICENSE.txt"): z.write(os.path.join(PKG, f), f)
print("EXAMPLE", zp, os.path.getsize(zp))
