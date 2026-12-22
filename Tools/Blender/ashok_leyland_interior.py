"""Cockpit and saloon of the HRTC Ashok Leyland ordinary bus (exec'd by build_ashok_leyland.py with --interior; shares its helpers).
FROM PHOTOS of HRTC ordinary buses (private; not this exact bus): blue 2+2 seats with grey moulded backs and black handles, black rack tubes, bare sheet-metal ceiling with ribs,
green window posts, steel front pole; green painted metal boxes, steel grab rail and route board behind the screen (Inside_HRTC_bus_at_Theog).
ESTIMATED: the whole dashboard (no usable photo of a Leyland one was found), engine cover, floor heights, seat count and pitch.
Objects carry "grp" exactly as in the Volvo and Tata, so one exporter can serve all."""
import importlib.util
def _mod(n): s = importlib.util.spec_from_file_location(n, os.path.join(HERE, n + ".py")); m = importlib.util.module_from_spec(s); s.loader.exec_module(m); return m
def borrow_src(path, want, *subs):
    src = open(os.path.join(HERE, path)).read(); t = ast.parse(src); got = {n.name: ast.get_source_segment(src, n) for n in t.body if isinstance(n, ast.FunctionDef) and n.name in want}; assert set(got) == set(want), set(want) - set(got)
    code = "\n".join(got.values())
    for a, b in subs: assert a in code, a; code = code.replace(a, b)
    exec(compile(code, path + " (functions)", "exec"), globals())
DEC = _mod("ashok_leyland_decals"); FL, FF, CEIL = .95, 1.10, 2.93; DX = -.70; EYE = Vector((DX, -2.70, 2.27)); MARK = {"CabinEye": EYE.copy()}; GRP = ["cockpit"]; X, Z = (1, 0, 0), (0, 0, 1); AH, AT = .70, 1.16      # half length and height of the wheel boxes
borrow_src("volvo_9600_interior.py", ["nodes", "tag", "T_", "mesh_of", "ibox", "rod", "frame", "plate", "slab", "decal_quad", "yfront", "needle", "sect", "shell_pt"])
borrow_src("tata_1613_interior.py", ["ext", "face_in", "seat_pair", "inner_wall"], ("1.095", "(AT - .005)"), (".62", "AH"), ("2.70]", "2.76]"), ("1.60, 2.76", "1.745, 2.76"), ("z > 1.86", "z > 1.745"), ("-3.60", "-3.66"))
for n, c, me, r, k in (("SeatBlue", (.020, .11, .27), 0, .5, .15), ("SeatShell", (.36, .36, .34), 0, .55, 0), ("Laminate", (.52, .53, .53), .55, .34, 0), ("PostGreen", (.018, .26, .10), 0, .38, .3), ("PanelLam", (.44, .55, .47), 0, .5, 0), ("FloorSteel", (.19, .19, .185), .3, .6, 0), ("Alu", (.46, .47, .48), .9, .36, 0), ("DashBlack", (.024, .024, .025), 0, .62, 0), ("DashGreen", (.030, .19, .095), 0, .42, .25),
                       ("DashGrey", (.13, .135, .14), 0, .6, 0), ("Rexine", (.050, .030, .022), 0, .5, .1), ("PanelBlack", (.010, .010, .012), 0, .35, 0), ("WheelGrey", (.018, .018, .020), 0, .40, .1), ("Steel", (.55, .56, .58), 1, .3, 0), ("RedItem", (.45, .012, .012), 0, .35, 0), ("LampWarm", (.95, .93, .85), 0, .4, 0)): mat(n, c, me, r, k)
