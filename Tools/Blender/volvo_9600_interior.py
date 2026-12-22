"""Cockpit and saloon of the Volvo 9600 12.2 m (exec'd by build_volvo_9600.py with --interior; shares its helpers).
MEASURED BY EYE from the brochure photos (private): dash layout, burl band, driver-facing console, cluster, wheel shape, side console,
seat, saloon seats, racks, curtains. VERIFIED: 43 seats, 6-speed manual, wheel 0.50 m (9400 sheet). ESTIMATED: floor heights (0.88 / 1.30),
all interior depths, the manual lever and clutch (the brochure photo shows the I-Shift selector of the longer coach), seat pitch, HRTC trim colours.
Objects are grouped by the custom property "grp": cockpit, cabin, decal, or the name of a moving part."""
import importlib.util
_d = os.path.dirname(os.path.abspath(sys.argv[sys.argv.index("-P") + 1]))
_s = importlib.util.spec_from_file_location("v96decals", os.path.join(_d, "volvo_9600_decals.py")); DEC = importlib.util.module_from_spec(_s); _s.loader.exec_module(DEC)
DFL, CFL, CEIL = 0.88, 1.30, 3.36           # driver floor, saloon floor, ceiling
DX = -0.68                                   # driver's centre line
EYE = Vector((DX, -4.74, 2.08))
MARK = {"CabinEye": EYE.copy()}

mat("Beige", (.40, .31, .235), 0, .62); mat("BeigeLight", (.66, .53, .36), 0, .6); mat("DashTop", (.030, .032, .038), 0, .62); mat("PanelBlack", (.010, .010, .012), 0, .35)
mat("Leather", (.030, .032, .037), 0, .38); mat("Fabric", (.024, .026, .032), 0, .9); mat("Stitch", (.75, .16, .02), 0, .7); mat("WheelGrey", (.075, .080, .092), 0, .5); mat("Steel", (.55, .56, .58), 1, .3)
mat("RackBeige", (.56, .43, .27), 0, .55); mat("DuctBlue", (.03, .035, .085), 0, .45); mat("Carpet", (.035, .037, .042), 0, .95); mat("Curtain", (.012, .07, .36), 0, .85); mat("LEDStrip", (.95, .97, 1), 0, .3, 0, 3.0)
mat("Yellow", (.75, .42, .02), 0, .6); mat("RedItem", (.45, .012, .012), 0, .35); mat("Needle", (.75, .04, .015), 0, .4, 0, .15); mat("Header", (.05, .053, .06), 0, .7); mat("Trim", (.12, .12, .125), .3, .4); mat("ClearGlass", (.6, .68, .7), 0, .03, 0, 0, .06)
def nodes(n): m = MAT[n]; nt = m.node_tree; return nt, nt.nodes["Principled BSDF"], nt.nodes.new, nt.links.new
def wood(n, dark, light, plank):
    nt, b, new, ln = nodes(n); tc = new("ShaderNodeTexCoord"); mp = new("ShaderNodeMapping"); ln(tc.outputs["Object"], mp.inputs[0]); r = new("ShaderNodeValToRGB"); r.color_ramp.elements[0].color = (*dark, 1); r.color_ramp.elements[1].color = (*light, 1)
    if plank:
        mp.inputs["Rotation"].default_value = (0, 0, math.pi / 2); br = new("ShaderNodeTexBrick"); br.inputs["Scale"].default_value = 1; br.inputs["Brick Width"].default_value = .62; br.inputs["Row Height"].default_value = .085; br.inputs["Mortar Size"].default_value = .0012
        br.inputs["Color1"].default_value = (.75, .75, .75, 1); br.inputs["Color2"].default_value = (1.25, 1.25, 1.25, 1); br.inputs["Mortar"].default_value = (.35, .35, .35, 1); ln(mp.outputs[0], br.inputs[0])
        no = new("ShaderNodeTexNoise"); m2 = new("ShaderNodeMapping"); m2.inputs["Scale"].default_value = (60, 3.5, 1); ln(tc.outputs["Object"], m2.inputs[0]); ln(m2.outputs[0], no.inputs[0]); no.inputs["Detail"].default_value = 5
        ln(no.outputs[0], r.inputs[0]); r.color_ramp.elements[0].position = .3; r.color_ramp.elements[1].position = .72; mu = new("ShaderNodeMix"); mu.data_type = "RGBA"; mu.blend_type = "MULTIPLY"; mu.inputs["Factor"].default_value = 1; ln(r.outputs[0], mu.inputs["A"]); ln(br.outputs[0], mu.inputs["B"]); ln(mu.outputs["Result"], b.inputs["Base Color"])
    else:       # burl: warped noise with dark eyes
        a = new("ShaderNodeTexNoise"); a.inputs["Scale"].default_value = 22; a.inputs["Detail"].default_value = 6; a.inputs["Distortion"].default_value = 2.6; ln(tc.outputs["Object"], a.inputs[0]); ln(a.outputs[0], r.inputs[0]); r.color_ramp.elements[0].position = .36; r.color_ramp.elements[1].position = .62
        v = new("ShaderNodeTexVoronoi"); v.inputs["Scale"].default_value = 42; ln(tc.outputs["Object"], v.inputs[0]); q = new("ShaderNodeValToRGB"); q.color_ramp.elements[0].color = (.18, .15, .15, 1); q.color_ramp.elements[1].position = .32; ln(v.outputs[0], q.inputs[0])
        mu = new("ShaderNodeMix"); mu.data_type = "RGBA"; mu.blend_type = "MULTIPLY"; mu.inputs["Factor"].default_value = .8; ln(r.outputs[0], mu.inputs["A"]); ln(q.outputs[0], mu.inputs["B"]); ln(mu.outputs["Result"], b.inputs["Base Color"])
mat("Plank", (.16, .05, .025), 0, .42, .15); wood("Plank", (.075, .020, .010), (.27, .085, .040), True)
mat("Burl", (.20, .02, .01), 0, .16, .9); wood("Burl", (.045, .004, .003), (.33, .035, .014), False)
mat("Decal", (1, 1, 1), 0, .4); _nt, _b, _new, _ln = nodes("Decal"); _t = _new("ShaderNodeTexImage"); _t.image = bpy.data.images.load(os.path.join(_d, "livery_122", "Cockpit_Decals.png")); _ln(_t.outputs[0], _b.inputs["Base Color"]); _ln(_t.outputs[0], _b.inputs["Emission Color"]); _b.inputs["Emission Strength"].default_value = .35

