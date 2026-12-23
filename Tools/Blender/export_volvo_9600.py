"""Game export of the Volvo 9600 (exec'd by build_volvo_9600.py with --export <dir>; needs --interior --paint hrtc).
Writes HRTC_Volvo.fbx (body + LOD1/LOD2 + glass, lamps, door, cockpit, saloon, markers), HRTC_Wheel.fbx, HRTC_WheelRear.fbx and the baked
atlases. Object and marker names follow HRTCBusBuilder.cs. --fast skips the bakes (geometry check)."""
import numpy as np
DST = os.path.abspath(opt("--export")); os.makedirs(DST, exist_ok=True); FAST = "--fast" in A
for o in list(SC.objects):
    if o.type == "MESH" and o.modifiers:
        with bpy.context.temp_override(object=o, active_object=o, selected_objects=[o]): bpy.ops.object.convert(target="MESH")
def sel(obs):
    bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in obs]; bpy.context.view_layer.objects.active = obs[0]
def freeze(o):
    if o.data.users > 1: o.data = o.data.copy()
    flip = o.matrix_world.determinant() < 0; o.data.transform(o.matrix_world); o.matrix_world = Matrix()
    if flip: o.data.flip_normals()
def join(obs, name):
    obs = [o for o in obs if o and len(o.data.polygons)]
    if not obs: return None
    for o in obs:
        if not o.data.uv_layers: o.data.uv_layers.new(name="UVMap")
        o.data.uv_layers[0].name = "UVMap"
    sel(obs); 
    if len(obs) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = o.data.name = name; return o
def split(o, test, name):
    """Moves the faces for which test(centre, material name) is true into a new object."""
    names = [m.name for m in o.data.materials]; hit = [test(p.center, names[p.material_index]) for p in o.data.polygons]
    if not any(hit): return None
    c = o.copy(); c.data = o.data.copy(); SC.collection.objects.link(c); c.name = name
    for ob, keep in ((o, False), (c, True)):
        bm = bmesh.new(); bm.from_mesh(ob.data); bm.faces.ensure_lookup_table(); bmesh.ops.delete(bm, geom=[f for f, h in zip(bm.faces, hit) if h != keep], context="FACES"); bm.to_mesh(ob.data); bm.free()
    return c
tris = lambda o: sum(len(p.vertices) - 2 for p in o.data.polygons)

# ---------------------------------------------------------------- UV: flat projections for the body, unwraps for the rest
TEX = 2048; PX = 160.0        # sides at 160 px/m: 12.24 m = 1958 px
BOX = {"L": (8, 8, PX), "R": (8, 584, PX), "F": (8, 1160, PX), "B": (442, 1160, PX), "T": (880, 1160, 90.0)}       # pixel origin (x from left, y from bottom)
STRIP, LAMPS = (8 / 2048, 1738 / 2048, 2030 / 2048, 302 / 2048), (880 / 2048, 1420 / 2048, 300 / 2048, 300 / 2048)      # packed unwraps
def body_uv(o):
    """Outer skin only: everything else is unwrapped into STRIP, or it would be painted over the livery."""
    me = o.data; uv = (me.uv_layers[0] if me.uv_layers else me.uv_layers.new(name="UVMap")).data
    for p in me.polygons:
        n, c = p.normal, p.center
        if n.z > .72 and c.z > 3.0: k = "T"
        elif n.z > .3 and c.z > 3.3: k = "T"
        elif abs(n.y) > abs(n.x) * 1.35 and (c.y < -5.0 or c.y > 5.4): k = "F" if c.y < 0 else "B"
        else: k = "L" if c.x > 0 else "R"
        x0, y0, s = BOX[k]
        for li in p.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co
            u, w = {"L": (v.y + 6.12, v.z - .25), "R": (6.14 - v.y, v.z - .25), "F": (v.x + 1.33, v.z - .25), "B": (1.33 - v.x, v.z - .25), "T": (v.y + 6.12, v.x + 1.33)}[k]
            uv[li].uv = ((x0 + max(0, u) * s) / TEX, (y0 + max(0, w) * s) / TEX)