mat("Needle", (.85, .82, .70), 0, .4, 0, .15); mat("ClearGlass", (.6, .68, .7), 0, .03, 0, 0, .10); mat("Decal", (1, 1, 1), 0, .45)
_nt, _b, _new, _ln = nodes("Decal"); _i = _new("ShaderNodeTexImage"); _i.image = bpy.data.images.load(os.path.join(HERE, "livery_al", "Cockpit_Decals.png")); _ln(_i.outputs[0], _b.inputs["Base Color"])
# ================================================================ dashboard: green sheet metal, black flat instrument plate with separate round dials
ext("Dash", [(-3.76, 1.24), (-3.76, 1.70), (-3.52, 1.715), (-3.47, 1.69), (-3.47, 1.30), (-3.52, 1.24)], -1.16, 1.16, "DashGreen", .012, 3); ext("DashTop", [(-3.77, 1.70), (-3.77, 1.716), (-3.52, 1.732), (-3.455, 1.705), (-3.455, 1.685), (-3.52, 1.71)], -1.155, 1.155, "DashBlack", .005); ibox("FrontPanel", (-1.17, -3.775, FF), (1.17, -3.75, 1.28), "PanelLam", .004, 1)
CL = Vector((DX, -3.452, 1.735)); ncl = Vector((0, .940, .342)).normalized(); ucl = Vector((-1, 0, 0)); vcl = ncl.cross(ucl).normalized(); MCL = Matrix((ucl, vcl, ncl)).transposed().to_4x4(); MCL.translation = CL + ncl * .012
ext("Binnacle", [(-3.66, 1.56), (-3.66, 1.70), (-3.535, 1.845), (-3.485, 1.838), (-3.412, 1.632), (-3.425, 1.56)], DX - .315, DX + .315, "DashGreen", .012); ibox("BinnacleHood", (DX - .315, -3.55, 1.838), (DX + .315, -3.435, 1.850), "DashBlack", .005)
plate("ClusterPlate", rounded([(-.288, -.104), (.288, -.104), (.288, .104), (-.288, .104)], .008), -.02, -.002, "PanelBlack", .002, MCL); decal_quad("DialPrint", "cluster", DEC.W_M, DEC.H_M, MCL @ Matrix.Translation((0, 0, .001)), "DialPrint"); [tag(disc_at("PlateScrew", MCL @ Vector((x, y, -.001)), ncl, .005, "Steel", .003, 8)) for x in (-.279, .279) for y in (-.094, .094)]
def ring(a, b, r):      # chrome bezel of one instrument
    bm = bmesh.new(); pr = [(r - .001, .001), (r + .001, .009), (r + .005, .009), (r + .008, .001)]; n = 40; v = [[bm.verts.new((a + q * math.cos(2 * math.pi * k / n), b + q * math.sin(2 * math.pi * k / n), z)) for q, z in pr] for k in range(n)]
    for k in range(n):
        for j in range(3): bm.faces.new((v[k][j], v[k][j + 1], v[(k + 1) % n][j + 1], v[(k + 1) % n][j]))
    bm.normal_update(); (sum(f.normal.z for f in bm.faces) < 0) and bmesh.ops.reverse_faces(bm, faces=bm.faces[:]); T_(mesh_of("Bezel", bm, ["Chrome"], 0), MCL)
