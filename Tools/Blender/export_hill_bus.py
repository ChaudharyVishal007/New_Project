"""Game package of a front-engine hill bus (exec'd by build_tata_1613.py / build_ashok_leyland.py with --interior --export <dir>); zipped by check_vehiclemod.py.
The defaults are the Tata 1613; another bus sets EXPORT_CFG before running this file
(Docs/VEHICLE_MOD_FORMAT.md, version 1). --fast skips the bakes. Functions are shared with export_volvo_9600.py.
The loader reads metallic and roughness as factors only and does not animate the cockpit: moving parts are separate nodes, needles rest at zero."""
import numpy as np, json, zipfile
CFG = dict(id="hill_ordinary", name="Hill Ordinary", version="2.0.0", root="HillOrdinary", script="build_tata_1613.py", decals="livery_1613", seats=27, mass=9200, brake=15300, ztop=2.66, beam=1.02,
    head=("LampBowl", "LampGlass", "Bulb", "ParkLamp"), far=("DestBoard", "Spare", "MirrorHead", "Underbody", "WheelWell", "PlateF", "PlateR", "Mudflap"), strips=(), doors=None, collider=([0, 1.66, -.04], [2.46, 2.42, 7.7]),
    engine={"torqueCurve": [[600, 250], [900, 340], [1250, 410], [1500, 410], [2000, 395], [2500, 371], [2700, 0]], "idleRpm": 600, "maxRpm": 2500, "engineBrakeNm": 220}, ratios=[6.2, 3.4, 2.1, 1.4, 1.0], reverse=5.6, final=5.11, vmax=94,
    text="HRTC ordinary hill bus on the short 4.2 m wheelbase, front engine, 27 seats, two doors, roof carrier. Modelled from photographs; some dimensions are estimated.")
CFG.update(globals().get("EXPORT_CFG", {}))
DST = os.path.abspath(opt("--export")); os.makedirs(DST, exist_ok=True); FAST = "--fast" in A; TEX = 2048
_w = {"sel", "freeze", "join", "split", "smart", "bakeable", "unbake", "bake", "grow", "lod", "pivot"}; _t = ast.parse(open(os.path.join(HERE, "export_volvo_9600.py")).read()); _t.body = [n for n in _t.body if isinstance(n, ast.FunctionDef) and n.name in _w]
assert {n.name for n in _t.body} == _w; exec(compile(_t, "export_volvo_9600.py (functions)", "exec")); tris = lambda o: sum(len(p.vertices) - 2 for p in o.data.polygons); base = lambda o: o.name.split(".")[0]
PX = 240.0; BOX = {"L": (8, 8, PX), "R": (8, 660, PX), "F": (8, 1312, PX), "B": (632, 1312, PX), "T": (1256, 1312, 90.0)}; r4 = lambda x, y, w, h: (x / TEX, y / TEX, w / TEX, h / TEX); STRIP, LAMPS = r4(1256, 1564, 550, 476), r4(1820, 1564, 220, 220)
def body_uv(o):
    me = o.data; uv = (me.uv_layers[0] if me.uv_layers else me.uv_layers.new(name="UVMap")).data
    for p in me.polygons:
        n, c = p.normal, p.center; k = "T" if n.z > .6 and c.z > 2.6 else ("F" if c.y < 0 else "B") if abs(n.y) > abs(n.x) * 1.2 and (c.y < YF + .35 or c.y > YR - .35) else "L" if c.x > 0 else "R"; x0, y0, s = BOX[k]
        for li in p.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co; u, w = {"L": (v.y + 3.95, v.z - .25), "R": (3.95 - v.y, v.z - .25), "F": (v.x + 1.28, v.z - .25), "B": (1.28 - v.x, v.z - .25), "T": (v.y + 3.95, v.x + 1.28)}[k]; uv[li].uv = ((x0 + max(0, u) * s) / TEX, (y0 + (min(w, 2.70) if k in "LR" else max(0, w)) * s) / TEX) if w > 0 else ((x0 + max(0, u) * s) / TEX, y0 / TEX)
# ---------------------------------------------------------------- parts
allm = [o for o in SC.objects if o.type == "MESH"]
for o in [o for o in allm if o.modifiers]:
    with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]): bpy.ops.object.convert(target="MESH")
