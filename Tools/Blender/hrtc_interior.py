"""
B2 interior for build_hrtc_volvo.py (exec'd inside it, shares its helpers and globals).
Original geometry: Volvo/Himsuta-style intercity coach cockpit and 2+2 passenger cabin, designed around the driver's eye.
Returns (via globals): cockpit_static, cabin_static, cockpit_parts (dict name -> object), cockpit_markers (name -> loc).
Blender frame: front -Y, door side (bus LEFT) +X, driver on the right (-X).
"""
import bpy, bmesh, math
from mathutils import Vector, Matrix, Euler

# ------------------------------------------------------------------ materials (interior bake sources; dirt ≈ 0)
IM = dict(
    Fabric=mat("Fabric", (0.12, 0.17, 0.38), 0.0, 0.95, 0.0),
    FabricDark=mat("FabricDark", (0.05, 0.055, 0.065), 0.0, 0.9, 0.0),
    Cover=mat("Cover", (0.86, 0.85, 0.80), 0.0, 0.95, 0.0),
    PanelLight=mat("PanelLight", (0.70, 0.68, 0.64), 0.0, 0.62, 0.0),
    Ceiling=mat("Ceiling", (0.80, 0.79, 0.76), 0.0, 0.7, 0.0),
    DashPlastic=mat("DashPlastic", (0.085, 0.088, 0.095), 0.0, 0.72, 0.0),
    DashTrim=mat("DashTrim", (0.17, 0.17, 0.18), 0.0, 0.45, 0.0),
    FloorVinyl=mat("FloorVinyl", (0.15, 0.15, 0.16), 0.0, 0.8, 0.15),
    Aisle=mat("Aisle", (0.25, 0.24, 0.23), 0.0, 0.85, 0.2),
    Rail=mat("Rail", (0.76, 0.76, 0.77), 1.0, 0.22, 0.0),
    SeatFrame=mat("SeatFrame", (0.19, 0.19, 0.2), 0.6, 0.5, 0.0),
    Curtain=mat("Curtain", (0.33, 0.07, 0.09), 0.0, 0.95, 0.0),
    DialFace=mat("DialFace", (0.018, 0.018, 0.022), 0.0, 0.88, 0.0),     # matte: a smooth face mirrored the windscreen
    DialPrint=mat("DialPrint", (0.92, 0.92, 0.92), 0.0, 0.85, 0.0),
    DialRed=mat("DialRed", (0.80, 0.05, 0.05), 0.0, 0.4, 0.0),
    NeedleM=mat("NeedleM", (0.98, 0.38, 0.04), 0.0, 0.35, 0.0),
    Switch=mat("Switch", (0.045, 0.045, 0.05), 0.0, 0.5, 0.0),
    SwitchSym=mat("SwitchSym", (0.75, 0.75, 0.75), 0.0, 0.5, 0.0),
    TellGreen=mat("TellGreen", (0.04, 0.16, 0.06), 0.0, 0.2, 0.0),
    TellAmber=mat("TellAmber", (0.26, 0.13, 0.02), 0.0, 0.2, 0.0),
    TellRed=mat("TellRed", (0.24, 0.02, 0.02), 0.0, 0.2, 0.0),
    TellBlue=mat("TellBlue", (0.03, 0.06, 0.24), 0.0, 0.2, 0.0),
    LightLens=mat("LightLens", (0.88, 0.88, 0.84), 0.0, 0.3, 0.0),
    StepNose=mat("StepNose", (0.85, 0.65, 0.05), 0.0, 0.5, 0.3),
    RedItem=mat("RedItem", (0.62, 0.04, 0.03), 0.0, 0.35, 0.0),
    Screen=mat("Screen", (0.01, 0.012, 0.015), 0.0, 0.1, 0.0),
)
for k in ("Fabric", "FabricDark", "Curtain"): IM[k]["pattern"] = 1.0     # woven fabric variation in the bake
IM["FloorVinyl"]["pattern"] = 0.5
for n in ("Board", "LED"): IM[n] = M[n]

