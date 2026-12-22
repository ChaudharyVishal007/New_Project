"""Building kit for original Kangra houses (Blender 5, headless). Units metres; front = -Y, up = +Z, ground = z 0.
Geometry is collected per PART (a named group) so that LODs can drop small parts and swap the laid slates for flat slopes.
Every face gets two UV sets: 'tile' (metres, for the CC0 source textures) and 'atlas' (packed; the bake target the game uses)."""
import bpy, bmesh, math, os, random
from mathutils import Vector, noise
HERE = os.path.dirname(os.path.abspath(__file__)); PH = os.path.join(HERE, "..", "Materials", "polyhaven")

# name: (texture set or None, metres per repeat, tint sRGB, how much the tint replaces the texture's own hue, dirt)
MATS = {
    "ochre": ("clay_plaster", 2.0, (0.66, 0.43, 0.27), 0.9, 0.5), "mudgrey": ("clay_plaster", 2.0, (0.60, 0.50, 0.38), 0.7, 0.5),
    "white": ("clay_plaster", 2.3, (0.86, 0.85, 0.81), 0.9, 0.9), "bluewash": ("clay_plaster", 2.3, (0.66, 0.74, 0.82), 0.9, 0.7),
    "plinth": ("clay_plaster", 2.0, (0.40, 0.33, 0.26), 0.7, 0.3), "drystone": ("castle_wall_slates", 2.0, None, 0, 0.2),
    "stone": ("rustic_stone_wall", 1.5, (0.50, 0.47, 0.42), 0.5, 0.3), "slate": ("painted_plaster_wall", 1.1, (0.36, 0.39, 0.42), 0.95, 0.0),
    "paving": ("slate_driveway", 1.8, (0.50, 0.49, 0.46), 0.65, 0.1), "wood": ("brown_planks_09", 1.0, (0.40, 0.28, 0.19), 0.6, 0.1),
    "bluewood": ("brown_planks_09", 1.0, (0.13, 0.30, 0.52), 0.92, 0.1), "greyblue": ("brown_planks_09", 1.0, (0.42, 0.49, 0.58), 0.92, 0.15),
    "tin": ("worn_corrugated_iron", 1.8, None, 0, 0.0), "redtin": ("painted_plaster_wall", 1.0, (0.48, 0.22, 0.16), 0.95, 0.0),
    "cream": ("painted_plaster_wall", 2.0, (0.88, 0.80, 0.62), 0.95, 0.8), "coral": ("painted_plaster_wall", 2.0, (0.80, 0.43, 0.33), 0.95, 0.6),
    "cement": ("painted_plaster_wall", 2.0, (0.56, 0.55, 0.52), 0.95, 0.8), "steel": (None, 1, (0.62, 0.64, 0.66), 1, 0), "maroon": (None, 1, (0.30, 0.10, 0.09), 1, 0),
    "glass": (None, 1, (0.10, 0.14, 0.17), 1, 0), "dark": (None, 1, (0.035, 0.03, 0.028), 1, 0), "black": (None, 1, (0.06, 0.06, 0.065), 1, 0), "pvc": (None, 1, (0.70, 0.69, 0.66), 1, 0.3),
}
SMALL = set()      # parts dropped at LOD1

