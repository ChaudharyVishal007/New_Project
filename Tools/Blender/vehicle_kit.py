"""
Vehicle production kit for Bharat Bus Simulator (vehicle pipeline brief, 2026-12-22). Shared, reusable Blender (bpy)
building blocks used by every spec-driven vehicle builder (Tools/Blender/build_vehicle.py):

  Materials    the game's slot names: TrafficPaint (body colour, tinted per vehicle in Unity), TrafficDetail (cells of
               the shared 8 x 8 traffic palette), TrafficGlass (transparent glazing), lamp slots LampHead / LampTail /
               LampIndL / LampIndR. Preview materials (metallic paint with clear coat, glass, chrome, rubber) are set up
               only for the Blender renders.
  Curves       piecewise-smooth interpolation of (y, value) knots from a vehicle spec
  Loft         a body cage from stations along the length and a half cross-section per station, mirrored, with
               per-face material zones and creased character lines, smoothed by a Catmull-Clark subdivision
  Surface      BVH ray casts onto the finished body, so lamps, grilles, plates, panel gaps and handles sit ON it
  Parts        tyres with tread and sidewall, alloy and steel wheels, lamps with bezels, mirrors, wipers, seats,
               steering wheel, dashboard, a seated driver
  Mesh tools   join, LOD by decimation, triangle counts, FBX export in the living-traffic contract

Original, project-owned geometry. Blender frame: front faces -Y, +X is the vehicle's left, ground at z = 0.
"""
import bpy, bmesh, math, os
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree

# ------------------------------------------------------------------ palette (same cells as the traffic converters)
PAL = {"glass": (0, 0), "trim": (1, 0), "tyre": (2, 0), "chrome": (3, 0), "head": (4, 0), "tail": (5, 0), "amber": (6, 0),
       "rim": (7, 0), "wood": (0, 1), "tarp": (1, 1), "tarp2": (2, 1), "seat": (3, 1), "skin": (4, 1), "shirt": (5, 1),
       "pants": (6, 1), "helmet": (7, 1), "plate": (0, 2), "under": (1, 2), "grille": (2, 2), "yellowplate": (3, 2), "silver": (4, 2), "flute": (5, 2)}
PALETTE_PNG = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "BharatBus", "Art", "Traffic", "traffic_palette.png")

# per-cell surface: (metallic, smoothness); everything not listed is a non-metal at 0.45 smoothness
# values follow photographic PBR references (proyecto26 realistic-style pbr-values: chrome metallic 1 / roughness 0.05,
# rubber roughness 0.8, clean glass roughness 0)
PAL_SURFACE = {"chrome": (1.0, 0.95), "silver": (0.75, 0.78), "flute": (0.75, 0.70), "rim": (0.85, 0.65), "glass": (0.0, 0.97), "tyre": (0.0, 0.20), "trim": (0.0, 0.32),
               "grille": (0.0, 0.40), "seat": (0.0, 0.15), "under": (0.0, 0.20), "head": (0.0, 0.90), "tail": (0.0, 0.85),
               "amber": (0.0, 0.85), "plate": (0.0, 0.55), "yellowplate": (0.0, 0.55), "skin": (0.0, 0.35), "shirt": (0.0, 0.20),
               "pants": (0.0, 0.20), "helmet": (0.0, 0.75), "wood": (0.0, 0.30), "tarp": (0.0, 0.15), "tarp2": (0.0, 0.15)}

def palette_mask_pixels(size=64):
    """RGBA rows (top row first) of the palette mask: R = metallic, A = smoothness per 8 x 8 cell (URP metallic map)."""
    cell = size // 8; rows = []
    for py in range(size):
        row = []
        for px in range(size):
            cx, cy = px // cell, py // cell
            name = next((n for n, (x, y) in PAL.items() if x == cx and y == cy), None)
            met, sm = PAL_SURFACE.get(name, (0.0, 0.45))
            row.append((met, 0.0, 0.0, sm))
        rows.append(row)
    return rows

def palette_mask_image():
    img = bpy.data.images.get("TrafficPaletteMask")
    if img: return img
    rows = palette_mask_pixels(); n = len(rows)
    img = bpy.data.images.new("TrafficPaletteMask", n, n, alpha=True, float_buffer=False)
    flat = []
    for r in reversed(rows):            # Blender images start at the bottom row
        for px in r: flat.extend(px)
    img.pixels = flat; return img

def cell_uv(name):
    cx, cy = PAL[name]; return ((cx + 0.5) / 8, 1 - (cy + 0.5) / 8)

# slot indices of every body mesh
PAINT, DETAIL, GLASS, LENS = 0, 1, 2, 3

def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)

def materials():
    """The body slots (paint, detail, glass) and the four lamp slots, created once per scene."""
    def m(name, rgb):
        mm = bpy.data.materials.get(name) or bpy.data.materials.new(name); mm.diffuse_color = (*rgb, 1); return mm
    body = [m("TrafficPaint", (0.8, 0.8, 0.8)), m("TrafficDetail", (0.3, 0.3, 0.3)), m("TrafficGlass", (0.1, 0.12, 0.14)), m("TrafficLens", (0.9, 0.95, 1.0))]
    lamps = [m("LampHead", (1, 1, 0.9)), m("LampTail", (0.7, 0.05, 0.05)), m("LampIndL", (0.9, 0.5, 0.1)), m("LampIndR", (0.9, 0.5, 0.1))]
    return body, lamps

# ------------------------------------------------------------------ curves
def curve(knots):
    """(y, v) knots -> f(y): shape-preserving monotone cubic (Fritsch-Carlson PCHIP) through every knot, clamped at the
    ends. It passes exactly through measured points without overshoot, and unlike a smoothstep blend it does not flatten
    every knot into a plateau (which gave bodies bulges and flat spots)."""
    ks = sorted(knots); xs = [k[0] for k in ks]; ys = [k[1] for k in ks]; n = len(ks)
    if n < 3: return lin(knots)
    h = [xs[i + 1] - xs[i] for i in range(n - 1)]; dl = [(ys[i + 1] - ys[i]) / h[i] if h[i] > 0 else 0.0 for i in range(n - 1)]
    m = [dl[0]] + [0.0] * (n - 2) + [dl[-1]]
    for i in range(1, n - 1):
        if dl[i - 1] * dl[i] <= 0: m[i] = 0.0
        else:
            w1, w2 = 2 * h[i] + h[i - 1], h[i] + 2 * h[i - 1]
            m[i] = (w1 + w2) / (w1 / dl[i - 1] + w2 / dl[i])
    def f(y):
        if y <= xs[0]: return ys[0]
        if y >= xs[-1]: return ys[-1]
        for i in range(n - 1):
            if xs[i] <= y <= xs[i + 1]:
                hh = h[i]; t = (y - xs[i]) / hh if hh > 0 else 0.0
                h00, h10, h01, h11 = 2*t**3 - 3*t**2 + 1, t**3 - 2*t**2 + t, -2*t**3 + 3*t**2, t**3 - t**2
                return h00 * ys[i] + h10 * hh * m[i] + h01 * ys[i + 1] + h11 * hh * m[i + 1]
    return f

