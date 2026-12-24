"""
Himachali people for Bharat Bus Simulator: MakeHuman (CC0) bodies and faces, our own clothes draped with cloth physics.

Needs the separate Blender profile that holds the MPFB add-on and the CC0 "makehuman system assets" pack:
  BLENDER_USER_RESOURCES=~/BlenderPeopleTools/profile blender -b -t 4 -P Tools/Blender/build_himachali_people.py -- <out_dir> <Name> [<Name> …]   (names: see specs())
MPFB (GPLv3) is a tool only: nothing of its code goes into the game. Only assets marked CC0 are used.
Writes <out>/<Name>.blend and preview pictures. Blender frame: the person faces -Y, ground at z = 0, metres.
"""
import bpy, bmesh, math, os, sys, random
from mathutils import Vector, Matrix, noise
from mathutils.bvhtree import BVHTree
from bl_ext.blender_org.mpfb.services.humanservice import HumanService as H
from bl_ext.blender_org.mpfb.services.targetservice import TargetService as TS

ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = ARGS[0]; WHO = ARGS[1:]
os.makedirs(OUT, exist_ok=True)
DATA = os.path.expanduser("~/BlenderPeopleTools/profile/extensions/.user/blender_org/mpfb/data")
# Every face is designed by hand: head shape, then nose, eyes, mouth, jaw. "*" means both sides. asian: share of East-Himalayan features.
FACES = {
    "Man":         (0.08, {"head-square": 0.7, "nose-hump-incr": 0.55, "nose-scale-vert-incr": 0.35, "chin-width-incr": 0.6, "chin-cleft-incr": 0.5, "*-cheek-bones-incr": 0.3, "mouth-scale-horiz-incr": 0.3, "*-eye-scale-incr": 0.02}),
    "Woman":       (0.05, {"head-oval": 0.9, "nose-scale-horiz-decr": 0.5, "nose-hump-decr": 0.3, "*-eye-scale-incr": 0.14, "*-eye-corner2-up": 0.3, "mouth-upperlip-volume-incr": 0.5, "mouth-lowerlip-volume-incr": 0.6, "chin-width-decr": 0.65, "head-fat-decr": 0.4, "*-cheek-bones-incr": 0.35}),
    "GaddiElder":  (0.15, {"head-rectangular": 0.8, "head-fat-decr": 0.7, "nose-hump-incr": 0.6, "nose-point-down": 0.5, "nose-scale-vert-incr": 0.5, "*-cheek-bones-incr": 0.9, "*-cheek-volume-decr": 0.4, "chin-height-incr": 0.5, "*-ear-scale-incr": 0.5}),
    "GaddiWoman":  (0.60, {"head-diamond": 0.8, "*-cheek-bones-incr": 0.8, "*-eye-corner2-up": 0.6, "*-eye-scale-incr": 0.08, "nose-scale-vert-decr": 0.4, "nose-width2-incr": 0.2, "mouth-scale-horiz-incr": 0.35, "mouth-lowerlip-volume-incr": 0.4, "chin-width-decr": 0.4}),
    "OldWoman":    (0.40, {"head-round": 0.9, "head-fat-incr": 0.45, "*-cheek-volume-incr": 0.7, "nose-scale-horiz-incr": 0.3, "nose-point-up": 0.3, "*-eye-scale-incr": 0.04, "chin-height-decr": 0.3, "mouth-scale-horiz-incr": 0.3, "mouth-angles-up": 0.65}),
    "OldMan":      (0.0,  {"head-square": 0.5, "head-fat-incr": 0.5, "*-cheek-volume-incr": 0.4, "nose-scale-horiz-incr": 0.6, "nose-point-width-incr": 0.5, "nose-hump-decr": 0.4, "chin-width-incr": 0.4, "neck-double-incr": 0.4, "*-ear-lobe-incr": 0.8}),
    "YoungMan":    (0.0,  {"head-rectangular": 0.5, "nose-scale-horiz-decr": 0.35, "nose-hump-incr": 0.15, "chin-prominent-incr": 0.4, "chin-width-incr": 0.25, "*-cheek-volume-decr": 0.25, "*-cheek-bones-incr": 0.5, "*-eye-scale-incr": 0.07, "chin-bones-incr": 0.4}),
    "YoungMan2":   (0.65, {"head-oval": 0.8, "nose-scale-vert-decr": 0.3, "nose-width2-incr": 0.15, "*-cheek-bones-incr": 0.6, "*-eye-corner2-up": 0.4, "chin-width-decr": 0.35, "mouth-scale-horiz-decr": 0.15, "mouth-lowerlip-volume-incr": 0.35, "head-fat-decr": 0.3}),
    "YoungWoman":  (0.0,  {"head-invertedtriangular": 0.6, "*-eye-scale-incr": 0.17, "nose-scale-horiz-decr": 0.35, "nose-point-up": 0.25, "nose-hump-decr": 0.5, "mouth-cupidsbow-incr": 0.5, "mouth-upperlip-volume-incr": 0.35, "mouth-lowerlip-volume-incr": 0.5, "chin-width-decr": 0.7, "chin-height-decr": 0.2, "head-fat-decr": 0.3}),
    "YoungWoman2": (0.25, {"head-round": 0.6, "*-cheek-volume-incr": 0.3, "*-eye-scale-incr": 0.12, "*-eye-corner2-down": 0.15, "nose-scale-vert-decr": 0.45, "nose-width2-incr": 0.1, "mouth-scale-horiz-incr": 0.3, "mouth-dimples-in": 0.4, "mouth-lowerlip-volume-incr": 0.7, "mouth-upperlip-volume-incr": 0.55, "chin-cleft-incr": 0.2}),
    "Boy":         (0.10, {"head-round": 0.5, "*-cheek-volume-incr": 0.5, "*-ear-scale-incr": 0.4, "*-ear-wing-incr": 0.6, "*-eye-scale-incr": 0.07, "nose-point-up": 0.3}),
    "Girl":        (0.35, {"head-oval": 0.4, "*-eye-scale-incr": 0.11, "*-cheek-volume-incr": 0.35, "nose-scale-horiz-decr": 0.3, "mouth-angles-up": 0.3, "chin-width-decr": 0.3}),
}
def features(name):
    asian, look = FACES[name]; t = {}
    for n, w in look.items():
        for q in ([n.replace("*", c) for c in "lr"] if "*" in n else [n]): t[q] = w
    t.update({"mouth-angles-up": look.get("mouth-angles-up", 0.15), "eyebrows-trans-up": 0.1, "forehead-scale-vert-decr": 0.7})
    return t, dict(asian=asian, caucasian=1 - asian, african=0.0)

# ------------------------------------------------------------------ materials
def shader(name, color, rough=0.85, color2=None, pattern=None, scale=40.0, bump=0.25):
    m = bpy.data.materials.new(name); m.use_fake_user = True; m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]
    b.inputs["Roughness"].default_value = rough; b.inputs["Base Color"].default_value = (*color, 1)
    tc = nt.nodes.new("ShaderNodeTexCoord")
    if color2:
        mix = nt.nodes.new("ShaderNodeMix"); mix.data_type = "RGBA"; mix.inputs[6].default_value = (*color, 1); mix.inputs[7].default_value = (*color2, 1)
        if pattern == "buti":                                     # small printed motifs, as on everyday kameez cloth
            v = nt.nodes.new("ShaderNodeTexVoronoi"); v.inputs["Scale"].default_value = scale; v.inputs["Randomness"].default_value = 0.15
            r = nt.nodes.new("ShaderNodeMapRange"); r.inputs[1].default_value = 0.20; r.inputs[2].default_value = 0.26; r.inputs[3].default_value = 1; r.inputs[4].default_value = 0
            nt.links.new(tc.outputs["Object"], v.inputs["Vector"]); nt.links.new(v.outputs["Distance"], r.inputs[0]); nt.links.new(r.outputs[0], mix.inputs[0])
        else:
            n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = 6
            nt.links.new(tc.outputs["Object"], n.inputs["Vector"]); nt.links.new(n.outputs[0], mix.inputs[0])
        nt.links.new(mix.outputs[2], b.inputs["Base Color"])
    if bump:
        n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = 350; bp = nt.nodes.new("ShaderNodeBump")
        bp.inputs["Strength"].default_value = bump; bp.inputs["Distance"].default_value = 0.002
        nt.links.new(tc.outputs["Object"], n.inputs["Vector"]); nt.links.new(n.outputs[0], bp.inputs["Height"]); nt.links.new(bp.outputs[0], b.inputs["Normal"])
    return m

def picture(name, w, h, fn, rough=0.8):
    """Material from a picture painted here (fn gets arrays u, v in 0..1 and returns r, g, b), tiled on the cloth UVs."""
    import numpy as np
    v, u = np.mgrid[0:h, 0:w]; u = (u + 0.5) / w; v = (v + 0.5) / h; px = np.ones((h, w, 4), np.float32); px[..., :3] = fn(np, u, v)
    img = bpy.data.images.new(name, w, h); img.pixels.foreach_set(px.ravel()); img.pack(); img.use_fake_user = True
    m = shader(name, (1, 1, 1), rough, None, None, 40, 0.25); nt = m.node_tree; t = nt.nodes.new("ShaderNodeTexImage"); t.image = img
    uvn = nt.nodes.new("ShaderNodeUVMap"); uvn.uv_map = "Cloth"; nt.links.new(uvn.outputs[0], t.inputs[0]); nt.links.new(t.outputs[0], nt.nodes["Principled BSDF"].inputs["Base Color"])
    return m