def place(ob, basis_u, basis_v, origin):
    """Map an object built in local XY (normal +Z) onto a plane with axes u, v (normal u×v... given) at origin."""
    n = basis_u.cross(basis_v).normalized()
    mtx = Matrix(((basis_u.x, basis_v.x, n.x, origin.x), (basis_u.y, basis_v.y, n.y, origin.y), (basis_u.z, basis_v.z, n.z, origin.z), (0, 0, 0, 1)))
    # matrix_basis (from location/rotation/scale) is always current; matrix_world is only refreshed on the next
    # depsgraph update, so using it here dropped every offset set just before (ticks, numbers, column all at the origin)
    ob.matrix_basis = mtx @ ob.matrix_basis
    return ob

def rbox(name, size, m, bevel=0.02, seg=2, loc=(0, 0, 0), rot=(0, 0, 0)):
    """Rounded box centred at its origin, then rotated/moved (object transform; applied on join)."""
    sx, sy, sz = size
    ob = box(name, (-sx / 2, -sy / 2, -sz / 2), (sx / 2, sy / 2, sz / 2), m, bevel=bevel, seg=seg)
    ob.rotation_euler = Euler(rot); ob.location = loc
    return ob

def apply_xform(ob):
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)

def disc(name, r, depth, m, verts=40):
    return cylinder(name, r, depth, (0, 0, 0), None, m, verts)

cockpit, cabin = [], []
tells = {k: [] for k in ("Tell_IndL", "Tell_IndR", "Tell_Head", "Tell_Retarder", "Tell_Park", "Tell_Door", "Tell_Engine")}
markers = {}
C = cockpit.append
K = cabin.append

# ================================================================== COCKPIT
# driver's well (lowered floor) and its walls; front landing for the door steps
C(box("WellFloor", (-1.26, -5.95, 0.75), (-0.22, -3.86, 0.79), IM["FloorVinyl"]))
C(box("FrontLanding", (-0.22, -5.95, 0.75), (1.26, -4.86, 0.79), IM["FloorVinyl"]))
C(box("WellWall", (-0.24, -4.86, 0.79), (-0.20, -3.86, 1.15), IM["PanelLight"]))
C(box("WellBack", (-1.26, -3.90, 0.79), (-0.20, -3.86, 1.15), IM["PanelLight"]))
for i, z in enumerate((0.55, 0.75, 0.95)):        # entrance steps with yellow nosing
    y1 = -5.18 + 0.25 * (3 - i)      # B4.1: entrance 0.6 m further back (door moved behind the rounded nose)
    C(box("Step", (0.35, -5.18, 0.40), (1.24, y1, z), IM["FloorVinyl"]))
    C(box("StepNose", (0.35, y1 - 0.04, z - 0.005), (1.24, y1 + 0.002, z + 0.004), IM["StepNose"]))
C(box("DeckEdge", (0.30, -4.28, 1.145), (1.24, -4.24, 1.155), IM["StepNose"]))

# main dashboard: wraparound shelf under the windscreen
dash_prof = [(-5.93, 0.79), (-5.93, 1.60), (-5.88, 1.72), (-5.62, 1.76), (-5.50, 1.70), (-5.48, 0.79)]
C(prism_x("Dash", dash_prof, -1.24, 1.24, IM["DashPlastic"], bevel=0.015))
C(box("DashTopTrim", (-1.24, -5.66, 1.755), (1.24, -5.60, 1.77), IM["DashTrim"]))
# driver pod around the cluster (hood) and the column shroud
pod = [(-5.52, 1.20), (-5.52, 1.80), (-5.44, 1.84), (-5.30, 1.79), (-5.27, 1.74), (-5.40, 1.26)]
C(prism_x("DriverPod", pod, -1.10, -0.34, IM["DashPlastic"], bevel=0.02))

# ---- instrument cluster on a panel tilted toward the eye
EYE = Vector((-0.72, -4.40, 2.12))
CL_C = Vector((-0.72, -5.33, 1.56))           # seen through the upper half of the wheel (between hub and rim)
n_cl = (EYE - CL_C).normalized()
u_cl = Vector((-1, 0, 0))                          # driver's right on the panel
v_cl = n_cl.cross(u_cl).normalized()               # panel "up"
u_cl = v_cl.cross(n_cl).normalized()
def onpanel(ob, a, b, off=0.0):
    return place(ob, u_cl, v_cl, CL_C + u_cl * a + v_cl * b + n_cl * off)
C(onpanel(rbox("ClusterFace", (0.62, 0.30, 0.012), IM["DialFace"], bevel=0.01), 0, 0, -0.004))