GRP = ["cockpit"]
def tag(o, g=None): o["grp"] = g or GRP[0]; return o
def T_(o, m): o.matrix_world = m @ o.matrix_world; return o
def mesh_of(name, bm, mats, sharp=38):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    for m in mats: me.materials.append(MAT[m])
    for p in me.polygons: p.use_smooth = True
    if sharp: me.set_sharp_from_angle(angle=math.radians(sharp))
    return tag(link(me, name))
def ibox(name, lo, hi, m, bev=.008, seg=2): return tag(boxy(name, lo, hi, m, min(bev, .45 * min(abs(h - l) for l, h in zip(lo, hi))), seg))
def rod(name, pts, r, m, n=8): return tag(tube(name, [(p, r, r) for p in pts], m, n))
def frame(c, u, v): u = Vector(u).normalized(); n = u.cross(Vector(v)).normalized(); v = n.cross(u); M = Matrix((u, v, n)).transposed().to_4x4(); M.translation = Vector(c); return M
def plate(name, pts, z0, z1, m, bev=.004, M=None, seg=2):
    """Extruded outline in local (x, y), from z0 to z1, front edges rounded."""
    bm = bmesh.new(); a = [bm.verts.new((x, y, z0)) for x, y in pts]; b = [bm.verts.new((x, y, z1)) for x, y in pts]; n = len(pts); top = bm.faces.new(b); bm.faces.new(a[::-1])
    for i in range(n): bm.faces.new((a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]))
    if bev: bmesh.ops.bevel(bm, geom=list(top.edges), offset=bev, segments=seg, profile=.5, affect="EDGES")
    o = mesh_of(name, bm, [m]); return T_(o, M) if M else o
def slab(name, st, m, n=20, p=3.4, M=None):
    """Upholstered body: superellipse sections (centre, half width, half depth, section x axis, section y axis)."""
    bm = bmesh.new(); rs = []
    for c, a, b, ux, uy in st:
        r = []
        for k in range(n):
            t = 2 * math.pi * k / n; cs, sn = math.cos(t), math.sin(t); r.append(bm.verts.new(Vector(c) + Vector(ux) * a * math.copysign(abs(cs) ** (2 / p), cs) + Vector(uy) * b * math.copysign(abs(sn) ** (2 / p), sn)))
        rs.append(r)
    for r, s in zip(rs, rs[1:]):
        for k in range(n): bm.faces.new((r[k], r[(k + 1) % n], s[(k + 1) % n], s[k]))
    bm.faces.new(rs[0][::-1]); bm.faces.new(rs[-1]); o = mesh_of(name, bm, [m], 50); return T_(o, M) if M else o
def decal_quad(name, reg, w, h, M, g="decal", sub=None):
    x0, y0, x1, y1 = DEC.REG[reg]; 
    if sub: x0, y0, x1, y1 = x0 + (x1 - x0) * sub[0], y0 + (y1 - y0) * sub[1], x0 + (x1 - x0) * sub[2], y0 + (y1 - y0) * sub[3]
    me = bpy.data.meshes.new(name); me.from_pydata([(-w / 2, -h / 2, 0), (w / 2, -h / 2, 0), (w / 2, h / 2, 0), (-w / 2, h / 2, 0)], [], [(0, 1, 2, 3)]); uv = me.uv_layers.new(name="UVMap")
    for i, c in enumerate(((x0, y1), (x1, y1), (x1, y0), (x0, y0))): uv.data[i].uv = (c[0] / 2048, 1 - c[1] / 1024)
    me.materials.append(MAT["Decal"]); return T_(tag(link(me, name), g), M)
def yfront(x, z): return P(qF(min(abs(x), 1.24), z), z).y

# ================================================================ dashboard: one lofted surface over 14 stations from the door side to the driver's window
XS = [1.20, .75, .33, .20, .10, 0.0, -.36, -.48, -.68, -.87, -.96, -1.08, -1.17, -1.23]
TY = [-5.66, -5.66, -5.65, -5.64, -5.635, -5.63, -5.62, -5.62, -5.62, -5.60, -5.58, -5.52, -5.45, -5.40]
K = [(1.20, -5.63), (.75, -5.62), (.40, -5.56), (.27, -5.42), (.18, -5.27), (.06, -5.235), (-.325, -5.565), (-.47, -5.60), (-.68, -5.605), (-.87, -5.58), (-.965, -5.53), (-1.09, -5.33), (-1.17, -5.18), (-1.23, -5.07)]
C = [(1.20, -5.66), (.75, -5.65), (.34, -5.50), (.19, -5.31), (.10, -5.13), (-.03, -5.085), (-.40, -5.44), (-.47, -5.62), (-.68, -5.68), (-.87, -5.64), (-.93, -5.46), (-1.04, -5.25), (-1.14, -5.09), (-1.23, -5.00)]
def inset_y(p, d): return [(x, y - d) for x, y in p]
Lo = [(1.20, -5.70), (.75, -5.70), (.36, -5.56), (.23, -5.39), (.14, -5.24), (.04, -5.21), (-.37, -5.53), (-.44, -5.70), (-.68, -5.78), (-.87, -5.76), (-1.00, -5.62), (-1.10, -5.48), (-1.18, -5.36), (-1.23, -5.28)]
def row(xy, z): return [(x, y, zz) for (x, y), zz in zip(xy, z if isinstance(z, list) else [z] * 14)]
fx = [min(1.17, max(-1.17, x)) for x in XS]
hood = [0, 0, 0, 0, 0, 0, .006, .022, .030, .022, .010, 0, 0, 0]          # the shelf rises a little over the cluster
ROWS = [([(x, yfront(x, 1.47) + .05, 1.475) for x in fx], None), ([(x, yfront(x, 1.5) * .55 + t * .45, 1.60) for x, t in zip(fx, TY)], "DashTop"), ([(x, t - .07, 1.655 + h) for x, t, h in zip(XS, TY, hood)], "DashTop"),
        ([(x, t, 1.658 + h) for x, t, h in zip(XS, TY, hood)], "DashTop"), ([(x, t + .012, 1.645 + h) for x, t, h in zip(XS, TY, hood)], "DashTop"), ([(x, t + .004, 1.626 + h) for x, t, h in zip(XS, TY, hood)], "DashTop"), ([(x, t - .024, 1.622 + h) for x, t, h in zip(XS, TY, hood)], "DashTop"),
        ([(x, t - .004, z) for x, t, z in zip(XS, TY, [1.53, 1.53, 1.53, 1.53, 1.53, 1.525, 1.50, 1.455, 1.44, 1.455, 1.50, 1.53, 1.54, 1.54])], "Burl"), (row(K, [1.50, 1.50, 1.50, 1.50, 1.495, 1.49, 1.455, 1.44, 1.43, 1.44, 1.46, 1.48, 1.485, 1.485]), "Beige"),
        (row(C, 1.235), "Beige"), (row([(x, y + .010) for x, y in C], 1.215), "Beige"), (row([(x, y + .004) for x, y in C], 1.195), "Beige"), (row(Lo, [.93] * 9 + [1.02, 1.06, 1.08, 1.10, 1.10]), "Beige"), (row([(x, y - .06) for x, y in Lo], [.88] * 9 + [1.0, 1.04, 1.06, 1.08, 1.08]), "Beige")]