def smart(obs, margin=.003, rect_=None):
    sel(obs); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(60), island_margin=margin, area_weight=.3, scale_to_bounds=False); bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.pack_islands(margin=margin); bpy.ops.object.mode_set(mode="OBJECT")
    if rect_:
        done = set()
        for o in obs:
            if o.data in done: continue
            done.add(o.data)
            for l in o.data.uv_layers["UVMap"].data: l.uv = (rect_[0] + l.uv[0] * rect_[2], rect_[1] + l.uv[1] * rect_[3])

# ---------------------------------------------------------------- sort everything into parts
wheels = {"Tyre", "TyreInner", "Rim", "Hub", "nut"}; base = lambda o: o.name.split(".")[0]
allm = [o for o in SC.objects if o.type == "MESH"]
for o in [o for o in allm if (base(o) in wheels or base(o).startswith("Wiper")) and "grp" not in o]: bpy.data.objects.remove(o)      # the game builds moving wipers (BusWipers.cs)
allm = [o for o in SC.objects if o.type == "MESH"]; [freeze(o) for o in allm if base(o) != "SeatPair"]
ext = [o for o in allm if "grp" not in o]; lampob = {k: [] for k in ("Lamp_Head", "Lamp_Brake", "Lamp_Reverse", "Lamp_IndicatorL", "Lamp_IndicatorR")}
head = [o for o in ext if base(o) in ("DRL_In", "DRL_Low", "Bulb", "Bowl", "Fog")]; lampob["Lamp_Head"] += head; ext = [o for o in ext if o not in head]
door_yz = door_pts([(136, 523), (257, 523), (257, 216), (149, 216), (145, 250), (140, 300), (137, 350), (136, 420)]); doorp = []
for o in [o for o in ext if base(o) in ("Body_L", "Body_R")]:
    lampob["Lamp_Brake"].append(split(o, lambda c, m: m == "Red" and c.y > 5.5, "x")); lampob["Lamp_Reverse"].append(split(o, lambda c, m: m == "LampWhite" and c.y > 5.5, "x"))
    lampob["Lamp_IndicatorL" if base(o) == "Body_L" else "Lamp_IndicatorR"].append(split(o, lambda c, m: m == "Amber" and (c.y > 5.75 or c.y < -4.3), "x"))
    if base(o) == "Body_L": doorp.append(split(o, lambda c, m: c.x > .9 and inside(door_yz, (c.y, c.z)), "x"))
for o in [o for o in allm if base(o) == "InnerWall"]: doorp.append(split(o, lambda c, m: c.x > .9 and -5.565 < c.y < -4.775 and c.z < 2.80, "x"))
by = {}
for o in allm:
    if "grp" in o and base(o) not in ("SeatPair", "RackLED", "HeaderLamp"): by.setdefault(o["grp"], []).append(o)
lights_ = [o for o in allm if base(o) in ("RackLED", "HeaderLamp")]; seats_ = [o for o in allm if base(o) == "SeatPair"]
skin = [o for o in ext if base(o) in ("Body_L", "Body_R", "Roof", "ACPod")]; misc = [o for o in ext if o not in skin] + doorp[1:]; rear_l = [o for k, v in lampob.items() if k != "Lamp_Head" for o in v if o]
[body_uv(o) for o in skin + doorp[:1] + rear_l]; [o.data.uv_layers.new(name="UVMap") for o in misc + head if o and not o.data.uv_layers]; smart([o for o in misc if o], .002, STRIP); smart(head, .01, LAMPS)
lampj = {k: join(v, k) for k, v in lampob.items()}; door = join(doorp, "DoorLeaf"); body = join(ext, "HRTC_Volvo_Mesh"); cockpit = join(by.pop("cockpit"), "Interior_Cockpit"); shell = join(by.pop("cabin"), "Interior_Cabin")
decals = join(by.pop("decal"), "Interior_Decals"); parts = {k: join(v, k) for k, v in by.items()}; lights_ = join(lights_, "CabinLights")
print("PARTS", {o.name: tris(o) for o in [body, door, cockpit, shell, decals, lights_, *lampj.values(), *parts.values()] if o})

seat = seats_[2]; keep = {id(s.data) for s in seats_}
for s in seats_:
    if not s.data.uv_layers: s.data.uv_layers.new(name="UVMap")