class Kit:
    def __init__(self, seed=1):
        self.bm = bmesh.new(); self.tile = self.bm.loops.layers.uv.new("tile"); self.atlas = self.bm.loops.layers.uv.new("atlas")
        self.part = self.bm.faces.layers.int.new("part"); self.var = self.bm.faces.layers.float.new("var")
        self.mats, self.parts, self.cache, self.slopes = [], [], {}, {}; self.rnd = random.Random(seed); self.cur = 0; self.wobble = 0.0
    def begin(self, name, small=False, wobble=0.0, res=1.0):
        """res: texture density of this part in the atlas (below 1 for faces nobody looks at)."""
        self.res = res
        self.parts.append(name); self.cur = len(self.parts) - 1; self.wobble = wobble
        if small: SMALL.add(name)
    def _m(self, n):
        if n not in self.mats: self.mats.append(n)
        return self.mats.index(n)
    def v(self, p):
        p = Vector(p)
        if self.wobble: q = noise.noise_vector(Vector((p.x * 0.7, p.y * 0.7, p.z * 0.9))) * self.wobble; p = p + Vector((q.x, q.y, 0))
        k = (self.cur, round(p.x, 4), round(p.y, 4), round(p.z, 4)); w = self.cache.get(k)
        if w is None or not w.is_valid: w = self.cache[k] = self.bm.verts.new(p)
        return w
    def face(self, pts, mat, uv=None, var=0.5, flat_uv=None, own=False):
        """uv: metre coordinates per corner (default: planar on the face's dominant axis). flat_uv: atlas chart coordinates.
        own: give the face its own atlas chart (needed wherever neighbours would share a corner and overlap when unfolded)."""
        vs = [self.v(p) for p in pts]
        if len(set(vs)) < 3: return None
        try: f = self.bm.faces.new(vs)
        except ValueError: return None
        f.material_index = self._m(mat); f[self.part] = self.cur; f[self.var] = var; f.normal_update(); n = f.normal
        if uv is None:
            if abs(n.z) > 0.8: uv = [(p[0], p[1]) for p in pts]
            elif abs(n.y) >= abs(n.x): uv = [(p[0], p[2]) for p in pts]
            else: uv = [(p[1], p[2]) for p in pts]
        s = MATS[mat][1]
        if own: self.nchart = getattr(self, "nchart", 0) + 1; flat_uv = [(a[0] + 1000.0 * self.nchart, a[1]) for a in (flat_uv or uv)]
        for l, t, a in zip(f.loops, uv, flat_uv or uv): l[self.tile].uv = (t[0] / s, t[1] / s); l[self.atlas].uv = (a[0] * self.res, a[1] * self.res)
        return f
    def box(self, x0, x1, y0, y1, z0, z1, mat, skip="", grain=None, var=0.5):
        """skip: faces left out, letters of 'lrfbtd' (left, right, front, back, top, down). grain='x'|'z' runs plank grain along that axis."""
        F = {"l": [(x0, y1, z0), (x0, y0, z0), (x0, y0, z1), (x0, y1, z1)], "r": [(x1, y0, z0), (x1, y1, z0), (x1, y1, z1), (x1, y0, z1)],
             "f": [(x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1)], "b": [(x1, y1, z0), (x0, y1, z0), (x0, y1, z1), (x1, y1, z1)],
             "t": [(x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1)], "d": [(x0, y1, z0), (x1, y1, z0), (x1, y0, z0), (x0, y0, z0)]}
        for k, p in F.items():
            if k in skip: continue
            uv = None
            if grain == "z": uv = [(q[2], q[0] + q[1]) for q in p]
            self.face(p, mat, uv=uv, var=var, flat_uv=[(q[0], q[1]) if k in "td" else (q[0], q[2]) if k in "fb" else (q[1], q[2]) for q in p], own=True)
    def wall(self, a, b, z0, z1, bands, holes=(), depth=0.42, step=1.3):
        """Outside face of a wall from a to b (plan points, outside on the right-hand side), cut around holes (s0, s1, z0, z1),
        with reveals `depth` deep. bands: [(z_top, material)] from the bottom up."""
        a, b = Vector((a[0], a[1], 0)), Vector((b[0], b[1], 0)); d = b - a; L = d.length; d /= L; n = Vector((d.y, -d.x, 0))
        S = sorted({0.0, L} | {round(L * i / max(1, round(L / step)), 4) for i in range(1, max(1, round(L / step)))} | {h[i] for h in holes for i in (0, 1)})
        Z = sorted({z0, z1} | ({0.0} if z0 < 0 < z1 else set()) | {z for z, _ in bands if z0 < z < z1} | {h[i] for h in holes for i in (2, 3) if z0 < h[i] < z1})
        w, self.wobble = self.wobble, 0.0       # unevenness moves the wall face in and out and fades to nothing at the corners
        def P(s, z, k=0.0):
            q = a + d * s + Vector((0, 0, z)); f = w * 1.6 * min(1.0, max(0.0, min(s, L - s) / 0.8))
            return tuple(q - n * (k + (noise.noise(q * 0.8) * f if f else 0.0)))
        mat = lambda z: next((m for t, m in bands if z < t - 1e-6), bands[-1][1])
        for i in range(len(S) - 1):
            for j in range(len(Z) - 1):
                sm, zm = (S[i] + S[i + 1]) / 2, (Z[j] + Z[j + 1]) / 2
                if any(h[0] < sm < h[1] and h[2] < zm < h[3] for h in holes): continue
                q = [(S[i], Z[j]), (S[i + 1], Z[j]), (S[i + 1], Z[j + 1]), (S[i], Z[j + 1])]; keep = self.res; self.res = keep * (0.12 if zm < 0 else 1); self.face([P(*c) for c in q], mat(zm), uv=q, own=zm < 0); self.res = keep
        for s0, s1, h0, h1 in holes:
            m = mat((h0 + h1) / 2)
            for q in ([(s0, h0, 0), (s0, h0, depth), (s0, h1, depth), (s0, h1, 0)], [(s1, h0, depth), (s1, h0, 0), (s1, h1, 0), (s1, h1, depth)],
                      [(s0, h1, 0), (s0, h1, depth), (s1, h1, depth), (s1, h1, 0)], [(s0, h0, depth), (s0, h0, 0), (s1, h0, 0), (s1, h0, depth)]):
                self.face([P(*c) for c in q], m, uv=[(c[0] + c[2], c[1] + c[2]) for c in q], own=True)
        self.wobble = w
        return lambda s, z, k=0.0: Vector(P(s, z, k))
    def slope(self, name, x0, x1, eave, ridge, expo=0.29, width=0.46, mat="slate", drop=0.05):
        """One roof slope of individually laid slates. eave, ridge = (y, z). Overlaps are real steps with uneven lower edges."""
        self.begin(name, res=0.6 if "back" in name else 1.0); r = self.rnd; E, R = Vector((0, *eave)), Vector((0, *ridge)); d = R - E; L = d.length; d /= L
        sg = 1 if d.y > 0 else -1; n = Vector((0, -d.z * sg, d.y * sg)); rows = max(1, round(L / expo)); ex = L / rows
        self.slopes[name] = dict(x0=x0, x1=x1, E=E, d=d, n=n, L=L, sg=sg, mat=mat); at = lambda x, s, h: Vector((x, 0, 0)) + E + d * s + n * h
        for i in range(rows):
            x = x0 - r.uniform(0, width * 0.6)
            while x < x1:
                w = width * r.uniform(0.7, 1.35); a, b = max(x, x0), min(x + w, x1); x += w
                if b - a < 0.05: continue
                j0, j1, t = r.uniform(-0.035, 0.03), r.uniform(-0.035, 0.03), r.uniform(0.018, 0.05); va = r.random(); g = 0.004
                q = [(a + g, i * ex + j0), (b - g, i * ex + j1), (b - g, (i + 1) * ex + 0.03), (a + g, (i + 1) * ex + 0.03)]; h = [t, t * r.uniform(0.8, 1.2), 0.004, 0.004]
                if sg < 0: q = [q[1], q[0], q[3], q[2]]; h = [h[1], h[0], h[3], h[2]]
                off = (r.uniform(0, 9), r.uniform(0, 9)); fl = [(c[0] * sg, min(max(c[1], i * ex), (i + 1) * ex)) for c in q]
                self.face([at(c[0], c[1], k) for c, k in zip(q, h)], mat, uv=[(c[0] + off[0], c[1] + off[1]) for c in q], var=va, flat_uv=fl)
                e = [at(q[0][0], q[0][1], h[0] - drop), at(q[1][0], q[1][1], h[1] - drop), at(q[1][0], q[1][1], h[1]), at(q[0][0], q[0][1], h[0])]
                self.face(e, mat, var=va * 0.5, flat_uv=[fl[0], fl[1], fl[1], fl[0]])
    def object(self, name):
        me = bpy.data.meshes.new(name); self.bm.normal_update(); self.bm.to_mesh(me); o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
        for m in self.mats: me.materials.append(material(m))
        return o