def along(r, u):
    """Point on a row at station parameter u (0..13): straight in the panels, rounded at the corners."""
    i = min(int(u), 12); t = u - i; a, b = Vector(r[i]), Vector(r[i + 1])
    if t < .18 and i > 0: p = Vector(r[i - 1]); k = t / .36 + .5; e = a + (p - a) * .18; f = a + (b - a) * .18; return e.lerp(a, k).lerp(a.lerp(f, k), k)
    if t > .82 and i < 12: q = Vector(r[i + 2]); k = (t - .82) / .36; e = b + (a - b) * .18; f = b + (q - b) * .18; return e.lerp(b, k).lerp(b.lerp(f, k), k)
    return a.lerp(b, t)
def dash_pt(u, i, t): return along(ROWS[i][0], u).lerp(along(ROWS[i + 1][0], u), t)
US = sorted(set([i + k for i in range(13) for k in (0, .06, .12, .18, .5, .82, .88, .94)] + [13]))
bm = bmesh.new(); mats = ["DashTop", "Burl", "Beige"]; g = [[bm.verts.new(along(r, u)) for u in US] for r, _ in ROWS]
for i in range(1, len(ROWS)):
    for a in range(len(US) - 1):
        f = bm.faces.new((g[i - 1][a], g[i - 1][a + 1], g[i][a + 1], g[i][a])); f.material_index = mats.index(ROWS[i][1])
mesh_of("Dash", bm, mats, 32)
def on_dash(name, u0, u1, i, t0, t1, off, m, reg=None, grp=None, nu=10, nv=4, edge=.004):
    """A panel lying on the dash loft: inset face with a raised rim, optionally with artwork."""
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new("UVMap"); vs = []
    for b in range(nv + 1):
        for a in range(nu + 1):
            u, t = u0 + (u1 - u0) * a / nu, t0 + (t1 - t0) * b / nv; p = dash_pt(u, i, t); n = (dash_pt(u + .02, i, t) - dash_pt(u - .02, i, t)).cross(dash_pt(u, i, min(1, t + .02)) - dash_pt(u, i, max(0, t - .02))).normalized()
            if n.dot(EYE - p) < 0: n = -n
            vs.append(bm.verts.new(p + n * off))
    R0 = DEC.REG[reg] if reg else (0, 0, 1, 1)
    for b in range(nv):
        for a in range(nu):
            k = b * (nu + 1) + a; f = bm.faces.new((vs[k + nu + 1], vs[k + nu + 2], vs[k + 1], vs[k]))
            for l, (ca, cb) in zip(f.loops, ((a, b + 1), (a + 1, b + 1), (a + 1, b), (a, b))): l[uvl].uv = ((R0[0] + (R0[2] - R0[0]) * ca / nu) / 2048, 1 - (R0[1] + (R0[3] - R0[1]) * cb / nv) / 1024)
    f = next(iter(bm.faces)); f.normal_update(); 
    if f.normal.dot(EYE - f.calc_center_median()) < 0: bmesh.ops.reverse_faces(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(MAT[m]); [setattr(p, "use_smooth", True) for p in me.polygons]; return tag(link(me, name), grp)
# driver-facing console: switches + screen above, radio box below; right console with brake lever
on_dash("LeftPanel", 5.20, 5.97, 8, .10, .93, .003, "Decal", "left", "decal"); on_dash("RadioPanel", 5.14, 5.92, 11, .10, .90, .003, "Decal", "radio", "decal"); on_dash("RightPanel", 10.10, 12.2, 8, .12, .92, .003, "Decal", "right", "decal", 16)
# glove-box lid on the sloping top of the console, with its lock
def lid(u, t): return dash_pt(u, 7, t)
on_dash("GloveLid", 1.2, 5.2, 7, .16, .86, .004, "Beige", nu=26); p = dash_pt(5.0, 7, .72); tag(disc_at("Lock", p + Vector((0, 0, .003)), (dash_pt(5.0, 7, .9) - p).cross(Vector((-1, 0, 0))).normalized() * -1 if False else Vector((0, .3, .95)).normalized(), .011, "Chrome", .005, 16))
# windscreen-side vents
for x in (.55, -.10, -.68): ibox("DefrostSlot", (x - .20, yfront(x, 1.5) + .10, 1.555), (x + .20, yfront(x, 1.5) + .125, 1.565), "Plastic", .002, 1)

# ---------------------------------------------------------------- instrument cluster
CL = Vector((DX, -5.592, 1.556)); ncl = (EYE - CL).normalized(); ucl = Vector((-1, 0, 0)); vcl = ncl.cross(ucl).normalized(); MCL = Matrix((ucl, vcl, ncl)).transposed().to_4x4(); MCL.translation = CL
cw, ch = .375, .160; rim = rounded([(-cw / 2 - .016, -ch / 2 - .012), (cw / 2 + .016, -ch / 2 - .012), (cw / 2 + .022, ch / 2 + .012), (-cw / 2 - .022, ch / 2 + .012)], .022)
plate("ClusterBox", rim, -.05, -.002, "Trim", .003, MCL); decal_quad("DialPrint", "cluster", cw, ch, MCL @ Matrix.Translation((0, 0, .0005)), "DialPrint")
bm = bmesh.new(); inr = inset(rim, .013) if abs(sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(rim, rim[1:] + rim[:1]))) else rim      # raised hood ring
a = [bm.verts.new((x, y, -.003)) for x, y in rim]; b = [bm.verts.new((x, y, .020)) for x, y in rim]; c = [bm.verts.new((x, y, .017)) for x, y in inr]; e = [bm.verts.new((x, y, .001)) for x, y in inr]; n = len(rim)
for p, q in ((a, b), (b, c), (c, e)):
    for i in range(n): bm.faces.new((p[i], p[(i + 1) % n], q[(i + 1) % n], q[i]))