def bakeable(m, mode):
    nt = m.node_tree; b = nt.nodes["Principled BSDF"]; s = b.inputs[{"base": "Base Color", "rough": "Roughness", "metal": "Metallic"}[mode]]; e = nt.nodes.get("BakeEmit") or nt.nodes.new("ShaderNodeEmission"); e.name = "BakeEmit"; out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL")
    [nt.links.remove(l) for l in list(e.inputs[0].links)]
    if s.links: nt.links.new(s.links[0].from_socket, e.inputs[0])
    else: v = s.default_value; e.inputs[0].default_value = tuple(v) if hasattr(v, "__len__") else (v, v, v, 1)
    nt.links.new(e.outputs[0], out.inputs[0])
def unbake(m): nt = m.node_tree; nt.links.new(nt.nodes["Principled BSDF"].outputs[0], next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL").inputs[0])
def grow(a, n=8):
    """Spreads colour into EMPTY pixels only. Blender's own margin is applied object by object, so the door painted over the body beside it."""
    full = a[..., 3] > .5
    for _ in range(n):
        acc, cnt = np.zeros_like(a), np.zeros(full.shape, np.float32)
        for ax, d in ((0, 1), (0, -1), (1, 1), (1, -1)): f = np.roll(full, d, ax); acc += np.roll(a, d, ax) * f[..., None]; cnt += f
        new = ~full & (cnt > 0); a[new] = acc[new] / cnt[new][:, None]; full |= new
    return a
def bake(obs, prefix, size, ao_dist, samples=32, ao_floor=.3):
    SC.render.engine = "CYCLES"; SC.cycles.device = "CPU"; SC.world = SC.world or bpy.data.worlds.new("BW"); SC.world.light_settings.distance = ao_dist; mats_ = {sl.material for o in obs for sl in o.material_slots if sl.material}; arr = {}
    for mode in ("base", "rough", "metal", "ao"):
        im = bpy.data.images.new(prefix + mode, size, size, float_buffer=True); im.colorspace_settings.name = "Non-Color"
        for m in mats_:
            t = m.node_tree.nodes.get("BakeT") or m.node_tree.nodes.new("ShaderNodeTexImage"); t.name = "BakeT"; t.image = im; m.node_tree.nodes.active = t; (unbake if mode == "ao" else lambda q: bakeable(q, mode))(m)
        sel(obs); SC.cycles.samples = samples if mode == "ao" else 1; bpy.ops.object.bake(type="AO" if mode == "ao" else "EMIT", margin=0, use_clear=True); arr[mode] = grow(np.array(im.pixels[:], dtype=np.float32).reshape(size, size, 4))
    ao = np.clip(arr["ao"][..., :1], 0, 1) ** .6 * (1 - ao_floor) + ao_floor; lin = np.clip(arr["base"][..., :3] * ao, 0, 1); rgb = np.where(lin <= .0031308, lin * 12.92, 1.055 * np.power(np.maximum(lin, 1e-6), 1 / 2.4) - .055)
    one = np.ones((size, size, 1), np.float32); mask = np.concatenate([arr["metal"][..., :1], ao, 0 * one, 1 - arr["rough"][..., :1]], 2)
    for nm, d in ((prefix + "_Albedo", np.concatenate([rgb, one], 2)), (prefix + "_Mask", mask)):
        im = bpy.data.images.new(nm, size, size, alpha=True); im.colorspace_settings.name = "Non-Color"; im.alpha_mode = "CHANNEL_PACKED"; im.pixels[:] = d.astype(np.float32).ravel(); im.filepath_raw = os.path.join(DST, nm + ".png"); im.file_format = "PNG"; im.save()
    print("BAKED", prefix, flush=True)
opaque = [body, door] + [o for o in lampj.values() if o]; only = opt("--only", "body,cockpit,cabin,wheel").split(",")
ck = [cockpit] + [o for k, o in parts.items() if not k.startswith("Tell_") and k != "DialPrint"]
# the knob pattern keeps its artwork: split it from the lever so it stays on the decal sheet
kp = split(parts["GearLever"], lambda c, m: m == "Decal", "KnobPattern_"); ck = [o for o in ck if o]
smart(ck, .002); [setattr(l, 'uv', (.999, .001)) for l in lights_.data.uv_layers['UVMap'].data]; smart([shell], .002, (0, 0, 1, .62)); sd = {}
for s in seats_: sd.setdefault(s.data.name, s)
smart(list(sd.values()), .003, (0, .63, 1, .37))
if not FAST:
    if "body" in only: bake(opaque, "HRTC_Body", TEX, .6)
    if "cockpit" in only: bake(ck, "HRTC_Cockpit", 2048, .25, 48, .35)
    if "cabin" in only: bake([shell] + list(sd.values()), "HRTC_Cabin", 2048, .35, 48, .35)

# ---------------------------------------------------------------- final materials, joins, LODs
FM = {n: bpy.data.materials.new("F_" + n) for n in ("Body", "Lamp", "Glass", "Windscreen", "Cockpit", "Cabin", "Tell", "Wheel", "Decal")}
def remap(o, rule):
    me = o.data; names = [m.name for m in me.materials]; idx = [p.material_index for p in me.polygons]; tg = [rule(n) for n in names]; uq = list(dict.fromkeys(tg)); me.materials.clear(); [me.materials.append(FM[t]) for t in uq]
    for p, i in zip(me.polygons, idx): p.material_index = uq.index(tg[i])
er = lambda n: {"GlassBlack": "Glass", "Screen": "Windscreen", "Lens": "Windscreen"}.get(n, "Body")
remap(body, er); remap(door, er); [remap(o, lambda n: "Lamp") for o in lampj.values() if o]; remap(cockpit, lambda n: "Decal" if n == "Decal" else "Cockpit"); remap(lights_, lambda n: "Tell"); remap(decals, lambda n: "Decal"); remap(kp, lambda n: "Decal")
for k, o in parts.items(): remap(o, lambda n, k=k: "Decal" if k == "DialPrint" or k.startswith("Tell_") else "Tell" if k.endswith("Needle") else "Cockpit")
for s in seats_:
    if s.data.materials[0].name != "F_Cabin": remap(s, lambda n: "Cabin")
remap(shell, lambda n: "Cabin"); [freeze(s) for s in seats_]; cabin = join([shell] + seats_, "Interior_Cabin"); parts["GearLever"] = join([parts["GearLever"], kp], "GearLever")
def lod(r, name, small=0.0):
    """small: loose pieces whose bounding-box diagonal is below this are left out; seams are welded first so the shell cannot tear."""
    o = body.copy(); o.data = body.data.copy(); SC.collection.objects.link(o); o.name = o.data.name = name
    b = bmesh.new(); b.from_mesh(o.data); bmesh.ops.remove_doubles(b, verts=b.verts, dist=.0015); seen = set(); drop = []
    for v0 in b.verts:
        if v0 in seen: continue
        isl, st = [], [v0]; seen.add(v0)
        while st:
            v = st.pop(); isl.append(v)
            for e in v.link_edges:
                w = e.other_vert(v)
                if w not in seen: seen.add(w); st.append(w)
        d = [max(v.co[k] for v in isl) - min(v.co[k] for v in isl) for k in range(3)]
        if sum(x * x for x in d) ** .5 < small: drop += isl
    bmesh.ops.delete(b, geom=drop, context="VERTS"); b.to_mesh(o.data); b.free(); m = o.modifiers.new("d", "DECIMATE"); m.ratio = r; m.use_collapse_triangulate = True; sel([o]); bpy.ops.object.modifier_apply(modifier="d"); return o
lod1, lod2 = lod(.30, "HRTC_Volvo_LOD1"), lod(.17, "HRTC_Volvo_LOD2", .30)
root = bpy.data.objects.new("HRTC_Volvo", None); SC.collection.objects.link(root)
def pivot(o, c): o.data.transform(Matrix.Translation(-Vector(c))); o.location = c
bb_ = [sum((v.co for v in door.data.vertices), Vector()) / len(door.data.vertices)]; pivot(door, bb_[0]); pivot(parts["SteeringWheel"], WC); pivot(parts["GearLever"], MARK["GearLeverPivot"])
for k in ("RpmNeedle", "SpeedNeedle", "OilNeedle", "TempNeedle", "FuelNeedle", "AirNeedle"): pivot(parts[k], MARK[k.replace("Needle", "Axis")] - ncl * .05)
for k in ("Pedal_Accel", "Pedal_Brake", "Pedal_Clutch"): pivot(parts[k], MARK[k + "Axis"] - Vector((.1, 0, 0)))
for n in ("Origin",): 
    e = bpy.data.objects.get(n); e and bpy.data.objects.remove(e)
MK = dict(MARK); MK.update(Origin=(0, 0, 0), FrontMarker=(0, -6, 0), UpMarker=(0, 0, 3), DoorMarker=(1.3, 0, 0), DoorOpenOffset=(.09, .92, 0), Headlamp_L=(1.0, -5.95, .86), Headlamp_R=(-1.0, -5.95, .86), MirrorGlass_L=(1.505, -6.282, 2.41), MirrorGlass_R=(-1.505, -6.282, 2.41),
                             WheelFL=(TRACK_F / 2, AXF, WR), WheelFR=(-TRACK_F / 2, AXF, WR), WheelRL=(TRACK_R / 2 + .1675, AXR, WR), WheelRR=(-TRACK_R / 2 - .1675, AXR, WR))
for k in MARK: e = bpy.data.objects.get(k); e and bpy.data.objects.remove(e)
mk = []
for k, v in MK.items(): e = bpy.data.objects.new(k, None); e.location = v; SC.collection.objects.link(e); e.parent = root; mk.append(e)
game = [o for o in [body, lod1, lod2, door, cockpit, cabin, decals, lights_, *lampj.values(), *parts.values()] if o]
for o in game: o.parent = root; "grp" in o and o.pop("grp")
def export(path, obs):
    for n, m in FM.items():
        old = bpy.data.materials.get(n)
        if old and old != m: old.name = "src_" + n
        m.name = n
    sel(obs); bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"EMPTY", "MESH"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_mesh_modifiers=False, add_leaf_bones=False, bake_anim=False, path_mode="STRIP")