# ---------------------------------------------------------------- joinery (wall-aligned: P(s, z, depth) from wall())
def slab(k, P, s0, s1, z0, z1, d0, d1, mat, faces="ftdlr", grain=None):
    """A box in wall coordinates between depths d0 (outer) and d1 (inner); negative depth stands proud of the wall."""
    c = lambda s, z, d: P(s, z, d)
    F = {"f": [(s0, z0, d0), (s1, z0, d0), (s1, z1, d0), (s0, z1, d0)], "t": [(s0, z1, d0), (s1, z1, d0), (s1, z1, d1), (s0, z1, d1)], "d": [(s0, z0, d1), (s1, z0, d1), (s1, z0, d0), (s0, z0, d0)],
         "l": [(s0, z0, d1), (s0, z0, d0), (s0, z1, d0), (s0, z1, d1)], "r": [(s1, z0, d0), (s1, z0, d1), (s1, z1, d1), (s1, z1, d0)]}
    for f in faces:
        q = F[f]; uv = [(p[1], p[0] + p[2]) for p in q] if grain == "z" else [(p[0] + p[2], p[1] + p[2] * (f in "td")) for p in q]
        k.face([c(*p) for p in q], mat, uv=uv, own=True)
def frame(k, P, h, w=0.09, d0=0.05, d1=0.16, mat="wood", sill=True):
    s0, s1, z0, z1 = h; slab(k, P, s0, s0 + w, z0, z1, d0, d1, mat, "fr", "z"); slab(k, P, s1 - w, s1, z0, z1, d0, d1, mat, "fl", "z"); slab(k, P, s0 + w, s1 - w, z1 - w, z1, d0, d1, mat, "fd")
    if sill: slab(k, P, s0 + w, s1 - w, z0, z0 + w * 0.7, d0, d1, mat, "ft")