def curve_smoothstep(knots):
    """(y, v) knots -> f(y): smoothstep blend between knots (the earlier interpolation, kept for reference)."""
    ks = sorted(knots)
    def f(y):
        if y <= ks[0][0]: return ks[0][1]
        if y >= ks[-1][0]: return ks[-1][1]
        for (y0, v0), (y1, v1) in zip(ks, ks[1:]):
            if y0 <= y <= y1:
                t = (y - y0) / (y1 - y0) if y1 > y0 else 0.0
                t = t * t * (3 - 2 * t)
                return v0 + (v1 - v0) * t
    return f

def lin(knots):
    ks = sorted(knots)
    def f(y):
        if y <= ks[0][0]: return ks[0][1]
        if y >= ks[-1][0]: return ks[-1][1]
        for (y0, v0), (y1, v1) in zip(ks, ks[1:]):
            if y0 <= y <= y1: return v0 + (v1 - v0) * ((y - y0) / (y1 - y0) if y1 > y0 else 0.0)
    return f

def stations(y0, y1, step, extra=()):
    """Stations from y0 to y1 at about `step` spacing plus every breakpoint in `extra` (merged when closer than 2 cm)."""
    n = max(2, int(round((y1 - y0) / step)))
    ys = sorted(set([y0 + (y1 - y0) * i / n for i in range(n + 1)] + [e for e in extra if y0 < e < y1]))
    out = [ys[0]]
    for y in ys[1:]:
        if y - out[-1] >= 0.02: out.append(y)
        else: out[-1] = (out[-1] + y) / 2 if out[-1] not in (y0,) else out[-1]
    if out[-1] != y1: out[-1] = y1
    return out

# ------------------------------------------------------------------ mesh builder
class Mesh:
    """bmesh builder with material slots: every new part is painted with a slot and, for the detail slot, a palette cell."""
    def __init__(self):
        self.bm = bmesh.new(); self.uv = self.bm.loops.layers.uv.verify()

    def paint(self, verts_or_faces, slot, cell=None):
        faces = verts_or_faces if verts_or_faces and isinstance(next(iter(verts_or_faces)), bmesh.types.BMFace) else \
            {f for v in verts_or_faces for f in v.link_faces}
        for f in faces:
            f.material_index = slot
            uv = cell_uv(cell) if cell else (0.5, 0.5)
            for l in f.loops: l[self.uv].uv = uv
        return faces

    def part(self, slot_cell):
        """'paint', 'glass', or a palette cell name -> (slot, cell)."""
        if slot_cell == "paint": return PAINT, None
        if slot_cell == "glass": return GLASS, "glass"
        if slot_cell == "lens": return LENS, None
        return DETAIL, slot_cell

    def box(self, lo, hi, what, bevel=0.0, bevel_segments=1):
        r = bmesh.ops.create_cube(self.bm, size=1.0)
        c = [(a + b) / 2 for a, b in zip(lo, hi)]; s = [b - a for a, b in zip(lo, hi)]
        for v in r["verts"]: v.co = Vector((c[0] + v.co.x * s[0], c[1] + v.co.y * s[1], c[2] + v.co.z * s[2]))
        if bevel > 0:
            es = list({e for v in r["verts"] for e in v.link_edges})
            bmesh.ops.bevel(self.bm, geom=es, offset=bevel, segments=bevel_segments, affect="EDGES", profile=0.5)
            vs = [v for v in self.bm.verts if lo[0] - 1e-4 <= v.co.x <= hi[0] + 1e-4 and lo[1] - 1e-4 <= v.co.y <= hi[1] + 1e-4 and lo[2] - 1e-4 <= v.co.z <= hi[2] + 1e-4]
        else:
            vs = r["verts"]
        slot, cell = self.part(what); self.paint(vs, slot, cell); return vs

    def tube(self, a, b, r1, what, seg=8, r2=None, caps=True):
        a, b = Vector(a), Vector(b); d = b - a
        m = Matrix.Translation((a + b) / 2) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4()
        r = bmesh.ops.create_cone(self.bm, cap_ends=caps, segments=seg, radius1=r1, radius2=r1 if r2 is None else r2, depth=d.length, matrix=m)
        slot, cell = self.part(what); self.paint(r["verts"], slot, cell); return r["verts"]

    def ball(self, c, r, what, scale=(1, 1, 1), u=10, v=6):
        m = Matrix.Translation(Vector(c)) @ Matrix.Diagonal((*scale, 1.0))
        res = bmesh.ops.create_uvsphere(self.bm, u_segments=u, v_segments=v, radius=r, matrix=m)
        slot, cell = self.part(what); self.paint(res["verts"], slot, cell); return res["verts"]

    def torus(self, c, R, r, what, axis="Y", seg=16, rseg=6, tilt=0.0):
        vs = []
        rot = Matrix.Rotation(math.radians(90), 4, "X") if axis == "Y" else Matrix.Identity(4)
        rot = Matrix.Rotation(tilt, 4, "X") @ rot
        rings = []
        for i in range(seg):
            a = 2 * math.pi * i / seg; ring = []
            for j in range(rseg):
                b = 2 * math.pi * j / rseg
                p = Vector(((R + r * math.cos(b)) * math.cos(a), (R + r * math.cos(b)) * math.sin(a), r * math.sin(b)))
                ring.append(self.bm.verts.new(Vector(c) + (rot @ p.to_4d()).to_3d()))
            rings.append(ring)
        for i in range(seg):
            for j in range(rseg):
                a0, a1 = rings[i], rings[(i + 1) % seg]
                self.bm.faces.new((a0[j], a1[j], a1[(j + 1) % rseg], a0[(j + 1) % rseg]))
        for r_ in rings: vs += r_
        slot, cell = self.part(what); self.paint(vs, slot, cell); return vs

    def obj(self, name, mats):
        me = bpy.data.meshes.new(name); self.bm.normal_update(); self.bm.to_mesh(me); self.bm.free()
        o = bpy.data.objects.new(name, me); bpy.context.scene.collection.objects.link(o)
        for mm in mats: o.data.materials.append(mm)
        return o