for o in [o for o in allm if (base(o) in {"Tyre", "TyreInner", "Rim", "Hub", "nut"} and "grp" not in o) or o.get("grp", "").startswith("Tell_")]: bpy.data.objects.remove(o)
allm = [o for o in SC.objects if o.type == "MESH"]; [freeze(o) for o in allm if base(o) != "SeatPair"]; ext_ = [o for o in allm if "grp" not in o]; seats_ = [o for o in allm if base(o) == "SeatPair"]
head = [o for o in ext_ if base(o) in CFG["head"]]; ext_ = [o for o in ext_ if o not in head]; lamp = {k: [] for k in ("Lamp_Brake", "Lamp_Reverse", "Lamp_IndicatorL", "Lamp_IndicatorR")}; leaf = {"DoorFront": [], "DoorRear": []}
DOORS = CFG["doors"] or {"DoorFront": (AXF + .68, AXF + 1.42), "DoorRear": (AXR + .70, AXR + 1.42)}
strips = [o for o in allm if o.data.materials and o.data.materials[0].name in CFG["strips"]]; ext_ = [o for o in ext_ if o not in strips]; allm = [o for o in allm if o not in strips]      # painted strips move onto the decal sheet
for o in strips:
    x0, y0, x1, y1 = CFG["strips"][o.data.materials[0].name]
    for l in o.data.uv_layers.active.data: u, v = l.uv; l.uv = ((x0 + (x1 - x0) * u) / 2048, 1 - (y1 - (y1 - y0) * v) / 1024)
strip_far = [o for o in strips if "grp" not in o]
for o in [o for o in ext_ if base(o) in ("Body_L", "Body_R")]:
    lamp["Lamp_Brake"].append(split(o, lambda c, m: m == "Red" and c.y > 3.5 and abs(c.x) > .9 and c.z > .76 and c.z < 1.2, "x")); lamp["Lamp_Reverse"].append(split(o, lambda c, m: m == "LampWhite" and c.y > 3.5, "x")); lamp["Lamp_IndicatorL" if base(o) == "Body_L" else "Lamp_IndicatorR"].append(split(o, lambda c, m: m == "Amber", "x"))
    if base(o) == "Body_L": [leaf[k].append(split(o, lambda c, m, a=a, b=b: c.x > .9 and a < c.y < b and SILL + .05 < c.z < CFG["ztop"], "x")) for k, (a, b) in DOORS.items()]
for o in [o for o in allm if base(o) == "InnerWall"]: [leaf[k].append(split(o, lambda c, m, a=a, b=b: c.x > .9 and a < c.y < b and c.z < CFG["ztop"], "x")) for k, (a, b) in DOORS.items()]
by = {}
for o in allm:
    if "grp" in o and base(o) != "SeatPair": by.setdefault(o["grp"], []).append(o)
MOVE = ("SteeringWheel", "GearLever", "ParkLever", "Pedal_Accel", "Pedal_Brake", "Pedal_Clutch", "RpmNeedle", "SpeedNeedle"); SMALL = ("OilNeedle", "TempNeedle", "FuelNeedle", "AirNeedle")
for k, nm in (("rpm", "RpmNeedle"), ("speed", "SpeedNeedle")):      # modelled at mid sweep; turn back to zero
    a, b, _r, a0, sw, *_ = DEC.G[k]; c = MCL @ Vector((a, b, 0)); M = Matrix.Translation(c) @ Matrix.Rotation(math.radians(-sw / 2), 4, ncl) @ Matrix.Translation(-c); [o.data.transform(M) for o in by[nm]]
skin = [o for o in ext_ if base(o) in ("Body_L", "Body_R", "Roof")]; misc = [o for o in ext_ if o not in skin] + [v[i] for v in leaf.values() for i in range(1, len(v))]; flat = skin + [v[0] for v in leaf.values()] + [o for v in lamp.values() for o in v if o]
[body_uv(o) for o in flat]; [o.data.uv_layers.new(name="UVMap") for o in misc + head if o and not o.data.uv_layers]; smart([o for o in misc if o], .002, STRIP); smart(head, .01, LAMPS)
lamps_ = {k: join(v, k) for k, v in lamp.items()}; lamps_["Lamp_Head"] = join(head, "Lamp_Head"); doors_ = {k: join(v, k) for k, v in leaf.items()}; far = []
for o in ext_:      # the far model starts from the big parts only: tubes cannot be reduced without tearing
    if o in skin or base(o) in CFG["far"]: c = o.copy(); c.data = o.data.copy(); SC.collection.objects.link(c); far.append(c)