def srgb(h): return [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
def buti(ground, a, b):
    """Small flower motifs in half-drop repeat (one tile = 2 motifs)."""
    def f(np, u, v):
        out = np.ones(u.shape + (3,)) * srgb(ground)
        for cx, cy in ((0.25, 0.25), (0.75, 0.75)):
            x, y = u - cx, v - cy; r = np.hypot(x, y); th = np.arctan2(y, x); petals = r < 0.105 * (0.62 + 0.38 * np.abs(np.cos(2.5 * th))); stem = (np.abs(x + 0.25 * (y + 0.17) ** 2) < 0.010) & (y < -0.06) & (y > -0.21)
            leaf = (((x - 0.05) / 0.05) ** 2 + ((y + 0.15) / 0.022) ** 2 < 1) | (((x + 0.05) / 0.05) ** 2 + ((y + 0.12) / 0.022) ** 2 < 1)
            out[petals | stem] = srgb(a); out[leaf] = srgb(b); out[r < 0.028] = srgb(ground)
        return out
    return f
def patti(velvet, strip, d1, d2, rows=1):
    """Woven strip of the topi flap: velvet ground, rows of diamonds between narrow lines."""
    def f(np, u, v):
        out = np.ones(u.shape + (3,)) * srgb(velvet); q = (u * rows) % 1.0; lo, hi = (0.24, 0.78) if rows == 1 else (0.36, 0.72)
        band = (v > lo) & (v < hi); out[band] = srgb(strip); d = np.abs(q - 0.5) * 2 + np.abs(v - (lo + hi) / 2) / ((hi - lo) / 2.1)
        for k, c in ((1.0, d1), (0.66, "1b1b1b"), (0.40, "f4ead2"), (0.18, d2)): out[band & (d < k)] = srgb(c)
        for a, b, c in ((lo - 0.04, lo, "f4ead2"), (hi, hi + 0.04, "f4ead2"), (hi + 0.04, hi + 0.08, "1b1b1b"), (lo - 0.08, lo - 0.04, "1b1b1b")): out[(v > a) & (v <= b)] = srgb(c)
        return out
    return f

def cloth_uv(o, tile, rig):
    """UVs in metres / tile, wrapped round the trunk or the arm, so prints keep their real size."""
    me = o.data; uv = me.uv_layers.get("Cloth") or me.uv_layers.new(name="Cloth"); names = {g.index: g.name for g in o.vertex_groups}; arm = []
    for v in me.vertices: arm.append(sum(g.weight for g in v.groups if names[g.group][:8] in ("upperarm", "lowerarm") or names[g.group][:4] == "hand"))
    for p in me.polygons:
        isarm = sum(arm[i] for i in p.vertices) / len(p.vertices) > 0.55; base = None
        for li in p.loop_indices:
            c = me.vertices[me.loops[li].vertex_index].co
            if isarm:
                s = "l" if p.center.x > 0 else "r"; sh, el, wr = (rig.data.bones[k + s].head_local for k in ("upperarm_", "lowerarm_", "hand_")); up = p.center.z > el.z; a, e = (sh, el) if up else (el, wr); t0 = 0 if up else (el - sh).length; ax = (e - a).normalized(); t = (c - a).dot(ax); d = c - a - ax * t; ang = math.atan2(d.y, d.x); w, y = ang * 0.055, t + t0
            else: ang = math.atan2(c.y, c.x); w, y = ang * 0.15, c.z
            r = 0.055 if isarm else 0.15
            if base is None: base = w
            elif w - base > math.pi * r: w -= 2 * math.pi * r
            elif base - w > math.pi * r: w += 2 * math.pi * r
            uv.data[li].uv = (w / tile, y / tile)

def even_edges(o, times=12):
    """Straighten the cut edges of a garment."""
    bm = bmesh.new(); bm.from_mesh(o.data)
    for _ in range(times):
        new = {}
        for v in bm.verts:
            if v.is_boundary:
                nb = [e.other_vert(v).co for e in v.link_edges if e.is_boundary]
                if len(nb) == 2: new[v] = v.co * 0.5 + (nb[0] + nb[1]) * 0.25
        for v, c in new.items(): v.co = c
    bm.to_mesh(o.data); bm.free()

def tint(obj, rgb, grey=False):
    """Multiply every picture-driven base colour of the object's materials (skin tone, hair colour)."""
    for m in obj.data.materials:
        nt = m.node_tree
        for b in [n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"]:
            s = b.inputs["Base Color"]
            if not s.is_linked: s.default_value = (*rgb, 1); continue
            src = s.links[0].from_socket; mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.blend_type = "MULTIPLY"
            if grey: hs = nt.nodes.new("ShaderNodeHueSaturation"); hs.inputs["Saturation"].default_value = 0.1; nt.links.new(src, hs.inputs["Color"]); src = hs.outputs[0]
            mx.inputs[0].default_value = 1; mx.inputs[7].default_value = (*rgb, 1); nt.links.new(src, mx.inputs[6]); nt.links.new(mx.outputs[2], s)
            b.inputs["Roughness"].default_value = 0.6

def brown_eyes(eyes):
    """Our own warm dark-brown iris (the library's "brown" is blood red), lid shadow on the white and one small light reflection."""
    import numpy as np
    for m in eyes.data.materials:
        nt = m.node_tree; t = next(n for n in nt.nodes if n.type == "TEX_IMAGE" and n.image); src = bpy.data.images.load(f"{DATA}/eyes/materials/brown_eye.png"); w, h = src.size; a = np.empty(w * h * 4, np.float32); src.pixels.foreach_get(a); a = a.reshape(h, w, 4)
        yy, xx = np.mgrid[0:h, 0:w]; yy = (yy + 0.5) / h; xx = (xx + 0.5) / w
        for cx, cy in ((0.2925, 0.29), (0.705, 0.703)):             # the two eyeballs on the sheet (v up)
            d = np.hypot(xx - cx, yy - cy); R0 = 0.118; iris = np.clip((R0 - d) / 0.008, 0, 1)[..., None]; lum = a[..., :3].max(-1, keepdims=True); up = np.clip((yy - cy) / 0.16 + 0.1, 0, 1)[..., None]; near = (d < 0.29)[..., None]
            fibre = 0.55 + 1.5 * lum + 0.35 * np.clip(d / R0, 0, 1)[..., None] * (yy < cy)[..., None]; col = np.array([0.30, 0.155, 0.07]) * fibre; col = np.where((d < 0.042)[..., None], 0.012, col); col = np.where((d > 0.106)[..., None], col * 0.45, col)
            grey = a[..., :3].mean(-1, keepdims=True); white = (a[..., :3] * 0.35 + grey * 0.65) * np.array([0.93, 0.89, 0.85]) * (1 - 0.45 * up)
            out = white * (1 - iris) + col * (1 - 0.35 * up) * iris; gl = np.exp(-(((xx - cx - 0.035) / 0.014) ** 2 + ((yy - cy - 0.040) / 0.014) ** 2))[..., None]; a[..., :3] = np.where(near, np.clip(out + gl * 0.9, 0, 1), a[..., :3])
        img = bpy.data.images.new("OwnBrownEye", w, h); img.pixels.foreach_set(a.ravel()); img.pack(); t.image = img
        for n in nt.nodes:
            if n.type == "BSDF_PRINCIPLED": n.inputs["Roughness"].default_value = 0.25

def blush(b, parts, woman):
    """Soft colour on cheeks, nose tip and lips, so the skin looks alive."""
    me = b.data; at = me.attributes.new("Blush", "FLOAT", "POINT"); names = {g.index: g.name for g in b.vertex_groups}; lips = [v.index for v in me.vertices if any(names[g.group] == "lips" and g.weight > 0.5 for g in v.groups)]; ls = set(lips)
    E = [v.co for v in parts["Eyes"].data.vertices]; ex = max(c.x for c in E) * 0.80; ez = sum(c.z for c in E) / len(E); lz = sum(me.vertices[i].co.z for i in lips) / len(lips); cz = ez + (lz - ez) * 0.52; fy = min(c.y for c in E); s = (ez - lz)
    for v in me.vertices:
        c = v.co; k = math.exp(-((abs(c.x) - ex) / (s * 0.42)) ** 2 - ((c.z - cz) / (s * 0.32)) ** 2) * (1 if c.y < fy + 0.05 else 0)
        at.data[v.index].value = (0.50 if woman else 0.05) if v.index in ls else k * (0.42 if woman else 0.25)
    for m in me.materials:
        nt = m.node_tree
        for bs in [n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"]:
            sk = bs.inputs["Base Color"]; src = sk.links[0].from_socket; A_ = nt.nodes.new("ShaderNodeAttribute"); A_.attribute_name = "Blush"; mx = nt.nodes.new("ShaderNodeMix"); mx.data_type = "RGBA"; mx.blend_type = "MULTIPLY"; mx.inputs[7].default_value = (1.0, 0.52, 0.47, 1)
            nt.links.new(A_.outputs["Fac"], mx.inputs[0]); nt.links.new(src, mx.inputs[6]); nt.links.new(mx.outputs[2], sk)

# ------------------------------------------------------------------ body
def body(spec):
    d = TS.get_default_macro_info_dict(); d.update(spec["macro"]); face, d["race"] = features(spec["name"])
    b = H.create_human(macro_detail_dict=d, scale=0.1)
    H.set_character_skin(f"{DATA}/skins/{spec['skin']}/{spec['skin']}.mhmat", b, skin_type="GAMEENGINE")
    for t, w in face.items(): TS.load_target(b, TS.target_full_path(t), weight=w, name=t)
    U = os.path.join(os.path.dirname(os.path.dirname(H.__module__ and sys.modules[H.__module__].__file__)), "data", "targets", "expression", "units", "caucasian")
    sm = random.Random(spec["seed"] + 5).uniform(0.24, 0.32)       # a gentle closed smile; relaxed upper lids
    for t, w in (("mouth-corner-puller", sm), ("eye-left-slit", 0.06), ("eye-right-slit", 0.06), ("eye-left-closure", 0.10), ("eye-right-closure", 0.10), ("eyebrows-left-inner-up", 0.12), ("eyebrows-right-inner-up", 0.12)): TS.load_target(b, f"{U}/{t}.target.gz", weight=w, name=t)
    rig = H.add_builtin_rig(b, "game_engine")                    # before the clothes, so shoes and hair follow the bones
    parts = {}
    for kind, path in dict(Eyes="eyes/low-poly/low-poly", Hair=f"hair/{spec['hair']}/{spec['hair']}", Eyebrows=f"eyebrows/{spec['brow']}/{spec['brow']}",
                           Eyelashes="eyelashes/eyelashes01/eyelashes01", Clothes=f"clothes/{spec['shoes']}/{spec['shoes']}").items():
        parts[kind] = H.add_mhclo_asset(f"{DATA}/{path}.mhclo", b, asset_type=kind, subdiv_levels=0, material_type="GAMEENGINE")
    # arms hang down beside the body
    bpy.context.view_layer.update()
    for side, sgn in (("l", 1), ("r", -1)):
        pb = rig.pose.bones[f"upperarm_{side}"]; h = pb.head.copy()
        pb.matrix = Matrix.Translation(h) @ Matrix.Rotation(sgn * math.radians(spec.get("arm", 32)), 4, "Y") @ Matrix.Translation(-h) @ pb.matrix
        bpy.context.view_layer.update()
    for side, sgn in (("l", 1), ("r", -1)):
        for bone, deg in ((f"thigh_{side}", 4.5), (f"foot_{side}", -4.5)):
            pb = rig.pose.bones[bone]; h = pb.head.copy(); pb.matrix = Matrix.Translation(h) @ Matrix.Rotation(sgn * math.radians(deg), 4, "Y") @ Matrix.Translation(-h) @ pb.matrix; bpy.context.view_layer.update()
    objs = [b] + [o for o in bpy.data.objects if o.type == "MESH" and o is not b]
    for o in objs:                                                # freeze shape and pose
        for m in o.modifiers:
            if m.type != "ARMATURE": m.show_viewport = False
    dg = bpy.context.evaluated_depsgraph_get()
    new = {o: bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg) for o in objs}
    for o, me in new.items():
        mw = o.matrix_world.copy(); o.modifiers.clear(); o.shape_key_clear() if o.data.shape_keys else None
        o.data = me; o.parent = None; o.matrix_world = mw
    bpy.context.view_layer.objects.active = rig; bpy.ops.object.mode_set(mode="POSE"); bpy.ops.pose.armature_apply(); bpy.ops.object.mode_set(mode="OBJECT")
    sc_ = b.vertex_groups["scalp"].index                          # the skull sits a little inside the hair, so no skin shows through
    for v in b.data.vertices:
        if any(g.group == sc_ and g.weight > 0.5 for g in v.groups): v.co -= v.normal * 0.005
    tint(b, spec["tone"]); brown_eyes(parts["Eyes"]); blush(b, parts, spec["macro"]["gender"] < 0.5)
    if spec.get("hair_tint"): tint(parts["Hair"], spec["hair_tint"], spec.get("grey", False))
    if spec.get("grey"): tint(parts["Eyebrows"], (2.2, 2.2, 2.2), True)
    return b, parts, rig

def groups(o, v): return {o.vertex_groups[g.group].name: g.weight for g in v.groups}

def piece(src, name, keep, mat):
    """Copy the vertices of src for which keep(index) is true (faces need every corner)."""
    o = src.copy(); o.data = src.data.copy(); o.name = name; bpy.context.scene.collection.objects.link(o)
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not keep(v.index)], context="VERTS"); bm.to_mesh(o.data); bm.free()
    o.data.materials.clear(); o.data.materials.append(mat)
    for p in o.data.polygons: p.material_index = 0; p.use_smooth = True
    return o

