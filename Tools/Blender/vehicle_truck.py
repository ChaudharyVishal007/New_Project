"""
Spec-driven builder for cab-over trucks (vehicle pipeline): a rounded cab-over cab (lofted, creased, subdivided) with the
windscreen laid onto its front, chassis rails, fuel tank, side guards, mud flaps, and a cargo body (container with
corrugations, rear doors, lock bars and corner castings, or a high-sided goods body), on any number of axles (front
single tyres, rear twin tyres). Lamps sit on the cab front, the rear underrun bar and the container sides.
Spec fields: dimensions, wheels (radius, widths, tracks), axles [y...] (front first), cab {...}, cargo {...}, lights,
interior (driver), lod_budget, traffic, audio, preview.
"""
import math, bpy
from mathutils import Vector
import vehicle_kit as K

def build(spec, mats, lampmats):
    D, Wh, C, X = spec["dimensions"], spec["wheels"], spec["cab"], spec["cargo"]
    L, W, H = D["length"], D["width"], D["height"]
    yF, yR = -L / 2, L / 2
    R = Wh["radius"]; axles = spec["axles"]
    hw = C["width"] / 2; cy0, cy1 = yF, yF + C["depth"]; ctop = C["height"]; cz0 = C["floor"]; belt = C["belt"]

    # ---- cab: lofted rounded box (8-point half section, like the car builder so zone indices match)
    def section(y):
        t = ctop - (C.get("roof_drop_front", 0.0) if y < cy0 + 0.25 else 0.0)
        return [(0.0, cz0), (hw - 0.06, cz0), (hw, cz0 + 0.06), (hw, belt - 0.05), (hw - 0.005, belt),
                (hw - C.get("tumble", 0.05), t - 0.12), (hw - 0.18, t - 0.01), (0.0, t)]
    def zone(y, k, side):
        if k == 0: return "under"
        if k == 4 and C["side_window"][0] <= y <= C["side_window"][1]: return "glass"
        return C.get("what", "paint")                     # a white cab ("plate" cell) keeps the paint slot for the cargo
    ys = K.stations(cy0, cy1, 0.35, [cy0 + 0.02, cy0 + 0.06, cy1 - 0.04] + list(C["side_window"]))
    cm = K.loft(ys, section, zone, {4: 0.9, 2: 0.8, 5: 0.6}, cap_crease=C.get("cap_crease", 0.85), cap_what=C.get("what", "paint"))
    cab = cm.obj("Cab", mats); K.subdivide(cab, 1); K.smooth_shading(cab, 35)

    # ---- chassis, cargo body, underrun bar (boxes)
    m = K.Mesh()
    for s in (1, -1):
        m.box((s * 0.45 - 0.07, cy1 - 0.3, X["deck"] - 0.32), (s * 0.45 + 0.07, yR - 0.1, X["deck"] - 0.08), "under")   # rails
    m.box((-1.25, yR - 0.10, 0.55), (1.25, yR, 0.70), "trim")                                                            # rear underrun bar
    m.box((-1.22, yF - 0.06, 0.40), (1.22, yF + 0.12, 0.70), C.get("bumper", "trim"))                                    # front bumper
    m.box((-1.15, yF + 0.02, 0.70), (1.15, yF + 0.40, cz0 + 0.04), "trim")                                              # lower front panel / step
    for s in (1, -1):                                                                                                    # side guards
        m.box((s * 1.18 - 0.015, axles[0] + 0.9, 0.55), (s * 1.18 + 0.015, axles[1] - 0.75, 0.62), "chrome")
        m.box((s * 1.18 - 0.015, axles[0] + 0.9, 0.80), (s * 1.18 + 0.015, axles[1] - 0.75, 0.87), "chrome")
    m.tube((1.00, axles[0] + 1.0, 0.78), (1.00, axles[0] + 2.1, 0.78), 0.28, "chrome", seg=12)                         # fuel tank
    m.box((-1.15, axles[0] + 1.0, 0.55), (-0.70, axles[0] + 1.6, 0.95), "trim")                                         # battery box
    for a in axles[1:]:
        for s in (1, -1): m.box((s * 1.0 - 0.28, a + R + 0.10, 0.18), (s * 1.0 + 0.28, a + R + 0.12, 0.95), "grille")    # mud flaps
    # cargo: a container (corrugated walls, rear doors) or a high-sided goods body
    x0, x1, z0, z1 = X["y0"], X["y1"], X["deck"], X["top"]; cw = X["half_width"]
    if X["type"] == "container":
        m.box((-cw, x0, z0), (cw, x1, z1), X.get("what", "paint"))
        n = int((x1 - x0) / 0.30)
        for i in range(1, n):                                                                                           # corrugations
            y = x0 + i * (x1 - x0) / n
            for xa, xb in ((cw - 0.004, cw + 0.022), (-cw - 0.022, -cw + 0.004)):
                m.box((xa, y - 0.05, z0 + 0.12), (xb, y + 0.05, z1 - 0.12), X.get("what", "paint"))
        for xa, xb in ((cw - 0.09, cw + 0.01), (-cw - 0.01, -cw + 0.09)):                                            # corner posts
            for ya, yb in ((x0 - 0.01, x0 + 0.09), (x1 - 0.09, x1 + 0.01)):
                m.box((xa, ya, z0), (xb, yb, z1), "trim")
        m.box((-cw, x1, z0 + 0.02), (cw, x1 + 0.02, z1 - 0.02), X.get("what", "paint"))                                    # doors
        m.box((-0.012, x1 + 0.02, z0 + 0.05), (0.012, x1 + 0.035, z1 - 0.05), "trim")                                    # door seam
        for xb in (-0.85, -0.45, 0.45, 0.85):                                                                           # lock bars
            m.tube((xb, x1 + 0.05, z0 + 0.08), (xb, x1 + 0.05, z1 - 0.08), 0.016, "chrome", seg=6)
        for xa, xb in ((cw - 0.06, cw + 0.02), (-cw - 0.02, -cw + 0.06)):                                             # top side rails
            m.box((xa, x0 - 0.02, z1 - 0.10), (xb, x1 + 0.02, z1 + 0.02), "trim")
        m.box((-cw, x0 - 0.02, z0 - 0.02), (cw, x1 + 0.02, z0 + 0.10), "trim")                                          # bottom rails
    else:
        m.box((-cw, x0, z0), (cw, x1, z0 + 0.10), "wood")
        for s in (1, -1): m.box((s * cw - 0.03, x0, z0 + 0.10), (s * cw + 0.03, x1, z1), "wood")
        m.box((-cw, x0, z0 + 0.10), (cw, x0 + 0.06, z1 + 0.3), "wood"); m.box((-cw, x1 - 0.06, z0 + 0.10), (cw, x1, z1), "wood")
    chassis = m.obj("Chassis", mats)

    # ---- surface for projected parts: cab + chassis/cargo
    tmp = K.join([K.copy_obj(cab, "SurfCab"), K.copy_obj(chassis, "SurfChassis")], "Surf")
    surf = K.Surface(tmp)
    d = K.Mesh()
    for w_ in C.get("windows_front", []):
        if not K.patch(d, surf, w_, (0, 1, 0), "glass", proud=0.008, grid=6): print("WARNING cab windscreen missed")
    for p in spec.get("details", {}).get("end_patches", []):
        if not K.patch(d, surf, p["outline"], (0, 1 if p["end"] == "front" else -1, 0), p.get("what", "trim"), proud=p.get("proud", 0.006), grid=p.get("grid", 3)):
            print(f"WARNING end patch {p.get('what')} missed: {p['outline']}")
    for s_ in spec.get("details", {}).get("chrome_front", []):
        K.strip(d, surf, s_["path"], (0, 1, 0), s_.get("width", 0.012), "chrome", proud=0.006)
    for side in (1, -1):                                                                                                # door gap and handle
        K.strip(d, surf, [(cy0 + 0.35, cz0 + 0.1), (cy0 + 0.35, belt + 0.55)], (-side, 0, 0), 0.006, "trim")
        K.strip(d, surf, [(cy1 - 0.25, cz0 + 0.1), (cy1 - 0.25, belt + 0.55)], (-side, 0, 0), 0.006, "trim")
        hx = side * hw
        m2 = d
        m2.box((hx - 0.02 if side > 0 else hx - 0.03, cy0 + 0.20, belt + 0.25), (hx + 0.03 if side > 0 else hx + 0.02, cy0 + 0.45, belt + 0.28), "trim")   # step/handle bar
        mi = C.get("mirror")
        if mi:                                                                                                          # mirrors on arms
            a = Vector((side * hw, cy0 + 0.25, belt + 0.55)); b = Vector((side * (hw + 0.25), cy0 + 0.10, belt + 0.55))
            d.tube(a, b, 0.018, "trim", seg=6)
            d.box((b.x - 0.05, b.y - 0.05, belt + 0.05), (b.x + 0.05, b.y + 0.05, belt + 0.62), "trim", bevel=0.015)
    details = d.obj("Details", mats)

    # ---- lamps: head 0 (cab front / bumper), tail 1 (underrun bar), indicators 2 / 3, side markers (amber, indicator slots)
    lm = K.Mesh(); Lg = spec["lights"]
    for side in (1, -1):
        def mx(pts): return [(side * x, z) for x, z in pts] if side > 0 else [(side * x, z) for x, z in reversed(pts)]
        ind = 2 if side > 0 else 3
        for key, slot, end, cell in (("head", 0, "front", "head"), ("tail", 1, "rear", "tail"), ("ind_front", ind, "front", "amber"), ("ind_rear", ind, "rear", "amber")):
            for ol in Lg.get(key, []):
                vs = K.patch(lm, surf, mx([tuple(p) for p in ol]), (0, 1 if end == "front" else -1, 0), cell, proud=0.008, grid=2)
                if not vs: print(f"WARNING lamp {key} missed")
                for f in {f for v in vs for f in v.link_faces}: f.material_index = slot
        for y, z in Lg.get("side_markers", []):
            vs = K.patch(lm, surf, [(y - 0.04, z - 0.02), (y + 0.04, z - 0.02), (y + 0.04, z + 0.02), (y - 0.04, z + 0.02)], (-side, 0, 0), "amber", proud=0.008, grid=1)
            for f in {f for v in vs for f in v.link_faces}: f.material_index = ind
    lamps = lm.obj("Lamps", lampmats)
    bpy.data.objects.remove(tmp, do_unlink=True)

    # ---- interior: dash, steering wheel, driver (right-hand drive: driver at -X)
    I = spec.get("interior", {}); mi_ = K.Mesh()
    if I.get("driver"):
        dr = I["driver"]; K.seated_person(mi_, tuple(dr["hip"]), tuple(dr["hands"]), dr["floor"], shirt=dr.get("shirt", "shirt"))
        mi_.box((-hw + 0.1, cy0 + 0.12, belt - 0.25), (hw - 0.1, cy0 + 0.45, belt + 0.05), "trim")
        sw = I["steering"]; mi_.torus(sw["c"], 0.22, 0.018, "trim", axis="Y", seg=14, rseg=5, tilt=math.radians(sw.get("tilt", 50)))
    interior = mi_.obj("Interior", mats)

    # ---- wheels: front single, rear twin (one wide wheel object per side and axle)
    wheels = []
    for i, a in enumerate(axles):
        front = i == 0; tr = (Wh["track_front"] if front else Wh["track_rear"]) / 2; wd = Wh["width_front"] if front else Wh["width_rear"]
        tag = "F" if front else f"R{i}"
        wheels += [K.wheel(f"Wheel_{tag}L", tr, a, R, wd, mats, "steel"), K.wheel(f"Wheel_{tag}R", -tr, a, R, wd, mats, "steel")]

    body = K.join([cab, chassis, details, interior], "Body")
    # LOD1: unsubdivided cab + boxes (no corrugations, interior or projected details); LOD2: cab + cargo block + wheel stand-ins
    l1 = K.Mesh()
    l1.box((-hw, cy0, cz0), (hw, cy1, ctop), "paint", bevel=0.08)
    for w_ in C.get("windows_front", []):
        l1.box((min(p[0] for p in w_), cy0 - 0.012, min(p[1] for p in w_)), (max(p[0] for p in w_), cy0 - 0.002, max(p[1] for p in w_)), "glass")
    l1.box((-cw, x0, z0), (cw, x1, z1), X.get("what", "paint") if X["type"] == "container" else "wood")
    for s in (1, -1): l1.box((s * 0.45 - 0.07, cy1 - 0.3, X["deck"] - 0.32), (s * 0.45 + 0.07, yR - 0.1, X["deck"] - 0.08), "under")
    l1.box((-1.25, yR - 0.10, 0.55), (1.25, yR, 0.70), "trim"); l1.box((-1.22, yF - 0.06, 0.40), (1.22, yF + 0.12, 0.70), "trim")
    lod1 = l1.obj("Body_LOD1", mats)
    for p in lod1.data.polygons:
        if p.material_index == K.GLASS: p.material_index = K.DETAIL
    l2 = K.Mesh()
    l2.box((-hw, cy0, cz0), (hw, cy1, ctop), "paint"); l2.box((-cw, x0, z0), (cw, x1, z1), X.get("what", "paint") if X["type"] == "container" else "wood")
    for w in wheels:
        x, y, z = w.location; wd = Wh["width_front"] if "F" in w.name else Wh["width_rear"]
        l2.tube((x - wd / 2, y, z), (x + wd / 2, y, z), R, "tyre", seg=8)
    lod2 = l2.obj("Body_LOD2", mats)
    return dict(body=body, lod1=lod1, lod2=lod2, lamps=lamps, wheels=wheels, yfront=yF, size=(L, W, H))