far = join(far, "FarSource"); far.hide_render = True; bpy.context.view_layer.update();      # hidden, or the bake sees it lying on the body and shades it black
body = join(ext_, "Body0"); needles = [o for k in SMALL for o in by.pop(k)]
cockpit = join(by.pop("cockpit") + needles, "Cockpit0"); shell = join(by.pop("cabin"), "Cabin0"); decals = join(by.pop("decal") + by.pop("DialPrint"), "Decals0"); parts = {k: join(by.pop(k), k) for k in MOVE}; assert not by, by.keys()
kp = split(parts["GearLever"], lambda c, m: m == "Decal", "Knob_"); sfar = []
for o in strip_far: c = o.copy(); c.data = o.data.copy(); SC.collection.objects.link(c); sfar.append(c)
sfar = join(sfar, "StripsFar") if sfar else None; sfar and setattr(sfar, "hide_render", True); decals = join([decals, kp] + strips, "Decals0")
smart([cockpit, *parts.values()], .002); smart([shell], .002, (0, 0, 1, .6)); [s.data.uv_layers.new(name="UVMap") for s in {s.data.name: s for s in seats_}.values() if not s.data.uv_layers]; sd = list({s.data.name: s for s in seats_}.values()); smart(sd, .003, (0, .61, 1, .39))
opaque = [body, *doors_.values(), *lamps_.values()]
wh = {}
def drum(parts):
    """Closed brake drum on the inner side, so nobody looks through the wheel from under the bus."""
    lo = min((o.matrix_world @ Vector(c)).x for o in parts for c in o.bound_box); n = 28; prof = [(lo + .035, .0), (lo + .035, .17), (lo + .055, .20), (lo + .075, .315), (lo + .13, .315)]; v, f = [(prof[0][0], 0, WR)], []
    for x, r in prof[1:]: v += [(x, r * math.cos(2 * math.pi * k / n), WR + r * math.sin(2 * math.pi * k / n)) for k in range(n)]
    for k in range(n):
        f.append((0, 1 + (k + 1) % n, 1 + k)); f += [(1 + j * n + k, 1 + j * n + (k + 1) % n, 1 + (j + 1) * n + (k + 1) % n, 1 + (j + 1) * n + k) for j in range(len(prof) - 2)]
    me = bpy.data.meshes.new("Drum"); me.from_pydata(v, [], f); me.materials.append(bpy.data.materials["Frame"]); o = bpy.data.objects.new("Drum", me); SC.collection.objects.link(o)
    if me.polygons[0].normal.x > 0: me.flip_normals()
    me.uv_layers.new(name=parts[0].data.uv_layers.active.name if parts[0].data.uv_layers.active else "UVMap"); return o
for nm, rear in (("WF", False), ("WR", True)):
    b4 = set(SC.objects); wheel(0, 0, 1, rear); bpy.context.view_layer.update(); nw = [o for o in SC.objects if o not in b4]; nw.append(drum(nw)); [freeze(o) for o in nw]; w_ = join(nw, nm); w_.data.transform(Matrix.Translation((0, 0, -WR))); wh[nm] = w_
smart(list(wh.values()), .004)
ONLY = opt("--only", "Body,Cockpit,Cabin,Wheel").split(",")
for n, a in (("Body", (opaque, "T_Body", TEX, .6, 24)), ("Cockpit", ([cockpit, *parts.values()], "T_Cockpit", 1024, .25, 32, .35)), ("Cabin", ([shell] + sd, "T_Cabin", 1024, .35, 32, .35)), ("Wheel", (list(wh.values()), "T_Wheel", 512, .3, 32))):
    if not FAST and n in ONLY: bake(*a)
# ---------------------------------------------------------------- game materials
FM = {}
def fm(n, rough, metal=0, tex=None, rgba=(1, 1, 1, 1)):
    m = bpy.data.materials.new("G_" + n); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = rough; b.inputs["Metallic"].default_value = metal; b.inputs["Base Color"].default_value = rgba; b.inputs["Alpha"].default_value = rgba[3]; m.use_backface_culling = True; m.surface_render_method = "BLENDED" if rgba[3] < 1 else "DITHERED"
    if tex and os.path.exists(tex): i = bpy.data.images.load(tex); i.colorspace_settings.name = "sRGB"; i.alpha_mode = "NONE"; t = m.node_tree.nodes.new("ShaderNodeTexImage"); t.image = i; m.node_tree.links.new(t.outputs[0], b.inputs["Base Color"])
    FM[n] = m