def inflate(o, amount, smooth=6):
    """Push outwards (amount: metres, or a function of the vertex), then relax so it no longer follows every muscle."""
    bm = bmesh.new(); bm.from_mesh(o.data); bm.normal_update()
    off = [(v, v.normal * (amount(v) if callable(amount) else amount)) for v in bm.verts]
    for v, d in off: v.co += d
    for _ in range(smooth): bmesh.ops.smooth_vert(bm, verts=[v for v in bm.verts if not v.is_boundary], factor=0.5, use_axis_x=True, use_axis_y=True, use_axis_z=True)
    bm.to_mesh(o.data); bm.free()

def drape(garment, colliders, frames=32, pin=None, mass=0.2, bend=0.05, sub=1, full=0.11):
    """Cloth physics: gravity, body contact, real folds; the result is frozen."""
    sc = bpy.context.scene; sc.frame_set(1)
    for c in colliders:
        if "Collision" not in c.modifiers: c.modifiers.new("Collision", "COLLISION"); c.collision.thickness_outer = 0.004; c.collision.cloth_friction = 12
    if sub: s = garment.modifiers.new("Sub", "SUBSURF"); s.levels = sub; s.render_levels = sub
    cl = garment.modifiers.new("Cloth", "CLOTH"); st = cl.settings; st.quality = 6; st.mass = mass; st.bending_stiffness = bend
    st.tension_stiffness = 25; st.compression_stiffness = 25; st.shear_stiffness = 8; st.air_damping = 3; st.shrink_min = -full; st.shrink_max = -full
    cl.collision_settings.distance_min = 0.004; cl.collision_settings.collision_quality = 3; cl.collision_settings.use_self_collision = False
    if pin: st.vertex_group_mass = pin
    cl.point_cache.frame_start = 1; cl.point_cache.frame_end = frames
    for f in range(1, frames + 1): sc.frame_set(f)
    dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(garment.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg)
    garment.modifiers.clear(); garment.data = me; sc.frame_set(1)
    for p in me.polygons: p.use_smooth = True

def extrude_hem(o, zmax, z_to, flare, rings, waves=0):
    """Continue the lower edge of a garment down to z_to, opening out by flare (kameez skirt, shirt tail)."""
    bm = bmesh.new(); bm.from_mesh(o.data)
    dl = bm.verts.layers.deform.verify(); arms = {g.index for g in o.vertex_groups if g.name[:8] in ("upperarm", "lowerarm") or g.name[:4] == "hand"}
    trunk = lambda v: sum(w for k, w in v[dl].items() if k in arms) < 0.3
    edges = [e for e in bm.edges if e.is_boundary and max(e.verts[0].co.z, e.verts[1].co.z) < zmax and trunk(e.verts[0]) and trunk(e.verts[1])]
    z0 = sum(e.verts[0].co.z for e in edges) / len(edges)
    for i in range(rings):
        r = bmesh.ops.extrude_edge_only(bm, edges=edges); vs = [g for g in r["geom"] if isinstance(g, bmesh.types.BMVert)]; edges = [g for g in r["geom"] if isinstance(g, bmesh.types.BMEdge) and g.is_boundary]
        t = (i + 1) / rings; cy = sum(v.co.y for v in vs) / len(vs)
        for v in vs:
            a = math.atan2(v.co.y - cy, v.co.x); k = 1 + flare / rings * (1 + 0.35 * math.sin(a * waves) if waves else 1)
            v.co.x *= k; v.co.y = cy + (v.co.y - cy) * k; v.co.z = z0 + (z_to - z0) * t
    bm.normal_update(); bm.to_mesh(o.data); bm.free()

def collar(top, b, neck, mat):
    """Turned-down shirt collar with an open throat, and the button strip below it."""
    pts = [v.co.copy() for v in b.data.vertices if any(b.vertex_groups[g.group].name == "body" for g in v.groups) and abs(v.co.x) < 0.09]
    n = 36; zc = neck + 0.028; cx, cy, rr = hull_ring(pts, zc, 0.012, n); bm = bmesh.new(); prev = None; gap = 0.20
    for i in range(n + 1):
        a = -math.pi / 2 + gap + (2 * math.pi - 2 * gap) * i / n; k = ((a % (2 * math.pi)) / (2 * math.pi) * n) % n; r0 = rr[int(k)] * (1 - k % 1) + rr[(int(k) + 1) % n] * (k % 1); f = max(0, -math.sin(a)); col = []
        for z, ad in ((-0.030, 0.012), (0.006, 0.007), (0.012, 0.010), (-0.004, 0.019), (-0.030 - 0.022 * f ** 6, 0.030 + 0.004 * f)):
            r = r0 + ad; col.append(bm.verts.new((cx + r * math.cos(a), cy + r * math.sin(a), zc + z + 0.018 * math.sin(a) - 0.012 * f)))
        if prev:
            for q in range(4): bm.faces.new((prev[q], col[q], col[q + 1], prev[q + 1]))
        prev = col
    dg = bpy.context.evaluated_depsgraph_get(); tr = BVHTree.FromObject(top, dg); prev = None
    for i in range(14):                                           # placket and buttons
        z = neck - 0.02 - i * 0.034; h = tr.ray_cast(Vector((0, -1, z)), Vector((0, 1, 0)))
        if not h[0]: continue
        y = h[0].y - 0.003; row = [bm.verts.new((x, y + dy, z)) for x, dy in ((-0.014, 0.004), (-0.012, 0), (0.012, 0), (0.014, 0.004))]
        if prev: [bm.faces.new((prev[q], prev[q + 1], row[q + 1], row[q])) for q in range(3)]
        prev = row
        if i % 3 == 1: bmesh.ops.create_circle(bm, cap_ends=True, segments=8, radius=0.0055, matrix=Matrix.Translation((0, y - 0.0025, z)) @ Matrix.Rotation(math.pi / 2, 4, "X"))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new("Collar"); bm.to_mesh(me); bm.free(); me.materials.append(mat)
    for p in me.polygons: p.use_smooth = True
    o = bpy.data.objects.new("Collar", me); bpy.context.scene.collection.objects.link(o); return o

def hull_ring(points, zc, dz, n=32):
    """Outline of the head (or body) at height zc as radii by angle about its centre."""
    P = [p for p in points if abs(p.z - zc) < dz]; cx = (max(p.x for p in P) + min(p.x for p in P)) / 2; cy = (max(p.y for p in P) + min(p.y for p in P)) / 2
    rr = []
    for i in range(n):
        a = 2 * math.pi * i / n; d = Vector((math.cos(a), math.sin(a))); rr.append(max((p.x - cx) * d.x + (p.y - cy) * d.y for p in P))
    return cx, cy, rr