def door(k, P, h, mat="wood", leaf="wood", arch=False, w=0.13):
    s0, s1, z0, z1 = h; frame(k, P, h, w, 0.03, 0.2, mat, False); a, b, t = s0 + w, s1 - w, z1 - w; m = (a + b) / 2
    slab(k, P, a, b, z0, t, 0.15, 0.2, leaf, "f", "z"); slab(k, P, m - 0.025, m + 0.025, z0, t, 0.125, 0.15, mat, "flr", "z")
    for x0, x1 in ((a + 0.05, m - 0.05), (m + 0.05, b - 0.05)):
        for r in range(4):
            y0 = z0 + 0.08 + r * (t - z0 - 0.1) / 4; slab(k, P, x0, x1, y0, y0 + (t - z0 - 0.1) / 4 - 0.07, 0.13, 0.15, leaf, "ftdlr", "z")
    if arch:                                   # cusped-arch head of the carved Kangra door, simplified to a round arch board
        rx, rz, cz, N = (b - a) / 2, 0.34, t - 0.36, 8
        for i in range(N):
            u, v_ = math.pi * i / N, math.pi * (i + 1) / N; x0, x1 = m - rx * math.cos(u), m - rx * math.cos(v_)
            k.face([P(x0, cz + rz * math.sin(u), 0.1), P(x1, cz + rz * math.sin(v_), 0.1), P(x1, t, 0.1), P(x0, t, 0.1)], mat)
