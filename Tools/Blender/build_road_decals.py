"""Road decal atlas (road realism, 2026-12-24): broken asphalt edges, grass fringe, patches, cracks, oil.
Own work: every stone, blade and slab is real geometry, seen from straight above; no photographs.
  blender -b -t 4 -P Tools/Blender/build_road_decals.py -- <out_dir>
Writes road_decals.png (2048, RGBA) and road_decals_nor.png (2048; tangent normal map, GL). Atlas, u to the right, v up:
  u 0.00-0.25  edge strip, 0.9 m wide (left = on the asphalt, right = on the shoulder), 3.6 m long, tiles along v
  u 0.25-0.50  grass fringe, 0.9 m wide (left = shoulder, right = verge), 3.6 m long, tiles along v
  u 0.50-1.00  4 x 2 cells of 0.25: (from the top) patch A, patch B / long patch, trench / crazed net, long cracks / oil (added by make_road_decals.py), pothole
One atlas unit = 3.6 m (569 px per metre).
"""
import bpy, bmesh, math, os, random, sys
import numpy as np
from mathutils import Vector, Matrix, noise
OUT = sys.argv[sys.argv.index("--") + 1]; os.makedirs(OUT, exist_ok=True)
random.seed(2412); R = random.uniform; U = 3.6; RES = 2048
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; col = sc.collection

def mat(name, rgb, var=0.25, scale=30, alpha=None):
    m = bpy.data.materials.new(name); m.use_nodes = True; nt = m.node_tree; b = nt.nodes["Principled BSDF"]; b.inputs["Roughness"].default_value = 1; b.inputs["Specular IOR Level"].default_value = 0
    oi = nt.nodes.new("ShaderNodeObjectInfo"); ge = nt.nodes.new("ShaderNodeNewGeometry"); n = nt.nodes.new("ShaderNodeTexNoise"); n.inputs["Scale"].default_value = scale; n.inputs["Detail"].default_value = 8
    nt.links.new(ge.outputs["Position"], n.inputs["Vector"])
    mul = nt.nodes.new("ShaderNodeMapRange"); mul.inputs[1].default_value = .3; mul.inputs[2].default_value = .7; mul.inputs[3].default_value = 1 - var; mul.inputs[4].default_value = 1 + var
    nt.links.new(n.outputs["Fac"], mul.inputs[0]); mx = nt.nodes.new("ShaderNodeVectorMath"); mx.operation = "SCALE"; mx.inputs[0].default_value = rgb
    nt.links.new(mul.outputs[0], mx.inputs["Scale"]); nt.links.new(mx.outputs[0], b.inputs["Base Color"])
    if alpha is not None: b.inputs["Alpha"].default_value = alpha
    return m
STONES = [mat("st%d" % i, c, .3, 60) for i, c in enumerate([(.20, .185, .165), (.27, .255, .235), (.145, .135, .125), (.24, .205, .165), (.33, .315, .295)])]
TAR = mat("tar", (.038, .038, .04), .35, 90); TAR2 = mat("tar2", (.055, .054, .053), .45, 140); SEAL = mat("seal", (.012, .012, .013), .2, 40)
DUST = mat("dust", (.21, .175, .135), .3, 25); IRON = mat("iron", (.06, .052, .046), .4, 50); CONC = mat("conc", (.24, .23, .215), .25, 30)
GRASS = [mat("g%d" % i, c, .25, 20) for i, c in enumerate([(.075, .115, .025), (.11, .14, .035), (.17, .16, .06), (.05, .085, .02)])]