T_(mesh_of("ClusterRing", bm, ["PanelBlack"]), MCL)
def needle(name, a, b, r, mid, tail=.012, w=.0016):
    """Pivot at the dial centre, modelled at the MIDDLE of its sweep (the game turns it by half a sweep each way)."""
    bm = bmesh.new(); d = Vector((math.cos(math.radians(mid)), math.sin(math.radians(mid)), 0)); s = Vector((-d.y, d.x, 0)); v = [bm.verts.new(p) for p in (d * -tail + s * w, d * -tail - s * w, d * r - s * w * .4, d * r + s * w * .4)]; f = bm.faces.new(v)
    e = bmesh.ops.extrude_face_region(bm, geom=[f]); [setattr(x.co, "z", .0015) for x in e["geom"] if isinstance(x, bmesh.types.BMVert)]; bmesh.ops.create_cone(bm, cap_ends=True, segments=14, radius1=.0065, radius2=.005, depth=.005, matrix=Matrix.Translation((0, 0, .002)))
    o = mesh_of(name, bm, ["Needle"]); o["grp"] = name; o.matrix_world = MCL @ Matrix.Translation((a, b, .005)); MARK[name.replace("Needle", "Axis")] = MCL @ Vector((a, b, .055)); return o
for k, nm in (("rpm", "RpmNeedle"), ("speed", "SpeedNeedle")): a, b, r, a0, sw, *_ = DEC.G[k]; needle(nm, a, b, r, a0 + sw / 2)
for k, nm in (("oil", "OilNeedle"), ("temp", "TempNeedle"), ("fuel", "FuelNeedle"), ("air", "AirNeedle")): a, b = DEC.SMALL[k]; needle(nm, a, b, .018, 90, .005, .0011)
LCD = (-.004, -.042); decal_quad("LCD", "lcd", .092, .062, MCL @ Matrix.Translation((*LCD, .002)), "decal"); MARK["GearDisplay"] = MCL @ Vector((*LCD, .006))
for k, a, b in (("IndL", -.030, .062), ("IndR", .018, .062), ("Park", -.006, .062), ("Head", -.006, .040), ("Retarder", -.006, .020), ("Door", -.172, .062), ("Engine", .172, .062)): decal_quad("Tell_" + k, k, .013, .013, MCL @ Matrix.Translation((a, b, .003)), "Tell_" + k)

# ---------------------------------------------------------------- steering wheel (0.50 m, four spokes, broad hub pad) and column
WC = Vector((DX, -5.215, 1.615)); MW = Matrix((Vector((-1, 0, 0)), Vector((0, -.857, .515)), Vector((0, .515, .857)))).transposed().to_4x4(); MW.translation = WC; MARK["SteeringAxis"] = WC + MW.to_3x3() @ Vector((0, 0, .1)); g0 = GRP[0]; GRP[0] = "SteeringWheel"
bm = bmesh.new(); N1, N2, Rw = 56, 12, .234
v = [[bm.verts.new(((Rw + .0165 * math.cos(q)) * math.cos(p), (Rw + .0165 * math.cos(q)) * math.sin(p), .016 * math.sin(q))) for q in [2 * math.pi * j / N2 for j in range(N2)]] for p in [2 * math.pi * i / N1 for i in range(N1)]]
for i in range(N1):
    for j in range(N2): bm.faces.new((v[i][j], v[(i + 1) % N1][j], v[(i + 1) % N1][(j + 1) % N2], v[i][(j + 1) % N2]))
T_(mesh_of("Rim_", bm, ["WheelGrey"], 0), MW)
px = lambda pts: [((a - 575) * .00045, (560 - b) * .00045) for a, b in pts]
hub = px([(330, 770), (430, 838), (735, 850), (850, 765), (857, 512), (780, 455), (590, 440), (400, 447), (315, 492)][::-1]); hub = hub if sum(a[0] * b[1] - b[0] * a[1] for a, b in zip(hub, hub[1:] + hub[:1])) > 0 else hub[::-1]
plate("HubPad", rounded(hub, .012), -.050, .004, "WheelGrey", .014, MW, 3); plate("HubBase", [(x * .82, y * .82) for x, y in rounded(hub, .012)], -.095, -.045, "WheelGrey", .004, MW)
plate("HubSeam", px([(322, 634), (322, 638), (400, 658), (590, 668), (780, 664), (850, 652), (850, 648), (780, 660), (590, 664), (400, 654)][::-1]), .0035, .0046, "PanelBlack", 0, MW)
for s in (1, -1):
    sp = [(s * .112, .036), (s * .180, .030), (s * .226, .026), (s * .226, -.012), (s * .175, -.022), (s * .112, -.034)]; plate("SpokeS", sp if s < 0 else sp[::-1], -.022, -.002, "WheelGrey", .006, MW)
    bt = [(s * .122, .031), (s * .164, .027), (s * .164, -.017), (s * .122, -.026)]; plate("SpokePad", bt if s < 0 else bt[::-1], -.006, .003, "PanelBlack", .003, MW)
    lw = [(s * .105, -.095), (s * .060, -.128), (s * .052, -.165), (s * .046, -.226), (s * .118, -.202), (s * .108, -.160)]; plate("SpokeL", lw if s < 0 else lw[::-1], -.024, -.002, "WheelGrey", .007, MW)
    tag(disc_at("HornBtn", MW @ Vector((s * .082, -.120, -.001)), MW.to_3x3() @ Vector((0, 0, 1)), .013, "PanelBlack", .004, 16))
