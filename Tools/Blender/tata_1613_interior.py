"""Cockpit and saloon of the Tata 1613 / ACGL hill bus (exec'd by build_tata_1613.py with --interior; shares its helpers).
FROM PHOTOS of HRTC buses (private; other buses of the class, not this exact body): 2+2 blue seats with grey moulded backs and black grab handles, tube racks,
black poles, ceiling grab rails on brackets, white laminate ceiling, green window posts, framed glass partition and guard rail, stepped front platform.
LISTED: analogue cluster, power steering, 5 forward + reverse manual. ESTIMATED: the whole dashboard, engine cover, floor heights, seat count and pitch.
Objects carry "grp" exactly as in the Volvo (moving parts by name), so one exporter can serve both."""
import importlib.util
def _mod(n): s = importlib.util.spec_from_file_location(n, os.path.join(HERE, n + ".py")); m = importlib.util.module_from_spec(s); s.loader.exec_module(m); return m
DEC = _mod("tata_1613_decals"); FL, FF, CEIL = .95, 1.10, 2.79; DX = -.72; EYE = Vector((DX, -2.62, 2.20)); MARK = {"CabinEye": EYE.copy()}; GRP = ["cockpit"]; X, Z = (1, 0, 0), (0, 0, 1)
_w = {"nodes", "tag", "T_", "mesh_of", "ibox", "rod", "frame", "plate", "slab", "decal_quad", "yfront", "needle", "sect", "shell_pt"}; _t = ast.parse(open(os.path.join(HERE, "volvo_9600_interior.py")).read()); _t.body = [n for n in _t.body if isinstance(n, ast.FunctionDef) and n.name in _w]
assert {n.name for n in _t.body} == _w; exec(compile(_t, "volvo_9600_interior.py (functions)", "exec"))
for n, c, me, r, k in (("SeatBlue", (.018, .085, .22), 0, .55, .1), ("SeatShell", (.36, .36, .34), 0, .55, 0), ("Laminate", (.74, .75, .72), 0, .22, .3), ("PostGreen", (.025, .20, .085), 0, .4, .3), ("PanelLam", (.50, .55, .50), 0, .5, 0), ("FloorSteel", (.20, .20, .195), .3, .6, 0), ("Alu", (.46, .47, .48), .9, .36, 0), ("DashBlack", (.028, .029, .031), 0, .6, 0),
                       ("DashGrey", (.13, .135, .14), 0, .6, 0), ("Rexine", (.022, .022, .024), 0, .5, .1), ("PanelBlack", (.010, .010, .012), 0, .35, 0), ("WheelGrey", (.018, .018, .020), 0, .45, 0), ("Steel", (.55, .56, .58), 1, .3, 0), ("RedItem", (.45, .012, .012), 0, .35, 0), ("LampWarm", (.95, .93, .85), 0, .4, 0)): mat(n, c, me, r, k)