for k, nm in (("rpm", "RpmNeedle"), ("speed", "SpeedNeedle")): a, b, r, a0, sw, *_ = DEC.G[k]; needle(nm, a, b, r, a0 + sw / 2); ring(a, b, DEC.RB)
for k, nm in (("oil", "OilNeedle"), ("temp", "TempNeedle"), ("fuel", "FuelNeedle"), ("air", "AirNeedle")): a, b = DEC.SMALL[k]; needle(nm, a, b, .021, 90, .005, .0011); ring(a, b, DEC.RS)
decal_quad("LCD", "lcd", .034, .012, MCL @ Matrix.Translation((0, -.088, .002)), "decal"); MARK["GearDisplay"] = MCL @ Vector((0, -.088, .006))
for k, a, b in (("IndL", -.178, -.034), ("IndR", .178, -.034), ("Head", -.236, .034), ("Park", .236, .034), ("Air", 0, .078), ("Engine", 0, .055), ("Door", 0, .032)): decal_quad("Tell_" + k, k, .015, .015, MCL @ Matrix.Translation((a, b, .002)), "Tell_" + k)
# row of chrome toggle switches on the flat of the dash, with a printed label strip
SWM = frame((-.06, -3.468, 1.643), (-1, 0, 0), (0, 0, 1)); ibox("SwitchPlate", (-.32, -3.475, 1.600), (.20, -3.466, 1.686), "PanelBlack", .003); decal_quad("Switches", "switches", .50, .08, SWM @ Matrix.Translation((0, 0, .004)), "decal")
for i in range(10): c = Vector((-.06 + .225 - .05 * i, -3.462, 1.660)); tag(disc_at("ToggleBase", c, Vector((0, 1, 0)), .010, "Steel", .006, 12)); rod("Toggle", [c, c + Vector((0, .024, -.010 if i % 3 else .010))], .0035, "Chrome", 8)
ibox("KeyPlate", (DX - .315 - .10, -3.476, 1.60), (DX - .315 - .04, -3.462, 1.66), "Steel", .003); tag(disc_at("Key", Vector((DX - .385, -3.462, 1.63)), Vector((0, 1, 0)), .014, "Chrome", .014, 14))
ibox("Locker", (.42, -3.474, 1.33), (1.04, -3.464, 1.62), "DashGreen", .004); ibox("LockerLatch", (.70, -3.466, 1.575), (.76, -3.452, 1.60), "Steel", .003); [ibox("LockerHinge", (x, -3.466, 1.325), (x + .06, -3.458, 1.345), "Steel", .002) for x in (.50, .90)]
decal_quad("RouteBoard", "route", .56, .061, frame((.62, yfront(.62, 1.83) + .035, 1.835), (1, 0, 0), (0, 0, 1)), "decal"); ibox("RouteBoardBack", (.33, yfront(.62, 1.83) + .038, 1.80), (.91, yfront(.62, 1.83) + .048, 1.87), "Alu", .003)
# steel grab rail in front of the conductor's seat (Theog photo)
rod("FrontRail", [(1.08, -3.30, FF), (1.08, -3.30, 1.93), (1.05, -3.30, 1.96), (.13, -3.30, 1.96), (.10, -3.30, 1.93), (.10, -3.30, 1.52)], .017, "Steel", 12); rod("FrontRailMid", [(1.08, -3.30, 1.60), (.10, -3.30, 1.60)], .012, "Steel", 10)
# steering wheel: large thin black rim, two pairs of round steel spokes, small pad
WC = Vector((DX, -3.13, 1.745)); MW = Matrix((Vector((-1, 0, 0)), Vector((0, -.883, .469)), Vector((0, .469, .883)))).transposed().to_4x4(); MW.translation = WC; MARK["SteeringAxis"] = WC + MW.to_3x3() @ Vector((0, 0, .1)); GRP[0] = "SteeringWheel"; bm = bmesh.new(); N1, N2, Rw, Rt = 60, 12, .250, .0125
v = [[bm.verts.new(((Rw + Rt * math.cos(q)) * math.cos(p), (Rw + Rt * math.cos(q)) * math.sin(p), Rt * math.sin(q))) for q in [2 * math.pi * j / N2 for j in range(N2)]] for p in [2 * math.pi * i / N1 for i in range(N1)]]
for i in range(N1):
    for j in range(N2): bm.faces.new((v[i][j], v[(i + 1) % N1][j], v[(i + 1) % N1][(j + 1) % N2], v[i][(j + 1) % N2]))