GRP[0] = g0
rod("Column", [MW @ Vector((0, 0, z)) for z in (-.09, -.24, -.55)], .045, "PanelBlack", 16); rod("ColumnBoot", [MW @ Vector((0, 0, z)) for z in (-.30, -.42, -.62)], .075, "Plastic", 16)
for s, nm in ((1, "Retarder"), (-1, "Indicator")):       # right stalk: retarder; left stalk: indicators and wipers
    rod(nm + "Stalk", [MW @ Vector((s * .05, .015, -.085)), MW @ Vector((s * .15, .040, -.080)), MW @ Vector((s * .205, .052, -.072))], .007, "PanelBlack"); o = ibox(nm + "Grip", (-.030, -.013, -.011), (.030, .013, .011), "PanelBlack", .005); o.matrix_world = MW @ Matrix.Translation((s * .205, .052, -.070)) @ Matrix.Rotation(s * .24, 4, "Z")

# ---------------------------------------------------------------- pedals (clutch, brake, accelerator), manual gear lever, parking brake
def pedal(name, x, w, h, z):
    M = Matrix.Translation((x, -5.60, z)) @ Matrix.Rotation(math.radians(-38), 4, "X"); o = plate(name, rounded([(-w / 2, 0), (w / 2, 0), (w / 2, h), (-w / 2, h)], .012), 0, .016, "Rubber", .003); o["grp"] = name
    o.matrix_world = Matrix.Translation((x, -5.60, z)) @ Matrix.Rotation(math.radians(52), 4, "X"); MARK[name + "Axis"] = Vector((x + .1, -5.60, z))
pedal("Pedal_Accel", DX - .20, .075, .24, .91); pedal("Pedal_Brake", DX - .05, .095, .16, .96); pedal("Pedal_Clutch", DX + .15, .095, .16, .96)
GX, GY = DX + .40, -4.98; bm = bmesh.new(); st = [(DFL, .085), (.90, .083), (.925, .060), (.94, .066), (.965, .044), (.98, .049), (1.005, .028), (1.03, .018)]; rs = [[bm.verts.new((GX + r * math.cos(t), GY + r * math.sin(t), z)) for t in [2 * math.pi * k / 18 for k in range(18)]] for z, r in st]
for a, b in zip(rs, rs[1:]):
    for k in range(18): bm.faces.new((a[k], a[(k + 1) % 18], b[(k + 1) % 18], b[k]))
mesh_of("GearBoot", bm, ["Rubber"], 0); GRP[0] = "GearLever"; rod("GearRod", [(GX, GY, .98), (GX, GY - .02, 1.12), (GX + .01, GY + .02, 1.33)], .009, "Steel", 10); kn = Vector((GX + .01, GY + .02, 1.36)); slab("GearKnob", [(kn + Vector((0, 0, z)), r, r, (1, 0, 0), (0, 1, 0)) for z, r in ((-.036, .012), (-.022, .020), (0, .0265), (.016, .025), (.026, .016))], "PanelBlack", 18, 2)
GRP[0] = g0; decal_quad("KnobPattern", "knob", .030, .030, frame(kn + Vector((0, 0, .0268)), (-1, 0, 0), (0, -1, 0)), "GearLever"); MARK["GearLeverPivot"] = Vector((GX, GY, .93))
pb = dash_pt(11.75, 8, .62); nb = Vector((.62, .35, .70)).normalized(); GRP[0] = "ParkLever"; slab("ParkBoot", [(pb + nb * h, r, r, Vector((0, 1, 0)).cross(nb).normalized(), nb.cross(Vector((0, 1, 0)).cross(nb)).normalized()) for h, r in ((0, .030), (.012, .030), (.018, .021), (.028, .024), (.034, .015), (.055, .009), (.066, .014), (.088, .013), (.094, .006))], "PanelBlack", 16, 2); GRP[0] = g0

# ---------------------------------------------------------------- driver's seat (air pedestal, wide cushion, tall back with headrest, red buckle)
SY0 = -4.80; X, Z = (1, 0, 0), (0, 0, 1); ibox("SeatRail", (DX - .20, SY0 - .24, DFL), (DX + .20, SY0 + .26, .93), "Trim"); slab("SeatBellows", [((DX, SY0, z), w, w * .95, X, (0, 1, 0)) for z, w in ((.92, .20), (.96, .165), (1.0, .195), (1.05, .165), (1.10, .20), (1.13, .21))], "Rubber", 16)
def sect(c, w, d, tilt): return (c, w, d, X, (0, math.cos(tilt), math.sin(tilt)))
slab("DCushion", [((DX, SY0 - .27 + .06 * k + (0 if k else .015), 1.225 + (.012 if k < 3 else 0)), w, h, X, Z) for k, (w, h) in enumerate(((.17, .030), (.225, .060), (.245, .072), (.25, .075), (.25, .075), (.25, .073), (.25, .070), (.25, .066), (.24, .05), (.22, .03)))], "Fabric", 24)
slab("DCushionMid", [((DX, SY0 - .255 + .10 * k, 1.236), .13, h, X, Z) for k, h in enumerate((.050, .070, .073, .070, .062))], "Leather", 16)
bk = lambda h: (DX, SY0 + .235 + h * .20, 1.24 + h)
slab("DBack", [sect(bk(h), w, d, .2) for h, w, d in ((0, .20, .04), (.04, .245, .065), (.20, .255, .075), (.40, .25, .070), (.55, .235, .062), (.62, .205, .045), (.64, .17, .02))], "Fabric", 24); slab("DBackMid", [sect((bk(h)[0], bk(h)[1] - .013, bk(h)[2]), .135, d, .2) for h, d in ((.05, .050), (.10, .066), (.35, .066), (.52, .058), (.57, .03))], "Leather", 16)
slab("DHead", [sect(bk(h), w, d, .2) for h, w, d in ((.655, .10, .02), (.67, .135, .045), (.76, .14, .05), (.84, .134, .044), (.87, .115, .032), (.885, .08, .012))], "Leather", 18); rod("DHeadPost", [bk(.60), bk(.69)], .012, "Steel"); ibox("Buckle", (DX + .265, SY0 + .13, 1.20), (DX + .29, SY0 + .16, 1.27), "RedItem", .004)
rod("Belt", [(DX - .30, SY0 + .36, 2.02), (DX - .29, SY0 + .33, 1.6), (DX - .275, SY0 + .27, 1.22)], .012, "Fabric", 6)