export(os.path.join(DST, "HRTC_Volvo.fbx"), [root] + mk + game); print("GAME", {o.name: tris(o) for o in game})
for name, rear in (("HRTC_Wheel", False), ("HRTC_WheelRear", True)):
    before = set(SC.objects); wheel(0, 0, 1, rear); bpy.context.view_layer.update(); new_ = [o for o in SC.objects if o not in before]; [freeze(o) for o in new_]; w = join(new_, name + "_Mesh"); w.data.transform(Matrix.Translation((0, 0, -WR))); r = bpy.data.objects.new(name, None); SC.collection.objects.link(r); w.parent = r; ks = []
    for k, v in (("WOrigin", (0, 0, 0)), ("Outer", (.2, 0, 0)), ("Top", (0, 0, .5))): e = bpy.data.objects.new(k, None); e.location = v; SC.collection.objects.link(e); e.parent = r; ks.append(e)
    FM[name] = (w, r, ks)
ws = [FM.pop("HRTC_Wheel"), FM.pop("HRTC_WheelRear")]; smart([w[0] for w in ws], .004)
if not FAST and "wheel" in only: bake([w[0] for w in ws], "HRTC_Wheel", 1024, .3)
for (w, r, ks), f in zip(ws, ("HRTC_Wheel", "HRTC_WheelRear")):
    remap(w, lambda n: "Wheel"); [setattr(k, "name", k.name.split(".")[0] + "_tmp") for k in ks]
for (w, r, ks), f in zip(ws, ("HRTC_Wheel", "HRTC_WheelRear")):
    for k, n in zip(ks, ("WOrigin", "Outer", "Top")): k.name = n
    export(os.path.join(DST, f + ".fbx"), [r, w] + ks); print("WHEEL", f, tris(w)); [setattr(k, "name", k.name + "_done") for k in ks]
print("GLASS centre line", [(z, round(yfront(0, z), 3)) for z in (1.45, 1.5, 2.0, 2.5, 3.0, 3.26)], "at x 1.1", round(yfront(1.1, 2.0), 3)); print("EXPORT DONE")