# ------------------------------------------------------------------ loft
def loft(stations_y, section, zone, creases=(), end_caps=True, cap_crease=0.0, ring_creases=None, cap_what="paint", ring_from=4):
    """Body cage: section(y) -> half cross-section [(x, z)] from the bottom centre (x = 0) to the top centre (x = 0),
    the same point count at every station; zone(y_mid, k, side) -> 'paint' / 'glass' / palette cell for the face between
    two stations on profile segment k. creases: {k: weight} for the edges running along the length at profile point k.
    ring_creases: {station index: weight} creases the ring's edges across the upper body (profile segments 4-6), for
    crisp glass edges (windscreen base and top) that a subdivision would otherwise round off.
    Returns a Mesh (not yet an object)."""
    m = Mesh(); bm = m.bm
    rings = []
    for y in stations_y:
        half = section(y); n = len(half)
        full = [(x, z) for x, z in half] + [(-x, z) for x, z in reversed(half[1:-1])]
        rings.append([bm.verts.new((x, y, z)) for x, z in full])
    n = len(section(stations_y[0])); N = 2 * n - 2
    def seg_of(j):          # ring index j -> (profile segment k, side)
        if j < n - 1: return j, 1
        return N - 1 - j, -1
    for i in range(len(rings) - 1):
        a, b = rings[i], rings[i + 1]; ym = (stations_y[i] + stations_y[i + 1]) / 2
        for j in range(N):
            jn = (j + 1) % N
            f = bm.faces.new((a[j], a[jn], b[jn], b[j]))
            k, side = seg_of(j)
            slot, cell = m.part(zone(ym, k, side)); m.paint([f], slot, cell)
    if end_caps:
        for ring, ysgn in ((rings[0], -1), (rings[-1], 1)):
            c = sum((v.co for v in ring), Vector()) / len(ring)
            cv = bm.verts.new(c)
            for j in range(N):
                f = bm.faces.new((ring[j], ring[(j + 1) % N], cv) if ysgn > 0 else (ring[(j + 1) % N], ring[j], cv))
                slot, cell = m.part(cap_what); m.paint([f], slot, cell)       # end caps: body colour (bumper faces)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if creases or cap_crease or ring_creases:
        cl = bm.edges.layers.float.get("crease_edge") or bm.edges.layers.float.new("crease_edge")
        for ri, w in (ring_creases or {}).items():
            ring = rings[ri]
            for j in range(N):
                k, _ = seg_of(j)
                if k >= ring_from:
                    e = bm.edges.get((ring[j], ring[(j + 1) % N]))
                    if e: e[cl] = w
        for ring in (rings[0], rings[-1]):                    # the end rings: flatter front and rear faces
            for j in range(N):
                e = bm.edges.get((ring[j], ring[(j + 1) % N]))
                if e and cap_crease: e[cl] = cap_crease
        for i in range(len(rings) - 1):
            for k, w in creases.items():
                for j in (k, N - k if k else 0):
                    e = bm.edges.get((rings[i][j % N], rings[i + 1][j % N]))
                    if e: e[cl] = w
    return m

def subdivide(o, levels=1):
    mod = o.modifiers.new("subd", "SUBSURF"); mod.levels = levels; mod.render_levels = levels; mod.use_creases = True
    mod.uv_smooth = "NONE"                      # palette cells must stay at their cell centres
    bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="subd")
    return o

def weighted_normals(o, weight=50):
    """Weighted Normal modifier (face-area weighting, keep sharp): large flat panels shade flat and edges stay crisp,
    instead of the soft, inflated shading of plain smooth normals (technique from proyecto26 hard-surface bevel_stack)."""
    mod = o.modifiers.new("wnormal", "WEIGHTED_NORMAL"); mod.weight = weight; mod.keep_sharp = True; mod.mode = "FACE_AREA"
    bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="wnormal")
    return o

def transfer_normals(o, source, max_dist=0.009, min_dot=0.9):
    """Shade the cut body with the normals of the uncut smooth surface: the slivers a cut leaves behind then no longer
    show up as dents and zig-zag reflections. Recess walls, lips and wheel openings keep their own normals."""
    sm = source.data; sm.calc_loop_triangles(); tris_ = [tuple(t.vertices) for t in sm.loop_triangles]
    cn = [tuple(sm.corner_normals[l].vector) for l in range(len(sm.loops))]; tl = [tuple(t.loops) for t in sm.loop_triangles]
    vs = [v.co.copy() for v in sm.vertices]; bvh = BVHTree.FromPolygons(vs, tris_)
    me = o.data; out = [tuple(c.vector) for c in me.corner_normals]; used = 0
    from mathutils.interpolate import poly_3d_calc
    for p in me.polygons:
        for l in p.loop_indices:
            co = me.vertices[me.loops[l].vertex_index].co; q = co.lerp(p.center, 0.03)      # stay on this face's side of an edge
            loc, nn, i, d = bvh.find_nearest(q, max_dist)
            if loc is None or nn.dot(p.normal) < min_dot: continue
            w = poly_3d_calc([vs[k] for k in tris_[i]], loc); n = Vector((0, 0, 0))
            for wk, lk in zip(w, tl[i]): n += Vector(cn[lk]) * wk
            if n.length > 0.1 and n.normalized().dot(p.normal) > 0.75: out[l] = tuple(n.normalized()); used += 1
    me.normals_split_custom_set(out); print(f"NORMALS transferred {used}/{len(out)}"); return o

def take_faces(o, cells, y_min, mesh, slot_of):
    """Move the faces painted with the given palette cells (lamps cut into the body) to a lamp mesh, slot by slot."""
    bm = bmesh.new(); bm.from_mesh(o.data); uv = bm.loops.layers.uv.verify(); gone = []; seen = {}
    for f in bm.faces:
        if f.material_index != DETAIL or f.calc_center_median().y < y_min: continue
        for c in cells:
            if (f.loops[0][uv].uv - Vector(cell_uv(c))).length < 0.01:
                vs = [seen.setdefault((v.index, c), None) or seen.__setitem__((v.index, c), mesh.bm.verts.new(v.co)) or seen[(v.index, c)] for v in f.verts]
                g = mesh.bm.faces.new(vs); g.smooth = True; mesh.paint([g], slot_of(c, f.calc_center_median().x), c); gone.append(f); break
    bmesh.ops.delete(bm, geom=gone, context="FACES"); bm.to_mesh(o.data); bm.free(); return len(gone)