def obj(name, bm, m, loc=(0, 0, 0)):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free(); me.materials.append(m); o = bpy.data.objects.new(name, me); o.location = loc; col.objects.link(o); return o
protos = []
for k in range(14):                                    # crushed stones: squashed, chipped icospheres
    bm = bmesh.new(); bmesh.ops.create_icosphere(bm, subdivisions=2, radius=1)
    for v in bm.verts: v.co *= 1 + .42 * noise.noise(v.co * 1.3 + Vector((k * 7.1, 0, 0))); v.co.x *= .8 + .05 * (k % 5); v.co.z *= .62
    for _ in range(3):
        n = Vector((R(-1, 1), R(-1, 1), R(.1, 1))).normalized(); bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=n * .72, plane_no=n, clear_outer=True)
        ed = [e for e in bm.edges if e.is_boundary]; bmesh.ops.holes_fill(bm, edges=ed) if ed else None
    me = bpy.data.meshes.new("p%d" % k); bm.to_mesh(me); bm.free(); protos.append(me)
def stone(x, y, r, z=0, tile=False, m=None):
    me = protos[random.randrange(14)]; rot = Matrix.Rotation(R(0, 6.28), 4, "Z") @ Matrix.Rotation(R(-.4, .4), 4, "X"); mm = m or random.choice(STONES)
    for dy in ((-U, 0, U) if tile else (0,)):
        if not -r * 2 < y + dy < U + r * 2: continue
        o = bpy.data.objects.new("s", me); o.matrix_world = Matrix.Translation((x, y + dy, z + r * .25)) @ rot @ Matrix.Scale(r, 4); col.objects.link(o)
        if not me.materials: me.materials.append(mm)
        o.material_slots[0].link = "OBJECT"; o.material_slots[0].material = mm
def wob(y, seed, f=1.0):                              # a wobbly line that closes on itself after U metres
    a = y / U * 2 * math.pi; return noise.fractal(Vector((math.cos(a) * 1.9 * f, math.sin(a) * 1.9 * f, seed)), .9, 2.1, 5)
def sheet(name, pts, m, z=.002, th=.0):
    bm = bmesh.new(); f = bm.faces.new([bm.verts.new((x, y, 0)) for x, y in pts]); bmesh.ops.triangulate(bm, faces=[f])
    if th:
        e = bmesh.ops.extrude_face_region(bm, geom=bm.faces[:]); bmesh.ops.translate(bm, verts=[v for v in e["geom"] if isinstance(v, bmesh.types.BMVert)], vec=(0, 0, th))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces); return obj(name, bm, m, (0, 0, z))

# --- edge strip: x 0..0.9 (asphalt edge of the road at x = 0.35)
N = 720; ys = [U * i / N for i in range(N + 1)]
edge = [.35 + .16 * wob(y, 3.1) + .035 * wob(y, 9.7, 6) for y in ys]
sheet("shoulder_dust", [(e, y) for e, y in zip(edge, ys)] + [(min(.80, e + .33 + .10 * wob(y, 5.5, 2)), y) for e, y in reversed(list(zip(edge, ys)))], DUST, .001)
for i in range(5200):                                  # packed gravel at the broken edge, thinning out both ways
    y = R(0, U); e = edge[int(y / U * N)]; d = random.gauss(.10, .11)
    if d < -.01 and random.random() < .75: continue
    x = e + d
    if .02 < x < .88: stone(x, y, abs(random.gauss(.006, .005)) + .003, 0, True)
for i in range(900): stone(max(.03, .35 - abs(random.gauss(0, .13))), R(0, U), R(.0015, .005), 0, True)          # loose grit on the asphalt
for i in range(150):                                   # broken-off asphalt pieces
    y = R(0, U); stone(edge[int(y / U * N)] + abs(random.gauss(.02, .05)), y, R(.012, .034), 0, True, TAR2)