# ================================================================ driver's platform, entrance steps, partition
ibox("DriverFloor", (-1.24, -5.86, DFL - .03), (.16, -4.18, DFL), "Plank", .002, 1); ibox("EntryFloor", (.16, -4.62, DFL - .03), (.34, -4.18, DFL), "Plank", .002, 1)
for y0, y1, z in ((-5.62, -4.74, .40), (-5.62, -4.74, .64)): ibox("Step", (.16 if z > .5 else .50, y0, z - .05), (.84 if z > .5 else 1.24, y1, z), "Plank", .003, 1)
for x, z in ((.84, .64), (.16, DFL), (1.22, .40)): ibox("StepNose", (x - .03, -5.62, z - .004), (x + .006, -4.74, z + .004), "Yellow", .002, 1)
ibox("StepRiser1", (.80, -5.62, .40), (.83, -4.74, .62), "BeigeLight", .003, 1); ibox("StepRiser2", (.14, -5.62, .62), (.17, -4.74, DFL - .01), "BeigeLight", .003, 1); ibox("EntryFront", (.16, -5.68, .40), (1.24, -5.63, 1.2), "BeigeLight")
ibox("DeckRiser", (-1.24, -4.20, DFL), (1.24, -4.16, CFL), "BeigeLight", .003, 1); ibox("DeckMid", (-.30, -4.40, DFL), (.34, -4.18, 1.09), "Plank", .003, 1); ibox("DeckNose", (-.30, -4.405, 1.085), (.34, -4.36, 1.095), "Yellow", .002, 1); ibox("DeckNose2", (-.30, -4.205, CFL - .004), (.34, -4.15, CFL + .005), "Yellow", .002, 1)
slab("Partition", [((-.77, -4.21, z), w, d, X, (0, 1, 0)) for z, w, d in ((1.28, .46, .03), (1.34, .47, .035), (2.02, .46, .032), (2.10, .44, .026), (2.13, .40, .012))], "BeigeLight", 20, 6); rod("PartRail", [(-1.18, -4.21, 2.18), (-.34, -4.21, 2.18), (-.31, -4.21, 2.10), (-.31, -4.21, CFL)], .015, "Steel")
slab("DoorPartition", [((.79, -4.21, z), w, d, X, (0, 1, 0)) for z, w, d in ((1.28, .42, .03), (1.34, .43, .035), (1.98, .42, .032), (2.06, .40, .026), (2.09, .36, .012))], "BeigeLight", 20, 6); rod("EntryPole", [(.36, -4.24, DFL), (.36, -4.24, 2.3), (.36, -4.12, 2.95)], .016, "Yellow"); rod("EntryRail", [(1.17, -5.45, 1.25), (1.17, -4.85, 1.65), (1.17, -4.60, 1.9)], .015, "Yellow")
tag(revolve("Extinguisher", [(0, .0001), (0, .055), (.02, .062), (.33, .062), (.37, .035), (.40, .018), (.42, .0001)], [0] * 6, 18), "cockpit"); o = bpy.data.objects["Extinguisher"]; o.data.materials[0] = MAT["RedItem"]; o.matrix_world = Matrix.Translation((.28, -5.50, .90)) @ Matrix.Rotation(-math.pi / 2, 4, "Y")
# tray and cup holder under the driver's window, grab bar, front header with roller blind
ibox("SideTray", (-1.24, -5.26, 1.21), (-1.03, -4.62, 1.245), "PanelBlack", .012); tag(revolve("CupHolder", [(0, .048), (.006, .050), (.006, .040), (-.03, .038), (-.03, .0001)], [0] * 4, 20)); o = bpy.data.objects["CupHolder"]; o.data.materials[0] = MAT["Trim"]; o.matrix_world = Matrix.Translation((-1.115, -4.82, 1.247)) @ Matrix.Rotation(-math.pi / 2, 4, "Y")
slab("SideBox", [((-1.16, y, 1.08), .075, h, X, Z) for y, h in ((-5.30, .10), (-5.24, .13), (-4.60, .13), (-4.50, .10))], "BeigeLight", 16, 5); rod("WindowBar", [(-1.215, -5.36, 1.775), (-1.185, -5.33, 1.77), (-1.185, -4.95, 1.735), (-1.215, -4.92, 1.735)], .012, "PanelBlack")

# ================================================================ inner shell: side walls with real openings, ceiling, header
def yw(px): return SY(px)
PIL = [172, 312, 640, 875, 1105, 1330, 1500, 1608]
def win_open(side):
    o = [(yw(b) + .035, yw(a) - .035, 2.33, 3.12) for a, b in zip(PIL, PIL[1:])]
    if side < 0: return o + [(-5.44, -4.84, 1.83, 2.42), (-5.44, -4.90, 1.42, 1.70)]
    return o + [(-5.56, -4.78, 1.78, 2.72), (-5.52, -4.84, .84, 1.62)]