tx = lambda n: os.path.join(DST, f"T_{n}_Albedo.png"); fm("Body", .42, 0, tx("Body")); fm("Lamp", .15, 0, tx("Body")); fm("Cockpit", .55, 0, tx("Cockpit")); fm("Cabin", .55, 0, tx("Cabin")); fm("Wheel", .7, 0, tx("Wheel")); fm("Decal", .4, 0, os.path.join(HERE, CFG["decals"], "Cockpit_Decals.png")); fm("Chrome", .12, 1, None, (.8, .81, .82, 1)); fm("Glass", .06, 0, None, (.02, .025, .03, .72)); fm("Screen", .04, 0, None, (.02, .026, .03, .38)); fm("Dark", .5, 0, None, (.016, .016, .017, 1)); fm("GlassFar", .08, 0, None, (.03, .037, .04, 1))
def remap(o, rule):
    me = o.data; names = [m.name for m in me.materials]; idx = [p.material_index for p in me.polygons]; tg = [rule(n) for n in names]; uq = list(dict.fromkeys(tg[i] for i in idx)); me.materials.clear(); [me.materials.append(FM[t]) for t in uq]; [setattr(p, "material_index", uq.index(tg[i])) for p, i in zip(me.polygons, idx)]
er = lambda n: {"GlassBlack": "Glass", "Screen": "Screen", "Chrome": "Chrome", **{k: "Dark" for k in ("Frame", "Gloss", "Plastic", "Rubber", "Hub", "Seam", "Tyre")}}.get(n, "Body"); remap(body, er); remap(far, er); [remap(o, lambda n: "GlassFar" if n == "GlassBlack" else er(n)) for o in doors_.values()]; [remap(o, lambda n: "Lamp") for o in lamps_.values()]; [remap(o, lambda n: "Cockpit") for o in (cockpit, *parts.values())]; remap(decals, lambda n: "Decal"); [remap(o, lambda n: "Wheel") for o in wh.values()]
[remap(s, lambda n: "Cabin") for s in sd]; remap(shell, lambda n: "Glass" if n == "ClearGlass" else "Cabin"); [freeze(s) for s in seats_]; cabin = join([shell] + seats_, "Cabin0")
l1 = lod(.30, "Body1", .05); l2 = far; l2.hide_render = False; l2.name = l2.data.name = "Body2"
b_ = bmesh.new(); b_.from_mesh(l2.data); bmesh.ops.remove_doubles(b_, verts=b_.verts, dist=.0015); uv_ = b_.loops.layers.uv.active      # planar panels merged: the outline stays exact, nothing can tear
bmesh.ops.dissolve_limit(b_, angle_limit=math.radians(9), use_dissolve_boundaries=False, verts=b_.verts, edges=b_.edges, delimit={"MATERIAL", "UV"}); bmesh.ops.triangulate(b_, faces=b_.faces); b_.to_mesh(l2.data); b_.free()
for o in (l1, l2):
    for i, m in enumerate(o.data.materials):
        if m in (FM["Glass"], FM["Screen"]): o.data.materials[i] = FM["GlassFar"]
if sfar:
    remap(sfar, lambda n: "Decal"); sfar.hide_render = False; c = sfar.copy(); c.data = sfar.data.copy(); SC.collection.objects.link(c); l1, l2 = join([l1, sfar], "Body1"), join([l2, c], "Body2")
# ---------------------------------------------------------------- nodes
[bpy.data.objects.remove(o) for o in list(SC.objects) if o.type == "EMPTY"]
def node(n, par=None): e = bpy.data.objects.new(n, None); SC.collection.objects.link(e); e.parent = par; return e
root = node(CFG["root"]); L0, L1, L2 = (node(f"LOD{i}", root) for i in range(3)); cen = lambda o: sum((v.co for v in o.data.vertices), Vector()) / len(o.data.vertices)
for o in doors_.values(): pivot(o, cen(o))
pivot(parts["SteeringWheel"], WC); pivot(parts["GearLever"], MARK["GearLeverPivot"]); pivot(parts["ParkLever"], MARK["ParkLeverPivot"]); [pivot(parts[k], MARK[k + "Axis"] - Vector((.1, 0, 0))) for k in ("Pedal_Accel", "Pedal_Brake", "Pedal_Clutch")]; [pivot(parts[k], MARK[k.replace("Needle", "Axis")] - ncl * .05) for k in ("RpmNeedle", "SpeedNeedle")]
wn = []
for k, src, x, y in (("FL", "WF", TRACK_F / 2 + .06, AXF), ("FR", "WF", -TRACK_F / 2 - .06, AXF), ("RL", "WR", TRACK_R / 2 + .1675, AXR), ("RR", "WR", -TRACK_R / 2 - .1675, AXR)):
    c = wh[src].copy(); c.data = wh[src].data.copy(); c.name = "Wheel_" + k; SC.collection.objects.link(c); x < 0 and c.data.transform(Matrix.Rotation(math.pi, 4, "Z")); c.location = (x, y, WR); wn.append(c)