T_(mesh_of("Rim_", bm, ["WheelGrey"], 0), MW); plate("HornPad", round_circle((0, 0), .050, 28), -.050, -.018, "PanelBlack", .012, MW, 3); plate("Hub", round_circle((0, 0), .044, 24), -.12, -.05, "WheelGrey", .004, MW)
for a in (0, 180, 270): c, s_ = math.cos(math.radians(a)), math.sin(math.radians(a)); [rod("Spoke", [MW @ Vector((.035 * c - s_ * w, .035 * s_ + c * w, -.050)), MW @ Vector((.14 * c - s_ * w * 1.3, .14 * s_ + c * w * 1.3, -.030)), MW @ Vector((.246 * c - s_ * w * 1.5, .246 * s_ + c * w * 1.5, -.002))], .0052, "Steel", 8) for w in (-.014, .014)]
GRP[0] = "cockpit"; rod("Column", [MW @ Vector((0, 0, z)) for z in (-.11, -.26, -.66)], .030, "DashGreen", 16); rod("IndicatorStalk", [MW @ Vector((-.03, .015, -.12)), MW @ Vector((-.13, .035, -.11)), MW @ Vector((-.19, .045, -.10))], .0055, "Steel"); tag(disc_at("StalkTip", MW @ Vector((-.195, .046, -.10)), MW.to_3x3() @ Vector((-1, .1, 0)), .010, "PanelBlack", .014, 12))
def pedal(name, x, w, h, z): o = plate(name, rounded([(-w / 2, 0), (w / 2, 0), (w / 2, h), (-w / 2, h)], .010), 0, .014, "Rubber", .003); o["grp"] = name; o.matrix_world = Matrix.Translation((x, -3.55, z)) @ Matrix.Rotation(math.radians(52), 4, "X"); MARK[name + "Axis"] = Vector((x + .1, -3.55, z))
pedal("Pedal_Accel", DX - .20, .07, .23, FF + .03); pedal("Pedal_Brake", DX - .05, .09, .10, FF + .10); pedal("Pedal_Clutch", DX + .14, .09, .10, FF + .10)
# engine box: green folded sheet metal with a padded lid, straight long gear lever beside it, hand brake valve on the right
EH = .40; ext("EngineBox", [(-3.46, FF), (-3.46, FF + EH), (-2.36, FF + EH), (-2.28, FF + EH - .10), (-2.28, FF)], -.30, .42, "DashGreen", .016, 3); ibox("EngineLid", (-.28, -3.30, FF + EH), (.40, -2.40, FF + EH + .035), "Rexine", .015, 3); [ibox("BoxLatch", (x - .006, y - .03, FF + EH - .10), (x + .006, y + .03, FF + EH - .02), "Steel", .003) for x in (-.306, .426) for y in (-3.05, -2.6)]; [ibox("BoxRib", (x - .004, -3.2 + .2 * k, FF + .06), (x + .004, -3.17 + .2 * k, FF + EH - .14), "DashGreen", .003) for x in (-.302, .422) for k in range(5)]
GX, GY, GZ = -.385, -2.92, FF; bm = bmesh.new(); st = [(0, .070), (.02, .068), (.04, .046), (.06, .052), (.085, .030), (.10, .034), (.13, .014)]; rs = [[bm.verts.new((GX + r * math.cos(t), GY + r * math.sin(t), GZ + z)) for t in [2 * math.pi * k / 18 for k in range(18)]] for z, r in st]
for a, b in zip(rs, rs[1:]):
    for k in range(18): bm.faces.new((a[k], a[(k + 1) % 18], b[(k + 1) % 18], b[k]))