def smooth_shading(o, angle=40):
    o.data.shade_smooth()
    try:
        bpy.context.view_layer.objects.active = o; bpy.ops.object.shade_auto_smooth(angle=math.radians(angle))
    except Exception:
        pass
    return o

# ------------------------------------------------------------------ surface projection
class Surface:
    """Ray casts onto a finished body, for parts that must sit on it."""
    def __init__(self, o):
        dg = bpy.context.evaluated_depsgraph_get(); self.o = o
        if any(p.material_index == LENS for p in o.data.polygons):      # clear lamp lenses do not carry parts
            self.bvh = BVHTree.FromPolygons([v.co.copy() for v in o.data.vertices], [tuple(p.vertices) for p in o.data.polygons if p.material_index != LENS])
        else:
            self.bvh = BVHTree.FromObject(o, dg)
    def hit(self, origin, direction):
        loc, nrm, idx, d = self.bvh.ray_cast(Vector(origin), Vector(direction).normalized(), 60.0)
        return (loc, nrm) if loc is not None else (None, None)

def patch(m, surf, outline, direction, what, proud=0.004, depth=0.0, grid=4, from_dist=20.0):
    """A patch of the body surface: outline [(u, w)] in the plane perpendicular to `direction` ((u, w) are the two other
    axes: x and z for a front/rear direction, y and z for a side direction), filled with a small grid, every vertex
    ray-cast onto the body and lifted `proud` along the hit normal (plus `depth` extra for a raised part with sides).
    Returns the new verts, or [] when the outline misses the body."""
    d = Vector(direction).normalized()
    axis = max(range(3), key=lambda i: abs(d[i])); others = [i for i in range(3) if i != axis]
    # fan-triangulated grid inside the outline: rows between the outline's min/max of w, clipped by the polygon
    us = [p[0] for p in outline]; ws = [p[1] for p in outline]
    wmin, wmax = min(ws), max(ws)
    def span(w):
        xs = []
        for (u0, w0), (u1, w1) in zip(outline, outline[1:] + outline[:1]):
            if (w0 <= w <= w1) or (w1 <= w <= w0):
                if abs(w1 - w0) < 1e-9: xs += [u0, u1]
                else: xs.append(u0 + (u1 - u0) * (w - w0) / (w1 - w0))
        return (min(xs), max(xs)) if xs else None
    rows = []
    for r in range(grid + 1):
        w = wmin + (wmax - wmin) * r / grid
        w = min(max(w, wmin + 1e-4), wmax - 1e-4)
        sp = span(w)
        if not sp: continue
        rows.append([(sp[0] + (sp[1] - sp[0]) * c / grid, w) for c in range(grid + 1)])
    verts_rows = []
    for row in rows:
        vr = []
        for u, w in row:
            o = [0.0, 0.0, 0.0]; o[others[0]] = u; o[others[1]] = w; o[axis] = -d[axis] * from_dist
            loc, nrm = surf.hit(o, d)
            if loc is None: return []
            vr.append(loc + nrm * proud)
        verts_rows.append(vr)
    bm = m.bm; new = []
    grid_v = [[bm.verts.new(p) for p in row] for row in verts_rows]
    for a, b in zip(grid_v, grid_v[1:]):
        for c in range(len(a) - 1):
            new.append(bm.faces.new((a[c], a[c + 1], b[c + 1], b[c])))
    if depth > 0:                                # extrude outward to give the part a lip
        ext = bmesh.ops.extrude_face_region(bm, geom=new)
        moved = [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]
        for v in moved: v.co += -d * depth
    vs = [v for row in grid_v for v in row]
    _face_out(list({f for v in vs for f in v.link_faces}), d, depth > 0, bm)
    slot, cell = m.part(what); m.paint(vs if depth == 0 else list({v for f in {f for v in vs for f in v.link_faces} for v in f.verts}), slot, cell)
    return vs

def _face_out(faces, d, closed, bm):
    """Open patches: every face looks back toward the ray origin (-d); recalc_face_normals picks an arbitrary side on an
    open surface and once flipped a vehicle's tail lamps. Closed (extruded) parts: consistent outward normals."""
    if closed:
        bmesh.ops.recalc_face_normals(bm, faces=faces); return
    for f in faces:
        f.normal_update()
        if f.normal.dot(-d) < 0: f.normal_flip()

def patch_radial(m, surf, axis_xy, outline_tz, what, proud=0.006, grid=6, slot=None, flutes=0.0):
    """A patch that wraps round a corner: outline [(theta_deg, z)] around a vertical axis at axis_xy inside the body
    (theta 0 = +X, -90 = front (-Y), +90 = rear (+Y)); every grid point is ray-cast horizontally from 3 m out toward the
    axis and lifted `proud` along the hit normal. Faces look away from the axis. Returns the verts ([] on a miss)."""
    ts = [p[0] for p in outline_tz]; zs = [p[1] for p in outline_tz]
    def span(z):
        xs = []
        for (t0, z0), (t1, z1) in zip(outline_tz, outline_tz[1:] + outline_tz[:1]):
            if (z0 <= z <= z1) or (z1 <= z <= z0):
                xs += [t0, t1] if abs(z1 - z0) < 1e-9 else [t0 + (t1 - t0) * (z - z0) / (z1 - z0)]
        return (min(xs), max(xs)) if xs else None
    zmin, zmax = min(zs), max(zs); rows = []
    for r in range(grid + 1):
        z = min(max(zmin + (zmax - zmin) * r / grid, zmin + 1e-4), zmax - 1e-4); sp = span(z)
        if not sp: continue
        rows.append([(sp[0] + (sp[1] - sp[0]) * c / grid, z) for c in range(grid + 1)])
    ax = Vector((axis_xy[0], axis_xy[1], 0.0)); pts = []
    for row in rows:
        pr = []
        for i_c, (t, z) in enumerate(row):
            dvec = Vector((math.cos(math.radians(t)), math.sin(math.radians(t)), 0.0))
            o = ax + dvec * 3.0; o.z = z
            loc, nrm = surf.hit(o, -dvec)
            if loc is None: return []
            pr.append(loc + nrm * (proud + (flutes if i_c % 2 else 0.0)))     # flutes: ribbed reflector behind a clear lamp
        pts.append(pr)
    bm = m.bm; gv = [[bm.verts.new(p) for p in row] for row in pts]; faces = []
    for a, b in zip(gv, gv[1:]):
        for c in range(len(a) - 1): faces.append(bm.faces.new((a[c], a[c + 1], b[c + 1], b[c])))
    for f in faces:
        f.normal_update(); c = f.calc_center_median(); out = Vector((c.x - ax.x, c.y - ax.y, 0.0))
        if f.normal.dot(out) < 0: f.normal_flip()
    vs = [v for row in gv for v in row]
    sl, cell = m.part(what); m.paint(vs, sl if slot is None else slot, cell); return vs

