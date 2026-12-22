"""
Spec-driven builder for two-wheelers (vehicle pipeline): commuter motorcycle and scooter. Original geometry from the
shared kit; the front fork is a separate object "Fork" (origin at the steering head) carrying the front wheel, handlebar,
mirrors and front lamp, so LivingTrafficPrefabBuilder steers it and leans the whole bike. A seated rider with a helmet
is merged into the body. Lamps: head 0, tail 1, indicators 2 (left, +X) / 3 (right), on stalks.
Spec: dimensions, wheels {radius, width}, bike {type: motorcycle | scooter, ...}, lights (positions), lod_budget, traffic.
"""
import math, bpy
from mathutils import Vector
import vehicle_kit as K

def rider(m, hip, hands, knees, feet, helmet="helmet", shirt="shirt"):
    """Riding person: torso leaning to the bars, helmet with visor, arms to the grips, legs to pegs or floorboard."""
    hip = Vector(hip); sh = Vector((0.0, hip.y - 0.16, hip.z + 0.50))
    m.tube(hip, sh, 0.14, shirt, seg=8, r2=0.17)
    m.tube(sh, sh + Vector((0, -0.02, 0.08)), 0.045, "skin", seg=6)
    head = sh + Vector((0, -0.05, 0.20))
    m.ball(head, 0.135, helmet, (0.95, 1.05, 1.0), u=10, v=6)
    m.ball(head + Vector((0, -0.115, -0.01)), 0.075, "glass", (1.2, 0.5, 0.75), u=8, v=4)
    for s in (1, -1):
        sho = sh + Vector((s * 0.18, 0, -0.03)); hand = Vector((s * hands[0], hands[1], hands[2]))
        elb = (sho + hand) / 2 + Vector((s * 0.05, 0, -0.07))
        m.tube(sho, elb, 0.05, shirt, seg=6); m.tube(elb, hand, 0.04, shirt, seg=6); m.ball(hand, 0.04, "skin", u=6, v=4)
        hj = hip + Vector((s * 0.10, 0, 0)); kn = Vector((s * knees[0], knees[1], knees[2])); ft = Vector((s * feet[0], feet[1], feet[2]))
        m.tube(hj, kn, 0.07, "pants", seg=6); m.tube(kn, ft, 0.05, "pants", seg=6)
        m.box((ft.x - 0.045, ft.y - 0.16, ft.z - 0.04), (ft.x + 0.045, ft.y + 0.04, ft.z + 0.03), "seat")