def topi(head_pts, z0, felt, band):
    """Himachali topi: round flat-topped wool cap with a coloured velvet flap across the front."""
    n = 40; cx, cy, rr = hull_ring(head_pts, z0 + 0.012, 0.018, n); bm = bmesh.new(); rings = []
    def ring(z, k, add=0.0, tilt=0.10):
        vs = []
        for i in range(n):
            a = 2 * math.pi * i / n; r = (rr[i] + 0.002 + add) * k; x, y = cx + r * math.cos(a), cy + r * math.sin(a); vs.append(bm.verts.new((x, y, z - tilt * (y - cy))))
        rings.append(vs); return vs
    for z, k, ad in ((0, 1, -0.003), (0, 1, 0), (0.035, 1.0, 0.001), (0.070, 0.985, 0.001), (0.082, 0.965, 0), (0.087, 0.92, 0), (0.084, 0.6, 0), (0.083, 0.2, 0)): ring(z0 + z, k, ad)
    for a, b in zip(rings, rings[1:]):
        for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    bm.faces.new(rings[-1])
    # the flap: a second layer around the front, lower at the sides
    fr = [i for i in range(n) if math.sin(2 * math.pi * i / n) < 0.42]; fr.sort(key=lambda i: ((2 * math.pi * i / n) + math.pi * 1.5 - math.pi * 2 * 0) % (2 * math.pi) if False else (i - n // 4) % n)
    prev = None; uvl = bm.loops.layers.uv.new("Cloth"); V = (0.0, 0.05, 0.95, 1.0); at = {}
    for i in fr:
        a = 2 * math.pi * i / n; e = max(0.0, -math.sin(a)); top = 0.034 + 0.030 * min(1, e * 1.6 + 0.25); col = []
        w = min(1, (0.42 - math.sin(a)) / 0.35)                     # the flap lies flat at its ends
        for z, ad in ((0.002, 0.002), (0.004, 0.0015 + 0.004 * w), (top - 0.004, 0.0015 + 0.005 * w), (top, 0.001)):
            r = rr[i] + 0.002 + ad; x, y = cx + r * math.cos(a), cy + r * math.sin(a); col.append(bm.verts.new((x, y, z0 + z - 0.10 * (y - cy)))); at[col[-1]] = (fr.index(i) / 2.0, V[len(col) - 1])
        if prev:
            for q in range(3): f = bm.faces.new((prev[q], col[q], col[q + 1], prev[q + 1])); f.material_index = 1; [setattr(l[uvl], "uv", at[l.vert]) for l in f.loops]
        prev = col
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new("Topi"); bm.to_mesh(me); bm.free(); me.materials.append(felt); me.materials.append(band)
    for p in me.polygons: p.use_smooth = True
    o = bpy.data.objects.new("Topi", me); bpy.context.scene.collection.objects.link(o); return o

def dhatu(b, brow, mat, neck):
    """Himachali women's headscarf: folded square over the hair, close at the forehead, knotted at the nape."""
    P = [v.co.copy() for v in b.data.vertices if any(b.vertex_groups[g.group].name == "body" for g in v.groups) and v.co.z > neck + 0.03]
    top = max(p.z for p in P); n = 40; bm = bmesh.new(); prev = None; front, back = brow + 0.030, neck + 0.075; uvl = bm.loops.layers.uv.new("Cloth"); at = {}
    for k in range(13):
        t = k / 12; row = []
        for i in range(n):
            a = 2 * math.pi * i / n; bk = 0.5 + 0.5 * math.sin(a); base = front + (back - front) * bk ** 1.3; z = base + (top + 0.014 - base) * (1 - (1 - t) ** 1.7)
            q = [p for p in P if abs(p.z - min(z, top - 0.004)) < 0.012]; cy = (max(p.y for p in q) + min(p.y for p in q)) / 2 if q else 0
            r = max([(p.x) * math.cos(a) + (p.y - cy) * math.sin(a) for p in q] or [0]) * (1 - (max(0, t - 0.6) / 0.4) ** 2 * 0.9) + 0.015 * (1 - 0.6 * max(0, t - 0.6) / 0.4) + 0.004 * bk + 0.002 * math.sin(a * 9 + k)
            v = bm.verts.new((r * math.cos(a), cy + r * math.sin(a), z)); at[v] = (i / n * 5, z / 0.11); row.append(v)
        if prev:
            for i in range(n): f = bm.faces.new((prev[i], prev[(i + 1) % n], row[(i + 1) % n], row[i])); [setattr(l[uvl], "uv", at[l.vert]) for l in f.loops]
        prev = row
    bm.faces.new(prev); yb = max(p.y for p in P) + 0.004                # knot and two tails
    for sx in (-1, 1):
        q = None
        for k in range(6):
            w = 0.012 + 0.010 * k ** 0.6; c = Vector((sx * (0.006 + 0.007 * k), yb - 0.012 + 0.004 * k, back + 0.018 - 0.020 * k)); e = [bm.verts.new(c + Vector((dx * w, dy, 0))) for dx, dy in ((-1, 0), (0, 0.008), (1, 0), (0, -0.004))]
            if q: [bm.faces.new((q[j], q[(j + 1) % 4], e[(j + 1) % 4], e[j])) for j in range(4)]
            q = e
    bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=6, radius=0.018, matrix=Matrix.Translation((0, yb, back + 0.018)) @ Matrix.Scale(1.4, 4, (1, 0, 0)))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4]); me = bpy.data.meshes.new("Dhatu"); bm.to_mesh(me); bm.free(); me.materials.append(mat)
    for p in me.polygons: p.use_smooth = True
    o = bpy.data.objects.new("Dhatu", me); bpy.context.scene.collection.objects.link(o); return o

def jewels(b, parts, brow, neck, bindi):
    """A red bindi and small gold earrings."""
    red, gold = shader("Bindi", rgb("a3121f"), 0.5, bump=0), shader("Gold", rgb("d8a62f"), 0.35, bump=0); gold.node_tree.nodes["Principled BSDF"].inputs["Metallic"].default_value = 0.3
    dg = bpy.context.evaluated_depsgraph_get(); tr = BVHTree.FromObject(b, dg); bm = bmesh.new()
    if bindi:
        h = tr.ray_cast(Vector((0, -1, brow + 0.001)), Vector((0, 1, 0)))
        if h[0]: bmesh.ops.create_circle(bm, cap_ends=True, segments=10, radius=0.0036, matrix=Matrix.Translation(h[0] + h[1] * 0.0012) @ h[1].to_track_quat("Z", "Y").to_matrix().to_4x4())
    n = set(bm.faces); E = [v.co for v in b.data.vertices if any(b.vertex_groups[g.group].name == "ears" and g.weight > 0.5 for g in v.groups)]
    for s in (-1, 1):
        e = [c for c in E if c.x * s > 0]
        if not e: continue
        lo = min(e, key=lambda c: c.z + abs(c.y - min(e, key=lambda q: q.z).y) * 0.2); c = Vector((lo.x + s * 0.002, lo.y - 0.001, lo.z + 0.002))
        bmesh.ops.create_uvsphere(bm, u_segments=8, v_segments=5, radius=0.0035, matrix=Matrix.Translation(c)); bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=0.0065, radius2=0.002, depth=0.009, matrix=Matrix.Translation(c - Vector((0, 0, 0.009))))
    bm.faces.ensure_lookup_table()
    for i, f in enumerate(bm.faces): f.material_index = 0 if f in n else 1
    me = bpy.data.meshes.new("Jewels"); bm.to_mesh(me); bm.free(); me.materials.append(red); me.materials.append(gold); o = bpy.data.objects.new("Jewels", me); bpy.context.scene.collection.objects.link(o); return o

def gota(np, u, v):
    out = np.ones(u.shape + (3,)) * srgb("d9a83a"); q, w = (u * 6) % 1, (v * 6) % 1; d = np.abs(q - 0.5) + np.abs(w - 0.5); out[d < 0.34] = srgb("8f1d2c"); out[d < 0.16] = srgb("f3dfa0"); return out

def facial_hair(b, style, color):
    """Moustache and/or short beard: a thin layer over the skin with a hair-like broken edge."""
    lips = [v.co for v in b.data.vertices if any(b.vertex_groups[g.group].name == "lips" and g.weight > 0.5 for g in v.groups)]
    front = min(c.y for c in lips); lips = [c for c in lips if c.y < front + 0.022]; lz0, lz1 = min(c.z for c in lips), max(c.z for c in lips); mid = (lz0 + lz1) / 2; hw = max(c.x for c in lips); out = []
    isb = [any(b.vertex_groups[g.group].name == "body" for g in v.groups) for v in b.data.vertices]; islip = [any(b.vertex_groups[g.group].name == "lips" and g.weight > 0.5 for g in v.groups) for v in b.data.vertices]
    V = b.data.vertices; ear = max(abs(v.co.x) for v, k in zip(V, isb) if k and abs(v.co.z - lz1) < 0.03 and v.co.y < front + 0.1)
    def mou(i): c = V[i].co; return isb[i] and not islip[i] and c.y < front + 0.028 and lz1 - 0.0095 * (abs(c.x) / hw) ** 2 - 0.002 < c.z < lz1 + 0.0125 - 0.008 * (abs(c.x) / hw) ** 2 and abs(c.x) < hw * 1.12
    def brd(i): c = V[i].co; t = (c.y - front) / 0.10; return isb[i] and not islip[i] and front - 0.01 < c.y < front + 0.095 and c.z > lz0 - 0.062 + 0.03 * max(0, t) and c.z < (lz0 - 0.004 if abs(c.x) < hw * 1.1 else lz0 - 0.004 + 0.062 * max(0, t) ** 0.8)
    m = shader("FaceHair", color, 0.9, tuple(min(1, c * 1.6 + 0.01) for c in color), None, 260, 0.8); nt = m.node_tree; n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = 1300; n.inputs["Detail"].default_value = 3; r = nt.nodes.new("ShaderNodeMath"); r.operation = "GREATER_THAN"; at = nt.nodes.new("ShaderNodeAttribute"); at.attribute_name = "Edge"; mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs[3].default_value = 0.72; mr.inputs[4].default_value = 0.30 if "full" in style else 0.40; nt.links.new(at.outputs["Fac"], mr.inputs[0]); nt.links.new(mr.outputs[0], r.inputs[1])
    tc = nt.nodes.new("ShaderNodeTexCoord"); nt.links.new(tc.outputs["Object"], n.inputs["Vector"]); nt.links.new(n.outputs[0], r.inputs[0]); nt.links.new(r.outputs[0], nt.nodes["Principled BSDF"].inputs["Alpha"])
    for nm, f, on in (("Moustache", mou, "m" in style.split("+")[0]), ("Beard", brd, "b" in style.split("+")[0])):
        if not on: continue
        o = piece(b, nm, f, m); even_edges(o, 4); sb = o.modifiers.new("S", "SUBSURF"); sb.levels = 1; dg = bpy.context.evaluated_depsgraph_get(); me = bpy.data.meshes.new_from_object(o.evaluated_get(dg), preserve_all_data_layers=True, depsgraph=dg); o.modifiers.clear(); o.data = me
        bm = bmesh.new(); bm.from_mesh(me); B = [v.co.copy() for v in bm.verts if v.is_boundary]; ED = [min(1.0, min((v.co - c).length for c in B) / (0.0035 if nm == "Moustache" else 0.012)) for v in bm.verts]; bm.free(); at_ = me.attributes.new("Edge", "FLOAT", "POINT"); at_.data.foreach_set("value", ED)
        bm = bmesh.new(); bm.from_mesh(o.data); bm.normal_update()
        for v in bm.verts: v.co += v.normal * (0.0006 if v.is_boundary else 0.0032 if nm == "Moustache" else 0.0016 if "full" not in style else 0.007)
        bm.to_mesh(o.data); bm.free(); out.append(o)
    return out