def shell_pt(s, y, z, off): q = qS(y, z); p = P(q, z) - N(q, z) * off; return Vector((p.x * s, p.y, p.z))
def inner_wall(s):
    op = win_open(s); ys = sorted(set([-5.72, -4.62, -4.16, 5.72] + [v for o in op for v in o[:2]])); zs = sorted(set([.40, DFL, CFL, 2.29, 2.33, 3.12, 3.30] + [v for o in op for v in o[2:]]))
    def ref(a, m): return [x for i in range(len(a) - 1) for x in [a[i] + (a[i + 1] - a[i]) * k / max(1, math.ceil((a[i + 1] - a[i]) / m)) for k in range(max(1, math.ceil((a[i + 1] - a[i]) / m)))]] + [a[-1]]
    ys, zs = ref(ys, .45), ref(zs, .30); bm = bmesh.new(); V = {}; ms = ["BeigeLight", "Header", "Plank"]
    def vt(i, j, off): return V.setdefault((i, j, off), bm.verts.new(shell_pt(s, ys[i], zs[j], off)))
    hole = lambda y, z: any(a < y < b and c < z < d for a, b, c, d in op); solid = set()
    for i in range(len(ys) - 1):
        for j in range(len(zs) - 1):
            y, z = (ys[i] + ys[i + 1]) / 2, (zs[j] + zs[j + 1]) / 2
            if hole(y, z) or (y > -4.16 and z < CFL): continue
            f = bm.faces.new((vt(i, j, .05), vt(i + 1, j, .05), vt(i + 1, j + 1, .05), vt(i, j + 1, .05))); f.material_index = 1 if (y > -4.16 and z > 2.29) or (y < -5.45 and z > 1.6) else 0; solid.add((i, j))
    for i in range(len(ys) - 1):
        for j in range(len(zs) - 1):
            if not hole((ys[i] + ys[i + 1]) / 2, (zs[j] + zs[j + 1]) / 2): continue
            for a, b, nb in (((i, j), (i + 1, j), (i, j - 1)), ((i, j + 1), (i + 1, j + 1), (i, j + 1)), ((i, j), (i, j + 1), (i - 1, j)), ((i + 1, j), (i + 1, j + 1), (i + 1, j))):
                if nb in solid: f = bm.faces.new((vt(*a, .05), vt(*b, .05), vt(*b, .008), vt(*a, .008))); f.material_index = 1
    bm.normal_update(); me = bpy.data.meshes.new("InnerWall"); 
    for f in bm.faces:
        c = f.calc_center_median(); 
        if f.normal.dot(Vector((0, c.y * .98, 2.0)) - c) < 0: f.normal_flip()
    bm.to_mesh(me); bm.free(); [me.materials.append(MAT[m]) for m in ms]; return tag(link(me, "InnerWall"), "cabin")
inner_wall(1); inner_wall(-1); GRP[0] = "cabin"
for s in (1, -1):      # handles and catches of the sliding driver's window; A-pillar lining
    def pil(k):      # follows the inside of the body corner between the windscreen edge and the side window
        z = 1.62 + .29 * k; q = qF(lerp_tab(WS_EDGE, z), z) + .10; p = P(q, z) - N(q, z) * .055; n = N(q, z); t = Vector((-n.y, n.x, 0)).normalized(); return (Vector((s * p.x, p.y, z)), .085, .030, (s * t.x, t.y, 0), (s * n.x, n.y, 0))
    slab("APillar", [pil(k) for k in range(6)], "Header", 14, 3)
rod("WindowSplit", [(-1.262, -5.14, 1.83), (-1.258, -5.14, 2.42)], .011, "Rubber", 6)
def ceil_z(x): return CEIL - .10 * max(0, abs(x) - .55)
bm = bmesh.new(); cx = [-1.21, -.56, -.555, 0, .555, .56, 1.21]; cy = [-5.2 + .5 * k for k in range(23)]; vv = [[bm.verts.new((x, y, ceil_z(x) - (.10 * smooth(-4.4, -5.2, y) if y < -4.4 else 0))) for x in cx] for y in cy]
for a, b in zip(vv, vv[1:]):
    for k in range(6): f = bm.faces.new((a[k], b[k], b[k + 1], a[k + 1])); f.material_index = 1 if 1 < k < 4 else 0
mesh_of("Ceiling", bm, ["BeigeLight", "Carpet"])
GRP[0] = "cockpit"; hx = [1.16 - .29 * k for k in range(9)]; bm = bmesh.new(); prof = [(.05, 3.30), (.06, 3.02), (.13, 2.985), (.24, 3.02), (.62, 3.22), (.86, 3.27)]; vv = [[bm.verts.new((x, yfront(x, 3.2) + d, z)) for d, z in prof] for x in hx]
for a, b in zip(vv, vv[1:]):
    for k in range(5): bm.faces.new((a[k], b[k], b[k + 1], a[k + 1]))
mesh_of("FrontHeader", bm, ["Header"]); rod("RollerBlind", [(x, yfront(.95, 2.95) + .07, 2.965) for x in (.95, -.95)], .022, "Trim", 12); ibox("HeaderLamp", (-.20, -5.36, 3.075), (.20, -5.26, 3.10), "LEDStrip"); ibox("CabinCam", (.30, -5.42, 2.98), (.42, -5.32, 3.08), "PanelBlack", .02)

# ================================================================ saloon
GRP[0] = "cabin"; ibox("CabinFloor", (-1.24, -4.18, CFL - .04), (1.24, 5.74, CFL), "Plank", .002, 1); ibox("RearBulkhead", (-1.23, 5.70, CFL), (1.23, 5.74, CEIL), "BeigeLight", .003, 1); y0r, y1r = -4.05, 5.55
for s in (1, -1):
    def ry(name, sec, m, a=y0r, b=y1r):      # extruded rack section, sec = (x, z)
        bm = bmesh.new(); A_ = [bm.verts.new((s * x, a, z)) for x, z in sec]; B_ = [bm.verts.new((s * x, b, z)) for x, z in sec]; k = len(sec)
        for i in range(k): bm.faces.new((A_[i], A_[(i + 1) % k], B_[(i + 1) % k], B_[i]))
        bm.faces.new(A_); bm.faces.new(B_[::-1]); return mesh_of(name, bm, [m], 30)
    ry("RackShelf", [(1.20, 3.02), (.80, 2.955), (.62, 3.00), (.615, 3.02), (.80, 2.98), (1.20, 3.045)], "RackBeige"); ry("RackEdge", [(.622, 2.995), (.600, 3.005), (.596, 3.045), (.612, 3.055), (.622, 3.03)], "Steel"); ry("RackLED", [(.596, 3.047), (.590, 3.056), (.598, 3.066), (.610, 3.056)], "LEDStrip")
    ry("ServiceStrip", [(1.21, 2.925), (.86, 2.90), (.815, 2.925), (.82, 2.95), (1.21, 3.01)], "DuctBlue"); ry("SideDuct", [(1.215, CFL), (1.12, CFL), (1.12, CFL + .13), (1.17, CFL + .16), (1.215, CFL + .16)], "BeigeLight", -4.1, 5.6); rod("CurtainRail", [(s * 1.165, y0r, 3.10), (s * 1.165, y1r, 3.10)], .008, "Steel", 6); rod("RackRail", [(s * .585, y0r, 3.17), (s * .585, y1r, 3.17)], .010, "Trim", 6)
    for k in range(12): y = -3.75 + .84 * k; rod("RackHanger", [(s * .59, y, 3.17), (s * .66, y, 3.24), (s * .74, y, 3.32)], .009, "Steel", 6)
    for px_ in PIL[1:]:          # curtains, tied back at every pillar
        y = yw(px_); bm = bmesh.new(); zz = [(3.09, .115), (2.95, .10), (2.75, .055), (2.62, .040), (2.50, .060), (2.34, .085)]; vv = [[bm.verts.new((s * (1.150 - .016 * (k % 2)), y + (k / 12 - .5) * 2 * w, z)) for k in range(13)] for z, w in zz]
        for a, b in zip(vv, vv[1:]):
            for k in range(12): bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
        o = mesh_of("CurtainTie", bm, ["Curtain"], 0); sm = o.modifiers.new("s", "SOLIDIFY"); sm.thickness = .004