def lamp_bowl(refl, bulb, surf, origin, direction, r, depth, bulb_slot, seg=16, bulb_r=0.3):
    """A round reflector: a parabolic chrome dish standing on the lamp's floor, open toward the viewer, with a small bulb
    in its centre (emissive lamp slot). `direction` is the ray toward the body."""
    loc, nrm = surf.hit(origin, direction)
    if loc is None: print("WARNING lamp bowl missed"); return
    d = Vector(direction).normalized(); ax = (nrm * 0.5 - d * 0.5).normalized()
    a = ax.cross(Vector((0, 0, 1))).normalized(); b = ax.cross(a).normalized()
    c0 = loc + ax * 0.002; bm = refl.bm; rings = []
    for t in (1.0, 0.8, 0.52, 0.24):
        rings.append([bm.verts.new(c0 + ax * (depth * t * t) + (a * math.cos(2 * math.pi * i / seg) + b * math.sin(2 * math.pi * i / seg)) * r * t) for i in range(seg)])
    fs = [bm.faces.new((p_[i], p_[(i + 1) % seg], q_[(i + 1) % seg], q_[i])) for p_, q_ in zip(rings, rings[1:]) for i in range(seg)] + [bm.faces.new(rings[-1])]
    for f in fs:
        f.normal_update()
        if f.normal.dot(ax) < 0: f.normal_flip()
        f.smooth = True
    refl.paint(fs, DETAIL, "silver"); refl.paint(fs[-1 - seg:], DETAIL, "flute")
    n = 8; tip = c0 + ax * depth * 0.62; br = r * bulb_r
    base = [bulb.bm.verts.new(c0 + ax * depth * 0.12 + (a * math.cos(2 * math.pi * i / n) + b * math.sin(2 * math.pi * i / n)) * br) for i in range(n)]
    mid = [bulb.bm.verts.new(v.co + ax * depth * 0.34 - (v.co - c0 - ax * depth * 0.12) * 0.25) for v in base]; top = bulb.bm.verts.new(tip)
    bf = [bulb.bm.faces.new((base[i], base[(i + 1) % n], mid[(i + 1) % n], mid[i])) for i in range(n)] + [bulb.bm.faces.new((mid[i], mid[(i + 1) % n], top)) for i in range(n)]
    for f in bf:
        f.normal_update()
        if f.normal.dot(f.calc_center_median() - (c0 + ax * depth * 0.2)) < 0: f.normal_flip()
        f.smooth = True
    bulb.paint(bf, bulb_slot, "head")

def cut_and_zone(o, cuts, regions):
    """Exact boundaries on a finished body: bisect it with planes (cuts: [{"axis": "x"|"y"|"z", "value": v}]), then give
    faces inside a region the region's part (regions: [{"what": cell or "paint"/"glass", "y_lt"/"y_gt"/"z_lt"/"z_gt"/
    "x_abs_lt": v}]). Used for black bumpers, cladding and similar parts that end on crisp lines."""
    bm = bmesh.new(); bm.from_mesh(o.data); uv = bm.loops.layers.uv.verify()
    for c in cuts:
        n = {"x": (1, 0, 0), "y": (0, 1, 0), "z": (0, 0, 1)}[c["axis"]]; co = [0.0, 0.0, 0.0]; co["xyz".index(c["axis"])] = c["value"]
        bmesh.ops.bisect_plane(bm, geom=list(bm.verts) + list(bm.edges) + list(bm.faces), plane_co=co, plane_no=n)
    tmp = Mesh(); tmp.bm.free(); tmp.bm = bm; tmp.uv = uv
    for f in bm.faces:
        c = f.calc_center_median()
        for r in regions:
            if all(((k == "y_lt" and c.y < v) or (k == "y_gt" and c.y > v) or (k == "z_lt" and c.z < v) or (k == "z_gt" and c.z > v) or
                    (k == "x_abs_lt" and abs(c.x) < v) or (k == "x_abs_gt" and abs(c.x) > v) or k in ("what", "only_paint")) for k, v in r.items()):
                if r.get("only_paint", True) and f.material_index != PAINT: break
                sl, cell = tmp.part(r["what"]); tmp.paint([f], sl, cell); break
    bm.to_mesh(o.data); bm.free(); return o

_VIEW = {"side": (1, 2), "front": (0, 2), "rear": (0, 2), "top": (0, 1)}

def round_poly(pts, r, n=2):
    """Round every corner of a convex polygon with radius about r (n segments); shorter sides limit the radius."""
    if r <= 0: return [tuple(q) for q in pts]
    out = []; N = len(pts)
    for i in range(N):
        a, b, c = Vector(pts[i - 1]), Vector(pts[i]), Vector(pts[(i + 1) % N])
        ta, tc = (a - b), (c - b); turn = math.pi - ta.angle(tc)
        if turn < math.radians(12): out.append(tuple(b)); continue
        cut = min(r * math.tan(turn / 2), ta.length * 0.45, tc.length * 0.45); p0, p1 = b + ta.normalized() * cut, b + tc.normalized() * cut
        for k in range(n + 1):                               # quadratic arc through the corner
            t = k / n; out.append(tuple(p0 * (1 - t) ** 2 + b * 2 * t * (1 - t) + p1 * t ** 2))
    return out