mesh_of("GearBoot", bm, ["Rubber"], 0); GRP[0] = "GearLever"; kn = Vector((GX + .02, GY + .02, GZ + .66)); rod("GearRod", [(GX, GY, GZ + .10), (GX, GY, GZ + .28), (GX + .01, GY + .015, GZ + .46), kn], .0095, "Steel", 10); slab("GearKnob", [(kn + Vector((0, 0, z)), r, r, X, (0, 1, 0)) for z, r in ((-.030, .012), (-.020, .024), (0, .030), (.018, .026), (.028, .014))], "PanelBlack", 18, 2)
decal_quad("KnobPattern", "knob", .020, .020, frame(kn + Vector((0, 0, .0288)), (-1, 0, 0), (0, -1, 0)), "GearLever"); MARK["GearLeverPivot"] = Vector((GX, GY, GZ)); GRP[0] = "cockpit"
ibox("SideConsole", (-1.19, -3.38, 1.42), (-1.06, -3.10, 1.47), "DashGreen", .006); GRP[0] = "ParkLever"; pb = Vector((-1.12, -3.22, 1.47)); rod("ParkRod", [pb, pb + Vector((0, .015, .075))], .008, "Steel"); slab("ParkKnob", [(pb + Vector((0, .016, .075 + z)), r, r, X, (0, 1, 0)) for z, r in ((0, .010), (.01, .020), (.03, .020), (.04, .010))], "RedItem", 14, 2); MARK["ParkLeverPivot"] = pb; GRP[0] = "cockpit"
Y0S = -2.84; [ibox("SeatFrame", (DX + s * .19 - .015, Y0S - .14, FF), (DX + s * .19 + .015, Y0S + .30, FF + .34), "DashGreen", .004, 1) for s in (1, -1)]; ibox("SeatPan", (DX - .23, Y0S - .19, FF + .33), (DX + .23, Y0S + .32, FF + .365), "Frame", .006); slab("DCushion", [((DX, Y0S - .21 + .09 * k, FF + .415), w, h, X, Z) for k, (w, h) in enumerate(((.18, .02), (.225, .050), (.23, .056), (.23, .054), (.23, .050), (.21, .03)))], "Rexine", 18)
bk = lambda h: (DX, Y0S + .27 + h * .20, FF + .44 + h); slab("DBack", [sect(bk(h), w, d, .20) for h, w, d in ((0, .18, .03), (.05, .225, .045), (.35, .23, .050), (.50, .215, .044), (.57, .18, .026))], "Rexine", 20)
# ================================================================ shell
WELL = [(D(2.90), D(3.60)), (AXR + .74, AXR + 1.46)]; hw = lambda z: smooth_tab(WIDTH, z) - .045
def bays(s):
    if s > 0: a0, b0 = WELL[0][1] + .07, WELL[1][0] - .07; st = (b0 - a0) / 3; return [(D(.37), D(1.53)), (D(1.60), D(2.80))] + [(a0 + st * k + .03, a0 + st * (k + 1) - .03) for k in range(3)] + [(WELL[1][1] + .08, YR - .32)]
    a0, b0 = D(.96), YR - .27; st = (b0 - a0) / 6; return [(a0 + st * k + .03, min(YR - .32, a0 + st * (k + 1) - .03)) for k in range(6)]
def win_open(s): return ([(D(.36), D(.84), 1.80, 2.60)] if s < 0 else [(a + .09, b - .09, 1.81, 2.55) for a, b in WELL]) + [(a, b, 1.80, 2.69) for a, b in bays(s)]
GRP[0] = "cabin"; inner_wall(1); inner_wall(-1)
for s in (1, -1):
    for a, b in bays(s): x = s * (hw(2.32) + .018); rod("WinRail", [(x, a, 2.32), (x, b, 2.32)], .015, "PostGreen", 6); m = (a + b) / 2; rod("WinMid", [(s * (hw(1.9) + .018), m, 1.80), (x, m, 2.32)], .009, "Alu", 6); [rod("InnerGuard", [(s * (hw(z) + .004), a, z), (s * (hw(z) + .004), b, z)], .007, "Frame", 6) for z in (1.92, 2.05)]
