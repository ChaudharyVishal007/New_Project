"""
Spec-driven builder for cars, SUVs and small vans (vehicle pipeline). Everything comes from the vehicle's JSON spec
(Tools/Vehicles/specs/<id>.json): dimensions, wheel layout, body curves, glazing zones, lights, details, interior.

Body: a lofted cage (half cross-section per station: underbody, sill, lower door, shoulder, beltline, roof edge, roof)
with wheel arches cut into the side bottom line, creased character lines, then one Catmull-Clark level for LOD0. Glass,
pillars, cladding and underbody are face zones of the same cage. Parts that must sit on the body (lamps, grille, plates,
panel gaps, handles) are ray-cast onto the finished surface.
"""
import math, bpy
from mathutils import Vector
import vehicle_kit as K

def clamp(v, a, b): return max(a, min(b, v))

def outline(o):
    """A spec outline: a list of [u, w] points, or {"circle": [cu, cw, r, n]} for round lamps."""
    if isinstance(o, dict) and "circle" in o:
        cu, cw, r, n = (o["circle"] + [14])[:4]
        return [(cu + r * math.cos(2 * math.pi * k / n), cw + r * math.sin(2 * math.pi * k / n)) for k in range(int(n))]
    return [tuple(p) for p in o]

def build(spec, mats, lampmats):
    D = spec["dimensions"]; Wh = spec["wheels"]; B = spec["body"]
    L, W, H = D["length"], D["width"], D["height"]
    yF, yR = -L / 2, L / 2
    R = Wh["radius"]; FA = yF + D["front_overhang"]; RA = FA + D["wheelbase"]
    top, hw, belt = K.curve(B["top"]), K.curve(B["half_width"]), K.curve(B["belt"])
    shoulder = K.curve(B["shoulder"]); roof_hw = K.curve(B["roof_half_width"])
    bot_c, bot_s = K.curve(B["bottom_centre"]), K.curve(B["bottom_side"])
    gap = B.get("arch_gap", 0.045); flare = B.get("arch_flare", 0.012)
    Ra = R + gap
    def arch(y):
        z = 0.0; f = 0.0
        for yw in (FA, RA):
            dy = abs(y - yw)
            if dy < Ra: z = max(z, R + math.sqrt(Ra * Ra - dy * dy))
            if dy < Ra + 0.12: f = max(f, 1.0 - max(0.0, dy - Ra * 0.6) / (Ra * 0.4 + 0.12))
        return z, clamp(f, 0.0, 1.0)

    def section(y):
        t, b_c = top(y), bot_c(y)
        az, af = arch(y)
        b_s = max(bot_s(y), az)
        w = hw(y) + flare * af
        g = clamp((t - belt(y)) / 0.25, 0.0, 1.0)              # 0 bonnet/boot, 1 full greenhouse
        z4 = min(belt(y), t - (0.05 + 0.05 * g))
        z5 = t - (0.025 + 0.045 * g)
        x5 = (w - 0.08) * (1 - g) + roof_hw(y) * g
        z3 = min(shoulder(y), z4 - 0.04)
        z2 = b_s + 0.08
        zs = [b_c, b_s, z2, z3, z4, z5, t - 0.006, t]
        for i in range(1, len(zs)):                             # strictly increasing heights, squeezed under the top
            zs[i] = max(zs[i], zs[i - 1] + 0.008)
        if zs[-1] > t + 1e-6:
            lo = zs[0]; s = (t - lo) / (zs[-1] - lo)
            zs = [lo + (z - lo) * s for z in zs]
        xs = [0.0, max(0.05, w - 0.12), w - 0.015, w, w - 0.02, min(x5, w - 0.025), min(x5, w - 0.025) * 0.5, 0.0]
        return list(zip(xs, zs))

    G = B["glazing"]
    def inr(y, ranges): return any(a <= y <= b for a, b in ranges)
    def zone(y, k, side):
        if k == 0: return "under"
        if k == 1: return B.get("sill", "paint")
        if k == 4:
            if inr(y, G.get("black_pillars", [])): return "trim"
            if inr(y, G["side"]): return "glass"
            return B.get("pillar", "paint")
        if k in (5, 6):
            if G["windscreen"][0] <= y <= G["windscreen"][1]: return "glass"
            if G["rear"][0] <= y <= G["rear"][1]: return "glass"
            if k == 5 and inr(y, G.get("side_upper", [])): return "glass"
            return B.get("roof", "paint")
        return "paint"

    extra = [FA + Ra * f for f in (-1, -0.85, -0.5, 0, 0.5, 0.85, 1)] + \
            [RA + Ra * f for f in (-1, -0.85, -0.5, 0, 0.5, 0.85, 1)] + \
            list(G["windscreen"]) + list(G["rear"]) + [v for r in G["side"] for v in r] + \
            [v for r in G.get("black_pillars", []) for v in r] + B.get("extra_stations", [])
    ys = K.stations(yF, yR, B.get("station_step", 0.11), extra)
    creases = {4: B.get("crease_belt", 0.7), 5: B.get("crease_roof", 0.35), 2: B.get("crease_sill", 0.5), 3: B.get("crease_shoulder", 0.15)}

    # crisp glass edges: crease the rings at the windscreen and rear-glass bounds (and any listed in the spec)
    rc = {}
    for y_, w_ in [(G["windscreen"][0], B.get("ring_crease", 0.85)), (G["windscreen"][1], B.get("ring_crease", 0.85)),
                   (G["rear"][0], B.get("ring_crease", 0.85)), (G["rear"][1], B.get("ring_crease", 0.85))] + [tuple(v) for v in B.get("ring_crease_at", [])]:
        if yF < y_ < yR:
            i_ = min(range(len(ys)), key=lambda i: abs(ys[i] - y_))
            if abs(ys[i_] - y_) < 0.03: rc[i_] = w_
    cage_mesh = K.loft(ys, section, zone, creases, cap_crease=B.get("cap_crease", 0.0), ring_creases=rc)
    cage = cage_mesh.obj("Cage", mats)
    body = K.copy_obj(cage, "BodyShell")
    K.subdivide(body, 1); K.smooth_shading(body, 35)
    surf = K.Surface(body)

    # ---- details ON the body (one mesh, joined into the body)
    m = K.Mesh(); Dt = spec.get("details", {})
    for g_ in Dt.get("grille", []):
        K.patch(m, surf, g_["outline"], (0, 1, 0), g_.get("what", "grille"), proud=0.003)
    for s_ in Dt.get("chrome_front", []):
        K.strip(m, surf, s_["path"], (0, 1, 0), s_.get("width", 0.012), "chrome", proud=0.004)
    for s_ in Dt.get("chrome_rear", []):
        K.strip(m, surf, s_["path"], (0, -1, 0), s_.get("width", 0.012), "chrome", proud=0.004)
    for w_ in Dt.get("windows", []):          # upright glazing (tailgates, bus ends) laid onto the surface
        vs = K.patch(m, surf, w_["outline"], (0, 1 if w_["end"] == "front" else -1, 0), "glass", proud=0.008, grid=8)
        if not vs: print(f"WARNING window patch at {w_['end']} missed the body")
    for p in Dt.get("plates", []):
        K.patch(m, surf, p["outline"], (0, 1 if p["end"] == "front" else -1, 0), "plate", proud=0.006, grid=2)
    for side in (1, -1):
        sx = (-1 if side > 0 else 1)                                 # ray direction toward the body from that side
        for path in Dt.get("panel_gaps", []):
            K.strip(m, surf, [(y, z) for y, z in path], (sx, 0, 0), 0.005, "trim", proud=0.0012)
        for h in Dt.get("handles", []):
            y, z = h
            K.patch(m, surf, [(y - 0.07, z - 0.012), (y + 0.07, z - 0.012), (y + 0.07, z + 0.012), (y - 0.07, z + 0.012)], (sx, 0, 0), "chrome", proud=0.006, grid=1)
        for cl in Dt.get("cladding_side", []):
            K.patch(m, surf, cl, (sx, 0, 0), "trim", proud=0.004, grid=3)
    for b_ in Dt.get("bumper_lower", []):
        K.patch(m, surf, b_["outline"], (0, 1 if b_["end"] == "front" else -1, 0), "trim", proud=0.004, grid=3)
    # black arch flares: a band around each wheel opening, just outside the arch line
    at = Dt.get("arch_trim")
    if at:
        for side in (1, -1):
            sx = -1 if side > 0 else 1
            for yw in (FA, RA):
                ra = Ra + at.get("offset", 0.025)
                path = [(yw + ra * math.cos(math.radians(a_)), R + ra * math.sin(math.radians(a_))) for a_ in range(180, -1, -12)]
                path = [(y, max(z, bot_s(y) + 0.02)) for y, z in path]
                K.strip(m, surf, path, (sx, 0, 0), at.get("width", 0.06), "trim", proud=0.006)
    # roof rails along the roof edges, on feet
    rr = Dt.get("roof_rails")
    if rr:
        for side in (1, -1):
            pts = []
            for y in (rr["y0"], (rr["y0"] + rr["y1"]) / 2, rr["y1"]):
                loc, _ = surf.hit((side * rr["x"], y, 4.0), (0, 0, -1))
                if loc is not None: pts.append((y, loc.z))
            if len(pts) == 3:
                zr = max(z for _, z in pts) + rr.get("h", 0.05)
                m.tube((side * rr["x"], rr["y0"], zr), (side * rr["x"], rr["y1"], zr), 0.016, "trim", seg=6)
                for y, z in pts: m.box((side * rr["x"] - 0.02, y - 0.04, z - 0.01), (side * rr["x"] + 0.02, y + 0.04, zr), "trim")
    # side steps under the doors
    ss = Dt.get("side_steps")
    if ss:
        for side in (1, -1):
            loc, _ = surf.hit((side * 3.0, (ss["y0"] + ss["y1"]) / 2, ss["z"] + 0.08), (-side, 0, 0))
            if loc is None: continue
            x0 = loc.x
            m.box((min(x0 - side * 0.10, x0 + side * ss.get("out", 0.05)), ss["y0"], ss["z"]), (max(x0 - side * 0.10, x0 + side * ss.get("out", 0.05)), ss["y1"], ss["z"] + 0.04), "trim")
    # spare wheel on the tailgate (off-roaders)
    sp = Dt.get("spare")
    if sp:
        loc, _ = surf.hit((0.0, 4.0, sp["z"]), (0, -1, 0))
        if loc is not None:
            y0 = loc.y + 0.02; r_ = sp["r"]
            m.tube((0, y0, sp["z"]), (0, y0 + sp["w"], sp["z"]), r_, "tyre", seg=16)
            m.tube((0, y0 + sp["w"], sp["z"]), (0, y0 + sp["w"] + 0.012, sp["z"]), r_ * 0.62, "rim", seg=12)
            m.tube((0, y0 - 0.02, sp["z"]), (0, y0, sp["z"]), 0.05, "trim", seg=6)
    # mirrors on the doors at the A-pillar base
    mi = Dt.get("mirror")
    if mi:
        for side in (1, -1):
            loc, nrm = surf.hit((side * 3.0, mi["y"], mi["z"]), (-side, 0, 0))
            if loc is None: continue
            x0 = loc.x
            m.box((x0 - side * 0.005, mi["y"] - 0.035, mi["z"] - 0.03), (x0 + side * 0.06, mi["y"] + 0.035, mi["z"] + 0.02), "trim")
            hx = x0 + side * (0.06 + mi["w"] / 2)
            m.box((hx - mi["w"] / 2, mi["y"] - 0.045, mi["z"] - mi["h"] / 2), (hx + mi["w"] / 2, mi["y"] + 0.045, mi["z"] + mi["h"] / 2), mi.get("what", "paint"), bevel=0.018, bevel_segments=2)
            m.box((hx - mi["w"] / 2 + 0.012, mi["y"] + 0.040, mi["z"] - mi["h"] / 2 + 0.012), (hx + mi["w"] / 2 - 0.012, mi["y"] + 0.048, mi["z"] + mi["h"] / 2 - 0.012), "chrome")
    # wipers lying at the windscreen base
    wp = Dt.get("wipers")
    if wp:
        for x0, x1 in wp["spans"]:
            a, _ = surf.hit((x0, wp["y"], 3.0), (0, 0, -1)); b, _ = surf.hit((x1, wp["y"] + wp.get("rise", 0.05), 3.0), (0, 0, -1))
            if a is not None and b is not None:
                m.tube(a + Vector((0, 0, 0.012)), b + Vector((0, 0, 0.012)), 0.006, "trim", seg=5)
    details = m.obj("Details", mats)

    # ---- interior (seen through the glass at LOD0)
    I = spec.get("interior", {})
    mi_ = K.Mesh()
    fl = I.get("floor", 0.30)
    for sx, sy in I.get("front_seats", []):
        mi_.box((sx - 0.24, sy - 0.25, fl + 0.20), (sx + 0.24, sy + 0.25, fl + 0.32), "seat", bevel=0.03)
        mi_.box((sx - 0.24, sy + 0.18, fl + 0.32), (sx + 0.24, sy + 0.30, fl + 0.85), "seat", bevel=0.03)
        mi_.box((sx - 0.10, sy + 0.20, fl + 0.85), (sx + 0.10, sy + 0.29, fl + 1.02), "seat", bevel=0.02)   # head rest
    rb = I.get("rear_bench")
    if rb:
        y0, w_ = rb["y"], rb["half_width"]
        mi_.box((-w_, y0 - 0.25, fl + 0.20), (w_, y0 + 0.22, fl + 0.32), "seat", bevel=0.03)
        mi_.box((-w_, y0 + 0.16, fl + 0.32), (w_, y0 + 0.28, fl + 0.82), "seat", bevel=0.03)
    db = I.get("dash")
    if db:
        mi_.box((-db["half_width"], db["y0"], db["z0"]), (db["half_width"], db["y1"], db["z1"]), "trim", bevel=0.02)
    sw = I.get("steering")
    if sw:
        mi_.torus(sw["c"], 0.17, 0.016, "trim", axis="Y", seg=14, rseg=5, tilt=math.radians(sw.get("tilt", 25)))
        mi_.tube(sw["c"], (sw["c"][0], sw["c"][1] - 0.22, sw["c"][2] - 0.12), 0.025, "trim", seg=6)
    dr = I.get("driver")
    if dr:
        K.seated_person(mi_, tuple(dr["hip"]), tuple(dr["hands"]), dr.get("floor", fl), shirt=dr.get("shirt", "shirt"))
    # inner trim: the cage's faces below the beltline and the roof, turned inward (stops the view through the far side)
    inner = K.copy_obj(cage, "Inner")
    import bmesh
    bm = bmesh.new(); bm.from_mesh(inner.data)
    kill = [f for f in bm.faces if f.material_index == K.GLASS or f.calc_center_median().z < fl + 0.1]
    bmesh.ops.delete(bm, geom=kill, context="FACES")
    for v in bm.verts: v.co = Vector((v.co.x * 0.965, v.co.y * 0.985, fl + (v.co.z - fl) * 0.975))
    bmesh.ops.reverse_faces(bm, faces=bm.faces)
    uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        f.material_index = K.DETAIL
        for l in f.loops: l[uv].uv = K.cell_uv("seat")
    bm.to_mesh(inner.data); bm.free()
    K.decimate(inner, I.get("inner_ratio", 0.5))         # only blocks the view through the far side: half is enough
    interior = mi_.obj("Interior", mats)

    # ---- lamps (four slots) ON the body: head 0, tail/brake 1, indicator left 2, right 3; bezels as chrome details
    lm = K.Mesh(); bz = K.Mesh(); Lg = spec["lights"]
    def lamp_patch(mesh, outline, end, what, proud, grid=3, side_dir=None):
        d = side_dir or (0, 1 if end == "front" else -1, 0)
        vs = K.patch(mesh, surf, outline, d, what, proud=proud, grid=grid)
        if not vs: print(f"WARNING lamp patch '{what}' at {end} missed the body: outline {outline}")
        return vs
    for side in (1, -1):
        def mx(pts): return [(side * x, z) for x, z in pts] if side > 0 else [(side * x, z) for x, z in reversed(pts)]
        ind = 2 if side > 0 else 3
        for key, slot, end, cell in (("head", 0, "front", "head"), ("tail", 1, "rear", "tail"), ("ind_front", ind, "front", "amber"), ("ind_rear", ind, "rear", "amber")):
            for ol in Lg.get(key, []):
                ol = outline(ol)
                vs = lamp_patch(lm, mx(ol), end, cell, 0.007)
                for f in {f for v in vs for f in v.link_faces}: f.material_index = slot
                if key in ("head", "tail") and Lg.get("bezel", 0.0) > 0:
                    e = Lg["bezel"]
                    c = (sum(p[0] for p in ol) / len(ol), sum(p[1] for p in ol) / len(ol))
                    big = [(c[0] + (x - c[0]) * (1 + e), c[1] + (z - c[1]) * (1 + e)) for x, z in ol]
                    lamp_patch(bz, mx(big), end, "chrome" if key == "head" else "trim", 0.0045)
        for ol in Lg.get("reverse", []):
            lamp_patch(bz, mx(outline(ol)), "rear", "head", 0.007)
        for y, z in Lg.get("side_repeater", []):
            vs = K.patch(lm, surf, [(y - 0.03, z - 0.012), (y + 0.03, z - 0.012), (y + 0.03, z + 0.012), (y - 0.03, z + 0.012)], ((-1 if side > 0 else 1), 0, 0), "amber", proud=0.006, grid=1)
            for f in {f for v in vs for f in v.link_faces}: f.material_index = ind
    lamps = lm.obj("Lamps", lampmats)
    bezels = bz.obj("Bezels", mats)

    # ---- wheels
    tf, tr = Wh["track_front"] / 2, Wh["track_rear"] / 2
    st = Wh.get("style", "alloy"); wd = Wh["width"]
    wheels = [K.wheel("Wheel_FL", tf, FA, R, wd, mats, st), K.wheel("Wheel_FR", -tf, FA, R, wd, mats, st),
              K.wheel("Wheel_RL", tr, RA, R, wd, mats, st), K.wheel("Wheel_RR", -tr, RA, R, wd, mats, st)]

    # ---- LOD0 body, LOD1 (cage, opaque glass, no interior), LOD2 (cage decimated + wheel stand-ins)
    print("PARTS " + ", ".join(f"{o.name} {K.tris(o)}" for o in (body, details, bezels, interior, inner, lamps)))
    lod0 = K.join([body, details, bezels, interior, inner], "Body")
    lod1 = K.copy_obj(cage, "Body_LOD1")
    for p in lod1.data.polygons:
        if p.material_index == K.GLASS: p.material_index = K.DETAIL
    _glass_to_cell(lod1)
    lod2 = K.copy_obj(lod1, "Body_LOD2"); K.decimate(lod2, B.get("lod2_ratio", 0.45))
    stand = K.Mesh()
    for w in wheels:
        x, y, z = w.location
        stand.tube((x - wd / 2, y, z), (x + wd / 2, y, z), R, "tyre", seg=8)
    lod2 = K.join([lod2, stand.obj("Stand", mats)], "Body_LOD2")
    bpy.data.objects.remove(cage, do_unlink=True)
    K.smooth_shading(lod1, 35); K.smooth_shading(lod2, 35)
    return dict(body=lod0, lod1=lod1, lod2=lod2, lamps=lamps, wheels=wheels, yfront=yF, size=(L, W, H))

def _glass_to_cell(o):
    """Faces moved from the glass slot to the detail slot get the palette's glass cell."""
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data); uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        if f.material_index == K.DETAIL and all(abs(l[uv].uv.x - 0.5) < 1e-6 and abs(l[uv].uv.y - 0.5) < 1e-6 for l in f.loops):
            for l in f.loops: l[uv].uv = K.cell_uv("glass")
    bm.to_mesh(o.data); bm.free()