mat("Needle", (.80, .10, .02), 0, .4, 0, .2); mat("ClearGlass", (.6, .68, .7), 0, .03, 0, 0, .10); mat("Decal", (1, 1, 1), 0, .45)
_nt, _b, _new, _ln = nodes("Decal"); _i = _new("ShaderNodeTexImage"); _i.image = bpy.data.images.load(os.path.join(HERE, "livery_1613", "Cockpit_Decals.png")); _ln(_i.outputs[0], _b.inputs["Base Color"])
def ext(name, prof, x0, x1, m, bev=.012, seg=3):
    """Section in (y, z), extruded along x."""
    a = sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(prof, prof[1:] + prof[:1])); prof = prof if a > 0 else prof[::-1]; bm = bmesh.new(); A_ = [bm.verts.new((x0, y, z)) for y, z in prof]; B_ = [bm.verts.new((x1, y, z)) for y, z in prof]; n = len(prof); bm.faces.new(A_[::-1]); bm.faces.new(B_)
    for i in range(n): bm.faces.new((A_[i], A_[(i + 1) % n], B_[(i + 1) % n], B_[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bev: bmesh.ops.bevel(bm, geom=[e for e in bm.edges if e.calc_face_angle(0) > .5], offset=bev, segments=seg, profile=.5, affect="EDGES", clamp_overlap=True)
    return mesh_of(name, bm, [m])
# ================================================================ dashboard (ESTIMATED: plain moulded shelf, square binnacle, switch row)
ext("Dash", [(-3.66, 1.19), (-3.66, 1.575), (-3.42, 1.60), (-3.36, 1.585), (-3.345, 1.46), (-3.42, 1.22)], -1.17, 1.17, "DashGrey", .022, 4); ext("DashTop", [(-3.67, 1.572), (-3.67, 1.585), (-3.42, 1.612), (-3.38, 1.60), (-3.42, 1.595)], -1.165, 1.165, "DashBlack", .004)
ext("Binnacle", [(-3.60, 1.44), (-3.60, 1.60), (-3.44, 1.735), (-3.325, 1.742), (-3.318, 1.715), (-3.395, 1.70), (-3.335, 1.475), (-3.33, 1.44)], DX - .285, DX + .285, "DashBlack", .010); [ext("BinnacleCheek", [(-3.56, 1.44), (-3.50, 1.69), (-3.44, 1.738), (-3.322, 1.742), (-3.315, 1.44)], DX + s * .285 - .016, DX + s * .285 + .016, "DashBlack", .007) for s in (1, -1)]
ibox("GloveLid", (.42, -3.362, 1.29), (1.02, -3.352, 1.44), "DashBlack", .004).rotation_euler = (0, 0, 0); ibox("GloveLatch", (.69, -3.356, 1.405), (.75, -3.342, 1.425), "Chrome", .003); ibox("FrontPanel", (-1.17, -3.66, FF), (1.17, -3.62, 1.24), "PanelLam", .004, 1)
CL = Vector((DX, -3.366, 1.588)); ncl = Vector((0, .955, .296)).normalized(); ucl = Vector((-1, 0, 0)); vcl = ncl.cross(ucl).normalized(); MCL = Matrix((ucl, vcl, ncl)).transposed().to_4x4(); MCL.translation = CL + ncl * .012
plate("ClusterBox", rounded([(-.222, -.080), (.222, -.080), (.222, .080), (-.222, .080)], .014), -.02, -.002, "PanelBlack", .002, MCL); decal_quad("DialPrint", "cluster", .42, .147, MCL @ Matrix.Translation((0, 0, .001)), "DialPrint")
for k, nm in (("rpm", "RpmNeedle"), ("speed", "SpeedNeedle")): a, b, r, a0, sw, *_ = DEC.G[k]; needle(nm, a, b, r, a0 + sw / 2)
for k, nm in (("oil", "OilNeedle"), ("temp", "TempNeedle"), ("fuel", "FuelNeedle"), ("air", "AirNeedle")): a, b = DEC.SMALL[k]; needle(nm, a, b, .018, 90, .005, .0011)
decal_quad("LCD", "lcd", .040, .013, MCL @ Matrix.Translation((0, -.055, .002)), "decal"); MARK["GearDisplay"] = MCL @ Vector((0, -.055, .006))
for k, a, b in (("IndL", -.012, .055), ("IndR", .012, .055), ("Head", 0, .034), ("Park", 0, .013), ("Air", 0, -.008), ("Engine", -.012, -.029), ("Door", .012, -.029)): decal_quad("Tell_" + k, k, .014, .014, MCL @ Matrix.Translation((a, b, .002)), "Tell_" + k)
fd = Vector((0, .996, .087)); decal_quad("Switches", "switches", .46, .0736, frame((-.155, -3.342, 1.52), (-1, 0, 0), fd.cross(Vector((-1, 0, 0)))), "decal"); ibox("Radio", (.13, -3.40, 1.475), (.33, -3.335, 1.545), "PanelBlack", .006); [tag(disc_at("RadioKnob", Vector((x, -3.334, 1.51)), Vector((0, 1, 0)), .013, "Alu", .012, 14)) for x in (.155, .305)]
# steering wheel: thin black rim, four plain spokes, round horn pad
WC = Vector((DX, -3.06, 1.665)); MW = Matrix((Vector((-1, 0, 0)), Vector((0, -.857, .515)), Vector((0, .515, .857)))).transposed().to_4x4(); MW.translation = WC; MARK["SteeringAxis"] = WC + MW.to_3x3() @ Vector((0, 0, .1)); GRP[0] = "SteeringWheel"; bm = bmesh.new(); N1, N2, Rw = 56, 12, .236
v = [[bm.verts.new(((Rw + .0145 * math.cos(q)) * math.cos(p), (Rw + .0145 * math.cos(q)) * math.sin(p), .0145 * math.sin(q))) for q in [2 * math.pi * j / N2 for j in range(N2)]] for p in [2 * math.pi * i / N1 for i in range(N1)]]
for i in range(N1):
    for j in range(N2): bm.faces.new((v[i][j], v[(i + 1) % N1][j], v[(i + 1) % N1][(j + 1) % N2], v[i][(j + 1) % N2]))
T_(mesh_of("Rim_", bm, ["WheelGrey"], 0), MW); plate("HornPad", circle((0, 0), .068, 32), -.055, -.012, "PanelBlack", .012, MW, 3); plate("Hub", circle((0, 0), .050, 24), -.12, -.05, "WheelGrey", .004, MW)
for a in (20, 160, 232, 308): c, s_ = math.cos(math.radians(a)), math.sin(math.radians(a)); pts = [(.055 * c - s_ * w, .055 * s_ + c * w) for w in (-.020, .020)] + [(.228 * c - s_ * w, .228 * s_ + c * w) for w in (.014, -.014)]; plate("Spoke", pts[::-1] if sum(p[0] * q[1] - q[0] * p[1] for p, q in zip(pts, pts[1:] + pts[:1])) < 0 else pts, -.040, -.026, "WheelGrey", .004, MW)
GRP[0] = "cockpit"; rod("Column", [MW @ Vector((0, 0, z)) for z in (-.11, -.24, -.60)], .038, "PanelBlack", 16)
for s, nm in ((1, "Retarder"), (-1, "Indicator")): rod(nm + "Stalk", [MW @ Vector((s * .04, .015, -.12)), MW @ Vector((s * .14, .035, -.11)), MW @ Vector((s * .20, .045, -.10))], .0065, "PanelBlack")
def pedal(name, x, w, h, z): o = plate(name, rounded([(-w / 2, 0), (w / 2, 0), (w / 2, h), (-w / 2, h)], .012), 0, .014, "Rubber", .003); o["grp"] = name; o.matrix_world = Matrix.Translation((x, -3.46, z)) @ Matrix.Rotation(math.radians(52), 4, "X"); MARK[name + "Axis"] = Vector((x + .1, -3.46, z))
pedal("Pedal_Accel", DX - .19, .075, .21, FF + .03); pedal("Pedal_Brake", DX - .04, .085, .12, FF + .09); pedal("Pedal_Clutch", DX + .14, .085, .12, FF + .09)
# engine cover beside the driver, long gear lever out of its rear corner, hand brake valve on the right
slab("EngineCover", [((0, y, FF + h / 2 - .02), w, h / 2 + .02, X, Z) for y, w, h in ((-3.42, .36, .34), (-3.36, .385, .37), (-2.45, .385, .37), (-2.24, .37, .33), (-2.20, .34, .28))], "Rexine", 28, 7); ibox("CoverTrim", (-.40, -3.42, FF), (.40, -2.18, FF + .035), "Alu", .006); [ibox("CoverLatch", (s * .392 - .008, y - .03, FF + .06), (s * .392 + .008, y + .03, FF + .13), "Steel", .003) for s in (1, -1) for y in (-3.0, -2.5)]
ibox("CoverMat", (-.30, -3.30, FF + .371), (.30, -2.40, FF + .380), "DashBlack", .004); GX, GY, GZ = -.30, -2.58, FF + .37
bm = bmesh.new(); st = [(0, .075), (.02, .072), (.035, .050), (.05, .056), (.07, .034), (.085, .038), (.11, .016)]; rs = [[bm.verts.new((GX + r * math.cos(t), GY + r * math.sin(t), GZ + z)) for t in [2 * math.pi * k / 18 for k in range(18)]] for z, r in st]
for a, b in zip(rs, rs[1:]):
    for k in range(18): bm.faces.new((a[k], a[(k + 1) % 18], b[(k + 1) % 18], b[k]))
mesh_of("GearBoot", bm, ["Rubber"], 0); GRP[0] = "GearLever"; kn = Vector((GX - .10, GY - .20, GZ + .37)); rod("GearRod", [(GX, GY, GZ + .08), (GX - .015, GY - .03, GZ + .18), (GX - .075, GY - .15, GZ + .27), kn], .0085, "Steel", 10); slab("GearKnob", [(kn + Vector((0, 0, z)), r, r, X, (0, 1, 0)) for z, r in ((-.028, .012), (-.018, .022), (0, .027), (.016, .024), (.026, .014))], "PanelBlack", 18, 2)
decal_quad("KnobPattern", "knob", .019, .019, frame(kn + Vector((0, 0, .0268)), (-1, 0, 0), (0, -1, 0)), "GearLever"); MARK["GearLeverPivot"] = Vector((GX, GY, GZ)); GRP[0] = "cockpit"
ibox("SideConsole", (-1.20, -3.30, 1.36), (-1.06, -2.98, 1.42), "DashGrey", .012); GRP[0] = "ParkLever"; pb = Vector((-1.13, -3.12, 1.42)); rod("ParkRod", [pb, pb + Vector((0, .015, .075))], .008, "Steel"); slab("ParkKnob", [(pb + Vector((0, .016, .075 + z)), r, r, X, (0, 1, 0)) for z, r in ((0, .010), (.01, .020), (.03, .020), (.04, .010))], "RedItem", 14, 2); MARK["ParkLeverPivot"] = pb; GRP[0] = "cockpit"
# driver's seat: plain rexine seat with a low back on a steel frame
Y0S = -2.76; [ibox("SeatFrame", (DX + s * .19 - .015, Y0S - .14, FF), (DX + s * .19 + .015, Y0S + .30, FF + .30), "Frame", .004, 1) for s in (1, -1)]; ibox("SeatPan", (DX - .23, Y0S - .19, FF + .29), (DX + .23, Y0S + .32, FF + .325), "Frame", .006); slab("DCushion", [((DX, Y0S - .21 + .09 * k, FF + .375), w, h, X, Z) for k, (w, h) in enumerate(((.18, .02), (.235, .050), (.24, .056), (.24, .054), (.24, .050), (.22, .03)))], "Rexine", 18)
bk = lambda h: (DX, Y0S + .27 + h * .22, FF + .40 + h); slab("DBack", [sect(bk(h), w, d, .22) for h, w, d in ((0, .18, .03), (.05, .23, .05), (.35, .235, .055), (.55, .215, .048), (.62, .18, .028))], "Rexine", 20); slab("DHead", [sect(bk(h), w, d, .22) for h, w, d in ((.66, .09, .02), (.69, .13, .04), (.80, .13, .042), (.84, .10, .02))], "Rexine", 16); rod("DHeadPost", [bk(.55), bk(.70)], .010, "Steel")
# ================================================================ shell
def face_in(o):      # the game draws one side only: turn every face of a lining towards the middle of the cabin
    bm = bmesh.new(); bm.from_mesh(o.data); bm.normal_update(); bmesh.ops.reverse_faces(bm, faces=[f for f in bm.faces if f.normal.dot(Vector((0, max(-2.6, min(3.0, f.calc_center_median().y)), 1.75)) - f.calc_center_median()) < 0]); bm.to_mesh(o.data); bm.free(); return o
def win_open(s):
    p = [(YF + DF + .20, -2.60, 1.68, 2.38)] if s < 0 else [(YF + DF + .22, -2.06, 1.92, 2.64), (-1.87, -1.27, 1.72, 2.56), (2.37, 2.95, 1.72, 2.56)]
    if s < 0: xs = [SX(k) for k in (655, 495, 370, 265, 176)]; return p + [(a + .035, b - .035, 1.92, 2.64) for a, b in zip(xs, xs[1:])] + [(SX(152) + .07, SX(110) - .07, 1.72, 2.56), (3.17, 3.60, 1.92, 2.64)]
    st = (2.30 + 1.20) / 4; return p + [(-1.20 + st * k + .045, -1.20 + st * (k + 1) - .035, 1.92, 2.64) for k in range(4)] + [(3.08, 3.60, 1.92, 2.64)]
WELL = [(-1.94, -1.20), (2.30, 3.02)]
def inner_wall(s):
    op = win_open(s); lo = lambda y: SILL + .04 if s > 0 and any(a < y < b for a, b in WELL) else 1.095 if min(abs(y - AXF), abs(y - AXR)) < .62 else FL; ys = sorted(set([-3.60, YR - .19] + [a + d for a in (AXF, AXR) for d in (-.62, .62)] + [c for o in op for c in o[:2]] + ([c for w in WELL for c in w] if s > 0 else []))); zs = sorted(set([SILL + .04, FL, 1.095, 1.60, 2.70] + [c for o in op for c in o[2:]]))
    ref = lambda a, m: [a[i] + (a[i + 1] - a[i]) * k / n for i in range(len(a) - 1) for n in [max(1, math.ceil((a[i + 1] - a[i]) / m))] for k in range(n)] + [a[-1]]; ys, zs = ref(ys, .4), ref(zs, .3); bm = bmesh.new(); V = {}; vt = lambda i, j, off: V.setdefault((i, j, off), bm.verts.new(shell_pt(s, ys[i], zs[j], off))); solid = set(); mid = lambda i, j: ((ys[i] + ys[i + 1]) / 2, (zs[j] + zs[j + 1]) / 2)
    hole = lambda y, z: any(a < y < b and c < z < d for a, b, c, d in op)
    for i in range(len(ys) - 1):
        for j in range(len(zs) - 1):
            y, z = mid(i, j)
            if hole(y, z) or z < lo(y): continue
            f = bm.faces.new((vt(i, j, .045), vt(i + 1, j, .045), vt(i + 1, j + 1, .045), vt(i, j + 1, .045))); f.material_index = 1 if z > 1.86 else 0; solid.add((i, j))
    for i in range(len(ys) - 1):
        for j in range(len(zs) - 1):
            if not hole(*mid(i, j)): continue
            for a, b, nb in (((i, j), (i + 1, j), (i, j - 1)), ((i, j + 1), (i + 1, j + 1), (i, j + 1)), ((i, j), (i, j + 1), (i - 1, j)), ((i + 1, j), (i + 1, j + 1), (i + 1, j))):
                if nb in solid: bm.faces.new((vt(*a, .045), vt(*b, .045), vt(*b, .016), vt(*a, .016))).material_index = 1
    bm.normal_update()
    for f in bm.faces:
        c = f.calc_center_median()
        if f.normal.dot(Vector((0, c.y * .98, 2.0)) - c) < 0: f.normal_flip()
    me = bpy.data.meshes.new("InnerWall"); bm.to_mesh(me); bm.free(); [me.materials.append(MAT[m]) for m in ("PanelLam", "PostGreen")]; return tag(link(me, "InnerWall"), "cabin")
GRP[0] = "cabin"; inner_wall(1); inner_wall(-1); hw = lambda z: smooth_tab(WIDTH, z) - .045
# sliding window frames and inner guard bars
for s in (1, -1):
    for a, b, c, d in win_open(s):
        if d - c < .73 and b - a < 1.0 or b - a > 1.0:
            if c > 1.9: rod("WinRail", [(s * (hw(2.40) + .02), a, 2.40), (s * (hw(2.40) + .02), b, 2.40)], .013, "Alu", 6); rod("WinMid", [(s * (hw(2.15) + .02), (a + b) / 2, c), (s * (hw(2.35) + .02), (a + b) / 2, 2.40)], .010, "Alu", 6)
rod("DrvWinMid", [(-(hw(1.68) + .02), (win_open(-1)[0][0] - 2.60) / 2, 1.68), (-(hw(2.38) + .02), (win_open(-1)[0][0] - 2.60) / 2, 2.38)], .011, "Rubber", 6)
ceil_z = lambda x: CEIL - .11 * max(0, (abs(x) - .75) / .43) ** 2; bm = bmesh.new(); cx = [1.116 - .124 * k for k in range(19)]; cy = [-3.60 + .5 * k for k in range(15)] + [3.72]; vv = [[bm.verts.new((x, y, ceil_z(x) - (.06 * smooth(-3.2, -3.62, -(-y)) if y < -3.2 else 0))) for x in cx] for y in cy]
for a, b in zip(vv, vv[1:]):
    for k in range(18): bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
face_in(mesh_of("Ceiling", bm, ["Laminate"]))
for k in range(8): y = -2.7 + .88 * k; rod("CeilStrip", [(x, y, ceil_z(x) - .004) for x in (1.14, .9, .6, 0, -.6, -.9, -1.14)], .010, "Alu", 6)
for x in (-.72, .72): rod("CeilStripL", [(x, -3.4, CEIL - .004), (x, 3.75, CEIL - .004)], .008, "Alu", 6)
for y in (-2.26, -.5, 1.26, 3.0): tag(disc_at("CeilLamp", Vector((0, y, CEIL - .004)), Vector((0, 0, -1)), .085, "LampWarm", .03, 24)); tag(disc_at("CeilLampRing", Vector((0, y, CEIL - .002)), Vector((0, 0, -1)), .105, "Alu", .012, 24))
# front header with notice, green sun strip on the top of the screen; rear bulkhead with the rear window opening
bm = bmesh.new(); hv = [[bm.verts.new((x, y, z)) for y, z in ((-3.28, 2.80), (-3.40, 2.60), (yfront(x, 2.60) + .05 + .10 * max(0, abs(x) - .9), 2.60))] for x in [1.10 - .11 * k for k in range(21)]]      # follows the curved screen
for a, b in zip(hv, hv[1:]): [bm.faces.new((a[k], b[k], b[k + 1], a[k + 1])) for k in range(2)]
face_in(mesh_of("Header", bm, ["Laminate"])); decal_quad("HeaderText", "nosmoke", .42, .06, frame((.45, -3.335, 2.695), (-1, 0, 0), (0, .514, .857)), "decal"); decal_quad("HeaderHRTC", "hrtc", .84, .07, frame((-.35, -3.335, 2.695), (-1, 0, 0), (0, .514, .857)), "decal")
bm = bmesh.new(); xs_ = [1.00 - .20 * k for k in range(11)]; vv = [[bm.verts.new((x, yfront(x, z) + .02, z)) for x in xs_] for z in (2.47, 2.60)]; [bm.faces.new((vv[0][k], vv[0][k + 1], vv[1][k + 1], vv[1][k])) for k in range(10)]; o = mesh_of("SunStrip", bm, ["PostGreen"], 0); face_in(o); c = o.copy(); c.data = o.data.copy(); SC.collection.objects.link(c); c.data.flip_normals(); c.data.transform(Matrix.Translation((0, -.003, 0)))
for s in (1, -1): slab("APillar", [((s * (hw(z) - .045), yfront(1.10, z) + .16, z), .035, .10, X, (0, 1, 0)) for z in (1.58, 1.9, 2.3, 2.70)], "PostGreen", 12, 4)
yb = YR - .19; [ibox("RearWall", lo, hi, "PanelLam", .003, 1) for lo, hi in (((-1.18, yb, FL), (1.18, yb + .03, 1.87)), ((-1.12, yb, 2.47), (1.12, yb + .02, 2.70)), ((-.98, yb, 2.70), (.98, yb + .02, 2.79)), ((-1.15, yb, 1.87), (-.965, yb + .02, 2.47)), ((.965, yb, 1.87), (1.15, yb + .02, 2.47)), ((-.035, yb, 1.87), (.035, yb + .03, 2.47)))]
decal_quad("ExitSign", "exit", .42, .087, frame((-(hw(2.63) - .012), 2.77, 2.64), (0, -1, 0), (0, 0, 1)), "decal")
# floors, step to the front platform, stepwells, wheel boxes
WB0, WB1, WX = AXR - .62, AXR + .62, .53; ibox("Floor", (-WX, -2.12, FL - .03), (WX, 3.78, FL), "FloorSteel", .002, 1); [ibox("FloorS", (min(x0, x1), a, FL - .03), (max(x0, x1), b, FL), "FloorSteel", .002, 1) for x0, x1, a, b in ((-1.20, -WX, -2.0, WB0), (-1.20, -WX, WB1, 3.74), (WX, .70, -2.12, WB0), (WX, .70, WB1, 3.74), (.70, 1.20, -2.0, -1.94), (.70, 1.20, -1.20, WB0), (.70, 1.20, WB1, 2.30), (.70, 1.20, 3.02, 3.74))]; ibox("Platform", (-1.20, -3.60, FF - .02), (1.21, -2.12, FF), "FloorSteel", .002, 1); ibox("PlatformRiser", (-1.21, -2.14, FL), (1.21, -2.10, FF), "PostGreen", .003, 1); ibox("PlatformNose", (-.42, -2.15, FF - .006), (1.21, -2.09, FF + .004), "Alu", .002, 1)
for k in range(9): x = -.30 + .075 * k; ibox("FloorRib", (x - .006, -2.05, FL), (x + .006, 3.0, FL + .004), "Alu", 0, 1)
for a, b in WELL:
    ibox("Step1", (.96, a, SILL + .035), (1.19, b, SILL + .06), "FloorSteel", .002, 1); ibox("Step2", (.70, a, .65), (.98, b, .68), "FloorSteel", .002, 1); [ibox("StepNose", (x - .012, a, z - .02), (x + .012, b, z + .003), "Yellow", .002, 1) for x, z in ((.97, .68), (.70, FL))]; ibox("Riser1", (.955, a, SILL + .04), (.965, b, .66), "PanelLam", 0, 1); ibox("Riser2", (.69, a, .66), (.70, b, FL - .02), "PanelLam", 0, 1); [ibox("WellSide", (.70, y - .006, SILL + .04), (1.19, y + .006, FL - .001), "PanelLam", 0, 1) for y in (a, b)]
for s in (1, -1):      # hollow: top plate and three sides, clear of the arch
    for lo, hi in (((WX, WB0, 1.085), (1.20, WB1, 1.10)), ((WX - .01, WB0, FL), (WX + .005, WB1, 1.10)), ((WX, WB0 - .01, FL), (1.20, WB0 + .003, 1.10)), ((WX, WB1 - .003, FL), (1.20, WB1 + .01, 1.10))): ibox("WheelBox", (min(s * lo[0], s * hi[0]), lo[1], lo[2]), (max(s * lo[0], s * hi[0]), hi[1], hi[2]), "FloorSteel", .002, 1)
# partition behind the driver, guard rail, poles, grab rails, racks
YP = -2.10; ibox("PartLower", (-1.19, YP - .012, FF), (-.47, YP + .012, 1.72), "PanelLam", .004, 1); [ibox("PartFrame", lo, hi, "PostGreen", .010) for lo, hi in (((-1.18, YP - .02, 1.70), (-.45, YP + .02, 1.75)), ((-1.13, YP - .02, 2.52), (-.45, YP + .02, 2.58)), ((-.50, YP - .02, FF), (-.45, YP + .02, CEIL)), ((-1.18, YP - .02, 1.70), (-1.13, YP + .02, 2.53)))]; ibox("PartGlass", (-1.15, YP - .003, 1.74), (-.49, YP + .003, 2.53), "ClearGlass", 0, 1)
rod("GuardTop", [(-.47, YP, 1.72), (.18, YP, 1.72), (.20, YP, 1.70), (.20, YP, FL)], .016, "PanelBlack", 10); [rod("GuardMid", [(-.47, YP, z), (.20, YP, z)], .011, "PanelBlack", 8) for z in (1.42,)]; rod("GuardMid", [(-.13, YP, 1.42), (-.13, YP, 1.72)], .011, "PanelBlack", 8)
for x, y in ((.24, -1.12), (-.24, .20), (.24, 2.24), (.68, -2.02)): rod("Pole", [(x, y, FL if y > -2.1 else FF), (x, y, CEIL)], .017, "PanelBlack", 12); tag(disc_at("PoleFoot", Vector((x, y, FL)), Vector((0, 0, 1)), .04, "PanelBlack", .01, 14))
for x in (-.30, .30):
    rod("GrabRail", [(x, -1.95, CEIL - .10), (x, 3.45, CEIL - .10)], .015, "Alu", 10)
    for k in range(7): y = -1.85 + .87 * k; rod("RailBracket", [(x, y, CEIL), (x, y, CEIL - .10)], .010, "PanelBlack", 6); ibox("RailClamp", (x - .024, y - .03, CEIL - .125), (x + .024, y + .03, CEIL - .075), "PanelBlack", .008)
for s in (1, -1):
    for x, z in ((1.13, 2.50), (1.05, 2.485), (.97, 2.47), (.89, 2.46), (.81, 2.465), (.785, 2.52)): rod("RackTube", [(s * x, -1.9, z), (s * x, 3.6, z)], .009, "Alu", 7)
    for k in range(7): y = -1.85 + .90 * k; rod("RackArm", [(s * 1.17, y, 2.515), (s * .97, y, 2.462), (s * .80, y, 2.455), (s * .785, y, 2.52), (s * .775, y, ceil_z(.775))], .009, "Alu", 7)
for a, b in WELL: rod("DoorRail", [(.74, a - .03, FL + .02), (.74, a - .03, 1.75), (1.12, a - .03, 1.75)], .014, "PanelBlack", 10); rod("DoorRail", [(.74, b + .03, FL + .02), (.74, b + .03, 1.75), (1.12, b + .03, 1.75)], .014, "PanelBlack", 10)
# ================================================================ seats (HRTC photo: grey moulded back with a recessed handle, blue cover folded over the top, black top handle)
def seat_pair():
    p0 = set(bpy.data.objects); b = lambda c, h, o=0: (c, .40 + h * .20 + o, .42 + h)
    for c in (-.225, .225):
        slab("Cushion", [((c, .02 + .085 * k, .43), w, h, X, Z) for k, (w, h) in enumerate(((.17, .02), (.205, .045), (.21, .050), (.21, .048), (.205, .040), (.18, .02)))], "SeatBlue", 14)
        slab("Pad", [sect(b(c, h), w, d, .2) for h, w, d in ((.03, .17, .02), (.07, .20, .035), (.30, .205, .042), (.50, .20, .038), (.57, .18, .02))], "SeatBlue", 16); slab("Shell", [sect(b(c, h, .040), w, d, .2) for h, w, d in ((-.04, .17, .012), (0, .205, .020), (.30, .212, .022), (.50, .206, .022), (.545, .19, .014))], "SeatShell", 20, 5)
        slab("Cap", [sect(b(c, h, .022), w, d, .2) for h, w, d in ((.43, .211, .050), (.44, .214, .054), (.56, .207, .052), (.60, .185, .040), (.61, .16, .025))], "SeatBlue", 18, 5); rod("TopHandle", [b(c + x, h, .03) for x, h in ((-.175, .55), (-.165, .645), (-.135, .675), (.135, .675), (.165, .645), (.175, .55))], .015, "PanelBlack", 10)
        slab("Recess", [sect(b(c, h, .0615), w, .003, .2) for h, w in ((.29, .05), (.30, .085), (.335, .105), (.37, .085), (.38, .05))], "Trim_" if "Trim_" in MAT else "DashGrey", 14, 2.2); rod("BackHandle", [b(c + x, .335, o) for x, o in ((-.075, .06), (-.06, .088), (.06, .088), (.075, .06))], .011, "PanelBlack", 8)
    ibox("SeatRail", (-.43, .05, .345), (.43, .085, .38), "Frame", .004, 1); ibox("SeatRail", (-.43, .36, .345), (.43, .395, .38), "Frame", .004, 1); [rod("Leg", [(x, .07, .36), (x, .09, .02), (x, .36, .02), (x, .38, .36)], .014, "Frame", 8) for x in (-.36, .36)]
    nw = [o for o in bpy.data.objects if o not in p0]; bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in nw]; bpy.context.view_layer.objects.active = nw[0]; bpy.ops.object.join(); o = bpy.context.view_layer.objects.active; o.data.transform(o.matrix_world); o.matrix_world = Matrix(); o.name = "SeatPair"; return o
bpy.context.view_layer.update(); proto = seat_pair(); ns = 0
def put(x, y, z=FL): global ns; o = proto.copy(); SC.collection.objects.link(o); o.matrix_world = Matrix.Translation((x, y, z)); tag(o, "cabin"); ns += 2
def trim(o, z):      # the seats over the wheel boxes stand on the box: shorten the legs, keep the seat height
    o.data = o.data.copy()
    for v in o.data.vertices: v.co.z = max(v.co.z, z)
for r in range(6): put(-.735, -1.90 + .70 * r)
for r in range(4): put(.735, -1.02 + .78 * r)
bpy.context.view_layer.update()
for o in [o for o in SC.objects if o.name.startswith("SeatPair") and o != proto and WB0 - .4 < o.location.y < WB1 - .05]: trim(o, 1.103 - FL)
put(.735, -2.95, FF); put(-.735, 3.12); put(.735, 3.12); one = proto.copy(); one.data = proto.data.copy(); SC.collection.objects.link(one); bm = bmesh.new(); bm.from_mesh(one.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.x > -.003], context="VERTS"); bm.to_mesh(one.data); bm.free(); one.matrix_world = Matrix.Translation((.225, 3.12, FL)); tag(one, "cabin"); ns += 1
print("SEATS", ns, "tris per pair", sum(len(p.vertices) - 2 for p in proto.data.polygons)); bpy.data.objects.remove(proto)
for k, v in MARK.items(): e = bpy.data.objects.new(k, None); e.location = v; e.empty_display_size = .04; SC.collection.objects.link(e)
bpy.context.view_layer.update(); cnt = {}
for o in SC.objects:
    if o.type == "MESH" and "grp" in o: cnt[o["grp"]] = cnt.get(o["grp"], 0) + sum(len(p.vertices) - 2 for p in o.data.polygons)
print("INTERIOR TRIS", cnt)