def cut_polys(o, polys, dissolve=0.0, dissolve_y=(-99, 99)):
    """True cut-lines on a finished body: each convex polygon is projected onto the body from one view and cut into its
    faces, so windows, grilles and recesses have their own outline and lie flush, whatever the mesh underneath.
    poly: {"view": "side" | "front" | "rear" | "top", "pts": [[u, w], ...] (side: y, z; front/rear: x, z; top: x, y),
    "what": part or "hole", "proud": metres (negative = recessed, with walls), "sides": [1, -1], "mirror": bool}, or a
    clipped box {"box": {"y_lt": v, "z_lt": v, ...}, "what", "proud"}. Only faces still inside are cut further."""
    bm = bmesh.new(); bm.from_mesh(o.data); uv = bm.loops.layers.uv.verify()
    tmp = Mesh(); tmp.bm.free(); tmp.bm = bm; tmp.uv = uv
    def clip(faces, co, no):
        """Keep the part of `faces` on the +no side of the plane."""
        if not faces: return []
        geom = list({e for f in faces for e in f.edges}) + list({v for f in faces for v in f.verts}) + faces
        res = bmesh.ops.bisect_plane(bm, geom=geom, dist=1e-5, plane_co=co, plane_no=no)
        co, no = Vector(co), Vector(no)
        return [f for f in {g for g in res["geom"] if isinstance(g, bmesh.types.BMFace) and g.is_valid} if (f.calc_center_median() - co).dot(no) > 0]
    def finish(faces, p):
        if not faces: print(f"WARNING cut {p.get('what')} missed the body: {p.get('pts') or p.get('box')}"); return
        if p["what"] == "hole":
            bmesh.ops.delete(bm, geom=faces, context="FACES"); return
        pr = p.get("proud", 0.0)
        if pr:
            nrm = {}
            for f in faces:
                f.normal_update()
                for v in f.verts: nrm[v.co.copy().freeze()] = nrm.get(v.co.copy().freeze(), Vector()) + f.normal * f.calc_area()
            slot, cell = tmp.part(p["what"])
            ext = bmesh.ops.extrude_face_region(bm, geom=faces)["geom"]
            moved = [g for g in ext if isinstance(g, bmesh.types.BMVert)]
            cover = [f for f in faces if f.is_valid]
            for f in cover:                                    # the extrusion may turn the old skin inside out
                f.normal_update(); near = nrm.get(f.verts[0].co.copy().freeze())
                if near is not None and f.normal.dot(near) < 0: f.normal_flip()
            if p.get("cover"): sl_, ce_ = tmp.part(p["cover"]); tmp.paint(cover, sl_, ce_)     # the old skin stays as a lens
            else: bmesh.ops.delete(bm, geom=cover, context="FACES_ONLY")
            faces = list({f for v in moved for f in v.link_faces} - set(cover if p.get("cover") else []))
            for v in moved: v.co = v.co + nrm[v.co.copy().freeze()].normalized() * pr
        for f in faces: f.normal_update()
        slot, cell = tmp.part(p["what"]); tmp.paint(faces, slot, cell)
    for p in polys:
        bm.faces.ensure_lookup_table()
        if "select" in p:                                      # everything already painted as one part, as a single region
            cu = cell_uv(p["select"]); a0, a1 = p.get("y", (-99, 99))
            faces = [f for f in bm.faces if f.material_index == DETAIL and (f.loops[0][uv].uv - Vector(cu)).length < 0.01 and a0 < f.calc_center_median().y < a1]
            finish(faces, p); continue
        if "box" in p:
            faces = [f for f in bm.faces if f.material_index == PAINT or not p.get("only_paint", True)]
            for k, v in p["box"].items():                    # only faces that reach into the box are cut at all
                i_ = "xyz".index(k[0]); faces = [f for f in faces if (max(q.co[i_] for q in f.verts) > v if k.endswith("gt") else min(q.co[i_] for q in f.verts) < v)]
            for k, v in p["box"].items():
                ax = "xyz".index(k[0]); co = [0, 0, 0]; co[ax] = v; no = [0, 0, 0]; no[ax] = 1 if k.endswith("gt") else -1
                faces = clip(faces, co, no)
            finish(faces, p); continue
        view = p["view"]; a, b = _VIEW[view]
        for s in (p.get("sides", [1, -1]) if view == "side" or p.get("mirror") else [1]):
            pts = [(u * (s if p.get("mirror") else 1), w) for u, w in round_poly(p["pts"], p.get("round", 0.0))]
            if sum(x0 * y1 - x1 * y0 for (x0, y0), (x1, y1) in zip(pts, pts[1:] + pts[:1])) < 0: pts.reverse()
            for f in bm.faces: f.normal_update()
            lim = p.get("min_facing", 0.2)
            face_ok = {"side": lambda n: n.x * s > lim, "front": lambda n: n.y < -lim, "rear": lambda n: n.y > lim, "top": lambda n: n.z > lim}[view]
            if p["what"] == "hole":
                faces = clip([f for f in bm.faces if any(v.co.x * s > p["x_min"] for v in f.verts)], (s * p["x_min"], 0, 0), (s, 0, 0))
            else:
                faces = [f for f in bm.faces if face_ok(f.normal)]
                if p.get("only"):                              # a band inside a part that is already cut (lamp sections)
                    cu = Vector(cell_uv(p["only"])); faces = [f for f in faces if f.material_index == DETAIL and (f.loops[0][uv].uv - cu).length < 0.01]
            u0, u1, w0, w1 = min(q[0] for q in pts), max(q[0] for q in pts), min(q[1] for q in pts), max(q[1] for q in pts)
            faces = [f for f in faces if max(v.co[a] for v in f.verts) > u0 and min(v.co[a] for v in f.verts) < u1 and
                     max(v.co[b] for v in f.verts) > w0 and min(v.co[b] for v in f.verts) < w1]
            for (x0, y0), (x1, y1) in zip(pts, pts[1:] + pts[:1]):
                co = [0, 0, 0]; co[a], co[b] = x0, y0; no = [0, 0, 0]; no[a], no[b] = -(y1 - y0), x1 - x0
                faces = clip(faces, co, Vector(no).normalized())
            finish(faces, p)
    # near-flat areas do not need the grid the cuts left behind; then no n-gons (they shade as spikes on curved panels)
    if dissolve:
        a0, a1 = dissolve_y                                   # the curved ends keep their grid: long triangles shade badly there
        vs = [v for v in bm.verts if a0 < v.co.y < a1]
        bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(dissolve), use_dissolve_boundaries=False, verts=vs, edges=[e for e in bm.edges if all(a0 < v.co.y < a1 for v in e.verts)], delimit={"MATERIAL", "UV"})
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4], quad_method="BEAUTY", ngon_method="BEAUTY")
    for e in bm.edges:                                        # part boundaries are real edges: do not blend shading across them
        if len(e.link_faces) == 2:
            f, g = e.link_faces
            if f.material_index != g.material_index or (f.loops[0][uv].uv - g.loops[0][uv].uv).length > 0.02: e.smooth = False
    bm.to_mesh(o.data); bm.free(); return o