ceil_z = lambda x: CEIL - .185 * (abs(x) / 1.12) ** 2.2; drop = lambda y: .045 * smooth(-3.2, -3.62, -(-y)) * (y < -3.2) + .09 * smooth(3.0, 3.72, y); cy = [-3.66 + .5 * k for k in range(15)] + [3.76]; bm = bmesh.new(); cx = [1.116 - .124 * k for k in range(19)]; vv = [[bm.verts.new((x, y, ceil_z(x) - drop(y))) for x in cx] for y in cy]
for a, b in zip(vv, vv[1:]):
    for k in range(18): bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
face_in(mesh_of("Ceiling", bm, ["Laminate"]))
for k in range(9): y = -2.95 + .80 * k; rod("CeilRib", [(x, y, ceil_z(x) - drop(y) - .004) for x in (1.13, .9, .6, .3, 0, -.3, -.6, -.9, -1.13)], .012, "Alu", 6)
for y in (-2.55, -.95, .65, 2.25): tag(disc_at("CeilLamp", Vector((0, y, CEIL - .004)), Vector((0, 0, -1)), .070, "LampWarm", .035, 24)); tag(disc_at("CeilLampRing", Vector((0, y, CEIL - .002)), Vector((0, 0, -1)), .090, "Steel", .012, 24))
bm = bmesh.new(); hv = [[bm.verts.new((x, y, z)) for y, z in ((-3.45, 2.885 - .12 * (abs(x) / 1.1) ** 2.2), (-3.56, 2.715), (yfront(x, 2.70) + .05 + .10 * max(0, abs(x) - .9), 2.70))] for x in [1.10 - .11 * k for k in range(21)]]
for a, b in zip(hv, hv[1:]): [bm.faces.new((a[k], b[k], b[k + 1], a[k + 1])) for k in range(2)]
face_in(mesh_of("Header", bm, ["PostGreen"])); hf = lambda x: frame((x, -3.488, 2.79), (-1, 0, 0), (0, .54, .84)); decal_quad("HeaderText", "nosmoke", .36, .051, hf(.50), "decal"); decal_quad("HeaderHRTC", "hrtc", .72, .060, hf(-.30), "decal")
for n_ in ("SunStripL", "SunStripR"):      # painted strip read backwards from inside, as in the photo
    o = bpy.data.objects[n_]; c = o.copy(); c.data = o.data.copy(); c.name = "InnerStrip"; SC.collection.objects.link(c); c.data.flip_normals(); c.data.transform(Matrix.Translation((0, .022, 0))); tag(c, "cabin")