def dial(prefix, a, vmax, step, red_from, label, num_div=1):
    """Dial at panel coords (a, 0): face, bezel, ticks and numbers (baked), needle (separate, pivot at centre)."""
    R = 0.088
    face = onpanel(disc(prefix + "Face", R, 0.006, IM["DialFace"]), a, 0.0, 0.004); C(face)
    ring = cylinder(prefix + "Bezel", R + 0.008, 0.012, (0, 0, 0), None, IM["DashTrim"], 48, cap=False); C(onpanel(ring, a, 0.0, 0.006))
    sweep = 240.0
    k = 0
    for v in range(0, vmax + 1, step):
        t = v / vmax; ang = math.radians(-120 + sweep * t)            # clockwise from 12 o'clock, as seen by the driver
        big = (v // step) % 2 == 0
        col = IM["DialRed"] if red_from is not None and v >= red_from else IM["DialPrint"]
        tick = rbox(prefix + "Tick", (0.0035 if big else 0.002, 0.016 if big else 0.009, 0.002), col, bevel=0.0)
        r_t = R - (0.012 if big else 0.008)
        tick.location = (math.sin(ang) * r_t, math.cos(ang) * r_t, 0); tick.rotation_euler = Euler((0, 0, -ang))
        C(onpanel(tick, a, 0.0, 0.009))
        if big:
            tx = text(prefix + "Num", str(v // num_div), 0.0115, (math.sin(ang) * (R - 0.032), math.cos(ang) * (R - 0.032), 0), (0, 0, 0), col, extrude=0.0005)
            C(onpanel(tx, a, 0.0, 0.009))
    C(onpanel(text(prefix + "Label", label, 0.0085, (0, -0.034, 0), (0, 0, 0), IM["DialPrint"], extrude=0.0005), a, 0.0, 0.009))
    # needle: built pointing to 12 o'clock (panel +v), pivot at the dial centre
    me = bpy.data.meshes.new(prefix + "Needle"); bm = bmesh.new()
    pts = [(-0.003, -0.012), (0.003, -0.012), (0.0009, R - 0.006), (-0.0009, R - 0.006)]
    vs = [bm.verts.new((x, y, 0.0)) for x, y in pts]; f = bm.faces.new(vs)
    ext = bmesh.ops.extrude_face_region(bm, geom=[f])
    for vv in [g for g in ext["geom"] if isinstance(g, bmesh.types.BMVert)]: vv.co.z = 0.002
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me); bm.free()
    needle = link(bpy.data.objects.new(prefix + "Needle", me)); needle.data.materials.append(IM["NeedleM"])
    cap = disc(prefix + "Cap", 0.011, 0.006, IM["DashTrim"], 20); cap.location = (0, 0, 0.003)
    needle = join([needle, cap], prefix + "Needle")
    onpanel(needle, a, 0.0, 0.012)
    apply_xform(needle)
    centre = CL_C + u_cl * a + n_cl * 0.012
    needle.data.transform(Matrix.Translation(-centre)); needle.location = centre       # origin at the pivot
    markers[prefix + "Axis"] = centre + n_cl * 0.05                                     # axis tip (toward the driver)
    return needle

needle_rpm = dial("Rpm", -0.16, 3000, 250, 2250, "x100 rpm", 100)
needle_spd = dial("Speed", 0.16, 120, 10, None, "km/h")
# centre display (gear / odometer text drawn by Unity) and tell-tale strip above the dials
C(onpanel(rbox("LCD", (0.075, 0.085, 0.004), IM["Screen"], bevel=0.004), 0.0, 0.005, 0.006))
markers["GearDisplay"] = CL_C + n_cl * 0.012 + v_cl * 0.012
def tell(key, a, glyph, lens, size=0.011):
    t = text(key + "_g", glyph, size, (0, 0, 0), (0, 0, 0), lens, extrude=0.0008)
    tells[key].append(onpanel(t, a, 0.118, 0.010))
tell("Tell_IndL", -0.07, "<", IM["TellGreen"], 0.016)
tell("Tell_IndR", 0.07, ">", IM["TellGreen"], 0.016)
tell("Tell_Head", -0.025, "D", IM["TellBlue"])
tell("Tell_Retarder", 0.025, "R", IM["TellAmber"])
tell("Tell_Park", -0.20, "(P)", IM["TellRed"], 0.009)
tell("Tell_Door", 0.20, "DOOR", IM["TellAmber"], 0.007)
tell("Tell_Engine", -0.135, "+-", IM["TellRed"], 0.009)    # battery / charging (engine not running)
dial_faces = []   # faces are part of the static cockpit; backlight drives the Tell material on the print below
# backlight: the printed numbers and ticks glow at night → collect them as a separate object
backlit = [o for o in cockpit if o.name.startswith(("RpmNum", "SpeedNum", "RpmTick", "SpeedTick", "RpmLabel", "SpeedLabel"))]
for o in backlit: cockpit.remove(o)

# ---- steering wheel (separate, pivot at the hub) and column
W_C = Vector((-0.72, -4.95, 1.60))
n_w = Vector((0, 0.5, 0.866))                       # wheel plane 30° from horizontal, facing the driver
u_w = Vector((-1, 0, 0)); v_w = n_w.cross(u_w).normalized()
def onwheel(ob):
    return place(ob, u_w, v_w, W_C)
rim = tube("WheelRim", [(math.cos(t) * 0.245, math.sin(t) * 0.245, 0) for t in [i * 2 * math.pi / 36 for i in range(37)]], 0.022, IM["FabricDark"], 4)
wparts = [rim]
for ang in (math.radians(-90), math.radians(30), math.radians(150)):    # three spokes (lower + two side)
    sp = rbox("Spoke", (0.05, 0.20, 0.018), IM["DashTrim"], bevel=0.006)
    sp.location = (math.cos(ang) * 0.13, math.sin(ang) * 0.13, -0.01); sp.rotation_euler = Euler((0, 0, ang - math.pi / 2))
    wparts.append(sp)
hub = disc("Hub", 0.075, 0.06, IM["DashPlastic"], 32); hub.location = (0, 0, -0.01); wparts.append(hub)
pad = disc("HornPad", 0.062, 0.012, IM["DashTrim"], 32); pad.location = (0, 0, 0.026); wparts.append(pad)
for bx, by in ((-0.105, 0.035), (-0.105, -0.005), (0.105, 0.035), (0.105, -0.005)):
    b = rbox("WheelBtn", (0.016, 0.014, 0.008), IM["Switch"], bevel=0.003); b.location = (bx, by, 0.008); wparts.append(b)
for o in wparts: onwheel(o)
steering = join(wparts, "SteeringWheel")
steering.data.transform(Matrix.Translation(-W_C)); steering.location = W_C
markers["SteeringAxis"] = W_C + n_w * 0.1
col_len = 0.42
col = cylinder("Column", 0.045, col_len, (0, 0, 0), None, IM["DashPlastic"], 20); col.location = (0, 0, -col_len / 2 - 0.04); onwheel(col); C(col)
shroud = rbox("ColumnShroud", (0.11, 0.09, 0.12), IM["DashPlastic"], bevel=0.02); shroud.location = (0, 0, -0.20); onwheel(shroud); C(shroud)
for side, ln in ((1, "IndicatorStalk"), (-1, "RetarderStalk")):   # +u = driver's right → retarder; left: indicator/wiper
    st = cylinder(ln, 0.009, 0.17, (0, 0, 0), "X", IM["Switch"], 10); st.location = (-side * 0.12, 0.0, -0.20); onwheel(st); C(st)
    knob = rbox(ln + "Knob", (0.035, 0.022, 0.022), IM["Switch"], bevel=0.008); knob.location = (-side * 0.21, 0.0, -0.20); onwheel(knob); C(knob)

# ---- consoles, switches, gear selector, parking brake, vents, visor
# left console (between driver and aisle): switch panel + D/N/R push buttons + parking brake valve
C(box("LeftConsole", (-0.40, -5.48, 0.79), (-0.20, -4.62, 1.36), IM["DashPlastic"], bevel=0.02))
C(box("LeftConsoleTop", (-0.41, -5.48, 1.34), (-0.19, -4.62, 1.38), IM["DashTrim"], bevel=0.01))
for i, lab in enumerate(("D", "N", "R")):
    y = -5.30 + i * 0.075
    C(box("GearBtn" + lab, (-0.35, y, 1.38), (-0.27, y + 0.06, 1.405), IM["Switch"], bevel=0.006))
    C(text("GearLbl" + lab, lab, 0.035, (-0.31, y + 0.03, 1.407), (0, 0, math.pi), IM["SwitchSym"], extrude=0.0005))
C(box("ParkValveBase", (-0.37, -4.95, 1.38), (-0.25, -4.80, 1.40), IM["DashTrim"], bevel=0.006))
C(cylinder("ParkLever", 0.009, 0.10, (-0.31, -4.875, 1.44), None, IM["Rail"], 10))
C(cylinder("ParkKnob", 0.022, 0.03, (-0.31, -4.875, 1.50), None, IM["StepNose"], 16))
# switch rows: dash centre panel and driver's right panel
for (x0, x1, y0) in ((-0.30, 0.30, -5.56), (-1.22, -1.08, -5.56)):
    nx = max(1, int((x1 - x0) / 0.05))
    for row in range(2):
        for i in range(nx):
            x = x0 + 0.025 + i * (x1 - x0) / nx
            C(box("Rocker", (x - 0.012, y0 + row * 0.05, 1.70 - row * 0.04), (x + 0.012, y0 + 0.035 + row * 0.05, 1.725 - row * 0.04), IM["Switch"], bevel=0.003))
            C(box("RockerSym", (x - 0.005, y0 + 0.012 + row * 0.05, 1.7255 - row * 0.04), (x + 0.005, y0 + 0.022 + row * 0.05, 1.727 - row * 0.04), IM["SwitchSym"]))
C(text("DashLbl", "AC   FAN   LIGHTS   WIPER   HAZARD", 0.016, (0.0, -5.60, 1.745), (math.radians(60), 0, math.pi), IM["SwitchSym"], extrude=0.0005))
for x in (-1.12, -0.05, 0.85):        # round dash vents
    C(cylinder("VentRing", 0.05, 0.03, (x, -5.60, 1.77), None, IM["DashTrim"], 24))
    C(cylinder("VentCore", 0.038, 0.032, (x, -5.60, 1.772), None, IM["Switch"], 24))
C(box("DashStorage", (0.25, -5.75, 1.72), (0.75, -5.52, 1.765), IM["DashTrim"], bevel=0.01))
visor = rbox("SunVisor", (0.62, 0.012, 0.22), IM["FabricDark"], bevel=0.008, loc=(-0.72, front_y(3.0) + 0.16, 3.05), rot=(math.radians(-20), 0, 0)); C(visor)
C(rbox("TV", (0.42, 0.05, 0.26), IM["Screen"], bevel=0.01, loc=(0.25, -4.90, 3.14), rot=(math.radians(-8), 0, 0)))
# pedals (separate, hinged)
def pedal(name, hinge, size, tilt):
    p = rbox(name, size, IM["Switch"], bevel=0.008)
    p.location = (0, size[1] / 2, size[2] / 2 + 0.01); p.rotation_euler = Euler((0, 0, 0))
    arm = rbox(name + "Arm", (0.02, 0.02, size[2] + 0.04), IM["DashTrim"], bevel=0.004); arm.location = (0, 0.02, size[2] / 2)
    ob = join([p, arm], name)
    ob.rotation_euler = Euler((math.radians(tilt), 0, 0)); ob.location = hinge
    bpy.ops.object.select_all(action="DESELECT"); ob.select_set(True); bpy.context.view_layer.objects.active = ob
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    markers[name + "Axis"] = Vector(hinge) + Vector((0.1, 0, 0))
    return ob
pedal_acc = pedal("Pedal_Accel", (-0.60, -5.58, 0.80), (0.075, 0.02, 0.24), -35)
pedal_brk = pedal("Pedal_Brake", (-0.86, -5.58, 0.80), (0.12, 0.02, 0.17), -40)

# ---- driver seat (air-suspension pedestal, bolstered cushion and back, headrest, armrests)
DS_X = -0.72
C(box("SeatPedestal", (DS_X - 0.16, -4.68, 0.79), (DS_X + 0.16, -4.22, 0.94), IM["SeatFrame"], bevel=0.02))
C(box("SeatBellows", (DS_X - 0.13, -4.64, 0.94), (DS_X + 0.13, -4.26, 1.10), IM["FabricDark"], bevel=0.03))
C(rbox("DCushion", (0.50, 0.50, 0.14), IM["FabricDark"], bevel=0.05, seg=4, loc=(DS_X, -4.43, 1.19), rot=(math.radians(-4), 0, 0)))
for s in (-1, 1):
    C(rbox("DBolster", (0.07, 0.46, 0.08), IM["FabricDark"], bevel=0.03, loc=(DS_X + s * 0.23, -4.43, 1.27)))
C(rbox("DBack", (0.50, 0.13, 0.78), IM["FabricDark"], bevel=0.05, seg=4, loc=(DS_X, -4.10, 1.68), rot=(math.radians(14), 0, 0)))
for s in (-1, 1):
    C(rbox("DBackBolster", (0.07, 0.12, 0.62), IM["FabricDark"], bevel=0.03, loc=(DS_X + s * 0.24, -4.13, 1.62), rot=(math.radians(14), 0, 0)))
C(rbox("DHeadrest", (0.30, 0.10, 0.20), IM["FabricDark"], bevel=0.04, loc=(DS_X, -3.99, 2.22), rot=(math.radians(14), 0, 0)))
for s in (-1, 1):
    C(rbox("DArmrest", (0.06, 0.34, 0.06), IM["FabricDark"], bevel=0.02, loc=(DS_X + s * 0.30, -4.36, 1.52)))
# low partition behind the driver with a grab rail; entrance poles; extinguisher
C(box("DriverPartition", (-1.24, -3.88, 1.15), (-0.30, -3.84, 1.95), IM["PanelLight"], bevel=0.01))
C(tube("PartitionRail", [(-1.20, -3.86, 1.98), (-0.75, -3.86, 1.99), (-0.30, -3.86, 1.98)], 0.016, IM["Rail"]))
C(tube("EntrancePole", [(0.36, -4.32, 0.95), (0.36, -4.32, 2.40), (0.36, -4.15, 2.9)], 0.018, IM["Rail"]))
C(tube("EntranceRail", [(1.18, -5.10, 1.20), (1.18, -4.65, 1.55), (1.18, -4.32, 1.80)], 0.016, IM["Rail"]))
C(cylinder("Extinguisher", 0.06, 0.38, (0.95, -5.45, 1.00), None, IM["RedItem"], 16))

# ================================================================== CABIN
K(box("CabinFloor", (-1.24, -3.86, FLOOR - 0.04), (1.24, 5.95, FLOOR), IM["FloorVinyl"]))
K(box("AisleStrip", (-0.28, -3.86, FLOOR), (0.28, 5.95, FLOOR + 0.004), IM["Aisle"]))
for s in (1, -1):
    xa, xb = sorted((s * 1.18, s * 1.25))
    K(box("FloorDuct", (xa, -3.86, FLOOR), (xb, 5.90, FLOOR + 0.16), IM["PanelLight"], bevel=0.01))
    xa, xb = sorted((s * 1.12, s * 1.25))
    K(box("WindowSill", (xa, -4.85, 2.0), (xb, 5.42, 2.04), IM["DashPlastic"]))
    # luggage rack (shelf + lip + aluminium edge) and passenger service units underneath
    xa, xb = sorted((s * 0.80, s * 1.22))
    K(box("RackShelf", (xa, -3.8, 3.02), (xb, 5.6, 3.05), IM["PanelLight"]))
    xl = s * 0.80
    K(box("RackLip", (xl - 0.015, -3.8, 2.96), (xl + 0.015, 5.6, 3.10), IM["DashTrim"], bevel=0.005))
    K(box("RackEdge", (xl - 0.02, -3.8, 3.095), (xl + 0.02, 5.6, 3.11), IM["Rail"]))
    xa, xb = sorted((s * 0.72, s * 1.10))
    K(box("PSUStrip", (xa, -3.8, 2.93), (xb, 5.6, 2.96), IM["PanelLight"]))
    # AC duct slope from the rack to the ceiling, with vent slots
    K(prism_y("ACDuct", [(s * 0.80, 3.10), (s * 0.55, 3.38), (s * 0.55, 3.40), (s * 0.82, 3.12)] if s > 0 else [(s * 0.82, 3.12), (s * 0.55, 3.40), (s * 0.55, 3.38), (s * 0.80, 3.10)], -3.8, 5.6, IM["PanelLight"]))
    for y in [i * 0.43 - 3.6 for i in range(22)]:
        K(box("DuctSlot", (s * 0.68 - 0.015, y, 3.235), (s * 0.68 + 0.015, y + 0.28, 3.245), IM["Switch"]))
    # curtains (pleated, folded at the pane joints) on a rail
    xc = s * 1.17
    K(box("CurtainRail", (xc - 0.01, -4.85, 3.16), (xc + 0.01, 5.42, 3.18), IM["Rail"]))
    for yj in (-4.80, -3.05, -1.25, 0.55, 2.35, 4.15, 5.35):
        pts = []
        for i in range(9):
            pts.append((yj - 0.08 + i * 0.02, (0.025 if i % 2 else 0.0)))
        me = bpy.data.meshes.new("Curtain"); bm = bmesh.new()
        top = [bm.verts.new((xc - s * dx, y, 3.15)) for y, dx in pts]
        bot = [bm.verts.new((xc - s * dx, y, 2.08)) for y, dx in pts]
        for i in range(len(pts) - 1): bm.faces.new((top[i], top[i + 1], bot[i + 1], bot[i]))
        bm.to_mesh(me); bm.free()
        cu = link(bpy.data.objects.new("Curtain", me)); cu.data.materials.append(IM["Curtain"])
        sol = cu.modifiers.new("t", "SOLIDIFY"); sol.thickness = 0.006
        K(cu)
    # emergency exit sign + hammer at the 3rd window
    K(text("ExitSign", "EMERGENCY EXIT", 0.05, (s * 1.20, 0.10, 2.92), (math.radians(90), 0, math.radians(90) * (-s)), IM["RedItem"], extrude=0.001))
    K(box("Hammer", (s * 1.18 - 0.02, 0.50, 2.25), (s * 1.18 + 0.02, 0.56, 2.45), IM["RedItem"], bevel=0.005))
# ceiling: central panel, LED strips (cabin lights, separate), hatch frames
K(box("CeilingPanel", (-0.56, -3.9, 3.39), (0.56, 5.6, 3.42), IM["Ceiling"]))
cabin_lights = []
for x in (-0.50, 0.50):
    cabin_lights.append(box("CabinLED", (x - 0.025, -3.7, 3.375), (x + 0.025, 5.5, 3.39), IM["LightLens"]))
for y in (-3.4, 4.6):
    K(box("HatchFrame", (-0.40, y - 0.36, 3.37), (0.40, y + 0.36, 3.39), IM["DashTrim"]))
K(box("RearWall", (-1.24, 5.84, FLOOR), (1.24, 5.88, 3.26), IM["PanelLight"]))   # B4: below the rounder rear dome (inner skin ≈ 3.29 m here)

# ---- seats: one detailed double seat (shared mesh), repeated
def seat_unit(name):
    parts_ = []
    for sx in (-0.225, 0.225):
        parts_.append(rbox("Cushion", (0.42, 0.46, 0.12), IM["Fabric"], bevel=0.035, seg=2, loc=(sx, 0.24, 0.47), rot=(math.radians(-4), 0, 0)))
        parts_.append(rbox("Back", (0.42, 0.10, 0.66), IM["Fabric"], bevel=0.035, seg=2, loc=(sx, 0.53, 0.88), rot=(math.radians(15), 0, 0)))
        parts_.append(rbox("HeadWing", (0.42, 0.14, 0.22), IM["Fabric"], bevel=0.045, seg=2, loc=(sx, 0.64, 1.30), rot=(math.radians(15), 0, 0)))
        parts_.append(rbox("Cover", (0.30, 0.012, 0.18), IM["Cover"], bevel=0.004, seg=1, loc=(sx, 0.565, 1.30), rot=(math.radians(15), 0, 0)))
        parts_.append(rbox("BackShell", (0.40, 0.03, 0.80), IM["DashTrim"], bevel=0.01, seg=1, loc=(sx, 0.63, 0.95), rot=(math.radians(15), 0, 0)))
        parts_.append(rbox("Pocket", (0.30, 0.012, 0.18), IM["FabricDark"], bevel=0.004, seg=1, loc=(sx, 0.67, 0.70), rot=(math.radians(15), 0, 0)))
    for ax in (-0.45, 0.0, 0.45):
        parts_.append(rbox("Armrest", (0.045, 0.36, 0.05), IM["FabricDark"], bevel=0.015, seg=1, loc=(ax, 0.30, 0.70)))
        parts_.append(rbox("ArmPost", (0.03, 0.03, 0.18), IM["SeatFrame"], bevel=0.0, loc=(ax, 0.42, 0.60)))
    parts_.append(rbox("Frame", (0.88, 0.40, 0.05), IM["SeatFrame"], bevel=0.01, seg=1, loc=(0, 0.28, 0.38)))
    parts_.append(rbox("Leg", (0.05, 0.05, 0.36), IM["SeatFrame"], bevel=0.0, loc=(-0.38, 0.30, 0.18)))     # aisle-side pedestal
    parts_.append(tube("Footrest", [(-0.40, -0.10, 0.18), (0.0, -0.12, 0.17), (0.40, -0.10, 0.18)], 0.012, IM["SeatFrame"], 1))
    parts_.append(tube("GrabHandle", [(-0.45, 0.68, 1.36), (-0.40, 0.72, 1.44), (-0.30, 0.72, 1.44)], 0.012, IM["Rail"], 1))
    return join(parts_, name)

proto = seat_unit("SeatPairProto")        # aisle side at local -X (handle, pedestal)
seats = []
y = -3.62
row = 0
while y < 4.6:
    for side in (1, -1):
        cx = side * 0.78
        s_ob = proto.copy(); s_ob.data = proto.data; link(s_ob)
        s_ob.location = (cx, y, FLOOR)
        if side < 0: s_ob.scale = (-1, 1, 1)               # mirror: aisle side faces the centre on both sides
        seats.append(s_ob)
    y += 0.86; row += 1
# rear row (5 seats across the full width)
for cx in (-0.78, 0.0, 0.78):
    s_ob = proto.copy(); s_ob.data = proto.data; link(s_ob); s_ob.location = (cx, 5.0, FLOOR + 0.05); seats.append(s_ob)
for s_ob in seats:
    s_ob.data = s_ob.data.copy()
    bpy.ops.object.select_all(action="DESELECT"); s_ob.select_set(True); bpy.context.view_layer.objects.active = s_ob
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if s_ob.matrix_world.determinant() < 0 or True:
        bm = bmesh.new(); bm.from_mesh(s_ob.data); bmesh.ops.recalc_face_normals(bm, faces=bm.faces); bm.to_mesh(s_ob.data); bm.free()
bpy.data.objects.remove(proto)
cabin.extend(seats)
SEAT_ROWS = row

# ---- B5: driver's cockpit moved 0.20 m rearward to clear the raked JB3-style front (approved 15-20 cm).
# Floors, steps, entrance, partition and the route board stay; everything the driver uses moves together
# (dashboard, cluster, wheel, column, stalks, consoles, pedals, driver seat, eye point and instrument markers).
COCKPIT_SHIFT = 0.20
_STAY = ("WellFloor", "FrontLanding", "WellWall", "WellBack", "Step", "StepNose", "DeckEdge", "EntrancePole", "EntranceRail",
         "Extinguisher", "DriverPartition", "PartitionRail", "TV", "SunVisor")
for _o in cockpit:
    if _o and _o.name.split(".")[0] not in _STAY: _o.location.y += COCKPIT_SHIFT
for _o in [steering, needle_rpm, needle_spd, pedal_acc, pedal_brk] + backlit + [o for v in tells.values() for o in v]:
    if _o: _o.location.y += COCKPIT_SHIFT
for _k in list(markers): markers[_k] = markers[_k] + Vector((0, COCKPIT_SHIFT, 0))
EYE = EYE + Vector((0, COCKPIT_SHIFT, 0))

# ---- outputs for the main script
cockpit.extend(interior)                 # route board / LED text built by the main script
cockpit_static = join(cockpit, "Interior_Cockpit")
nose_mesh(cockpit_static, subdiv=0.12)   # B4.1: dashboard, landing and well follow the rounded nose (no poke-through)
cabin_static = join(cabin, "Interior_Cabin")
nose_mesh(cabin_static, subdiv=0.15)     # B4.2: rear wall / racks follow the rounded rear corners
cockpit_parts = {
    "SteeringWheel": steering, "RpmNeedle": needle_rpm, "SpeedNeedle": needle_spd,
    "Pedal_Accel": pedal_acc, "Pedal_Brake": pedal_brk,
    "DialPrint": join(backlit, "DialPrint"),
    "CabinLights": join(cabin_lights, "CabinLights"),
}
for k, v in tells.items(): cockpit_parts[k] = join(v, k)
cockpit_markers = dict(markers)
cockpit_markers["CabinEye"] = EYE
print("INTERIOR seats", len(seats) * 2 - 1, "rows", SEAT_ROWS)
