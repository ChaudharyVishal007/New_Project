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
    V2 = B.get("section") == "v2"
    shoulder = K.curve(B["shoulder"]); roof_hw = K.curve(B["roof_half_width"])
    bot_c, bot_s = K.curve(B["bottom_centre"]), K.curve(B["bottom_side"])
    gap = B.get("arch_gap", 0.045); flare = B.get("arch_flare", 0.012)
    Ra = R + gap
    ARCH_CUT = B.get("arch_cut", False)                     # wheel openings cut as true circles instead of lofted
    def arch(y):
        if ARCH_CUT: return 0.0, 0.0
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
        z5 = t - (0.025 + (B.get("roof_edge_drop", 0.07) - 0.025) * g)
        x5 = (w - 0.08) * (1 - g) + roof_hw(y) * g
        z3 = min(shoulder(y), z4 - 0.04)
        z2 = b_s + 0.08
        zs = [b_c, b_s, z2, z3, z4, z5, t - (B.get("roof_k6", [0.5, 0.006])[1] * g + 0.006 * (1 - g)), t]
        for i in range(1, len(zs)):                             # strictly increasing heights, squeezed under the top
            zs[i] = max(zs[i], zs[i - 1] + 0.008)
        if zs[-1] > t + 1e-6:
            lo = zs[0]; s = (t - lo) / (zs[-1] - lo)
            zs = [lo + (z - lo) * s for z in zs]
        si, ri = B.get("sill_inset", 0.12), B.get("rocker_inset", 0.015)   # buses: small insets = flat sides, crisp bottom edge
        k6x, k6d = B.get("roof_k6", [0.5, 0.006])                         # buses: [0.88, 0.04] = flat roof, tight edge
        xs = [0.0, max(0.05, w - si), w - ri, w, w - B.get("belt_inset", 0.02), min(x5, w - 0.025), min(x5, w - 0.025) * k6x, 0.0]
        if V2: return section_v2(t, b_c, b_s, w, g, zs, x5, si, ri, k6x, y)
        return list(zip(xs, zs))

    def section_v2(t, b_c, b_s, w, g, zs8, x5, si, ri, k6x, y):
        """12-point half section with support points beside every character line, so one subdivision level keeps
        flat panels and tight radii instead of inflating the body: underbody, sill underside, sill corner, lower door,
        upper door (flat to the shoulder), shoulder, belt, window-seal top, window top, roof-edge support, roof, centre."""
        bi = B.get("belt_inset", 0.03)
        z_belt, z_win = zs8[4], zs8[5]
        z_sh = min(shoulder(y), z_belt - 0.03)
        zs = [b_c, b_s, b_s + 0.03, b_s + 0.10, z_sh - 0.07, z_sh, z_belt, z_belt + 0.025 * g + 0.004,
              z_win, z_win + (t - z_win) * 0.45, t - 0.006, t]
        for i in range(1, len(zs)):
            zs[i] = max(zs[i], zs[i - 1] + 0.004)
        if zs[-1] > t + 1e-6:
            lo = zs[0]; sc = (t - lo) / (zs[-1] - lo); zs = [lo + (z - lo) * sc for z in zs]
        xw = min(x5, w - 0.025); x6 = xw * k6x
        xs = [0.0, max(0.05, w - si), w - ri, w - 0.004, w, w, w - bi, w - bi - 0.006 * g, xw, xw - (xw - x6) * 0.35, x6, 0.0]
        return list(zip(xs, zs))

    G = B["glazing"]
    def inr(y, ranges): return any(a <= y <= b for a, b in ranges)
    PG = bool(B.get("polys"))                               # glazing comes from cut polygons, not from loft zones
    def zone_v2(y, k, side):
        if PG: return "under" if k == 0 else B.get("sill", "paint") if k <= 2 else "paint"
        if k <= 1: return "under" if k == 0 else B.get("sill", "paint")
        if k == 2: return B.get("sill", "paint")
        if k == 6: return "trim" if inr(y, G["side"]) else "paint"               # black rubber seal under the side glass
        if k == 7:
            if inr(y, G.get("black_pillars", [])): return "trim"
            if inr(y, G["side"]): return "glass"
            return B.get("pillar", "paint")
        if k >= 8:
            if G["windscreen"][0] <= y <= G["windscreen"][1]: return "glass"
            if G["rear"][0] <= y <= G["rear"][1]: return "glass"
            return B.get("roof", "paint")
        return "paint"
    def zone(y, k, side):
        if V2: return zone_v2(y, k, side)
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

    extra = ([] if ARCH_CUT else [FA + Ra * f for f in (-1, -0.85, -0.5, 0, 0.5, 0.85, 1)] +
             [RA + Ra * f for f in (-1, -0.85, -0.5, 0, 0.5, 0.85, 1)]) + \
            list(G["windscreen"]) + list(G["rear"]) + [v for r in G["side"] for v in r] + \
            [v for r in G.get("black_pillars", []) for v in r] + B.get("extra_stations", [])
    ys = K.stations(yF, yR, B.get("station_step", 0.11), extra)
    creases = {4: B.get("crease_belt", 0.7), 5: B.get("crease_roof", 0.35), 2: B.get("crease_sill", 0.5), 3: B.get("crease_shoulder", 0.15)}
    if V2:
        creases = {2: B.get("crease_sill", 0.7), 3: 0.35, 5: B.get("crease_shoulder", 0.6), 6: B.get("crease_belt", 1.0),
                   7: B.get("crease_seal", 0.9), 8: B.get("crease_roof", 0.8), 9: 0.45}

    # crisp glass edges: crease the rings at the windscreen and rear-glass bounds (and any listed in the spec)
    rc = {}
    for y_, w_ in [(G["windscreen"][0], B.get("ring_crease", 0.85)), (G["windscreen"][1], B.get("ring_crease", 0.85)),
                   (G["rear"][0], B.get("ring_crease", 0.85)), (G["rear"][1], B.get("ring_crease", 0.85))] + [tuple(v) for v in B.get("ring_crease_at", [])]:
        if yF < y_ < yR:
            i_ = min(range(len(ys)), key=lambda i: abs(ys[i] - y_))
            if abs(ys[i_] - y_) < 0.03: rc[i_] = w_
    cage_mesh = K.loft(ys, section, zone, creases, cap_crease=B.get("cap_crease", 0.0), ring_creases=rc, ring_from=7 if V2 else 4)
    cage = cage_mesh.obj("Cage", mats)
    polys = list(B.get("polys", []))
    if ARCH_CUT:
        for yw in (FA, RA):
            polys.insert(0, {"view": "side", "what": "hole", "x_min": B.get("well_x", 0.45),
                             "pts": [(yw + Ra * math.cos(2 * math.pi * k / 28), R + Ra * math.sin(2 * math.pi * k / 28)) for k in range(28)]})
    zoned = K.copy_obj(cage, "ZonedCage")                    # low-poly body with the same openings: LOD1 and the inner trim
    if polys: K.cut_polys(zoned, [dict(q, proud=0.0, round=0.0) for q in polys if not q.get("lod0_only")])
    body = K.copy_obj(cage, "BodyShell")
    K.subdivide(body, 1); K.smooth_shading(body, 35)
    smooth_src = K.copy_obj(body, "SmoothSource") if polys else None
    lm = K.Mesh()
    if B.get("cuts") or B.get("regions"):                     # crisp part boundaries (black bumpers, cladding)
        K.cut_and_zone(body, B.get("cuts", []), B.get("regions", []))
    if polys: K.cut_polys(body, polys, B.get("dissolve_deg", 0.0), B.get("dissolve_y", (-99, 99)))
    if B.get("weighted_normals"): K.smooth_shading(body, B.get("smooth_angle", 35)); K.weighted_normals(body)
    if smooth_src is not None:
        K.transfer_normals(body, smooth_src); bpy.data.objects.remove(smooth_src, do_unlink=True)
    surf = K.Surface(body)

    # ---- details ON the body (one mesh, joined into the body)
    m = K.Mesh(); Dt = spec.get("details", {})
    if ARCH_CUT:                                            # wheel wells: a dark half barrel and its inner wall
        xw = B.get("well_x", 0.45)
        for side in (1, -1):
            for yw in (FA, RA):
                outer, inn = [], []
                a0_ = math.asin(max(0.0, min(0.9, (bot_s(yw) + 0.012 - R) / Ra)))   # stops at the sill, nothing hangs below
                for k in range(15):
                    a_ = a0_ + (math.pi - 2 * a0_) * k / 14; c_, s_ = math.cos(a_), math.sin(a_)
                    loc, _ = surf.hit((side * 20.0, yw + (Ra + 0.012) * c_, R + (Ra + 0.012) * s_), (-side, 0, 0))
                    xo = abs(loc.x) - 0.004 if loc is not None else hw(yw) - 0.02
                    outer.append(m.bm.verts.new((side * xo, yw + Ra * c_, R + Ra * s_))); inn.append(m.bm.verts.new((side * xw, yw + Ra * c_, R + Ra * s_)))
                fs = [m.bm.faces.new((outer[k], outer[k + 1], inn[k + 1], inn[k])) for k in range(14)] + [m.bm.faces.new(inn)]
                for f in fs:
                    f.normal_update(); cc = f.calc_center_median()
                    if f.normal.dot(Vector((side * 0.62, yw, R)) - cc) < 0: f.normal_flip()
                m.paint(fs, K.DETAIL, "under")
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
        if p.get("box"):                                             # a real plate standing off the bumper
            us, zs_ = [q[0] for q in p["outline"]], [q[1] for q in p["outline"]]; sg = -1 if p["end"] == "front" else 1
            ys_ = [h_.y for h_ in (surf.hit((u, sg * 20.0, z), (0, -sg, 0))[0] for u in (min(us) - 0.02, 0, max(us) + 0.02) for z in (min(zs_) - 0.02, max(zs_) + 0.02)) if h_ is not None]
            y_ = min(ys_) if sg < 0 else max(ys_)
            m.box((min(us), min(y_, y_ + sg * 0.012), min(zs_)), (max(us), max(y_, y_ + sg * 0.012), max(zs_)), "plate"); continue
        K.patch(m, surf, p["outline"], (0, 1 if p["end"] == "front" else -1, 0), "plate", proud=0.006, grid=2)
    for side in (1, -1):
        sx = (-1 if side > 0 else 1)                                 # ray direction toward the body from that side
        for path in Dt.get("panel_gaps", []):
            K.strip(m, surf, K.resample(path), (sx, 0, 0), Dt.get("gap_width", 0.005), "tyre", proud=0.002)
        for path in Dt.get("top_gaps", []):                          # shut lines seen from above (bonnet): [[x, y], ...]
            K.strip(m, surf, K.resample([(side * x, y) for x, y in path]), (0, 0, -1), Dt.get("gap_width", 0.005), "tyre", proud=0.0035)
        for y, z in Dt.get("pull_handles", []):                      # dark recess in the door skin with a black pull bar
            ol = [(y - 0.085, z - 0.022), (y - 0.07, z - 0.034), (y + 0.07, z - 0.034), (y + 0.085, z - 0.022),
                  (y + 0.085, z + 0.02), (y + 0.07, z + 0.03), (y - 0.07, z + 0.03), (y - 0.085, z + 0.02)]
            K.patch(m, surf, ol, (sx, 0, 0), "tyre", proud=0.002, grid=3)
            K.patch(m, surf, [(y - 0.075, z - 0.002), (y + 0.075, z - 0.002), (y + 0.075, z + 0.024), (y - 0.075, z + 0.024)], (sx, 0, 0), "trim", proud=0.004, depth=0.016, grid=2)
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
                K.strip(m, surf, path, (sx, 0, 0), at.get("width", 0.06), at.get("what", "trim"), proud=at.get("proud", 0.006))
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
            loc, _ = surf.hit((side * 20.0, (ss["y0"] + ss["y1"]) / 2, ss["z"] + 0.08), (-side, 0, 0))
            if loc is None: continue
            x0 = loc.x
            m.box((min(x0 - side * 0.10, x0 + side * ss.get("out", 0.05)), ss["y0"], ss["z"]), (max(x0 - side * 0.10, x0 + side * ss.get("out", 0.05)), ss["y1"], ss["z"] + 0.04), "trim")
    # door glass on one side only (buses: the passenger door is on the left, +X)
    for d_ in Dt.get("doors", []):
        sx = -1 if d_["side"] > 0 else 1
        ol = [(d_["y0"], d_["z0"]), (d_["y1"], d_["z0"]), (d_["y1"], d_["z1"]), (d_["y0"], d_["z1"])]
        if not K.patch(m, surf, ol, (sx, 0, 0), "glass", proud=0.006, grid=4): print("WARNING door patch missed")
        for path in ([(d_["y0"], d_["z0"] - 0.05), (d_["y0"], d_["z1"] + 0.05)], [(d_["y1"], d_["z0"] - 0.05), (d_["y1"], d_["z1"] + 0.05)],
                     [((d_["y0"] + d_["y1"]) / 2, d_["z0"] - 0.05), ((d_["y0"] + d_["y1"]) / 2, d_["z1"] + 0.05)]):
            K.strip(m, surf, path, (sx, 0, 0), 0.03, "trim", proud=0.008)
    # side panel gaps on one side only (luggage bays, service flaps): {"side": 1 or -1, "path": [[y, z], ...]}
    for g_ in Dt.get("side_gaps", []):
        for side in ((g_["side"],) if g_.get("side") else (1, -1)):
            K.strip(m, surf, g_["path"], (-1 if side > 0 else 1, 0, 0), g_.get("width", 0.008), g_.get("what", "trim"), proud=0.0015)
    # slats and trim lines on the ends: {"end", "path": [[x, z], ...], "width", "what", "proud"}
    for q in Dt.get("end_strips", []):
        K.strip(m, surf, K.resample(q["path"], q.get("step", 0.12)), (0, 1 if q["end"] == "front" else -1, 0), q["width"], q.get("what", "trim"), proud=q.get("proud", 0.012))
    # generic patches on the front / rear faces (destination boards, lower grilles, reflectors)
    for p_ in Dt.get("end_patches", []):
        if not K.patch(m, surf, p_["outline"], (0, 1 if p_["end"] == "front" else -1, 0), p_.get("what", "trim"), proud=p_.get("proud", 0.006), grid=p_.get("grid", 3)):
            print(f"WARNING end patch {p_.get('what')} missed: {p_['outline']}")
    # roof box (air-conditioning pod) with a grille on top
    rb_ = Dt.get("roof_box")
    if rb_:
        loc, _ = surf.hit((0.0, (rb_["y0"] + rb_["y1"]) / 2, 9.0), (0, 0, -1))
        if loc is not None:
            z0 = loc.z - 0.02
            m.box((-rb_["half_width"], rb_["y0"], z0), (rb_["half_width"], rb_["y1"], z0 + rb_["h"]), rb_.get("what", "paint"), bevel=0.06, bevel_segments=2)
            m.box((-rb_["half_width"] + 0.15, rb_["y0"] + 0.3, z0 + rb_["h"]), (rb_["half_width"] - 0.15, rb_["y1"] - 0.3, z0 + rb_["h"] + 0.01), "grille")
    # rabbit-ear mirrors: arms from the roof front corners, heads ahead of the screen
    re_ = Dt.get("rabbit_mirrors")
    if re_:
        for side in (1, -1):
            pts = [Vector((side * x, y, z)) for x, y, z in re_["arm"]]
            for a_, b_ in zip(pts, pts[1:]): m.tube(a_, b_, 0.022, "trim", seg=6)
            hx, hy, hz = pts[-1].x, pts[-1].y, pts[-1].z
            m.box((hx - 0.13, hy - 0.06, hz - re_["h"]), (hx + 0.13, hy + 0.06, hz), "trim", bevel=0.03)
            m.box((hx - 0.11, hy - 0.065, hz - re_["h"] + 0.03), (hx + 0.11, hy - 0.06, hz - 0.03), "chrome")
    # fuel cap (one side), rear wiper, exhaust
    fc = Dt.get("fuel_cap")
    if fc:
        y, z, sd = fc["y"], fc["z"], fc["side"]
        a_, b_ = fc.get("half", [0.062, 0.052])
        K.strip(m, surf, K.resample([(y - a_, z - b_), (y + a_, z - b_), (y + a_, z + b_), (y - a_, z + b_), (y - a_, z - b_)]), (-sd, 0, 0), 0.004, "trim", proud=0.0025)
    rw = Dt.get("rear_wiper")
    if rw:
        a, _ = surf.hit((rw["x0"], 20.0, rw["z0"]), (0, -1, 0)); b, _ = surf.hit((rw["x1"], 20.0, rw["z1"]), (0, -1, 0))
        if a is not None and b is not None: m.tube(a + Vector((0, 0.012, 0)), b + Vector((0, 0.012, 0)), 0.006, "trim", seg=5)
    ex = Dt.get("exhaust")
    if ex: m.tube((ex["x"], ex["y0"], ex["z"]), (ex["x"], ex["y1"], ex["z"]), ex.get("r", 0.022), "rim", seg=8)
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
    if mi and mi.get("style") == "rounded":                  # black mirror on the window sail: foot, arm and rounded shell
        for side in (1, -1):
            loc, _ = surf.hit((side * 20.0, mi["y"], mi["z"]), (-side, 0, 0))
            if loc is None: continue
            c_ = Vector((loc.x + side * (0.05 + mi["w"] / 2), mi["y"] - 0.02, mi["z"] + 0.035))
            m.tube((loc.x - side * 0.01, mi["y"], mi["z"] - 0.01), (c_.x - side * mi["w"] * 0.35, c_.y, c_.z - 0.02), 0.026, "trim", seg=8, r2=0.02)
            m.box((c_.x - mi["w"] / 2, c_.y - 0.045, c_.z - mi["h"] / 2), (c_.x + mi["w"] / 2, c_.y + 0.035, c_.z + mi["h"] / 2), "trim", bevel=0.034, bevel_segments=3)
            m.box((c_.x - mi["w"] / 2 + 0.018, c_.y + 0.034, c_.z - mi["h"] / 2 + 0.018), (c_.x + mi["w"] / 2 - 0.018, c_.y + 0.037, c_.z + mi["h"] / 2 - 0.018), "chrome")
    elif mi:
        for side in (1, -1):
            loc, nrm = surf.hit((side * 20.0, mi["y"], mi["z"]), (-side, 0, 0))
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
    sr = I.get("seat_rows")                 # bus / coach passenger rows: 2 + 2 with an aisle
    if sr:
        for k_ in range(sr["rows"]):                     # one cushion and one backrest per seat pair (2 boxes, 24 triangles)
            y = sr["y0"] + k_ * sr["pitch"]
            for x0, x1 in sr["pairs"]:
                mi_.box((x0, y - 0.22, fl + 0.40), (x1, y + 0.20, fl + 0.50), "seat")
                mi_.box((x0, y + 0.14, fl + 0.50), (x1, y + 0.24, fl + 1.20), sr.get("what", "seat"))
    db = I.get("dash")
    if db:
        mi_.box((-db["half_width"], db["y0"], db["z0"]), (db["half_width"], db["y1"], db["z1"]), "trim", bevel=0.02)
    sw = I.get("steering")
    if sw:
        c_ = Vector(sw["c"]); tl_ = math.radians(sw.get("tilt", 25))
        mi_.torus(sw["c"], 0.17, 0.016, "trim", axis="Y", seg=16, rseg=5, tilt=tl_)
        mi_.tube(sw["c"], (sw["c"][0], sw["c"][1] - 0.22, sw["c"][2] - 0.12), 0.025, "trim", seg=6)
        for a_ in (math.radians(-90), math.radians(30), math.radians(150)):           # three spokes
            p_ = Vector((0.16 * math.cos(a_), 0.0, 0.16 * math.sin(a_)))
            p_ = Vector((p_.x, p_.z * math.sin(tl_), p_.z * math.cos(tl_)))
            mi_.tube(c_, c_ + p_, 0.014, "trim", seg=4)
    for c_ in I.get("console", []):                       # centre console, instrument hood, gear lever, rear-view mirror
        mi_.box(tuple(c_["lo"]), tuple(c_["hi"]), c_.get("what", "trim"), bevel=c_.get("bevel", 0.0))
    gl = I.get("gear_lever")
    if gl:
        mi_.tube(tuple(gl["base"]), tuple(gl["top"]), 0.008, "trim", seg=5); mi_.ball(tuple(gl["top"]), 0.025, "trim", u=6, v=4)
    dr = I.get("driver")
    if dr:
        K.seated_person(mi_, tuple(dr["hip"]), tuple(dr["hands"]), dr.get("floor", fl), shirt=dr.get("shirt", "shirt"), long_sleeves=dr.get("long_sleeves", False))
    # inner trim: the cage's faces below the beltline and the roof, turned inward (stops the view through the far side)
    inner = K.copy_obj(zoned, "Inner")
    import bmesh
    bm = bmesh.new(); bm.from_mesh(inner.data)
    yi0, yi1 = I.get("inner_y", (-99, 99))                  # cabin only: ahead of the dash it would sit in the lamp housings
    kill = [f for f in bm.faces if f.material_index == K.GLASS or f.calc_center_median().z < fl + 0.1 or max(v.co.y for v in f.verts) < yi0 or min(v.co.y for v in f.verts) > yi1]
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
    bz = K.Mesh(); Lg = spec["lights"]
    if Lg.get("cut_rear"):                                 # tail lamps cut into the body become the lamp mesh itself
        K.take_faces(body, ("tail", "amber"), 1.3, lm, lambda c, x: 1 if c == "tail" else (2 if x > 0 else 3))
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
        # wrap-around lamps: outline [(theta, z)] round an axis inside the corner; mirrored for the right side
        for rl in Lg.get("radial", []):
            ax = (side * rl["axis"][0], rl["axis"][1])
            ol = [(t if side > 0 else 180.0 - t, z) for t, z in rl["outline"]]
            slot = None if rl.get("detail") else {"head": 0, "tail": 1, "ind": ind}.get(rl["slot"])
            mesh = lm if slot is not None else bz
            cell = {"head": "head", "tail": "tail", "ind": "amber"}.get(rl["slot"], rl["slot"])
            vs = K.patch_radial(mesh, surf, ax, ol, cell, proud=rl.get("proud", 0.006), grid=rl.get("grid", 6), slot=slot, flutes=rl.get("flutes", 0.0))
            if not vs: print(f"WARNING radial lamp {rl['slot']} missed")
            if rl.get("lens"):
                if not K.patch_radial(bz, surf, ax, ol, "glass", proud=rl.get("proud", 0.006) + 0.010, grid=rl.get("grid", 6)):
                    print("WARNING lamp lens missed")
        for bw in Lg.get("bowls", []):                                # {"slot", "at": [x, y, z], "theta": ray angle, "r", "depth"}
            th = math.radians(bw["theta"]); dv = Vector((side * math.cos(th), math.sin(th), 0.0))
            at_ = Vector((side * bw["at"][0], bw["at"][1], bw["at"][2]))
            K.lamp_bowl(bz, lm, surf, at_ + dv * 3.0, -dv, bw["r"], bw["depth"], {"head": 0, "ind": ind}[bw["slot"]], bulb_r=bw.get("bulb_r", 0.3))
        for y, z in Lg.get("side_repeater", []):
            vs = K.patch(lm, surf, [(y - 0.03, z - 0.006), (y - 0.02, z - 0.014), (y + 0.02, z - 0.014), (y + 0.03, z - 0.006), (y + 0.03, z + 0.006), (y + 0.02, z + 0.014), (y - 0.02, z + 0.014), (y - 0.03, z + 0.006)], ((-1 if side > 0 else 1), 0, 0), "amber", proud=0.004, grid=3)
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
    lod1 = zoned; lod1.name = "Body_LOD1"
    if B.get("lod1_ratio"): K.decimate(lod1, B["lod1_ratio"])
    for p in lod1.data.polygons:
        if p.material_index == K.GLASS: p.material_index = K.DETAIL
    _glass_to_cell(lod1)
    lod2 = K.copy_obj(lod1, "Body_LOD2"); K.decimate(lod2, B.get("lod2_ratio", 0.45))
    stand = K.Mesh()
    for w in wheels:
        x, y, z = w.location
        stand.tube((x - wd / 2, y, z), (x + wd / 2, y, z), R, "tyre", seg=8)
    lod2 = K.join([lod2, stand.obj("Stand", mats)], "Body_LOD2")
    # editable master: the cage stays in the .blend (not exported) with a live level-2 subdivision for high-poly renders and bakes
    cage.name = "Master_Cage"; mod = cage.modifiers.new("master_subd", "SUBSURF"); mod.levels = 2; mod.render_levels = 2; mod.use_creases = True
    mod.uv_smooth = "NONE"; cage.hide_render = True; K.smooth_shading(cage, 35)
    K.smooth_shading(lod1, 35); K.smooth_shading(lod2, 35)
    for o in (lod0, lod1, lod2): _drop_loose(o)
    return dict(body=lod0, lod1=lod1, lod2=lod2, lamps=lamps, wheels=wheels, yfront=yF, size=(L, W, H))

def _drop_loose(o):
    """Remove edges and vertices that no face uses (left behind by the arch and window cuts)."""
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[e for e in bm.edges if not e.link_faces], context="EDGES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_edges], context="VERTS")
    bm.to_mesh(o.data); bm.free()

def _glass_to_cell(o):
    """Faces moved from the glass slot to the detail slot get the palette's glass cell."""
    import bmesh
    bm = bmesh.new(); bm.from_mesh(o.data); uv = bm.loops.layers.uv.verify()
    for f in bm.faces:
        if f.material_index == K.DETAIL and all(abs(l[uv].uv.x - 0.5) < 1e-6 and abs(l[uv].uv.y - 0.5) < 1e-6 for l in f.loops):
            for l in f.loops: l[uv].uv = K.cell_uv("glass")
    bm.to_mesh(o.data); bm.free()