[bpy.data.objects.remove(o) for o in wh.values()]
for o in (body, cockpit, cabin, decals, *parts.values()): o.parent = L0
l1.parent = L1; l2.parent = L2
for o in (*doors_.values(), *lamps_.values(), *wn): o.parent = root
for o in SC.objects: "grp" in o and o.pop("grp")
bpy.context.view_layer.update(); game = [o for o in SC.objects if o.type == "MESH"]; print("GAME", {o.name: tris(o) for o in game}); print("LOD0", sum(tris(o) for o in L0.children) + sum(tris(o) for o in root.children if o.type == "MESH"), "draws", sum(len(o.data.materials) for o in game if o.parent != L1 and o.parent != L2))
sel([root]); [o.select_set(True) for o in SC.objects]; glb = os.path.join(DST, "model.glb"); bpy.ops.export_scene.gltf(filepath=glb, export_format="GLB", export_yup=True, export_apply=False, use_selection=True, export_image_format="JPEG", export_image_quality=88, export_animations=False, export_cameras=False, export_lights=False)
vs = [o.matrix_world @ v.co for o in game for v in o.data.vertices]; mn, mx = [min(v[i] for v in vs) for i in range(3)], [max(v[i] for v in vs) for i in range(3)]; print("BOUNDS", [round(c, 2) for c in mn], [round(c, 2) for c in mx])
# ---------------------------------------------------------------- vehicle.json: +X right (Blender -x), +Z forward (Blender -y)
V = lambda p: [round(-p[0], 3), round(p[2], 3), round(-p[1], 3)]; off = lambda k: [-.07, 0, -round(DOORS[k][1] - DOORS[k][0] - .06, 2)]
vehicle = {"formatVersion": 1, "dimensions": {"length": round(mx[1] - mn[1], 2), "width": 2.5, "height": round(mx[2], 2)}, "modelTransform": {"position": [0, 0, 0], "rotationEuler": [0, 0, 0], "scale": 1.0}, "mass": CFG["mass"], "centreOfMass": [0, 1.15, .45],
    "axles": [{"z": -AXF, "track": round(TRACK_F + .12, 3), "wheelRadius": WR, "steering": True, "drive": False, "dual": False, "maxSteerDeg": 42}, {"z": -AXR, "track": round(TRACK_R + .335, 3), "wheelRadius": WR, "steering": False, "drive": True, "dual": True}],
    "suspension": {"travel": .24, "rideFrequencyFront": 1.45, "rideFrequencyRear": 1.6, "dampingRatio": .33, "antiRollFront": 8000, "antiRollRear": 9000}, "bodyCollider": dict(zip(("center", "size"), CFG["collider"])), "driverEye": V(EYE), "seats": CFG["seats"],
    "powertrain": {"engine": CFG["engine"], "gearbox": {"type": "automatic", "ratios": CFG["ratios"], "reverseRatio": CFG["reverse"], "finalDrive": CFG["final"], "shiftTime": .5}, "retarderNm": 0, "brakeTorque": CFG["brake"], "maxSpeedKmh": CFG["vmax"]},
    "wheels": {"useBuiltInWheels": False, "nodes": {k: "Wheel_" + k for k in ("FL", "FR", "RL", "RR")}}, "lights": {"headlights": ["Lamp_Head"], "brake": ["Lamp_Brake"], "reverse": ["Lamp_Reverse"], "indicatorLeft": ["Lamp_IndicatorL"], "indicatorRight": ["Lamp_IndicatorR"], "headlightBeams": [[-CFG["beam"], 1.05, 3.95], [CFG["beam"], 1.05, 3.95]]},
    "doors": [{"node": k, "openOffset": off(k), "openSeconds": 1.3} for k in DOORS]}
manifest = {"formatVersion": 1, "vehicleId": CFG["id"], "displayName": CFG["name"], "author": "Bharat Bus Simulator", "version": CFG["version"], "description": CFG["text"], "licence": "CC0 1.0", "model": "model.glb", "vehicleConfig": "vehicle.json", "preview": "preview.png"}
json.dump(vehicle, open(os.path.join(DST, "vehicle.json"), "w"), indent=2); json.dump(manifest, open(os.path.join(DST, "manifest.json"), "w"), indent=2, ensure_ascii=False); open(os.path.join(DST, "LICENSE.txt"), "w").write(f"{CFG['name']} - original model for Bharat Bus Simulator (Tools/Blender/{CFG['script']}).\nCC0 1.0 Universal: no rights reserved. https://creativecommons.org/publicdomain/zero/1.0/\n")
print("EXPORT DONE", os.path.getsize(glb) // 1024, "KB glb")      # preview.png and the zip: check_vehiclemod.py