rod("DividerIn", [(0, yfront(0, z) + .035, z) for z in (1.76, 2.0, 2.3, 2.70)], .020, "PostGreen", 10)
for s in (1, -1): slab("APillar", [((s * (hw(z) - .05), yfront(1.10, z) + .15, z), .036, .11, X, (0, 1, 0)) for z in (1.72, 2.0, 2.4, 2.74)], "PostGreen", 12, 4)
yb = YR - .19; [ibox("RearWall", lo, hi, m, .003, 1) for lo, hi, m in (((-1.18, yb, FL), (1.18, yb + .03, 1.83), "PanelLam"), ((-1.12, yb, 2.63), (1.12, yb + .02, 2.76), "PostGreen"), ((-.98, yb, 2.76), (.98, yb + .02, 2.83), "PostGreen"), ((-1.15, yb, 1.83), (-1.0, yb + .02, 2.63), "PostGreen"), ((1.0, yb, 1.83), (1.15, yb + .02, 2.63), "PostGreen"))]
decal_quad("ExitSign", "exit", .42, .087, frame((-(hw(2.72) - .014), 2.77, 2.725), (0, -1, 0), (0, 0, 1)), "decal")
WB0, WB1, WX = AXR - AH, AXR + AH, .53; YP = -2.20; ibox("Floor", (-WX, YP - .02, FL - .03), (WX, 3.78, FL), "FloorSteel", .002, 1)
[ibox("FloorS", (min(x0, x1), a, FL - .03), (max(x0, x1), b, FL), "FloorSteel", .002, 1) for x0, x1, a, b in ((-1.20, -WX, AXF + AH, WB0), (-1.20, -WX, WB1, 3.74), (WX, .70, AXF + AH, WB0), (WX, .70, WB1, 3.74), (.70, 1.20, AXF + AH, WELL[0][0]), (.70, 1.20, WELL[0][1], WB0), (.70, 1.20, WB1, WELL[1][0]), (.70, 1.20, WELL[1][1], 3.74))]
ibox("Platform", (-WX, -3.68, AT - .07), (WX, YP, AT - .05), "FloorSteel", .002, 1); [ibox("PlatformS", (min(s * WX, s * 1.215), -3.68, AT - .07), (max(s * WX, s * 1.215), AXF - AH, AT - .05), "FloorSteel", .002, 1) for s in (1, -1)]; [ibox("ArchLip", (min(s * WX, s * 1.215), AXF - AH - .004, AT - .06), (max(s * WX, s * 1.215), AXF - AH + .006, AT), "FloorSteel", .001, 1) for s in (1, -1)]; [ibox("ArchTop", (min(s * WX, s * 1.215), AXF - AH, AT - .018), (max(s * WX, s * 1.215), YP + .30, AT), "FloorSteel", .004, 1) for s in (1, -1)]; [ibox("ArchBack", (min(s * WX, s * 1.20), YP + .29, FL), (max(s * WX, s * 1.20), YP + .30, AT), "PostGreen", .001, 1) for s in (1, -1)]; [ibox("ArchSide", (s * WX - .005, AXF - AH, FL), (s * WX + .005, YP + .30, AT), "PostGreen", .001, 1) for s in (1, -1)]; ibox("PlatformRiser", (-WX, YP - .02, FL), (WX, YP, AT - .05), "PostGreen", .003, 1); ibox("PlatformNose", (-WX, YP - .03, AT - .056), (WX, YP + .012, AT - .046), "Alu", .002, 1)
for k in range(9): x = -.30 + .075 * k; ibox("FloorRib", (x - .006, YP + .06, FL), (x + .006, 3.0, FL + .004), "Alu", 0, 1)
for a, b in WELL: ibox("Step1", (.96, a, SILL + .035), (1.19, b, SILL + .06), "FloorSteel", .002, 1); ibox("Step2", (.70, a, .67), (.98, b, .70), "FloorSteel", .002, 1); [ibox("StepNose", (x - .012, a, z - .02), (x + .012, b, z + .003), "Yellow", .002, 1) for x, z in ((.97, .70), (.70, FL))]; ibox("Riser1", (.955, a, SILL + .04), (.965, b, .68), "PostGreen", 0, 1); ibox("Riser2", (.69, a, .68), (.70, b, FL - .02), "PostGreen", 0, 1); [ibox("WellSide", (.70, y - .006, SILL + .04), (1.19, y + .006, FL - .001), "PostGreen", 0, 1) for y in (a, b)]
for s in (1, -1):
    for lo, hi in (((WX, WB0, AT - .015), (1.20, WB1, AT)), ((WX - .01, WB0, FL), (WX + .005, WB1, AT)), ((WX, WB0 - .01, FL), (1.20, WB0 + .003, AT)), ((WX, WB1 - .003, FL), (1.20, WB1 + .01, AT))): ibox("WheelBox", (min(s * lo[0], s * hi[0]), lo[1], lo[2]), (max(s * lo[0], s * hi[0]), hi[1], hi[2]), "FloorSteel", .002, 1)