def build(spec, mats, lampmats):
    D, Wh, Bk = spec["dimensions"], spec["wheels"], spec["bike"]
    L, W, H, WB = D["length"], D["width"], D["height"], D["wheelbase"]
    R, wd = Wh["radius"], Wh["width"]; Rr = Wh.get("radius_rear", R)
    FA, RA = -WB / 2, WB / 2
    yF = FA - R - Bk.get("front_extra", 0.05)
    head = Vector(Bk["steer_head"])                     # steering head (top of the fork)
    m = K.Mesh(); f = K.Mesh(); lm = K.Mesh()
    lamp_faces = []
    def lamp(mesh_verts, slot):
        for face in {fc for v in mesh_verts for fc in v.link_faces}: face.material_index = slot

    if Bk["type"] == "motorcycle":
        # frame, tank, side panels, seat, engine, exhaust, rear mudguard, grab rail, chain guard
        m.tube(head, (0, -0.10, 0.42), 0.022, "trim", seg=6)                                 # down tube
        m.tube(head, (0, 0.25, 0.80), 0.022, "trim", seg=6)                                  # backbone
        m.tube((0, 0.25, 0.80), (0, RA, Rr + 0.05), 0.018, "trim", seg=6)
        m.ball((0, -0.20, 0.86), 0.16, "paint", (1.0, 1.85, 0.78), u=12, v=8)                # fuel tank
        m.box((-0.12, 0.10, 0.62), (0.12, 0.40, 0.78), "paint", bevel=0.03, bevel_segments=2)   # side panels
        m.box((-0.13, -0.02, 0.80), (0.13, 0.62, 0.88), "seat", bevel=0.035, bevel_segments=2)  # seat
        m.box((-0.13, -0.32, 0.30), (0.13, 0.06, 0.58), "trim", bevel=0.03)                  # engine
        for k in range(4): m.box((-0.15, -0.30 + k * 0.05, 0.50), (0.15, -0.28 + k * 0.05, 0.66), "rim")   # cylinder fins
        m.tube((-0.10, -0.25, 0.34), (-0.16, 0.30, 0.36), 0.03, "chrome", seg=8)             # exhaust
        m.tube((-0.16, 0.30, 0.36), (-0.16, 0.78, 0.46), 0.055, "chrome", seg=10)            # silencer
        m.box((0.10, 0.05, Rr + 0.02), (0.13, RA + 0.05, Rr + 0.08), "trim")                  # chain guard
        m.box((-0.09, RA - 0.30, Rr + 0.24), (0.09, RA + 0.32, Rr + 0.28), "paint", bevel=0.02)   # rear mudguard
        m.tube((-0.14, 0.40, 0.92), (-0.14, 0.75, 0.90), 0.012, "chrome", seg=6); m.tube((0.14, 0.40, 0.92), (0.14, 0.75, 0.90), 0.012, "chrome", seg=6)
        m.box((-0.06, 0.74, 0.60), (0.06, 0.90, 0.70), "plate")                              # number plate
        tail_c = Vector((0, 0.80, 0.78))
        rider(m, (0, 0.18, 0.92), (0.33, -0.40, 1.00), (0.20, -0.12, 0.70), (0.20, 0.02, 0.30))
    else:   # scooter: leg shield, floorboard, rear body, seat
        m.ball((0, 0.32, 0.62), 0.20, "paint", (1.0, 2.2, 0.95), u=14, v=8)                  # rear body cowl
        m.box((-0.12, 0.05, 0.78), (0.12, 0.62, 0.86), "seat", bevel=0.035, bevel_segments=2)
        m.box((-0.17, -0.30, 0.28), (0.17, 0.12, 0.33), "trim", bevel=0.01)                  # floorboard
        m.box((-0.20, -0.42, 0.30), (0.20, -0.34, 0.95), "paint", bevel=0.05, bevel_segments=2)   # leg shield
        m.box((-0.14, 0.15, 0.20), (0.14, 0.55, 0.42), "trim", bevel=0.03)                   # engine / swing arm
        m.tube((-0.10, 0.30, 0.30), (-0.14, 0.75, 0.36), 0.045, "chrome", seg=8)             # silencer
        m.box((-0.06, 0.74, 0.50), (0.06, 0.82, 0.58), "plate")
        tail_c = Vector((0, 0.78, 0.66))
        rider(m, (0, 0.18, 0.88), (0.30, -0.42, 1.00), (0.17, -0.20, 0.62), (0.14, -0.18, 0.31))
    # tail lamp and rear indicators on short stalks
    lamp(lm.box(tuple(tail_c + Vector((-0.06, 0.0, -0.03))), tuple(tail_c + Vector((0.06, 0.03, 0.03))), "tail"), 1)
    for s in (1, -1):
        c = tail_c + Vector((s * 0.16, -0.04, 0.0))
        m.tube(tail_c + Vector((s * 0.04, -0.04, 0)), c, 0.008, "trim", seg=4)
        lamp(lm.box(tuple(c + Vector((-0.025, -0.02, -0.015))), tuple(c + Vector((0.025, 0.02, 0.015))), "amber"), 2 if s > 0 else 3)

    # ---- fork: tubes to the axle, handlebar with grips and mirrors, front mudguard, head lamp, front indicators
    for s in (1, -1): f.tube(head + Vector((s * 0.07, 0, 0)), (s * 0.07, FA, R), 0.02, "chrome", seg=6)
    hb = head + Vector((0, 0.02, 0.10))
    f.tube(hb + Vector((-Bk["bar_half"], 0.04, 0)), hb + Vector((Bk["bar_half"], 0.04, 0)), 0.012, "chrome", seg=6)
    for s in (1, -1):
        f.tube(hb + Vector((s * (Bk["bar_half"] - 0.10), 0.04, 0)), hb + Vector((s * Bk["bar_half"], 0.04, 0)), 0.02, "trim", seg=6)
        mb = hb + Vector((s * (Bk["bar_half"] - 0.08), 0.03, 0.0)); mt = mb + Vector((s * 0.05, -0.02, 0.22))
        f.tube(mb, mt, 0.006, "trim", seg=4); f.ball(mt, 0.045, "trim", (1.0, 0.35, 0.8), u=8, v=4)
    f.box((-0.07, FA - 0.18, R + 0.06), (0.07, FA + 0.18, R + 0.10), "paint", bevel=0.02)    # front mudguard
    hl = head + Vector((0, -0.12, -0.02)) if Bk["type"] == "motorcycle" else head + Vector((0, -0.08, 0.06))
    f.ball(hl + Vector((0, 0.03, 0)), 0.095, "paint" if Bk["type"] == "scooter" else "chrome", (1.0, 0.8, 1.0), u=10, v=6)
    lamp(lm.tube(hl + Vector((0, -0.045, 0)), hl + Vector((0, -0.06, 0)), 0.075, "head", seg=12), 0)
    for s in (1, -1):
        c = hl + Vector((s * 0.16, 0.02, -0.06))
        f.tube(hl + Vector((s * 0.06, 0.02, -0.06)), c, 0.008, "trim", seg=4)
        lamp(lm.box(tuple(c + Vector((-0.025, -0.02, -0.015))), tuple(c + Vector((0.025, 0.02, 0.015))), "amber"), 2 if s > 0 else 3)
    body = m.obj("Body", mats); K.smooth_shading(body, 40)
    fork = f.obj("Fork", mats); K.smooth_shading(fork, 40)
    # the fork's origin at the steering head
    fork.data.transform(__import__("mathutils").Matrix.Translation(-head)); fork.location = head
    lamps = lm.obj("Lamps", lampmats)
    wheels = [K.wheel("Wheel_F", 0.0, FA, R, wd, mats, Wh.get("style", "alloy")), K.wheel("Wheel_R", 0.0, RA, Rr, wd * Wh.get("rear_width_scale", 1.15), mats, Wh.get("style", "alloy"))]
    # LODs: LOD1 decimated body (rider included) + fork copy; LOD2 a few blocks
    lod1 = K.copy_obj(body, "Body_LOD1"); K.decimate(lod1, 0.35)
    fc = K.copy_obj(fork, "ForkCopy"); lod1 = K.join([lod1, fc], "Body_LOD1"); K.decimate(lod1, 0.8)
    l2 = K.Mesh()
    l2.box((-0.12, FA, 0.35), (0.12, RA, 0.85), "paint"); l2.box((-0.16, -0.10, 0.85), (0.16, 0.30, 1.45), "shirt")
    l2.ball((0, -0.05, 1.62), 0.13, "helmet", u=6, v=4)
    for y, r_ in ((FA, R), (RA, Rr)): l2.tube((-wd / 2, y, r_), (wd / 2, y, r_), r_, "tyre", seg=8)
    lod2 = l2.obj("Body_LOD2", mats)
    return dict(body=body, lod1=lod1, lod2=lod2, lamps=lamps, wheels=wheels, yfront=yF, size=(L, W, H), extras=[fork],
                parent={"Wheel_F": "Fork"})