def resample(path, step=0.035):
    """Extra points along a path, so a ribbon laid on a curved panel does not dip below it between two points."""
    out = [tuple(path[0])]
    for (u0, w0), (u1, w1) in zip(path, path[1:]):
        n = max(1, int(math.ceil(math.hypot(u1 - u0, w1 - w0) / step)))
        out += [(u0 + (u1 - u0) * k / n, w0 + (w1 - w0) * k / n) for k in range(1, n + 1)]
    return out

def strip(m, surf, path, direction, width, what, proud=0.0015):
    """A thin ribbon (panel gap, trim line, chrome strip) along a path [(u, w)] projected onto the body."""
    d = Vector(direction).normalized(); axis = max(range(3), key=lambda i: abs(d[i])); others = [i for i in range(3) if i != axis]
    pts = []
    for u, w in path:
        o = [0.0, 0.0, 0.0]; o[others[0]] = u; o[others[1]] = w; o[axis] = -d[axis] * 20.0   # from well outside any vehicle
        loc, nrm = surf.hit(o, d)
        if loc is not None: pts.append((loc, nrm))
    if len(pts) < 2: return []
    bm = m.bm; left, right = [], []
    for i, (p, n) in enumerate(pts):
        t = (pts[min(i + 1, len(pts) - 1)][0] - pts[max(i - 1, 0)][0]).normalized()
        side = n.cross(t).normalized() * (width / 2)
        left.append(bm.verts.new(p + n * proud + side)); right.append(bm.verts.new(p + n * proud - side))
    for i in range(len(pts) - 1):
        bm.faces.new((left[i], left[i + 1], right[i + 1], right[i]))
    vs = left + right
    _face_out(list({f for v in vs for f in v.link_faces}), d, False, bm)
    slot, cell = m.part(what); m.paint(vs, slot, cell); return vs

# ------------------------------------------------------------------ wheels
def wheel(name, x, y, radius, width, mats, style="alloy", spokes=5, seg=16):
    """Tyre with tread blocks and rounded sidewalls + a rim (alloy spokes, steel with cover, or plain steel). Origin at
    the hub, axle along X; +X side of the object is the outer face for a left wheel, mirrored for a right one."""
    m = Mesh(); bm = m.bm; side = 1 if x >= 0 else -1
    hw = width / 2; rim_r = radius * 0.62
    # tyre: lathe of a profile (r, axial) around X; tread alternates groove depth for blocks
    prof = [(rim_r, -hw * 0.92), (radius * 0.90, -hw), (radius * 0.985, -hw * 0.86), (radius, -hw * 0.55),
            (radius, hw * 0.55), (radius * 0.985, hw * 0.86), (radius * 0.90, hw), (rim_r, hw * 0.92)]
    if style == "cover":                                     # square-shouldered economy tyre, rounder outline
        seg = 28
        prof = [(rim_r, -hw * 0.80), (radius * 0.80, -hw), (radius * 0.965, -hw * 0.90), (radius, -hw * 0.74),
                (radius, hw * 0.74), (radius * 0.965, hw * 0.90), (radius * 0.80, hw), (rim_r, hw * 0.80)]
    rings = []
    for i in range(seg):
        a = 2 * math.pi * i / seg; groove = 0.0 if i % 2 == 0 else (0.0025 if style == "cover" else 0.007)
        ring = []
        for k, (r, ax) in enumerate(prof):
            rr = r - (groove if k in (3, 4) else 0.0)
            ring.append(bm.verts.new((ax * side, rr * math.cos(a), rr * math.sin(a))))
        rings.append(ring)
    tyre_faces = []
    for i in range(seg):
        a, b = rings[i], rings[(i + 1) % seg]
        for k in range(len(prof) - 1):
            tyre_faces.append(bm.faces.new((a[k], b[k], b[k + 1], a[k + 1])))
    if side < 0:                                             # the profile is mirrored for right wheels: flip back outward
        for f in tyre_faces: f.normal_flip()
    m.paint(tyre_faces, DETAIL, "tyre")
    # rim face (outer side) and barrel
    out = side * hw * 0.80
    if style == "cover":        # silver plastic wheel cover: domed face, ring of slots near the rim, small centre cap
        def ring(r, ax, n=24): return [bm.verts.new((ax * side, r * math.cos(2 * math.pi * i / n), r * math.sin(2 * math.pi * i / n))) for i in range(n)]
        o0 = hw * 0.80; rs = [ring(rim_r * 1.03, o0 - 0.004), ring(rim_r * 0.965, o0 + 0.009), ring(rim_r * 0.62, o0 + 0.005), ring(rim_r * 0.30, o0 - 0.014), ring(rim_r * 0.24, o0 - 0.010)]   # lip, dished face, flat cap
        fs = []
        for ra_, rb_ in zip(rs, rs[1:]):
            for i in range(24): fs.append(bm.faces.new((ra_[i], ra_[(i + 1) % 24], rb_[(i + 1) % 24], rb_[i])))
        fs.append(bm.faces.new(rs[-1]))
        slots = []
        for k in range(12):                                  # tapered slots between the spokes
            a = 2 * math.pi * (k + 0.5) / 12; q = []
            for r, da, ax in ((0.64, -0.07, 0.0065), (0.90, -0.13, 0.0098), (0.90, 0.13, 0.0098), (0.64, 0.07, 0.0065)):
                q.append(bm.verts.new(((o0 + ax) * side, rim_r * r * math.cos(a + da), rim_r * r * math.sin(a + da))))
            slots.append(bm.faces.new(q))
        for f in fs + slots:
            f.normal_update()
            if f.normal.x * side < 0: f.normal_flip()
        m.paint(fs, DETAIL, "silver"); m.paint(fs[72:96], DETAIL, "flute"); m.paint(slots, DETAIL, "tyre")      # shadow ring round the cap
        back = bm.faces.new([bm.verts.new((-hw * 0.45 * side, rim_r * 1.01 * math.cos(2 * math.pi * i / 12), rim_r * 1.01 * math.sin(2 * math.pi * i / 12))) for i in range(12)])
        back.normal_update()                                 # dark inner disc: no see-through ring from the other side
        if back.normal.x * side > 0: back.normal_flip()
        m.paint([back], DETAIL, "under")
    elif style == "alloy":
        rim = m.tube((out - side * 0.03, 0, 0), (out, 0, 0), rim_r * 1.02, "chrome", seg=16, caps=False)
        hub = m.tube((out, 0, 0), (out + side * 0.012, 0, 0), rim_r * 0.22, "rim", seg=8)
        for s_ in range(spokes):
            a = 2 * math.pi * s_ / spokes
            p0 = Vector((out + side * 0.006, rim_r * 0.20 * math.cos(a), rim_r * 0.20 * math.sin(a)))
            p1 = Vector((out + side * 0.002, rim_r * 0.95 * math.cos(a), rim_r * 0.95 * math.sin(a)))
            m.tube(p0, p1, rim_r * 0.075, "rim", seg=4, r2=rim_r * 0.10)
        m.tube((out - side * 0.004, 0, 0), (out - side * 0.002, 0, 0), rim_r * 0.94, "trim", seg=16)   # dark disc behind spokes
    elif style == "hubcap":     # pressed-steel wheel under a full plastic cover with radial slots (entry cars)
        m.tube((out - side * 0.02, 0, 0), (out, 0, 0), rim_r * 1.02, "rim", seg=16, caps=False)
        m.tube((out, 0, 0), (out + side * 0.016, 0, 0), rim_r * 0.97, "chrome", seg=16, r2=rim_r * 0.82)
        for s_ in range(8):
            a = 2 * math.pi * s_ / 8; c0 = Vector((out + side * 0.017, rim_r * 0.55 * math.cos(a), rim_r * 0.55 * math.sin(a)))
            c1 = Vector((out + side * 0.017, rim_r * 0.88 * math.cos(a), rim_r * 0.88 * math.sin(a)))
            m.tube(c0, c1, rim_r * 0.045, "trim", seg=4)
        m.tube((out + side * 0.016, 0, 0), (out + side * 0.026, 0, 0), rim_r * 0.24, "rim", seg=8)
    elif style == "steel_cover":
        m.tube((out - side * 0.02, 0, 0), (out, 0, 0), rim_r * 1.02, "rim", seg=16, caps=False)
        cover = m.tube((out, 0, 0), (out + side * 0.018, 0, 0), rim_r * 0.96, "chrome", seg=16, r2=rim_r * 0.75)
        m.tube((out + side * 0.018, 0, 0), (out + side * 0.024, 0, 0), rim_r * 0.20, "trim", seg=8)
    else:   # plain steel (trucks, buses, utility): dished disc, ring of holes as dark dots, hub
        m.tube((out - side * 0.03, 0, 0), (out, 0, 0), rim_r * 1.02, "rim", seg=20, r2=rim_r * 0.9)
        m.tube((out, 0, 0), (out + side * 0.03, 0, 0), rim_r * 0.35, "chrome", seg=10, r2=rim_r * 0.25)
        for s_ in range(8):
            a = 2 * math.pi * s_ / 8
            c = Vector((out + side * 0.002, rim_r * 0.62 * math.cos(a), rim_r * 0.62 * math.sin(a)))
            m.tube(c, c + Vector((side * 0.003, 0, 0)), rim_r * 0.08, "trim", seg=6)
    o = m.obj(name, [mats[DETAIL]]); o.location = (x, y, radius)
    for p in o.data.polygons: p.material_index = 0
    smooth_shading(o, 50)
    return o

