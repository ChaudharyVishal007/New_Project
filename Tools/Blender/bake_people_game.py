"""
Light game versions of the people from build_himachali_people.py: one picture and one material each, a 17-bone skeleton, 3 detail levels.

  blender -b -t 4 -P Tools/Blender/bake_people_game.py -- <src_dir> <out_dir> <Name> [picture size]
Reads <src_dir>/<Name>.blend; writes <out_dir>/<Name>.fbx (<Name>_LOD0..2 + skeleton + Front marker) and <Name>_color.png (+ color1, color2 for the far levels), <Name>_normal.png.
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector

A = sys.argv[sys.argv.index("--") + 1:]; SRC, OUT, NAME = A[:3]; SIZE = int(A[3]) if len(A) > 3 else 1024
os.makedirs(OUT, exist_ok=True); bpy.ops.wm.open_mainfile(filepath=os.path.join(SRC, NAME + ".blend"))
sc = bpy.context.scene; rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
BUDGET = dict(Human=2000, eyebrow=60, eyelashes=0, lowpoly=172, shoes=360, hair=700, Top=1300, Trousers=600, Vest=420, Collar=160, Topi=330, Dhatu=420, Dora=420, Dupatta=420, Jewels=150, Moustache=90, Beard=160, Glasses=170, Footwear=460, Hairband=60, Plait=420)
KEEP = ["pelvis", "spine_01", "spine_03", "neck_01", "head"] + [f"{b}_{s}" for b in ("upperarm", "lowerarm", "hand", "thigh", "calf", "foot") for s in "lr"]
def to_bone(n):
    if n in KEEP: return n
    s = n[-1]
    if n == "Root": return "pelvis"
    if n == "spine_02": return "spine_01"
    if n.startswith("clavicle"): return "spine_03"
    if n.startswith("ball"): return "foot_" + s
    if n.split("_")[0] in ("index", "middle", "ring", "pinky", "thumb"): return "hand_" + s
    return None
def kind(o):
    n = o.name.split(".")
    if n[0] != "Human" or len(n) == 1: return n[0]
    return next((k for k in ("eyebrow", "eyelashes", "shoes") if n[1].startswith(k)), "lowpoly" if n[1].startswith("low") else "hair")

dg = bpy.context.evaluated_depsgraph_get(); meshes = [o for o in bpy.data.objects if o.type == "MESH"]
top = bpy.data.objects["Top"]
def rigid(o, bone): o.vertex_groups.clear(); o.vertex_groups.new(name=bone).add(range(len(o.data.vertices)), 1.0, "REPLACE")
def relax():
    """Arms hang nearly straight and the fingers curl a little; the skin and sleeves follow, and this becomes the rest pose."""
    from mathutils import Matrix
    pb = rig.pose.bones; up = bpy.context.view_layer.update
    def turn(b, R): h = pb[b].head.copy(); pb[b].matrix = Matrix.Translation(h) @ R.to_4x4() @ Matrix.Translation(-h) @ pb[b].matrix; up()
    for s, sx in (("l", 1), ("r", -1)):
        d = (pb["hand_" + s].head - pb["lowerarm_" + s].head).normalized(); turn("lowerarm_" + s, d.rotation_difference(Vector((sx * 0.10, -0.16, -1)).normalized()).to_matrix())
        d = (pb["middle_01_" + s].head - pb["hand_" + s].head).normalized(); turn("hand_" + s, d.rotation_difference(Vector((sx * 0.02, -0.14, -1)).normalized()).to_matrix())
        for f in ("index", "middle", "ring", "pinky"):
            for j, deg in ((1, 12), (2, 20), (3, 14)):
                b = f"{f}_0{j}_{s}"; d = (pb[b].tail - pb[b].head).normalized(); ax = d.cross(Vector((-sx, 0, 0)))
                if ax.length > 0.1: turn(b, Matrix.Rotation(math.radians(deg), 3, ax.normalized()))
    D = {b.name: b.matrix @ b.bone.matrix_local.inverted() for b in pb}
    for o in meshes:
        nm = {g.index: D[g.name] for g in o.vertex_groups if g.name in D and g.name != "Root"}
        if not nm: continue
        for v in o.data.vertices:
            w = [(nm[g.group], g.weight) for g in v.groups if g.group in nm and g.weight > 0]; q = sum(x for _, x in w)
            if q > 0: v.co = sum(((m @ v.co) * (x / q) for m, x in w), Vector())
        o.data.update()
    bpy.context.view_layer.objects.active = rig; bpy.ops.object.mode_set(mode="POSE"); bpy.ops.pose.armature_apply(); bpy.ops.object.mode_set(mode="OBJECT"); up()
relax()
def iron_sleeves():
    """The simulated sleeves crumple and fold over themselves (dark patches once baked): smooth them out, just clear of the arm."""
    from mathutils.bvhtree import BVHTree
    human = bpy.data.objects["Human"]
    def armw(o):
        ix = {g.index for g in o.vertex_groups if g.name.split("_")[0] in ("upperarm", "lowerarm", "hand")}; return [sum(g.weight for g in v.groups if g.group in ix) for v in o.data.vertices]
    ha, ta = armw(human), armw(top); skin = BVHTree.FromPolygons([v.co[:] for v in human.data.vertices], [p.vertices[:] for p in human.data.polygons if sum(ha[i] for i in p.vertices) > 0.5 * len(p.vertices)])
    me = top.data; near = [[] for _ in me.vertices]; [(near[e.vertices[0]].append(e.vertices[1]), near[e.vertices[1]].append(e.vertices[0])) for e in me.edges]
    co = [v.co.copy() for v in me.vertices]; F = {}
    for i, w in enumerate(ta):                                     # 0 at the shoulder seam, 1 from a third of the way down the upper arm
        if w < 0.5: continue
        s = "l" if co[i].x > 0 else "r"; a, b = rig.data.bones["upperarm_" + s].head_local, rig.data.bones["lowerarm_" + s].head_local
        f = min(1.0, ((co[i] - a).dot(b - a) / (b - a).length_squared - 0.22) / 0.25) * min(1.0, (w - 0.5) / 0.4)
        if f > 0: F[i] = f
    for it in range(30):
        new = {}
        for i, f in F.items():
            k = 0.6 * f; c = co[i].lerp(sum((co[j] for j in near[i]), Vector()) / len(near[i]), k)
            if f > 0.5:
                q, n, _, d = skin.find_nearest(c); s = (c - q).dot(n)
                if s < 0.010 or d > 0.035: c = q + n * max(0.010, min(0.035, s))
            new[i] = c
        for i, c in new.items(): co[i] = c
    for v, c in zip(me.vertices, co): v.co = c
    me.update()
iron_sleeves()
high = {}
for o in meshes:                                                   # cloth in one layer: the inner shell showed through as grey patches once thinned
    if kind(o) in ("Top", "Vest", "Trousers", "Collar", "Dhatu"): [o.modifiers.remove(m) for m in list(o.modifiers) if m.type == "SOLIDIFY"]
bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get()
if "Dupatta" in bpy.data.objects:                                  # one layer is enough: the game draws both sides
    q = bpy.data.objects["Dupatta"]; [q.modifiers.remove(m) for m in list(q.modifiers)]; bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get()
for o in meshes:                                                   # freeze modifiers
    if o.modifiers: me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg); o.modifiers.clear(); o.data = me
    k = kind(o)
    if BUDGET.get(k, 1) == 0: bpy.data.objects.remove(o, do_unlink=True); continue
    if k in ("Topi", "Dhatu", "Jewels", "Moustache", "Beard", "Glasses", "Hairband"): rigid(o, "head")
    elif k == "Footwear":
        o.vertex_groups.clear(); fl, fr = o.vertex_groups.new(name="foot_l"), o.vertex_groups.new(name="foot_r")
        for v in o.data.vertices: (fl if v.co.x > 0 else fr).add([v.index], 1.0, "REPLACE")
    elif k == "Plait":
        o.vertex_groups.clear(); hd, sp = o.vertex_groups.new(name="head"), o.vertex_groups.new(name="spine_03"); nz = rig.data.bones["neck_01"].head_local.z
        for v in o.data.vertices: w = max(0, min(1, (v.co.z - nz + 0.03) / 0.10)); hd.add([v.index], w, "REPLACE"); sp.add([v.index], 1 - w, "REPLACE")
    elif k == "Collar": rigid(o, "spine_03")
    elif k == "Dora": rigid(o, "spine_01")
    elif k == "Dupatta":
        o.vertex_groups.clear(); m = o.modifiers.new("W", "DATA_TRANSFER"); m.object = top; m.use_vert_data = True; m.data_types_verts = {"VGROUP_WEIGHTS"}; m.vert_mapping = "POLYINTERP_NEAREST"
        bpy.context.view_layer.objects.active = o; bpy.ops.object.datalayout_transfer(modifier="W"); bpy.ops.object.modifier_apply(modifier="W")
    h = o.copy(); h.data = o.data.copy(); h.name = "HI_" + o.name; sc.collection.objects.link(h); high[o] = h
kind_of = lambda o: o.get("k") or kind(o)
full = list(high)
def tris(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)
def decimate(o, target):
    t = tris(o)
    if t <= target: return
    m = o.modifiers.new("D", "DECIMATE"); m.ratio = target / t
    if kind_of(o) == "Human":                                      # keep the triangles round the eyes, nose and mouth
        g = o.vertex_groups.get("Keep") or o.vertex_groups.new(name="Keep"); nz = rig.data.bones["neck_01"].head_local.z + 0.05; fy = min(v.co.y for v in o.data.vertices if v.co.z > nz)
        for v in o.data.vertices: g.add([v.index], 0.12 if v.co.z > nz and v.co.y < fy + 0.055 else 1.0, "REPLACE")
        m.vertex_group = "Keep"; m.vertex_group_factor = 1.0
    m.use_collapse_triangulate = True; bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="D")
def sel(objs):
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[-1]
neck = rig.data.bones["neck_01"].head_local.z
hip = rig.data.bones["thigh_l"].head_local.z + 0.02; hem = min(v.co.z for v in top.data.vertices)
if hem < hip - 0.15:                                               # trousers hidden by a long kameez, chola or dress are left out
    for o in full:
        if kind(o) == "Trousers": bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z > hem + 0.10], context="VERTS"); bm.to_mesh(o.data); bm.free()
for o in full:                                                      # trousers under the shirt are drawn in, so a raised thigh stays inside it
    if kind(o) == "Trousers":
        o.data.update(); N_ = [v.normal.copy() for v in o.data.vertices]
        for v, n_ in zip(o.data.vertices, N_): v.co -= n_ * 0.024 * max(0.0, min(1.0, (v.co.z - hem - 0.01) / 0.05))
def hide_covered():
    """Skin well under the clothes is left out: it can never come through a sleeve, and its triangles go to the face and hands."""
    from mathutils.bvhtree import BVHTree
    human = next(o for o in full if kind(o) == "Human"); cloth = [BVHTree.FromPolygons([v.co[:] for v in o.data.vertices], [p.vertices[:] for p in o.data.polygons]) for o in full if kind(o) in ("Top", "Trousers", "Vest", "Dhatu", "shoes")]
    open_ = {g.index for g in human.vertex_groups if g.name in ("head", "neck_01") or g.name.split("_")[0] in ("hand", "index", "middle", "ring", "pinky", "thumb")}
    bm = bmesh.new(); bm.from_mesh(human.data); bm.verts.ensure_lookup_table(); bm.normal_update(); V = human.data.vertices; hid = set()
    for v in bm.verts:
        if sum(g.weight for g in V[v.index].groups if g.group in open_) > 0.25: continue
        if any(b.ray_cast(v.co - v.normal * 0.012, v.normal, 0.11)[0] for b in cloth): hid.add(v)
    for _ in range(2): hid = {v for v in hid if all(e.other_vert(v) in hid for e in v.link_edges)}      # keep two rows inside every cuff, collar and hem
    n = len(bm.faces); bmesh.ops.delete(bm, geom=[f for f in bm.faces if all(v in hid for v in f.verts)], context="FACES"); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    print("covered skin left out:", n - len(bm.faces), "of", n); bm.to_mesh(human.data); bm.free()
hide_covered()
for o in full:
    if kind(o) == "Human":                                         # the inside of the mouth and nose is never seen: keep what a ray from outside reaches
        li = o.vertex_groups["lips"].index; L_ = [v.co for v in o.data.vertices if any(g.group == li and g.weight > 0.5 for g in v.groups)]; fy = min(c.y for c in L_); lo, hi = min(c.z for c in L_), max(c.z for c in L_)
        bm = bmesh.new(); bm.from_mesh(o.data); bmesh.ops.delete(bm, geom=[f for f in bm.faces if abs(f.calc_center_median().x) < 0.016 and fy + 0.026 < f.calc_center_median().y < fy + 0.085 and lo - 0.012 < f.calc_center_median().z < hi + 0.012], context="FACES"); bm.to_mesh(o.data); bm.free()
    names = {g.index: g.name for g in o.vertex_groups}; W = []     # merge to the 17 kept bones, 2 per vertex
    for v in o.data.vertices:
        w = {}
        for g in v.groups:
            b = to_bone(names[g.group])
            if b: w[b] = w.get(b, 0) + g.weight
        W.append(dict(sorted(w.items(), key=lambda x: -x[1])[:2]) or {"spine_01": 1})
    if kind(o) in ("Top", "Dupatta"):                              # below the hip the cloth follows the leg on its side, so no leg comes through
        for v, w in zip(o.data.vertices, W):
            if sum(x for b, x in w.items() if b[:8] in ("upperarm", "lowerarm") or b[:4] == "hand") > 0.3 or v.co.z > hip: continue
            d = min(1.0, (hip - v.co.z) / 0.16); q = max(0.0, min(1.0, v.co.x / 0.16 + 0.5)); q = q * q * (3 - 2 * q); w.clear(); w.update({"pelvis": 1 - d, "thigh_l": d * q, "thigh_r": d * (1 - q)})
    o.vertex_groups.clear(); vg = {b: o.vertex_groups.new(name=b) for b in KEEP}
    for i, w in enumerate(W):
        t = sum(w.values())
        for b, x in w.items(): vg[b].add([i], x / t, "REPLACE")
for h in high.values(): h.hide_render = True
sc.render.engine = "CYCLES"; sc.cycles.device = "CPU"; sc.render.bake.margin = 6
import numpy as np
mats = {m for o in full for m in o.data.materials if m}
def target(img):
    for m in mats:
        nt = m.node_tree; n = nt.nodes.get("BAKE") or nt.nodes.new("ShaderNodeTexImage"); n.name = "BAKE"; n.image = img; nt.nodes.active = n
def emit(which):
    for m in mats:
        nt = m.node_tree; b = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None); out = next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"); e = nt.nodes.get("EM") or nt.nodes.new("ShaderNodeEmission"); e.name = "EM"
        s = b.inputs["Base Color" if which == "c" else "Alpha"]; inp = e.inputs[0]
        for l in list(inp.links): nt.links.remove(l)
        if s.is_linked: nt.links.new(s.links[0].from_socket, inp)
        else: inp.default_value = s.default_value if which == "c" else (s.default_value,) * 3 + (1,)
        m["bs"] = b.name; nt.links.new(e.outputs[0], out.inputs["Surface"])
def restore():
    for m in mats: nt = m.node_tree; nt.links.new(nt.nodes[m["bs"]].outputs[0], next(n for n in nt.nodes if n.type == "OUTPUT_MATERIAL").inputs["Surface"])
def arr(i, S): a = np.empty(S * S * 4, np.float32); i.pixels.foreach_get(a); return a.reshape(-1, 4)
def image(n, S, c, data): i = bpy.data.images.new(n, S, S, alpha=True, is_data=data); i.generated_color = c; return i

def level(n, share, S, skip=()):
    """One detail level: thin every part, unwrap onto one sheet (face enlarged), bake colour with soft shadows (and folds for level 0)."""
    low = []
    for o in full:
        if kind(o) in skip: continue
        q = o.copy(); q.data = o.data.copy(); q.hide_render = False; sc.collection.objects.link(q); q["k"] = kind(o); decimate(q, max(12, int(BUDGET.get(kind(o), 400) * share ** (0.6 if kind(o) in ("hair", "Top", "Topi", "Vest", "shoes", "Footwear", "Dhatu") else 1)))); [q.vertex_groups.remove(g) for g in list(q.vertex_groups) if g.name == "Keep"]; q.data.uv_layers.new(name="Atlas"); q.data.uv_layers["Atlas"].active = True; low.append(q)
        src = [u for u in q.data.uv_layers if u.active_render]; q["hi"] = high[o].name
    for o in full: o.hide_render = True
    sel(low); bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.mesh.select_all(action="SELECT"); bpy.ops.uv.smart_project(angle_limit=math.radians(70 if n == 0 else 88), island_margin=0.002); bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.average_islands_scale(); bpy.ops.object.mode_set(mode="OBJECT")
    for o in low:
        uv = o.data.uv_layers["Atlas"].data
        for p in o.data.polygons:
            k = 2.6 if (o["k"] == "Human" and p.center.z > neck) or o["k"] in ("eyebrow", "lowpoly") else 1.6 if o["k"] == "Topi" else 0.6 if o["k"] == "shoes" else 1
            if k != 1:
                for li in p.loop_indices: uv[li].uv = uv[li].uv * k
    bpy.ops.object.mode_set(mode="EDIT"); bpy.ops.uv.select_all(action="SELECT"); bpy.ops.uv.pack_islands(margin=0.004 if n == 0 else 2.0 / S, rotate=True); sc.render.bake.margin = 6 if n == 0 else 2; bpy.ops.object.mode_set(mode="OBJECT")
    col, al, ao = image(f"color{n}", S, (0.3, 0.25, 0.2, 1), False), image(f"alpha{n}", S, (1, 1, 1, 1), True), image(f"ao{n}", S, (1, 1, 1, 1), True); nor = None
    sc.cycles.samples = 6; target(col); emit("c"); sel(low); bpy.ops.object.bake(type="EMIT"); target(al); emit("a"); bpy.ops.object.bake(type="EMIT"); restore(); sc.cycles.samples = 24; target(ao); bpy.ops.object.bake(type="AO")
    if n == 0:
        nor = image("normal", S // 2, (0.5, 0.5, 1, 1), True); sc.cycles.samples = 2; target(nor); first = True
        for o in low:                                              # folds and face detail from the full model, part by part
            for q in low: q.hide_render = q is not o
            h = bpy.data.objects[o["hi"]]; h.hide_render = False; sel([h, o]); bpy.ops.object.bake(type="NORMAL", use_selected_to_active=True, cage_extrusion=0.006, max_ray_distance=0.02, use_clear=first); first = False; h.hide_render = True
        N = arr(nor, S // 2); bad = N[:, 2] < 0.68; N[bad] = (0.5, 0.5, 1, 1); nor.pixels.foreach_set(N.ravel())      # rays that met an inside face
        nor.filepath_raw = os.path.join(OUT, f"{NAME}_normal.png"); nor.file_format = "PNG"; nor.save()
    for q in low: q.hide_render = False
    C, L, O = arr(col, S), arr(al, S), arr(ao, S); C[:, :3] *= (0.74 + 0.26 * O[:, :1]); C[:, 3] = np.clip(L[:, 0], 0, 1); col.pixels.foreach_set(C.ravel()); col.filepath_raw = os.path.join(OUT, f"{NAME}_color{n if n else ''}.png"); col.file_format = "PNG"; col.save()
    sel(low); bpy.ops.object.join(); o = bpy.context.view_layer.objects.active; o.name = f"{NAME}_LOD{n}"
    for u in [u.name for u in o.data.uv_layers if u.name != "Atlas"]: o.data.uv_layers.remove(o.data.uv_layers[u])
    M = bpy.data.materials.new(f"Person_LOD{n}"); o.data.materials.clear(); o.data.materials.append(M); M.use_nodes = True; nt = M.node_tree; b = nt.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = 0.8
    for p in o.data.polygons: p.material_index = 0; p.use_smooth = True
    t = nt.nodes.new("ShaderNodeTexImage"); t.image = col; nt.links.new(t.outputs[0], b.inputs["Base Color"]); nt.links.new(t.outputs[1], b.inputs["Alpha"])
    if nor: x = nt.nodes.new("ShaderNodeTexImage"); x.image = nor; nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(x.outputs[0], nm.inputs["Color"]); nt.links.new(nm.outputs[0], b.inputs["Normal"])
    o.hide_render = True; return o
lods = [level(0, 1.0, SIZE), level(1, 0.27, SIZE // 2, ("eyebrow",)), level(2, 0.075, SIZE // 4, ("eyebrow", "lowpoly", "Collar", "Jewels", "Glasses", "Moustache", "Hairband"))]; L0 = lods[0]
for o in full + list(high.values()): bpy.data.objects.remove(o, do_unlink=True)
# skeleton: only the kept bones
rig.hide_render = False; sel([rig]); bpy.ops.object.mode_set(mode="EDIT"); eb = rig.data.edit_bones
for b in KEEP:
    if b == "pelvis": eb[b].parent = None; continue
    q = eb[b].parent
    while q and q.name not in KEEP: q = q.parent
    eb[b].use_connect = False; eb[b].parent = q or eb["pelvis"]
for b in [b.name for b in eb if b.name not in KEEP]: eb.remove(eb[b])
bpy.ops.object.mode_set(mode="OBJECT"); rig.name = "Rig"
for o in lods: o.hide_render = False; o.parent = rig; m = o.modifiers.new("Armature", "ARMATURE"); m.object = rig
f = bpy.data.objects.new("Front", None); f.location = (0, -0.5, 1); sc.collection.objects.link(f); f.parent = rig
sel(lods + [f, rig]); bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + ".fbx"), use_selection=True, object_types={"EMPTY", "MESH", "ARMATURE"}, apply_scale_options="FBX_SCALE_ALL", axis_forward="-Z", axis_up="Y",
                         mesh_smooth_type="FACE", use_mesh_modifiers=False, add_leaf_bones=False, bake_anim=False, use_tspace=True)
print("GAME", NAME, [tris(o) for o in lods], "bones", len(rig.data.bones), "max weights", max(len([g for g in v.groups if g.weight > 0]) for v in L0.data.vertices))
# preview of the light versions: full, middle, far
for b_, d in (("thigh_l", 22), ("thigh_r", -22), ("calf_r", 25), ("upperarm_l", -18), ("upperarm_r", 18)):   # a walking step, to test the weights
    from mathutils import Matrix
    pb = rig.pose.bones[b_]; h = pb.head.copy(); pb.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(d), 4, "X") @ Matrix.Translation(-h) @ pb.matrix; bpy.context.view_layer.update()
sc.render.engine = "BLENDER_EEVEE"; c = sc.camera; H = max(v.co.z for v in L0.data.vertices)
def shot(p, tg, lens, name, rx, ry): c.location = p; c.data.lens = lens; c.rotation_euler = (Vector(tg) - Vector(p)).to_track_quat("-Z", "Y").to_euler(); sc.render.resolution_x = rx; sc.render.resolution_y = ry; sc.render.filepath = os.path.join(SRC, name + ".png"); bpy.ops.render.render(write_still=True)
for i, o in enumerate(lods):
    for q in lods: q.hide_render = q is not o
    shot((1.4, -3.4, 1.25), (0, 0, H * 0.5), 60, f"{NAME}_game{i}", 520, 800)
    if i == 0: shot((0.35, -1.5, H - 0.05), (0, 0, H - 0.14), 75, f"{NAME}_gameface", 640, 800)