for y in (-2.6, 1.6): ibox("HatchFrame", (-.36, y - .34, CEIL - .03), (.36, y + .34, CEIL + .005), "Trim", .015); ibox("HatchHandle", (-.10, y - .02, CEIL - .055), (.10, y + .02, CEIL - .03), "RedItem", .008)
def seat_pair():
    """Two leather seats with winged backs, orange stitching line, tab, fold-down armrests; aisle at local x < 0. Origin: floor, cushion front."""
    parts0 = set(bpy.data.objects)
    for c in (-.235, .235):
        slab("Cushion", [((c, .03 + .09 * k, .43), w, h, X, Z) for k, (w, h) in enumerate(((.17, .025), (.215, .062), (.22, .068), (.22, .066), (.215, .055), (.19, .03)))], "Leather", 14)
        b = lambda h: (c, .46 + h * .27, .42 + h); slab("Back", [sect(b(h), w, d, .26) for h, w, d in ((0, .18, .03), (.05, .21, .055), (.32, .222, .068), (.58, .218, .066), (.74, .205, .064), (.80, .175, .05), (.82, .13, .02))], "Fabric", 20)
        f = lambda h, o: (c, .46 + h * .27 - o, .42 + h); slab("BackPad", [sect(f(h, .030), w, d, .26) for h, w, d in ((.10, .10, .025), (.16, .158, .050), (.40, .168, .053), (.60, .160, .052), (.66, .13, .03))], "Leather", 14); slab("HeadPad", [sect(f(h, .044), w, .045, .26) for h, w in ((.60, .075), (.63, .10), (.72, .112), (.79, .108))], "Leather", 12)
        slab("Piping", [sect(f(h, .0265), w, d, .26) for h, w, d in ((.096, .103, .0245), (.158, .1612, .0485), (.40, .1712, .0515), (.602, .1632, .0505), (.664, .1332, .029))], "Stitch", 14); q = f(.70, .092); ibox("Tab", (c - .04, q[1] - .005, q[2] - .006), (c + .04, q[1] + .006, q[2] + .006), "Stitch", .002, 1)
        ibox("BackShell", (c - .19, .60, .50), (c + .19, .63, 1.02), "PanelBlack", .012).rotation_euler = (0, 0, 0); o = bpy.context.scene.objects[-1]
    for ax in (-.475, 0, .475): slab("Armrest", [((ax, y, .655), .024, h, X, Z) for y, h in ((.10, .010), (.13, .019), (.35, .021), (.48, .014))], "Fabric", 10, 3); 
    ibox("ArmPost", (-.495, .36, .36), (-.465, .44, .64), "Steel", .006, 1); ibox("SeatBase", (-.45, .08, .32), (.45, .46, .365), "Trim", .006, 1); ibox("Leg", (-.40, .18, 0), (-.34, .34, .33), "Steel", .008, 1); ibox("WallFoot", (.40, .20, .10), (.46, .32, .33), "Trim", .006, 1); rod("Footrest", [(-.40, .60, .16), (.40, .60, .16)], .014, "Trim", 6)
    new_ = [o for o in bpy.data.objects if o not in parts0]; bpy.ops.object.select_all(action="DESELECT"); [o.select_set(True) for o in new_]; bpy.context.view_layer.objects.active = new_[0]; bpy.ops.object.join(); o = bpy.context.view_layer.objects.active; o.name = "SeatPair"; return o
for m_ in [o for o in SC.objects if o.type == "MESH" and o.modifiers]: 
    bpy.context.view_layer.objects.active = m_; bpy.ops.object.select_all(action="DESELECT"); m_.select_set(True); bpy.ops.object.modifier_apply(modifier=m_.modifiers[0].name)
bpy.context.view_layer.update(); proto = seat_pair(); pitch = .845; seats = []
def put(x, y, z, mirror): o = proto.copy(); SC.collection.objects.link(o); o.matrix_world = Matrix.Translation((x, y, z)) @ (Matrix.Scale(-1, 4, (1, 0, 0)) if mirror else Matrix()); seats.append(o)
for r in range(10):
    put(.735, -3.98 + r * pitch, CFL, False)
    if r != 9: put(-.735, -3.98 + r * pitch, CFL, True)          # the emergency door (right side, rear) takes one pair: 20 + 18 + 5 = 43
for x, mi in ((.735, False), (-.735, True)): put(x, 4.86, CFL + .04, mi)
one = proto.copy(); one.data = proto.data.copy(); SC.collection.objects.link(one); bm = bmesh.new(); bm.from_mesh(one.data); bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.x > -.005 or v.co.x < -.462], context="VERTS"); bm.to_mesh(one.data); bm.free(); one.matrix_world = Matrix.Translation((.235, 4.86, CFL + .04)); seats.append(one)
ns_ = proto.data; tris_seat = sum(len(p.vertices) - 2 for p in ns_.polygons); bpy.data.objects.remove(proto); [tag(o, "cabin") for o in seats]
print("SEATS", 20 + 18 + 5, "tris per pair", tris_seat)
for k, v in MARK.items(): e = bpy.data.objects.new(k, None); e.location = v; e.empty_display_size = .04; SC.collection.objects.link(e)
bpy.context.view_layer.update(); cnt = {}
for o in SC.objects:
    if o.type == "MESH" and "grp" in o: cnt[o["grp"]] = cnt.get(o["grp"], 0) + sum(len(p.vertices) - 2 for p in o.data.polygons)
print("INTERIOR TRIS", cnt)