def glasses(parts, b, mat):
    """Plain dark spectacles."""
    bm = bmesh.new(); E = [v.co for v in parts["Eyes"].data.vertices]; ears = max(v.co.x for v in b.data.vertices if any(b.vertex_groups[g.group].name == "ears" for g in v.groups)); C = {}
    def tube(pts, r, close=False):
        prev = first = None; n = len(pts)
        for i, c in enumerate(pts):
            d = (pts[(i + 1) % n] - pts[i - 1] if close or 0 < i < n - 1 else (pts[1] - pts[0] if i == 0 else pts[-1] - pts[-2])).normalized(); u = d.cross(Vector((0.1, 1, 0.2))).normalized(); w = d.cross(u); row = [bm.verts.new(c + (u * math.cos(q * math.pi / 2) + w * math.sin(q * math.pi / 2)) * r) for q in range(4)]
            if prev: [bm.faces.new((prev[j], prev[(j + 1) % 4], row[(j + 1) % 4], row[j])) for j in range(4)]
            first = first or row; prev = row
        if close: [bm.faces.new((prev[j], prev[(j + 1) % 4], first[(j + 1) % 4], first[j])) for j in range(4)]
    for s in (-1, 1):
        e = [c for c in E if c.x * s > 0]; c = sum(e, Vector()) / len(e); y = min(q.y for q in e) - 0.012; C[s] = Vector((c.x + s * 0.001, y, c.z - 0.003))
        tube([C[s] + Vector((0.0225 * math.cos(a), 0.004 * abs(math.cos(a)) * (math.cos(a) * s > 0), 0.0185 * math.sin(a))) for a in [k * math.pi / 9 for k in range(18)]], 0.0011, True)
        a = C[s] + Vector((s * 0.0225, 0.004, 0.006)); tube([a, Vector((s * (ears - 0.012), a.y + 0.03, a.z + 0.001)), Vector((s * (ears - 0.010), a.y + 0.10, a.z - 0.002))], 0.0012)
    tube([C[-1] + Vector((0.0225, 0, 0.004)), (C[-1] + C[1]) / 2 + Vector((0, -0.003, 0.006)), C[1] + Vector((-0.0225, 0, 0.004))], 0.0012)
    me = bpy.data.meshes.new("Glasses"); bm.to_mesh(me); bm.free(); me.materials.append(mat); o = bpy.data.objects.new("Glasses", me); bpy.context.scene.collection.objects.link(o); return o

def footwear(b, G, kind, main, accent, sole):
    """Own shoes fitted to the feet: jutti (closed, embroidered, pointed), flats, kolhapuri, slippers (rubber, V strap), sandals (two bands and a heel strap)."""
    dg = bpy.context.evaluated_depsgraph_get(); tr = BVHTree.FromObject(b, dg); bm = bmesh.new(); me_ = b.data
    for side, sg in (("l", 1), ("r", -1)):
        P = [v.co.copy() for v, g in zip(me_.vertices, G) if "body" in g and v.co.x * sg > 0 and v.co.z < 0.10 and g.get("foot_" + side, 0) + g.get("ball_" + side, 0) > 0.4]
        toe = min(P, key=lambda c: c.y); heel = max((c for c in P if c.z < 0.05), key=lambda c: c.y); d = Vector((toe.x - heel.x, toe.y - heel.y, 0)); L = d.length; d /= L; n = Vector((-d.y, d.x, 0)); o = Vector((heel.x, heel.y, 0))
        Q = [((c - o).dot(d), (c - o).dot(n), c.z) for c in P]; N = 20; st = []
        for i in range(N + 1):
            t = i / N; u = L * t; near = [q for q in Q if abs(q[0] - u) < L * 0.05 and q[2] < 0.075]; lowp = [q for q in near if q[2] < 0.03] or near; a, c = min(q[1] for q in lowp), max(q[1] for q in lowp); st.append([u, (a + c) / 2, (c - a) / 2, max(q[2] for q in near)])
        for _ in range(2): st = [st[0]] + [[st[i][0]] + [(st[i - 1][k] + 2 * st[i][k] + st[i + 1][k]) / 4 for k in (1, 2, 3)] for i in range(1, N)] + [st[-1]]
        st[0][2] *= 0.75; st[-1][2] *= 0.6; pad = 0.004; W = lambda u, v, z: o + d * u + n * v + Vector((0, 0, z)); closed = kind in ("jutti", "flats"); tip = 0.022 if kind == "jutti" else 0.005
        ext = [[-0.006, st[0][1], st[0][2] * 0.6, st[0][3]]] + st + [[L + tip * 0.6, st[-1][1], st[-1][2] * 0.55, st[-1][3] * 0.8], [L + tip, st[-1][1], st[-1][2] * 0.12, st[-1][3] * 0.6]]
        # sole
        th = 0.014 if kind == "slippers" else 0.010; ring = [(u, vc - hw - pad) for u, vc, hw, h in ext] + [(u, vc + hw + pad) for u, vc, hw, h in reversed(ext)]; up_ = [bm.verts.new(W(u, v, 0.002)) for u, v in ring]; dn = [bm.verts.new(W(u, v, 0.002 - th)) for u, v in ring]
        f = bm.faces.new(up_); f.material_index = 1 if kind == "slippers" else 2; bm.faces.new(dn[::-1]).material_index = 2
        for i in range(len(ring)): bm.faces.new((up_[i], dn[i], dn[(i + 1) % len(ring)], up_[(i + 1) % len(ring)])).material_index = 2
        if closed:
            K = 12; prev = None
            for si, (u, vc, hw, h) in enumerate(ext):
                t = max(0, min(1, u / L)); op = 0.10 < t < (0.66 if kind == "jutti" else 0.72); rim = 0.030 + 0.012 * max(0, 1 - t / 0.25) if op else 9; row = []; curl = 0.016 * max(0, (u - L * 0.97) / (tip + L * 0.03)) if kind == "jutti" else 0
                hh = min(h + pad, 0.052 if t < 0.12 else 0.045)
                for k in range(K + 1):
                    a = math.pi * k / K; v = vc - (hw + pad) * math.copysign(abs(math.cos(a)) ** 0.55, math.cos(a)); z = hh * math.sin(a) ** 0.6 + 0.001; row.append((bm.verts.new(W(u, v, min(z, rim) + curl)), op and z > rim))
                if prev:
                    for k in range(K):
                        q = (prev[k], row[k], row[k + 1], prev[k + 1])
                        if sum(x[1] for x in q) >= 3: continue
                        f = bm.faces.new([x[0] for x in q]); f.material_index = 1 if (kind == "jutti" and t > 0.74 and 4 <= k <= 7) or (any(x[1] for x in q)) else 0
                prev = row
        else:
            def strap(A, wid, mi=0, off=0.0035):                    # (t along, across -1..1) points laid over the skin
                prev = None; pts = []
                for i in range(len(A) - 1):
                    for k in range(7): pts.append(tuple(A[i][q] + (A[i + 1][q] - A[i][q]) * k / 7 for q in (0, 1)))
                pts.append(A[-1])
                def on(t, v):
                    i = max(0, min(N, int(round(t * N)))); u, vc, hw, h = st[i]; cap = L * (0.17 + 0.18 * max(0, 0.75 - t)); q = W(t * L, vc + v * (hw + pad * 0.6), cap); hit = tr.ray_cast(q, Vector((0, 0, -1)), 0.4); e = abs(v) > 0.93
                    return W(t * L, vc + v * (hw + pad * 0.6), 0.004) if e or not hit[0] else hit[0] + Vector((0, 0, off))
                for i, (t, v) in enumerate(pts):
                    a = pts[max(0, i - 1)]; c = pts[min(len(pts) - 1, i + 1)]; dt, dv = (c[0] - a[0]) * L, (c[1] - a[1]) * 0.04; m = math.hypot(dt, dv) or 1; e1 = (t - dv / m * wid / L, v + dt / m * wid / 0.04); e2 = (t + dv / m * wid / L, v - dt / m * wid / 0.04); row = [bm.verts.new(on(*e1)), bm.verts.new(on(t, v) + Vector((0, 0, 0.0015))), bm.verts.new(on(*e2))]
                    if prev:
                        for k in range(2): bm.faces.new((prev[k], prev[k + 1], row[k + 1], row[k])).material_index = mi
                    prev = row
            inner = 0.35 * (1 if n.x * sg < 0 else -1)
            if kind == "slippers": strap([(0.84, inner), (0.70, 0.55), (0.48, 1.0)], 0.005); strap([(0.84, inner), (0.70, -0.45), (0.48, -1.0)], 0.005)
            elif kind == "kolhapuri": strap([(0.62, -1), (0.66, 0), (0.62, 1)], 0.017); strap([(0.62, -0.55), (0.66, 0), (0.62, 0.55)], 0.005, 1, 0.006); strap([(0.86, inner), (0.68, 0.0)], 0.005)
            else: strap([(0.76, -1), (0.79, 0), (0.76, 1)], 0.008); strap([(0.62, -1), (0.65, 0), (0.62, 1)], 0.007); strap([(0.79, 0.0), (0.65, 0.0)], 0.004, 1, 0.005)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4]); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new("Footwear"); bm.to_mesh(me); bm.free()
    for m in (main, accent, sole): me.materials.append(m)
    for p in me.polygons: p.use_smooth = closed
    o = bpy.data.objects.new("Footwear", me); bpy.context.scene.collection.objects.link(o); return o