# --- grass fringe: x 0.9..1.8, denser to the right
bm = [bmesh.new() for _ in GRASS]
clumps = [(1.76 - abs(random.gauss(0, .26)), R(0, U)) for _ in range(330)]
for cx, cy in clumps:
    if cx < .98: continue
    h = R(.05, .13) * (.6 + .6 * (cx - .9) / .9)
    for _ in range(26):
        a = R(0, 6.28); L = h * R(.6, 1.2); w = R(.0022, .005); px, py = cx + random.gauss(0, .02), cy + random.gauss(0, .02); b = bm[random.randrange(4)]
        if px > 1.785: continue
        if px + math.cos(a) * L > 1.785 or px + math.cos(a) * L < .93: a = math.pi - a
        for dy in (-U, 0, U):
            if not -.2 < py + dy < U + .2: continue
            pr = None
            for s in range(4):
                t = s / 3; c = Vector((px + math.cos(a) * L * t, py + dy + math.sin(a) * L * t, .01 + .07 * math.sin(t * 2.2))); q = Vector((-math.sin(a), math.cos(a), 0)) * w * (1 - t * .85)
                cur = (b.verts.new(c - q), b.verts.new(c + q))
                if pr: b.faces.new((pr[0], pr[1], cur[1], cur[0]))
                pr = cur
for b, m in zip(bm, GRASS): obj("grass", b, m)
for i in range(700): stone(1.78 - abs(random.gauss(0, .33)) if R(0, 1) < .8 else R(.95, 1.75), R(0, U), R(.002, .009), 0, True)

# --- cells: 0.9 m of atlas each; drawn at any real size in the game
def cell(cx, cy): return 1.8 + .9 * cx + .45, .9 * cy + .45
def blob(x, y, w, h, wobble, seed, n=160, square=6):
    p = []
    for i in range(n):
        a = 2 * math.pi * i / n; c, s = math.cos(a), math.sin(a); k = (abs(c) ** square + abs(s) ** square) ** (-1 / square)
        k *= 1 + wobble * noise.fractal(Vector((c * 2, s * 2, seed)), .8, 2, 4); p.append((x + c * k * w, y + s * k * h))
    return p
def patch(c, w, h, wobble, seed, sq, m=TAR2, fine=1):
    x, y = cell(*c); sheet("seal", blob(x, y, w + .018, h + .018, wobble, seed, square=sq), SEAL, .001); sheet("patch", blob(x, y, w, h, wobble, seed, square=sq), m, .003, .004)
    for i in range(1500):
        a, b = R(-1, 1), R(-1, 1)
        if (abs(a) ** sq + abs(b) ** sq) < .85: stone(x + a * w, y + b * h, R(.0014, .0034) * fine, .0068, False, random.choice([TAR, TAR, TAR2, TAR2, STONES[2]]))
patch((0, 3), .36, .38, .10, 1.3, 7); patch((1, 3), .37, .34, .16, 4.2, 3, TAR)
patch((0, 2), .17, .41, .07, 8.8, 9); patch((1, 2), .40, .10, .05, 6.1, 12, TAR, .5)
def crack(x, y, a, steps, w, jit=.35, seg=.012, lim=.42, c=(0, 0)):
    pts = []; a0 = a
    for i in range(steps):
        pts.append((x, y, w * (.35 + R(0, .9)) * min(1, (steps - i) / 6, (i + 1) / 3))); a += random.gauss(0, jit) + .12 * (a0 - a); x += math.cos(a) * seg; y += math.sin(a) * seg
        if abs(x - c[0]) > lim or abs(y - c[1]) > lim: break
    if len(pts) < 3: return pts
    b = bmesh.new(); pr = None
    for i, (px, py, pw) in enumerate(pts):
        q = pts[min(i + 1, len(pts) - 1)]; r = pts[max(i - 1, 0)]; t = Vector((q[0] - r[0], q[1] - r[1], 0)).normalized(); n = Vector((-t.y, t.x, 0)) * pw
        cur = (b.verts.new((px - n.x, py - n.y, 0)), b.verts.new((px + n.x, py + n.y, 0)))
        if pr: b.faces.new((pr[0], pr[1], cur[1], cur[0]))
        pr = cur
    obj("crack", b, SEAL, (0, 0, .002)); return pts