# ------------------------------------------------------------------ people
def seated_person(m, hip, bar, floor, shirt="shirt", lean=0.05, cap=None, long_sleeves=False):
    """Seated driver (original, project palette): torso, neck, head with hair or a cap, arms to a wheel or bar
    (hands at hip x +- bar[0]), legs to the floor."""
    hx, hy, hz = hip
    sh = (hx, hy - 0.02 - lean, hz + 0.52)
    m.tube(hip, sh, 0.14, shirt, seg=8, r2=0.17)
    m.tube(sh, (hx, sh[1] - 0.01, sh[2] + 0.08), 0.045, "skin", seg=6)
    head = (hx, sh[1] - 0.02, sh[2] + 0.18)
    m.ball(head, 0.095, "skin", (0.9, 1.0, 1.1), u=8, v=5)
    m.ball((hx, head[1] + 0.012, head[2] + 0.045), 0.092, cap or "trim", (0.95, 1.0, 0.7), u=8, v=4)
    for s in (1, -1):
        shoulder = (hx + s * 0.17, sh[1], sh[2] - 0.03); hand = (hx + s * bar[0], bar[1], bar[2])
        elbow = ((shoulder[0] + hand[0]) / 2 + s * 0.05, (shoulder[1] + hand[1]) / 2, (shoulder[2] + hand[2]) / 2 - 0.08)
        m.tube(shoulder, elbow, 0.05, shirt, seg=6); m.tube(elbow, hand, 0.04, shirt if long_sleeves else "skin", seg=6)
        if long_sleeves: m.ball(hand, 0.042, "skin", u=6, v=4)
        knee = (hx + s * 0.14, hy - 0.40, hz + 0.06); foot = (hx + s * 0.13, hy - 0.50, floor + 0.05)
        m.tube((hx + s * 0.10, hy, hz), knee, 0.07, "pants", seg=6); m.tube(knee, foot, 0.05, "pants", seg=6)
        m.box((foot[0] - 0.045, foot[1] - 0.15, floor), (foot[0] + 0.045, foot[1] + 0.03, floor + 0.05), "seat")

# ------------------------------------------------------------------ objects, LODs, export
def join(objs, name):
    objs = [o for o in objs if o]
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]; bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = name; o.data.name = name; return o

def copy_obj(o, name, world=True):
    c = o.copy(); c.data = o.data.copy(); c.name = name; bpy.context.scene.collection.objects.link(c)
    if world: c.data.transform(c.matrix_world); c.matrix_world.identity()
    return c

def decimate(o, ratio):
    d = o.modifiers.new("dec", "DECIMATE"); d.ratio = ratio
    bpy.context.view_layer.objects.active = o; bpy.ops.object.modifier_apply(modifier="dec"); return o

def tris(o):
    me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    return sum(len(p.vertices) - 2 for p in me.polygons)

def export_fbx(root, path):
    bpy.ops.object.select_all(action="DESELECT")
    for o in [root] + list(root.children_recursive): o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"EMPTY", "MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_mesh_modifiers=True,
                             add_leaf_bones=False, bake_anim=False)