def open_hair(hr, length, wave, neck, band=None):
    """Open hair cut to a length (metres below the neck joint) with soft waves; an optional hair band."""
    bm = bmesh.new(); bm.from_mesh(hr.data); zc = neck - length
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, zc), plane_no=(0, 0.25, 1), clear_inner=True)
    rr = random.Random(4)
    for v in bm.verts:
        if v.is_boundary and v.co.z < zc + 0.03: v.co.z += rr.uniform(-0.030, 0.012)       # uneven, natural ends
        k = max(0.0, min(1.0, (neck + 0.10 - v.co.z) / 0.15)); a = v.co.z * 62 + v.co.x * 14; v.co.x += wave * k * math.sin(a); v.co.y += wave * k * 0.7 * math.cos(a * 0.9)
    bm.to_mesh(hr.data); bm.free()
    if band:
        P = [v.co.copy() for v in hr.data.vertices]; top = max(c.z for c in P); y0 = next(c.y for c in P if c.z == top) - 0.020; zc = top - 0.085; bm = bmesh.new(); prev = None
        bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); tr = BVHTree.FromObject(hr, dg)
        for i in range(25):
            a = math.pi * i / 24; di = Vector((math.cos(a), 0, math.sin(a))); h = tr.ray_cast(Vector((0, y0, zc)) + di * 0.4, -di, 0.4); r = (0.4 - h[3] if h[0] else 0.085) + 0.0015; row = [bm.verts.new((di.x * r, y0 + dy, zc + di.z * (r + b_))) for dy, b_ in ((-0.007, -0.002), (0, 0.002), (0.007, -0.002))]
            if prev: [bm.faces.new((prev[j], prev[j + 1], row[j + 1], row[j])) for j in range(2)]
            prev = row
        me = bpy.data.meshes.new("Hairband"); bm.to_mesh(me); bm.free(); me.materials.append(band); bpy.context.scene.collection.objects.link(bpy.data.objects.new("Hairband", me))

def plait(hr, neck, top, tassel):
    """A long three-strand plait down the back with a coloured tassel (paranda), in place of the loose tail."""
    bm = bmesh.new(); bm.from_mesh(hr.data); back = max(v.co.y for v in bm.verts if v.co.z > neck + 0.10); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < neck + 0.035 or v.co.y > back - 0.002 and v.co.z < neck + 0.10], context="VERTS")
    dg = bpy.context.evaluated_depsgraph_get(); tr = BVHTree.FromObject(top, dg); z0, z1 = neck + 0.085, neck - 0.33; M_ = 70; uvl = bm.loops.layers.uv.active; bm2 = bmesh.new()
    def cy(z):
        h = tr.ray_cast(Vector((0, 0.6, min(z, neck - 0.03))), Vector((0, -1, 0))); y = h[0].y if h[0] else 0.09; k = max(0, min(1, (z - neck + 0.05) / 0.13)); return (y + 0.016) * (1 - k) + (back - 0.012) * k
    for s in range(3):
        prev = None
        for i in range(M_ + 1):
            t = i / M_; z = z0 + (z1 - z0) * t; w = 0.0165 * (1 - 0.45 * t); a = t * 34 + s * 2 * math.pi / 3; c = Vector((w * 0.95 * math.sin(a), cy(z) + w * 0.45 * math.sin(2 * a), z)); row = [bm2.verts.new(c + Vector((w * 0.62 * math.cos(q * math.pi / 3), w * 0.5 * math.sin(q * math.pi / 3), 0))) for q in range(6)]
            if prev: [bm2.faces.new((prev[j], prev[(j + 1) % 6], row[(j + 1) % 6], row[j])) for j in range(6)]
            prev = row
    bmesh.ops.create_cone(bm2, cap_ends=True, segments=10, radius1=0.016, radius2=0.007, depth=0.075, matrix=Matrix.Translation((0, cy(z1) + 0.002, z1 - 0.035)))
    bm2.faces.ensure_lookup_table(); nT = 12
    for f in bm2.faces[-nT:]: f.material_index = 1
    bmesh.ops.recalc_face_normals(bm2, faces=bm2.faces); me = bpy.data.meshes.new("Plait"); bm2.to_mesh(me); bm2.free(); me.materials.append(shader("PlaitHair", (0.014, 0.011, 0.010), 0.55, (0.03, 0.022, 0.018), None, 180, 0.8)); me.materials.append(tassel)
    for p in me.polygons: p.use_smooth = True
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("Plait", me)); bm.to_mesh(hr.data); bm.free()