c = cell(0, 1)                                         # crazed ("alligator") asphalt: edges of a random cell pattern
P = [(c[0] + R(-.42, .42), c[1] + R(-.42, .42)) for _ in range(95)]
g = 330; gx = np.linspace(c[0] - .43, c[0] + .43, g); X, Y = np.meshgrid(gx, np.linspace(c[1] - .43, c[1] + .43, g))
WX = X + .006 * np.sin(Y * 41) + .003 * np.sin(Y * 127 + 1); WY = Y + .006 * np.sin(X * 37 + 2) + .003 * np.sin(X * 113)
D = np.sort(np.stack([np.hypot(WX - p[0], WY - p[1]) for p in P]), 0)[:2]; rad = np.hypot(X - c[0], Y - c[1]) / .42
gap = (D[1] - D[0]) < .0034 * np.clip(1.3 - rad ** 2, 0, 1) * (.55 + .9 * np.random.default_rng(3).random((g, g))); b = bmesh.new(); hs = (gx[1] - gx[0]) * .62
for j, i in zip(*np.nonzero(gap)): b.faces.new([b.verts.new((X[j, i] + dx * hs, Y[j, i] + dy * hs, 0)) for dx, dy in ((-1, -1), (1, -1), (1, 1), (-1, 1))])
obj("net", b, SEAL, (0, 0, .002))
c = cell(1, 1)
for k in range(3):
    t = crack(c[0] + (k - 1) * .13, c[1] - .41, math.pi / 2, 90, .0042, c=c)
    for q in t[8::14]: crack(q[0], q[1], R(0, 6.28), random.randrange(6, 22), .0022, c=c)
c = cell(1, 0)                                         # pothole: broken rim, gravel and dust in the hole
sheet("rim", blob(c[0], c[1], .30, .27, .30, 7.7, square=2.4), SEAL, .001); sheet("hole", blob(c[0], c[1], .275, .245, .30, 7.7, square=2.4), DUST, .002)
for i in range(1500):
    a = R(0, 6.28); d = min(.40, abs(random.gauss(.13, .10))); stone(c[0] + math.cos(a) * d, c[1] + math.sin(a) * d * .9, abs(random.gauss(.006, .005)) + .0025, .001)
for i in range(46): a = R(0, 6.28); d = R(.25, .31); stone(c[0] + math.cos(a) * d, c[1] + math.sin(a) * d * .9, R(.010, .026), 0, False, TAR2)

# --- straight-down render: colour under an even sky (soft contact shading), then the surface normals
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[0].default_value = (1, 1, 1, 1); w.node_tree.nodes["Background"].inputs[1].default_value = 1
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); col.objects.link(cam); sc.camera = cam; cam.data.type = "ORTHO"; cam.data.ortho_scale = U; cam.location = (U / 2, U / 2, 2)
sc.render.engine = "CYCLES"; sc.cycles.samples = 24; sc.cycles.use_denoising = False; sc.cycles.max_bounces = 2; sc.render.film_transparent = True; sc.render.resolution_x = sc.render.resolution_y = RES
sc.view_settings.view_transform = "Standard"; sc.render.image_settings.file_format = "PNG"; sc.render.image_settings.color_mode = "RGBA"; sc.render.filepath = os.path.join(OUT, "raw_col.png"); bpy.ops.render.render(write_still=True)
nm = bpy.data.materials.new("normals"); nm.use_nodes = True; nt = nm.node_tree; nt.nodes.clear(); ge = nt.nodes.new("ShaderNodeNewGeometry"); a = nt.nodes.new("ShaderNodeVectorMath"); a.operation = "MULTIPLY_ADD"
a.inputs[1].default_value = a.inputs[2].default_value = (.5, .5, .5); em = nt.nodes.new("ShaderNodeEmission"); o = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(ge.outputs["Normal"], a.inputs[0]); nt.links.new(a.outputs[0], em.inputs[0]); nt.links.new(em.outputs[0], o.inputs[0])
bpy.context.view_layer.material_override = nm; sc.view_settings.view_transform = "Raw"; sc.cycles.samples = 8; sc.render.filepath = os.path.join(OUT, "raw_nor.png"); bpy.ops.render.render(write_still=True)
print("DECALS rendered; objects", len(bpy.data.objects))