def window(k, P, h, mat="wood", bars=3, shutters=0.0, back="dark", vertical=True, grille="black"):
    s0, s1, z0, z1 = h; frame(k, P, h, 0.08, 0.05, 0.17, mat); slab(k, P, s0, s1, z0, z1, 0.3, 0.3, back, "f")
    for i in range(1, bars + 1):
        if vertical: x = s0 + (s1 - s0) * i / (bars + 1); slab(k, P, x - 0.012, x + 0.012, z0 + 0.05, z1 - 0.08, 0.1, 0.12, grille, "flr", "z")
        else: z = z0 + (z1 - z0) * i / (bars + 1); slab(k, P, s0 + 0.08, s1 - 0.08, z - 0.012, z + 0.012, 0.1, 0.12, grille, "ftd")
    if shutters:
        for a, b in ((s0 - shutters, s0 - 0.01), (s1 + 0.01, s1 + shutters)):
            slab(k, P, a, b, z0, z1, -0.045, 0, mat, "ftdlr", "z")
            for r in range(3): c = z0 + 0.06 + r * (z1 - z0 - 0.08) / 3; slab(k, P, a + 0.06, b - 0.06, c, c + (z1 - z0 - 0.08) / 3 - 0.06, -0.062, -0.045, mat, "ftdlr", "z")
def lattice(k, P, h, mat="white", n=6):
    s0, s1, z0, z1 = h; frame(k, P, h, 0.05, 0.02, 0.12, mat); slab(k, P, s0, s1, z0, z1, 0.25, 0.25, "dark", "f")
    for i in range(1, n): x = s0 + (s1 - s0) * i / n; slab(k, P, x - 0.014, x + 0.014, z0, z1, 0.06, 0.06, mat, "f")
    m = round(n * (z1 - z0) / (s1 - s0))
    for i in range(1, m): z = z0 + (z1 - z0) * i / m; slab(k, P, s0, s1, z - 0.014, z + 0.014, 0.07, 0.07, mat, "f")
def cylinder(k, x, y, z0, z1, r, mat, seg=12, top=True, r1=None):
    r1 = r if r1 is None else r1; c = [(math.cos(2 * math.pi * i / seg), math.sin(2 * math.pi * i / seg)) for i in range(seg + 1)]
    for i in range(seg):
        (a, b), (e, f) = c[i], c[i + 1]; q = [(x + a * r, y + b * r, z0), (x + e * r, y + f * r, z0), (x + e * r1, y + f * r1, z1), (x + a * r1, y + b * r1, z1)]
        u0, u1 = 2 * math.pi * r * i / seg, 2 * math.pi * r * (i + 1) / seg; k.face(q, mat, uv=[(u0, z0), (u1, z0), (u1, z1), (u0, z1)])
    if top: k.face([(x + a * r1, y + b * r1, z1) for a, b in c[:-1]], mat)