def dora(top, z, turns, mat):
    """The Gaddi rope belt: a long black wool cord wound round the waist."""
    pts = [v.co.copy() for v in top.data.vertices if abs(v.co.z - z) < 0.05 and abs(v.co.x) < 0.24]; bm = bmesh.new(); n = 40; rad = 0.0075; prev = None; N = turns * n
    dg = bpy.context.evaluated_depsgraph_get(); tr = BVHTree.FromObject(top, dg); cy = sum(p.y for p in pts) / len(pts)
    for i in range(N + 1):
        a = 2 * math.pi * i / n; zz = z + 0.014 * (i / n - turns / 2) + 0.004 * math.sin(a * 2 + i / n * 2); d = Vector((math.cos(a), math.sin(a), 0)); o = Vector((0, cy, zz)); h = tr.ray_cast(o, d, 0.3); r = (h[3] if h[0] else 0.15) + rad * 0.6 + (0.004 if (i // n) % 2 else 0)
        c = o + d * r; row = [bm.verts.new(c + d * (rad * math.cos(q * math.pi / 3)) + Vector((0, 0, rad * math.sin(q * math.pi / 3)))) for q in range(6)]
        if prev: [bm.faces.new((prev[j], prev[(j + 1) % 6], row[(j + 1) % 6], row[j])) for j in range(6)]
        prev = row
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new("Dora"); bm.to_mesh(me); bm.free(); me.materials.append(mat)
    for p in me.polygons: p.use_smooth = True
    o = bpy.data.objects.new("Dora", me); bpy.context.scene.collection.objects.link(o); return o

def ribbon_scarf(targets, path, width, mat, name="Dupatta"):
    """A long cloth laid over the shoulders: path points are pressed onto the clothes, then it is draped."""
    dg = bpy.context.evaluated_depsgraph_get(); trees = [BVHTree.FromObject(t, dg) for t in targets]
    pts = [Vector(p) for p in path]; fine = []
    for i in range(len(pts) - 1):                                 # Catmull-Rom
        p0, p1, p2, p3 = pts[max(0, i - 1)], pts[i], pts[i + 1], pts[min(len(pts) - 1, i + 2)]
        for k in range(8):
            t = k / 8; fine.append(0.5 * ((2 * p1) + (p2 - p0) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (3 * p1 - p0 - 3 * p2 + p3) * t ** 3))
    fine.append(pts[-1]); bm = bmesh.new(); prev = None; W = 25
    near = lambda q: min((h for h in (t.find_nearest(q) for t in trees) if h[0]), key=lambda h: h[3])
    hits = [near(c) for c in fine]; base = [h[0] + h[1] * 0.018 for h in hits]; N = [h[1] for h in hits]
    for _ in range(6): base = [base[0]] + [(base[i - 1] + base[i] * 2 + base[i + 1]) / 4 for i in range(1, len(base) - 1)] + [base[-1]]; N = [N[0]] + [(N[i - 1] + N[i] * 2 + N[i + 1]).normalized() for i in range(1, len(N) - 1)] + [N[-1]]
    for i, c in enumerate(base):
        tan = (base[min(i + 1, len(base) - 1)] - base[max(i - 1, 0)]).normalized(); sidev = tan.cross(N[i]).normalized(); row = []
        for j in range(W):
            q = c + sidev * ((j / (W - 1) - 0.5) * width) + N[i] * (0.007 * math.sin(j * 1.57 + 0.5 * math.sin(i * 0.15)))
            h = near(q); d = (q - h[0]).dot(h[1]); q = q + h[1] * max(0, 0.009 - d); row.append(bm.verts.new(q))
        if prev:
            for j in range(W - 1): bm.faces.new((prev[j], prev[j + 1], row[j + 1], row[j]))
        prev = row
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(mat)
    o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
    for p in me.polygons: p.use_smooth = True
    return o

# ------------------------------------------------------------------ dressing
def dress(spec, b, parts, rig):
    me = b.data; G = [groups(b, v) for v in me.vertices]; Z = [v.co.z for v in me.vertices]; X = [abs(v.co.x) for v in me.vertices]
    J = lambda n: rig.data.bones[n].head_local; hip, knee, ankle, neck, wrist, elbow = J("pelvis").z, J("calf_l").z, J("foot_l").z, J("neck_01").z, J("hand_l").z, J("lowerarm_l").z
    arm = lambda g: g.get("upperarm_l", 0) + g.get("upperarm_r", 0) + g.get("lowerarm_l", 0) + g.get("lowerarm_r", 0) + g.get("hand_l", 0) + g.get("hand_r", 0)
    fore = lambda g: g.get("lowerarm_l", 0) + g.get("lowerarm_r", 0); hand = lambda g: g.get("hand_l", 0) + g.get("hand_r", 0) + sum(w for k, w in g.items() if k[:5] in ("index", "middl", "ring_", "pinky", "thumb"))
    tights = [("helper-tights" in g) for g in G]; isbody = [("body" in g) for g in G]
    M = spec["cloth"]; out = {}
    long_sleeve = spec["sleeve"] == "long"
    def top_keep(i): return tights[i] and (arm(G[i]) > 0.35 or Z[i] > hip + 0.02) and Z[i] < neck + spec.get("neckline", 0.035) and (long_sleeve or fore(G[i]) < 0.25) and hand(G[i]) < 0.5
    def leg_keep(i): return tights[i] and arm(G[i]) < 0.35 and Z[i] < hip + 0.13 and Z[i] > ankle + (0.012 if spec["salwar"] else -0.02)
    legs = piece(b, "Trousers", leg_keep, M["bottom"]); top = piece(b, "Top", top_keep, M["top"])
    loose = spec["leg_ease"]
    inflate(legs, lambda v: 0.006 + loose * min(1, max(0, (hip + 0.02 - v.co.z) / 0.25)) * (0.55 if v.co.z < ankle + 0.05 and spec["salwar"] else 1), 4)
    inflate(top, lambda v: 0.013 + 0.010 * min(1, max(0, (neck - 0.12 - v.co.z) / 0.2)), 5)
    extrude_hem(top, hip + 0.12, spec["hem"] * hip if spec["hem"] < 1.5 else spec["hem"], spec["flare"], spec["rings"], spec["waves"])
    col = piece(b, "Collider", lambda i: isbody[i], M["top"])
    pin = legs.vertex_groups.new(name="PinW"); pin.add([v.index for v in legs.data.vertices if v.co.z > hip + 0.06], 1.0, "REPLACE")
    drape(legs, [col], 40, "PinW")
    pin = top.vertex_groups.new(name="PinN"); pin.add([v.index for v in top.data.vertices if v.co.z > neck - 0.04 and abs(v.co.x) < 0.14], 1.0, "REPLACE")
    drape(top, [col, legs], 44, "PinN")
    out["legs"], out["top"] = legs, top
    bm = bmesh.new(); bm.from_mesh(legs.data); bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, ankle + 0.012), plane_no=(0, 0, 1), clear_inner=True); bm.to_mesh(legs.data); bm.free()
    even_edges(legs, 6); even_edges(top, 25)
    if spec.get("collar"): out["collar"] = collar(top, b, neck, M["top"])
    for g in (legs, top): cloth_uv(g, spec["tile"], rig)
    if spec.get("vest"):
        vest = piece(b, "Vest", lambda i: tights[i] and arm(G[i]) < 0.6 and hip - 0.01 < Z[i] < neck - 0.005, M["vest"])
        inflate(vest, 0.026, 5); even_edges(vest); bm = bmesh.new(); bm.from_mesh(vest.data)       # open front
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_center_median().y < -0.02 and abs(f.calc_center_median().x) < 0.022 + 0.05 * max(0, f.calc_center_median().z - neck + 0.16) / 0.16], context="FACES")
        bm.to_mesh(vest.data); bm.free(); even_edges(vest, 25)
        bm = bmesh.new(); bm.from_mesh(vest.data); bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, hip + 0.05), plane_no=(0, 0, 1), clear_inner=True); bm.to_mesh(vest.data); bm.free()
        dg = bpy.context.evaluated_depsgraph_get(); tr = BVHTree.FromObject(top, dg)
        for v in vest.data.vertices:
            h = tr.find_nearest(v.co)
            if h[0] and (v.co - h[0]).dot(h[1]) < 0.009: v.co = h[0] + h[1] * 0.009
        s = vest.modifiers.new("S", "SUBSURF"); s.levels = 1; so = vest.modifiers.new("T", "SOLIDIFY"); so.thickness = 0.006; so.offset = 1; out["vest"] = vest
    if spec.get("dupatta"):
        s = neck - 0.03                                             # over the left shoulder, one end in front, one behind
        out["dupatta"] = ribbon_scarf([top, col, b], [(0.085, -0.20, hip - 0.02), (0.085, -0.20, hip + 0.16), (0.095, -0.19, s - 0.18), (0.105, -0.12, s - 0.04), (0.105, 0.0, s + 0.06), (0.105, 0.12, s - 0.02),
                                       (0.10, 0.18, s - 0.18), (0.095, 0.19, hip + 0.14), (0.09, 0.20, hip - 0.10)], 0.13, M["dupatta"])
        dp = out["dupatta"]; pg = dp.vertex_groups.new(name="PinS"); pg.add([v.index for v in dp.data.vertices if v.co.z > s - 0.02], 0.9, "REPLACE"); drape(dp, [top], 26, "PinS", 0.15, 0.4, 0, 0.0)
        so = dp.modifiers.new("T", "SOLIDIFY"); so.thickness = 0.003; so.offset = 1
    brow = max(v.co.z for v in parts["Eyebrows"].data.vertices)
    if "trim" in M:                                                # embroidered border at the hem and the cuffs
        top.data.materials.append(M["trim"]); zs = min(v.co.z for v in top.data.vertices)
        wr = [J("hand_l"), J("hand_r")]; ax = [(J("hand_" + c) - J("lowerarm_" + c)).normalized() for c in "lr"]
        for p in top.data.polygons:
            c = p.center; k = 0 if c.x > 0 else 1
            if c.z < zs + 0.035 or (abs(c.x) > 0.2 and (c - wr[k]).length < 0.12 and (c - wr[k]).dot(ax[k]) > -0.035): p.material_index = 1
    if spec.get("open"): open_hair(parts["Hair"], spec["open"][0], spec["open"][1], neck, M.get("band_hair"))
    if spec.get("plait"): plait(parts["Hair"], neck, top, M["tassel"])
    if spec.get("feet"):
        k, a, c, so_ = spec["feet"]; mk = lambda n, x: x if not isinstance(x, str) else shader(n, rgb(x), 0.7, bump=0.15)
        out["feet"] = footwear(b, G, k, mk("FootMain", a), mk("FootAccent", c), mk("FootSole", so_)); bpy.data.objects.remove(parts["Clothes"], do_unlink=True)
    if spec.get("hair_face"): facial_hair(b, *spec["hair_face"])
    if spec.get("glasses"): glasses(parts, b, shader("Frame", rgb("231c18"), 0.4, bump=0))
    if spec.get("jewels"): out["jewels"] = jewels(b, parts, brow, neck, spec["macro"]["age"] > 0.35)
    if spec.get("dora"): out["dora"] = dora(top, hip + 0.13, 5, M["dora"])
    if spec.get("dhatu"):
        out["dhatu"] = dhatu(b, brow, M["dhatu"], neck); hr = parts["Hair"]; bm = bmesh.new(); bm.from_mesh(hr.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z > brow + 0.055], context="VERTS"); bm.to_mesh(hr.data); bm.free()
    if spec.get("topi"):
        brow = max(v.co.z for v in parts["Eyebrows"].data.vertices); pts = [v.co.copy() for v, g in zip(me.vertices, G) if "body" in g and v.co.z > brow - 0.02]
        z0 = brow + 0.014; out["topi"] = topi(pts, z0, M["felt"], M["band"]); hr = parts["Hair"]; bm = bmesh.new(); bm.from_mesh(hr.data)
        cy = sum(p.y for p in pts) / len(pts); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z > z0 + 0.03 - 0.10 * (v.co.y - cy)], context="VERTS"); bm.to_mesh(hr.data); bm.free()
    bpy.data.objects.remove(col, do_unlink=True)
    # keep only the skin that shows: head, neck, hands (and forearms with short sleeves), ankles
    keep = lambda i: isbody[i] and (Z[i] > neck - 0.09 and X[i] < 0.13 or hand(G[i]) > 0.3 or fore(G[i]) > (0.75 if long_sleeve else 0.12) or spec.get("feet") and Z[i] < ankle + 0.05)
    bm = bmesh.new(); bm.from_mesh(me); bmesh.ops.delete(bm, geom=[v for v in bm.verts if not keep(v.index)], context="VERTS"); bm.to_mesh(me); bm.free()
    return out

rgb = lambda h: tuple((int(h[i:i + 2], 16) / 255) ** 2.2 for i in (0, 2, 4))
def plain(name, c, c2, rough=0.85): return shader(name, rgb(c), rough, rgb(c2))
def denim(name, c):
    def f(np, u, v):
        rng = np.random.default_rng(3); weave = 0.88 + 0.12 * (((u * 256 + v * 256).astype(int) % 4) < 2) + 0.10 * (rng.random(u.shape) - 0.5); return np.clip(np.array(srgb(c)) * weave[..., None], 0, 1)
    return picture(name, 256, 256, f, 0.9)
def stripes(a, b, n): return lambda np, u, v: np.where(((v * n) % 1 < 0.35)[..., None], srgb(b), srgb(a))
def checks(a, b): return lambda np, u, v: np.array(srgb(a)) * (1 - 0.5 * ((u * 4 % 1 < 0.3)[..., None] + (v * 4 % 1 < 0.3)[..., None]) * (1 - np.array(srgb(b))))
WOOL = lambda n, a, b: shader(n, rgb(a), 0.95, rgb(b), None, 120, 0.6)
MID, FAIR, WHEAT, TAN = (0.78, 0.59, 0.45), (0.96, 0.79, 0.66), (0.87, 0.68, 0.54), (0.68, 0.51, 0.39)
BLACK, GREY = (0.22, 0.19, 0.18), (3.0, 3.0, 3.0)