# driver's cage: sheet-metal half wall, steel tube frame with bars instead of the Tata's glass
PZ = AT - .05; ibox("PartLower", (-1.19, YP - .012, PZ), (-.44, YP + .012, 1.78), "PostGreen", .004, 1); rod("CagePost", [(-.44, YP, PZ), (-.44, YP, CEIL - .02)], .019, "Steel", 12); [rod("CageBar", [(-1.14, YP, z), (-.44, YP, z)], .012, "Steel", 8) for z in (1.90, 2.02, 2.14, 2.60)]; [rod("CageUp", [(x, YP, 1.78), (x, YP, 2.60)], .010, "Steel", 8) for x in (-.80,)]
for x, y, m in ((.24, -.98, "Steel"), (-.26, .30, "PanelBlack"), (.26, 2.28, "PanelBlack"), (.66, -1.06, "Steel")): rod("Pole", [(x, y, FL), (x, y, ceil_z(x))], .017, m, 12); tag(disc_at("PoleFoot", Vector((x, y, FL)), Vector((0, 0, 1)), .04, m, .01, 14))
for x in (-.30, .30):
    rod("GrabRail", [(x, YP + .15, CEIL - .13), (x, 3.40, CEIL - .13)], .015, "Alu", 10)
    for k in range(7): y = YP + .25 + .88 * k; rod("RailBracket", [(x, y, CEIL - drop(y)), (x, y, CEIL - .13)], .010, "PanelBlack", 6); ibox("RailClamp", (x - .024, y - .03, CEIL - .155), (x + .024, y + .03, CEIL - .105), "PanelBlack", .008)
for s in (1, -1):
    for x, z in ((1.12, 2.60), (1.03, 2.575), (.94, 2.555), (.85, 2.545), (.77, 2.55), (.735, 2.62)): rod("RackTube", [(s * x, YP + .1, z), (s * x, 3.6, z)], .008, "Frame", 7)
    for k in range(7): y = YP + .15 + .92 * k; rod("RackArm", [(s * 1.16, y, 2.61), (s * .94, y, 2.548), (s * .77, y, 2.54), (s * .735, y, 2.62), (s * .72, y, ceil_z(.72) - drop(y))], .008, "Frame", 7)
for a, b in WELL: [rod("DoorRail", [(.74, y, FL + .02), (.74, y, 1.80), (1.12, y, 1.80)], .015, "Steel", 10) for y in (a - .03, b + .03)]
# ================================================================ seats
bpy.context.view_layer.update(); proto = seat_pair(); ns = 0
def put(x, y, z=FL): global ns; o = proto.copy(); SC.collection.objects.link(o); o.matrix_world = Matrix.Translation((x, y, z)); tag(o, "cabin"); ns += 2; return o
def trim(o, z):
    o.data = o.data.copy()
    for v in o.data.vertices: v.co.z = max(v.co.z, z)
P_ = .72; rows = [put(-.735, -1.82 + P_ * r) for r in range(7)] + [put(.735, -.22 + .75 * r) for r in range(3)] + [put(.735, -1.62)] + [put(x, 3.14) for x in (-.735, .735)]; bpy.context.view_layer.update()
for o in rows:
    if WB0 - .42 < o.location.y < WB1 - .05: trim(o, AT + .003 - FL)
put(.785, -2.98, PZ); one = proto.copy(); one.data = proto.data.copy(); SC.collection.objects.link(one); bm = bmesh.new(); bm.from_mesh(one.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.x > -.003], context="VERTS"); bm.to_mesh(one.data); bm.free(); one.matrix_world = Matrix.Translation((.225, 3.14, FL)); tag(one, "cabin"); ns += 1
print("SEATS", ns); bpy.data.objects.remove(proto)
for k, v in MARK.items(): e = bpy.data.objects.new(k, None); e.location = v; e.empty_display_size = .04; SC.collection.objects.link(e)
bpy.context.view_layer.update(); cnt = {}
for o in SC.objects:
    if o.type == "MESH" and "grp" in o: cnt[o["grp"]] = cnt.get(o["grp"], 0) + sum(len(p.vertices) - 2 for p in o.data.polygons)
print("INTERIOR TRIS", cnt)