# ---------------------------------------------------------------- materials (Cycles, baked away before export)
def _lin(c): return tuple(((v + 0.055) / 1.055) ** 2.4 if v > 0.04045 else v / 12.92 for v in c)
def material(name):
    m = bpy.data.materials.get("B_" + name)
    if m: return m
    tex, _, tint, amount, dirt = MATS[name]; m = bpy.data.materials.new("B_" + name); m.use_nodes = True; T = m.node_tree; N, L = T.nodes, T.links; b = N["Principled BSDF"]
    b.inputs["Roughness"].default_value = 0.25 if name == "glass" else 0.85; col = None
    def node(t, **kw):
        n = N.new(t)
        for a, v in kw.items(): setattr(n, a, v)
        return n
    if tex:
        uv = node("ShaderNodeUVMap", uv_map="tile"); g = lambda s: os.path.abspath(os.path.join(PH, tex, f"{tex}_{s}_1k.jpg"))
        ic = node("ShaderNodeTexImage"); ic.image = bpy.data.images.load(g("col"), check_existing=True); L.new(uv.outputs[0], ic.inputs[0]); col = ic.outputs[0]
        nn = node("ShaderNodeTexImage"); nn.image = bpy.data.images.load(g("nor"), check_existing=True); nn.image.colorspace_settings.name = "Non-Color"; L.new(uv.outputs[0], nn.inputs[0])
        nm = node("ShaderNodeNormalMap", uv_map="tile"); nm.inputs[0].default_value = 1.0; L.new(nn.outputs[0], nm.inputs["Color"]); L.new(nm.outputs[0], b.inputs["Normal"])
        if tint:                                # keep the texture's light and dark, replace its hue
            px = ic.image; import numpy as np; a = np.empty(len(px.pixels), dtype=np.float32); px.pixels.foreach_get(a); mean = float((a.reshape(-1, 4)[::37, :3] @ [0.2126, 0.7152, 0.0722]).mean())
            mean = _lin((mean,))[0]; bw = node("ShaderNodeRGBToBW"); L.new(col, bw.inputs[0]); dv = node("ShaderNodeMath", operation="DIVIDE"); L.new(bw.outputs[0], dv.inputs[0]); dv.inputs[1].default_value = max(mean, 0.01)
            tm = node("ShaderNodeVectorMath", operation="SCALE"); tm.inputs[0].default_value = _lin(tint); L.new(dv.outputs[0], tm.inputs["Scale"])
            mx = node("ShaderNodeMix", data_type="RGBA"); mx.inputs[0].default_value = amount; L.new(col, mx.inputs[6]); L.new(tm.outputs[0], mx.inputs[7]); col = mx.outputs[2]
    else:
        rgb = node("ShaderNodeRGB"); rgb.outputs[0].default_value = (*_lin(tint), 1); col = rgb.outputs[0]
    # per-piece variation, large soft stains, and splash-back dirt near the ground
    va = node("ShaderNodeAttribute", attribute_name="var"); mr = node("ShaderNodeMapRange"); lo, hi = (0.55, 1.5) if name == "slate" else (0.9, 1.1); mr.inputs[3].default_value, mr.inputs[4].default_value = lo, hi
    L.new(va.outputs["Fac"], mr.inputs[0]); geo = node("ShaderNodeNewGeometry"); ns = node("ShaderNodeTexNoise"); ns.inputs["Scale"].default_value = 0.8; ns.inputs["Detail"].default_value = 5; L.new(geo.outputs["Position"], ns.inputs["Vector"])
    st = node("ShaderNodeMapRange"); st.inputs[1].default_value, st.inputs[2].default_value, st.inputs[3].default_value, st.inputs[4].default_value = 0.3, 0.7, 0.8, 1.12; L.new(ns.outputs[0], st.inputs[0])
    mu = node("ShaderNodeMath", operation="MULTIPLY"); L.new(mr.outputs[0], mu.inputs[0]); L.new(st.outputs[0], mu.inputs[1]); sc = node("ShaderNodeVectorMath", operation="SCALE"); L.new(col, sc.inputs[0]); L.new(mu.outputs[0], sc.inputs["Scale"]); col = sc.outputs[0]
    if dirt:
        sep = node("ShaderNodeSeparateXYZ"); L.new(geo.outputs["Position"], sep.inputs[0]); ad = node("ShaderNodeMath", operation="ADD"); L.new(sep.outputs[2], ad.inputs[0]); w = node("ShaderNodeMath", operation="MULTIPLY"); L.new(ns.outputs[0], w.inputs[0]); w.inputs[1].default_value = -1.4; L.new(w.outputs[0], ad.inputs[1])
        dr = node("ShaderNodeMapRange"); dr.inputs[1].default_value, dr.inputs[2].default_value, dr.inputs[3].default_value, dr.inputs[4].default_value = -0.35, 0.45, dirt * 0.8, 0.0; L.new(ad.outputs[0], dr.inputs[0])
        mx = node("ShaderNodeMix", data_type="RGBA"); L.new(dr.outputs[0], mx.inputs[0]); L.new(col, mx.inputs[6]); mx.inputs[7].default_value = (*_lin((0.42, 0.31, 0.21)), 1); col = mx.outputs[2]
    L.new(col, b.inputs["Base Color"]); return m