def specs():
    man = dict(sleeve="long", leg_ease=0.020, salwar=False, hem=0.93, flare=0.03, rings=3, waves=0, tile=0.1, shoes="shoes04", hair="short04", brow="eyebrow001", hair_tint=BLACK)
    lady = dict(neckline=0.0, jewels=True, sleeve="long", leg_ease=0.033, salwar=True, hem=0.60, flare=0.22, rings=9, waves=9, tile=0.085, shoes="shoes04", hair="ponytail01", brow="eyebrow002", hair_tint=BLACK)
    tee = dict(sleeve="short", neckline=0.012, hem=0.94, flare=0.0, rings=3, waves=0, salwar=False, leg_ease=0.010, tile=0.12)
    mac = lambda g, age, h=0.47, w=0.5, m=0.48: dict(gender=g, age=age, height=h, weight=w, muscle=m, proportions=0.9)
    cap = lambda wool=("8d8a84", "77746e"), band=("1f6a3c", "b3261e", "f0b429", "c2307a"): dict(felt=WOOL("TopiWool", *wool), band=picture("TopiBand", 128, 128, patti(*band)))
    return {
        "Man": lambda: dict(man, seed=11, macro=mac(1, 0.68), skin="middleage_caucasian_male", tone=MID, collar=True, vest=True, topi=True,
            hair_face=("m", (0.012, 0.010, 0.009)), brow="eyebrow009", shoes="shoes03", cloth=dict(cap(), top=plain("Shirt", "9fb0c4", "93a5ba"), bottom=plain("Trousers", "4a4640", "403c37"), vest=WOOL("Vest", "5b4a3a", "4a3c30"))),
        "Woman": lambda: dict(lady, seed=22, macro=mac(0, 0.54, 0.46, 0.55), skin="young_caucasian_female", tone=WHEAT, dupatta=True,
            brow="eyebrow010", plait=True, feet=("jutti", "8f1d35", "e0b24a", "5a3a22"), cloth=dict(tassel=shader("Tassel", rgb("b3202f"), 0.8), trim=picture("KameezBorder", 128, 128, gota, 0.6), top=picture("Kameez", 256, 256, buti("8c2c44", "e8c27a", "4f8a6a")), bottom=plain("Salwar", "d9c08a", "cdb47e"), dupatta=plain("DupattaCloth", "d9a441", "cf9836", 0.75))),
        "GaddiElder": lambda: dict(man, neckline=0.01, seed=33, macro=mac(1, 0.92, 0.44, 0.42, 0.4), skin="old_caucasian_male", tone=TAN, topi=True, dora=True, hem=0.56, flare=0.30, rings=9, waves=10, hair_tint=GREY, grey=True,
            hair_face=("mb+full", (0.62, 0.60, 0.57)), brow="eyebrow009", feet=("jutti", "5a3a22", "c79a4a", "2a1c12"), cloth=dict(cap(("5a4636", "4a392c"), ("7d1626", "24508a", "f0b429", "2f8a52", 2)), top=WOOL("Chola", "d8d0bd", "c6bca6"), bottom=plain("Pyjama", "b9b2a2", "aaa392"), dora=WOOL("DoraWool", "1d1a18", "2b2623"))),
        "GaddiWoman": lambda: dict(lady, seed=44, macro=mac(0, 0.56, 0.45, 0.5), skin="young_asian_female", tone=MID, dhatu=True, dora=True, hem=0.20, flare=0.62, rings=14, waves=12, tile=0.11,
            brow="eyebrow012", feet=("jutti", "23211f", "c2452d", "2a1c12"), cloth=dict(trim=picture("LuanchariBorder", 128, 128, gota, 0.6), top=picture("Luanchari", 256, 256, buti("1f4f5c", "e06a3a", "f0d9a0")), bottom=plain("Churidar", "7a1f2b", "6c1a25"), dhatu=picture("Dhatu", 256, 256, buti("b8242f", "f5e3b0", "2f7a4a")), dora=WOOL("DoraWool", "1d1a18", "2b2623"))),
        "OldWoman": lambda: dict(lady, seed=55, macro=mac(0, 0.93, 0.42, 0.55, 0.38), skin="old_asian_female", tone=MID, dhatu=True, vest=True, hair_tint=GREY, grey=True,
            brow="eyebrow010", feet=("slippers", "6a3a86", "efe9dc", "6a3a86"), cloth=dict(trim=picture("KameezOldBorder", 128, 128, gota, 0.6), top=picture("KameezOld", 256, 256, buti("5f6f52", "e6dcc0", "a9b58f")), bottom=plain("SalwarOld", "e2dccb", "d5cebb"), vest=WOOL("Cardigan", "6b2f3a", "5b2731"), dhatu=picture("DhatuOld", 256, 256, buti("d9d2c0", "8a3a44", "5f7a5a")))),
        "OldMan": lambda: dict(man, seed=66, macro=mac(1, 0.9, 0.46, 0.55, 0.42), skin="old_caucasian_male", tone=WHEAT, vest=True, hem=0.62, flare=0.10, rings=8, waves=6, collar=True, hair="short02", hair_tint=GREY, grey=True, shoes="shoes01",
            glasses=True, hair_face=("m", (0.5, 0.49, 0.47)), brow="eyebrow012", feet=("kolhapuri", "7a4a28", "c9a063", "4a2d18"), cloth=dict(top=plain("Kurta", "e6e0d2", "dad3c3"), bottom=plain("PyjamaW", "e8e3d8", "dcd6c9"), vest=WOOL("NehruVest", "3b3f46", "30343a"))),
        "YoungMan": lambda: {**man, **tee, **dict(shoes="shoes05", hair="short01", seed=77, macro=mac(1, 0.5, 0.52, 0.45, 0.55), skin="young_caucasian_male", tone=WHEAT,
            hair_face=("mb", (0.012, 0.010, 0.009)), brow="eyebrow001", cloth=dict(top=plain("Tee", "a8322e", "9c2d29"), bottom=denim("Jeans", "33415a")))},
        "YoungMan2": lambda: {**man, **dict(shoes="shoes06", hair="short02", seed=88, macro=mac(1, 0.47, 0.5, 0.4, 0.45), skin="young_asian_male", tone=MID, collar=True, leg_ease=0.012, tile=0.09, hem=0.92,
            brow="eyebrow012", cloth=dict(top=plain("OliveShirt", "5f7350", "566a48"), bottom=denim("JeansDark", "252c3b")))},
        "YoungWoman": lambda: {**lady, **tee, **dict(shoes="shoes05", hair="long01", seed=99, macro=mac(0, 0.48, 0.47, 0.45), skin="young_caucasian_female", tone=FAIR, sleeve="long", hem=0.90, flare=0.06,
            brow="eyebrow010", open=(0.26, 0.003), feet=("flats", "b9825a", "e4c9a4", "5a3c28"), cloth=dict(top=plain("TopMustard", "c98a2b", "bd8024"), bottom=denim("JeansBlue", "465877")))},
        "YoungWoman2": lambda: {**lady, **dict(shoes="shoes05", hair="long01", hair_tint=(0.55, 0.40, 0.30), seed=110, macro=mac(0, 0.5, 0.5, 0.48), skin="young_caucasian_female2", tone=MID, hem=0.70, flare=0.12, leg_ease=0.010, salwar=False, tile=0.1,
            brow="eyebrow001", open=(0.07, 0.009), feet=("kolhapuri", "9a6236", "e0c07a", "5a3820"), cloth=dict(trim=picture("KurtiBorder", 128, 128, gota, 0.6), top=picture("Kurti", 256, 256, buti("2f6f73", "f2efe2", "e0a94a")), bottom=denim("JeansLight", "6d86ab")))},
        "Boy": lambda: {**man, **tee, **dict(shoes="shoes06", hair="short04", seed=121, macro=mac(1, 0.20, 0.5, 0.45, 0.45), skin="young_caucasian_male", tone=MID, leg_ease=0.012,
            brow="eyebrow012", feet=("slippers", "2456a8", "e8e6df", "2456a8"), cloth=dict(top=picture("StripeTee", 64, 128, stripes("e9e4d6", "2f5f9a", 3)), bottom=denim("JeansKid", "3c4c68")))},
        "Girl": lambda: {**lady, **dict(shoes="shoes05", hair="long01", seed=132, macro=mac(0, 0.19, 0.5, 0.45, 0.42), skin="young_asian_female", tone=FAIR, hem=0.62, flare=0.35, tile=0.07, leg_ease=0.018,
            brow="eyebrow012", open=(0.12, 0.006), feet=("sandals", "d9577a", "f7e3c0", "f0ede6"), hair_tint=(0.34, 0.27, 0.23), cloth=dict(band_hair=shader("BandPink", rgb("e0406e"), 0.5), trim=picture("FrockBorder", 128, 128, gota, 0.6), top=picture("Frock", 256, 256, buti("e27d8c", "fff3d8", "7fb08a")), bottom=plain("Leggings", "f0e9dc", "e4dccd")))},
    }

def studio():
    sc = bpy.context.scene; sc.render.engine = "BLENDER_EEVEE"; sc.eevee.taa_render_samples = 24; w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.74, 0.76, 0.80, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 0.62; sc.view_settings.view_transform = "Standard"
    L = bpy.data.objects.new("Sun", bpy.data.lights.new("Sun", "SUN")); L.data.energy = 2.5; L.data.angle = 0.35; L.rotation_euler = (0.95, 0.0, 0.45); L.data.color = (1, 0.95, 0.88); sc.collection.objects.link(L)
    c = bpy.data.objects.new("Cam", bpy.data.cameras.new("Cam")); sc.collection.objects.link(c); sc.camera = c
    def shot(p, t, lens, name, rx, ry):
        c.location = p; c.data.lens = lens; c.rotation_euler = (Vector(t) - Vector(p)).to_track_quat("-Z", "Y").to_euler(); sc.render.resolution_x = rx; sc.render.resolution_y = ry
        sc.render.filepath = os.path.join(OUT, name + ".png"); bpy.ops.render.render(write_still=True)
    return shot

for who in WHO:
    bpy.ops.object.select_all(action="SELECT"); bpy.ops.object.delete()
    spec = specs()[who](); spec["name"] = who; b, parts, rig = body(spec); dress(spec, b, parts, rig)
    H_ = max(v.co.z for v in b.data.vertices); bpy.context.view_layer.update()
    n = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in bpy.data.objects if o.type == "MESH"}
    print("PERSON", who, "height %.2f" % H_, n); shot = studio()
    shot((0.8, -3.6, 1.25), (0, 0, H_ * 0.5), 62, who + "_front", 620, 1000); shot((-1.6, 3.3, 1.3), (0, 0, H_ * 0.5), 62, who + "_back", 620, 1000); shot((0.30, -1.5, H_ - 0.11), (0, 0, H_ - 0.14), 75, who + "_face", 800, 1000)
    shot((0.7, -1.5, 0.75), (0, -0.05, 0.05), 85, who + "_feet", 640, 420)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(OUT, who + ".blend"))
