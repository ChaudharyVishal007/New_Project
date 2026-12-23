"""3D buttons for the driving screen (own design and own symbols, no third-party art).
  Blender -b -t 2 -P Tools/Blender/build_hud_buttons.py -- <out folder> [samples] [wheel]      (wheel = only the steering wheel)
Writes hud_buttons.png (one sheet, so the whole screen draws from one texture), hud_wheel.png and hud_buttons.json (cell order).
Sheet: 6 columns of 168 px cells. Cell 0 = button body, 1 = its light (white, tinted by the game), then the raised symbols
(pale, tinted dark when lit), then the brake and accelerator pedals below. The camera looks straight down, 1 unit = 1 cell."""
import bpy, math, sys, os, re, json
from mathutils import Vector
a = sys.argv[sys.argv.index("--") + 1:]; out = a[0]; SAMPLES = int(a[1]) if len(a) > 1 else 128; WHEEL_ONLY = "wheel" in a[2:]; os.makedirs(out, exist_ok=True)
CELL = 168; COLS = 6; PEDAL_H = 2.5
# symbols on a 48 x 48 grid; "F:" = filled shape (first outline, then its holes), the rest are strokes
ICONS = dict(
 left='M29 11 L15 24 L29 37', right='M19 11 L33 24 L19 37',
 door='F:M10 9H21V39H10Z M13 13H18V27H13Z|F:M27 9H38V39H27Z M30 13H35V27H30Z',
 lights='F:M23 12H21A12 12 0 0 0 21 36H23Z|M31 14L40 17.5 M31 24L40 27.5 M31 34L40 37.5', high='F:M23 12H21A12 12 0 0 0 21 36H23Z|M31 14H41 M31 24H41 M31 34H41',
 fog='F:M20 12H18A12 12 0 0 0 18 36H20Z|M28 14L41 17 M28 24L41 27 M28 34L41 37 M35 9A7 7 0 0 0 35 19A7 7 0 0 1 35 29A7 7 0 0 0 35 39',
 park='O24 24 12 M8.5 13A20 20 0 0 0 8.5 35 M39.5 13A20 20 0 0 1 39.5 35 M21.5 30V18H25A3.7 3.7 0 0 1 25 25.5H21.5',
 camera='F:M9 15H16L19 11H29L32 15H39V37H9Z O24 25.5 7.4|D24 25.5 4.4', more='D15 15 4.8 D33 15 4.8 D15 33 4.8 D33 33 4.8', close='M14 14L34 34 M34 14L14 34',
 hazard='M24 9L41 38H7Z M24 21L31 33H17Z', wiper='M6 20A28 28 0 0 1 42 20L35 32A14 14 0 0 0 13 32Z M24 41L16 18',
 engine='M24 7V22 M15.5 12.5A15.5 15.5 0 1 0 32.5 12.5', airhorn='F:M8 20H14L28 12V36L14 28H8Z|M34 18A9 9 0 0 1 34 30 M38.5 13A16 16 0 0 1 38.5 35',
 horn='F:M9 20H15L30 11V37L15 28H9Z|M36 17A10 10 0 0 1 36 31', pause='F:M15 12H19V36H15Z|F:M29 12H33V36H29Z', eye='M5 24A23 23 0 0 1 43 24A23 23 0 0 1 5 24Z D24 24 6.2',
 people='D24 15 7.6|F:M11 39A13 13 0 0 1 37 39Z', fuel='F:M11 10H27V39H11Z M15 14H23V21H15Z|M7 41H31 M29 26H33V34A3 3 0 0 0 39 34V17L33 11', temp='M20 28V11A4 4 0 0 1 28 11V28A8 8 0 1 1 20 28Z D24 33 4 M24 19V33 M34 13H39 M34 20H39',
 airgauge='M10 38A18 18 0 1 1 38 38 M24 26L33 16 D24 26 3.8', warning='O24 24 17 M24 14V26 D24 33.5 2.8')
ORDER = ["body", "light"] + list(ICONS); ROWS = math.ceil(len(ORDER) / COLS); SW, SH = COLS, ROWS + PEDAL_H
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene

def mat(name, col, metal, rough, coat=0.0, emit=0):
    m = bpy.data.materials.new(name); m.use_nodes = True; b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*col, 1); b.inputs["Metallic"].default_value = metal; b.inputs["Roughness"].default_value = rough; b.inputs["Coat Weight"].default_value = coat; b.inputs["Coat Roughness"].default_value = 0.1
    if emit: b.inputs["Emission Color"].default_value = (*col, 1); b.inputs["Emission Strength"].default_value = emit
    return m
titan = mat("Titan", (0.36, 0.39, 0.41), 1, 0.30); glass = mat("Glass", (0.016, 0.022, 0.028), 0.0, 0.62); edge = mat("Edge", (0.20, 0.23, 0.25), 0.9, 0.26); piano = mat("Piano", (0.008, 0.010, 0.012), 0, 0.34, 0.5); satin = mat("Satin", (0.44, 0.46, 0.48), 1, 0.38); dark = mat("Dark", (0.004, 0.005, 0.005), 0, 0.7)
ink = mat("Ink", (0.80, 0.82, 0.82), 0, 0.6, 0, 0.62); accent = mat("Accent", (0.018, 0.40, 0.25), 0, 0.6, 0, 0.8); rubber = mat("Rubber", (0.014, 0.015, 0.016), 0, 0.62); alu = mat("Alu", (0.50, 0.50, 0.50), 1, 0.30); leather = mat("Leather", (0.030, 0.032, 0.035), 0, 0.55, 0.1)
def obj(name, v, f, m, smooth=True):
    me = bpy.data.meshes.new(name); me.from_pydata(v, [], f); me.update(); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o); me.materials.append(m)
    for p in me.polygons: p.use_smooth = smooth
    return o
def lathe(name, prof, m, at, seg=96):
    v = [(r*math.cos(2*math.pi*i/seg), r*math.sin(2*math.pi*i/seg), z) for r, z in prof for i in range(seg)]
    f = [(j*seg+i, j*seg+(i+1) % seg, (j+1)*seg+(i+1) % seg, (j+1)*seg+i) for j in range(len(prof)-1) for i in range(seg)]
    o = obj(name, v, f, m); o.location = at; return o
def slab(name, x, y, z, w, h, d, r, m, bevel):
    n = 10; pts = [(cx + r*math.cos(math.radians(a0+90*i/n)), cy + r*math.sin(math.radians(a0+90*i/n))) for cx, cy, a0 in ((w/2-r, h/2-r, 0), (r-w/2, h/2-r, 90), (r-w/2, r-h/2, 180), (w/2-r, r-h/2, 270)) for i in range(n+1)]; k = len(pts)
    o = obj(name, [(*p, -d) for p in pts] + [(*p, 0) for p in pts], [tuple(range(k))[::-1], tuple(range(k, 2*k))] + [(i, (i+1) % k, k+(i+1) % k, k+i) for i in range(k)], m, False); o.location = (x, y, z)
    b = o.modifiers.new("b", "BEVEL"); b.width = bevel; b.segments = 4; b.limit_method = "ANGLE"; b.angle_limit = math.radians(50); return o

def plate(name, pts, z, d, m, bevel):
    """a flat piece of any outline (counter-clockwise), top at z"""
    k = len(pts); o = obj(name, [(*p, z-d) for p in pts] + [(*p, z) for p in pts], [tuple(range(k))[::-1], tuple(range(k, 2*k))] + [(i, (i+1) % k, k+(i+1) % k, k+i) for i in range(k)], m, False)
    b = o.modifiers.new("b", "BEVEL"); b.width = bevel; b.segments = 5; b.limit_method = "ANGLE"; b.angle_limit = math.radians(40); return o
def soft(pts, r, n=8):
    """rounds the corners of an outline"""
    res = []; k = len(pts)
    for i in range(k):
        a, b, c = Vector(pts[i-1]), Vector(pts[i]), Vector(pts[(i+1) % k]); q = min(r, (a-b).length*0.48, (c-b).length*0.48); p, s = b+(a-b).normalized()*q, b+(c-b).normalized()*q
        res += [tuple(p*(1-u)**2 + b*2*u*(1-u) + s*u*u) for u in [j/n for j in range(n+1)]]
    return res

def paths(d):
    """small SVG path reader: M L H V A Z (absolute), plus O x y r = ring and D x y r = filled dot"""
    tok = re.findall(r"[A-Za-z]|-?\d+\.?\d*", d); i = 0; cur = None; res = []; c = None
    def num(n):
        nonlocal i; r = [float(t) for t in tok[i:i+n]]; i += n; return r
    while i < len(tok):
        if tok[i].isalpha(): c = tok[i]; i += 1
        if c == "M": p = num(2); cur = [tuple(p)]; res.append(("line", cur, False)); c = "L"
        elif c == "L": cur.append(tuple(num(2)))
        elif c == "H": cur.append((num(1)[0], cur[-1][1]))
        elif c == "V": cur.append((cur[-1][0], num(1)[0]))
        elif c == "Z": res[-1] = ("line", cur, True)
        elif c in "OD": x, y, r = num(3); res.append(("ring" if c == "O" else "dot", (x, y, r), True))
        elif c == "A":
            rx, _, _, large, sweep, x2, y2 = num(7); x1, y1 = cur[-1]; dx, dy = x2-x1, y2-y1; q = math.hypot(dx, dy); r = max(rx, q/2); h = math.sqrt(max(r*r-q*q/4, 0)); s = -1 if large == sweep else 1
            cx, cy = (x1+x2)/2 - s*h*dy/q*1, (y1+y2)/2 + s*h*dx/q; a1 = math.atan2(y1-cy, x1-cx); a2 = math.atan2(y2-cy, x2-cx)
            if sweep and a2 < a1: a2 += 2*math.pi
            if not sweep and a2 > a1: a2 -= 2*math.pi
            cur += [(cx + r*math.cos(a1+(a2-a1)*k/24), cy + r*math.sin(a1+(a2-a1)*k/24)) for k in range(1, 25)]
    return res
def symbol(d, x, y, z, size=0.56, m=ink, depth=2.15):
    u = size/48; P = lambda p: (x + (p[0]-24)*u, y - (p[1]-24)*u, z)
    if "|" in d:
        for part in d.split("|"): symbol(part, x, y, z, size, m, depth)
        return
    if d.startswith("F:"):
        cu = bpy.data.curves.new("Fill", "CURVE"); cu.dimensions = "2D"; cu.fill_mode = "BOTH"; cu.extrude = 0.004; o = bpy.data.objects.new("Fill", cu); o.location = (0, 0, z+0.012); sc.collection.objects.link(o); cu.materials.append(m)
        for n, (kind, data, _) in enumerate(paths(d[2:])):
            pts = [(data[0]+data[2]*math.cos(2*math.pi*k/64), data[1]+data[2]*math.sin(2*math.pi*k/64)) for k in range(64)] if kind == "ring" else data
            if math.dist(pts[0], pts[-1]) < 0.01: pts = pts[:-1]
            s = cu.splines.new("POLY"); s.points.add(len(pts)-1); s.use_cyclic_u = True
            for i, q in enumerate(pts): s.points[i].co = (*P(q)[:2], 0, 1)
        symbol(d[2:].split("Z")[0]+"Z", x, y, z, size, m, 1.7); return      # an outline round the shape gives it soft corners
    for kind, data, closed in paths(d):
        if kind == "dot": lathe("Dot", [(data[2]*u, -0.01), (data[2]*u, 0.012), (data[2]*u*0.85, 0.024), (0, 0.028)], m, P(data)); continue
        pts = [(data[0]+data[2]*math.cos(2*math.pi*k/64), data[1]+data[2]*math.sin(2*math.pi*k/64)) for k in range(64)] if kind == "ring" else data
        if closed and len(pts) > 2 and math.dist(pts[0], pts[-1]) < 0.01: pts = pts[:-1]
        cu = bpy.data.curves.new("Symbol", "CURVE"); cu.dimensions = "3D"; cu.bevel_depth = depth*u; cu.bevel_resolution = 5; cu.use_fill_caps = True; k = len(pts)
        for i in range(k if closed else k-1):          # one straight piece per edge, so the line keeps its width round corners
            s = cu.splines.new("POLY"); s.points.add(1); s.points[0].co = (*P(pts[i]), 1); s.points[1].co = (*P(pts[(i+1) % k]), 1)
        o = bpy.data.objects.new("Symbol", cu); sc.collection.objects.link(o); cu.materials.append(m)
        for q in pts:                                  # round joints and ends
            e = bpy.data.objects.new("Joint", ball(depth*u, m)); e.location = P(q); sc.collection.objects.link(e)
balls = {}
def ball(r, m):
    key = (round(r, 5), m.name)
    if key not in balls:
        n, k = 16, 10; v = [(r*math.sin(math.pi*j/k)*math.cos(2*math.pi*i/n), r*math.sin(math.pi*j/k)*math.sin(2*math.pi*i/n), r*math.cos(math.pi*j/k)) for j in range(k+1) for i in range(n)]
        me = bpy.data.meshes.new("Ball"); me.from_pydata(v, [], [(j*n+i, (j+1)*n+i, (j+1)*n+(i+1) % n, j*n+(i+1) % n) for j in range(k) for i in range(n)]); me.materials.append(m); [setattr(f, "use_smooth", True) for f in me.polygons]; balls[key] = me
    return balls[key]
def catcher(x, y, z, r, flat=None):
    o = lathe("Catch", [(r, 0), (0.0, 0)], dark, (x, y, z)); o.is_shadow_catcher = True
def body(x, y, r=0.44):      # smoked glass: thin satin edge, smooth shallow bowl
    k = r/0.44
    lathe("Edge", [(p*k, z) for p, z in [(0.408, 0.040), (0.414, 0.052), (0.422, 0.055), (0.431, 0.048), (0.437, 0.030), (0.438, 0.0), (0.438, -0.05)]], edge, (x, y, 0), 160)
    lathe("Glass", [(0.410*k, 0.030)] + [(0.410*k*(1-i/20), 0.045 + 0.055*(1-(1-i/20)**2.2)) for i in range(0, 21)], glass, (x, y, 0), 160)
at = lambda i: (i % COLS + 0.5 - SW/2, SH/2 - (i // COLS) - 0.5)
body(*at(0))
glow = bpy.data.materials.new("Glow"); glow.use_nodes = True; nt = glow.node_tree; nt.nodes.clear(); em = nt.nodes.new("ShaderNodeEmission"); em.inputs[1].default_value = 1.0; o_ = nt.nodes.new("ShaderNodeOutputMaterial"); nt.links.new(em.outputs[0], o_.inputs[0])
tc = nt.nodes.new("ShaderNodeTexCoord"); vl = nt.nodes.new("ShaderNodeVectorMath"); vl.operation = "LENGTH"; ramp = nt.nodes.new("ShaderNodeValToRGB"); nt.links.new(tc.outputs["Object"], vl.inputs[0]); nt.links.new(vl.outputs["Value"], ramp.inputs[0]); nt.links.new(ramp.outputs[0], em.inputs[0])
sx_ = nt.nodes.new("ShaderNodeSeparateXYZ"); mr = nt.nodes.new("ShaderNodeMapRange"); mr.inputs[1].default_value = -0.40; mr.inputs[2].default_value = 0.40; nt.links.new(tc.outputs["Object"], sx_.inputs[0]); nt.links.new(sx_.outputs["Y"], mr.inputs[0]); nt.links.new(mr.outputs[0], ramp.inputs[0])      # brighter towards the top
ramp.color_ramp.elements[0].position = 0.0; ramp.color_ramp.elements[0].color = (0.60, 0.60, 0.60, 1); ramp.color_ramp.elements[1].position = 1.0; ramp.color_ramp.elements[1].color = (1, 1, 1, 1)
lathe("Light", [(0.418, 0.05), (0.0, 0.05)], glow, (*at(1), 0), 160)
for n, d in ICONS.items(): x, y = at(ORDER.index(n)); symbol(d, x, y, 0.13, depth=1.7 if n in ('fog', 'park', 'hazard') else 2.15)

# ---- pedals: brake (wide) and accelerator (tall, tapered); dark satin plate, thin bright edge, soft rubber studs
def pedal(x, y, w, h, rows, taper):
    o = lambda g, rr: [(x+px, y+py) for px, py in soft([(w/2-g, h/2-g), (-w/2+g, h/2-g), (-w/2*taper+g, -h/2+g), (w/2*taper-g, -h/2+g)], rr, 14)]
    plate("Frame", o(0, 0.30), 0.02, 0.08, piano, 0.03); plate("Pad", o(0.045, 0.265), 0.040, 0.05, satin, 0.022)
    for i in range(rows):      # wide rubber bars, slightly slanted, following the taper
        yy = (i-(rows-1)/2)*(h-0.70)/(rows-1); hw = (w/2)*(taper+(1-taper)*(yy/h+0.5)) - 0.17; s = 0.055
        plate("Bar", [(x+px, y+yy+py) for px, py in soft([(hw, s+0.085), (-hw, -s+0.085), (-hw, -s-0.085), (hw, s-0.085)], 0.08, 10)], 0.075, 0.06, rubber, 0.022)
PY = -SH/2 + PEDAL_H/2
pedal(-SW/2 + 0.9, PY, 1.44, 2.10, 5, 0.90); pedal(-SW/2 + 2.6, PY, 1.24, 2.40, 6, 0.80)

# ---- light and camera
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; bgn = w.node_tree.nodes["Background"]; bgn.inputs[1].default_value = 1.0
wn = w.node_tree; tc = wn.nodes.new("ShaderNodeTexCoord"); dp = wn.nodes.new("ShaderNodeVectorMath"); dp.operation = "DOT_PRODUCT"; dp.inputs[1].default_value = (-0.45, 0.72, 0.53); rp = wn.nodes.new("ShaderNodeValToRGB")      # studio: bright band above and left, dark below, so metal edges show their shape
wn.links.new(tc.outputs["Generated"], dp.inputs[0]); wn.links.new(dp.outputs["Value"], rp.inputs[0]); wn.links.new(rp.outputs[0], bgn.inputs[0]); e = rp.color_ramp.elements
e[0].position = 0.0; e[0].color = (0.03, 0.035, 0.04, 1); e[1].position = 1.0; e[1].color = (1.0, 1.0, 0.98, 1); m_ = e.new(0.52); m_.color = (0.27, 0.28, 0.29, 1); m_ = e.new(0.80); m_.color = (0.62, 0.63, 0.63, 1)
def sun(rot, e, ang): l = bpy.data.lights.new("s", "SUN"); l.energy = e; l.angle = math.radians(ang); o = bpy.data.objects.new("s", l); sc.collection.objects.link(o); o.rotation_euler = rot      # suns: every cell gets the same light
sun((math.radians(-38), math.radians(-24), 0), 3.4, 14); sun((math.radians(30), math.radians(34), 0), 0.8, 30)
cam = bpy.data.objects.new("c", bpy.data.cameras.new("c")); sc.collection.objects.link(cam); sc.camera = cam; cam.data.type = "ORTHO"; cam.location = (0, 0, 10)
sc.render.engine = "CYCLES"; sc.cycles.samples = SAMPLES; sc.cycles.use_denoising = True; sc.render.film_transparent = True; sc.view_settings.view_transform = "Standard"; sc.render.image_settings.color_mode = "RGBA"
def shot(name, wpx, hpx, units): sc.render.resolution_x, sc.render.resolution_y = wpx, hpx; cam.data.ortho_scale = units; sc.render.filepath = os.path.join(out, name); bpy.ops.render.render(write_still=True)
if not WHEEL_ONLY:
    shot("hud_buttons.png", int(SW*CELL), int(SH*CELL), max(SW, SH))
    import numpy as np      # a soft halo round the light, and slightly see-through glass
    im = bpy.data.images.load(os.path.join(out, "hud_buttons.png")); px = np.array(im.pixels[:]).reshape(im.size[1], im.size[0], 4); c = px[-CELL:, CELL:2*CELL]
    yy, xx = np.mgrid[0:CELL, 0:CELL]; q = np.hypot(xx-CELL/2+0.5, yy-CELL/2+0.5)/CELL; halo = 0.55*np.clip((0.5-q)/0.085, 0, 1)**1.8*(q > 0.40); new = halo > c[..., 3]; c[..., :3][new] = 0.85; c[..., 3] = np.maximum(c[..., 3], halo)
    px[-CELL:, :CELL, 3] *= np.where(q < 0.405, 0.90, 1.0); im.pixels[:] = px.ravel(); im.filepath_raw = os.path.join(out, "hud_buttons.png"); im.file_format = "PNG"; im.save()
    json.dump(dict(cell=CELL, cols=COLS, rows=ROWS, order=ORDER, height=int(SH*CELL)), open(os.path.join(out, "hud_buttons.json"), "w"))

# ---- steering wheel with the horn pad: same size as a 2.4-unit picture
for o in list(sc.objects):
    if o.type in ("MESH", "CURVE"): bpy.data.objects.remove(o)
# a modern coach wheel: full round, large and slim, wide centre pad, four spokes with the thumb keys on the upper two
RIM = 0.082
def tube(name, a0, a1, rr, m, major=1.0, seg=28):
    n = max(2, int(abs(a1-a0)/2)); v = []
    for i in range(n+1):
        a = math.radians(a0+(a1-a0)*i/n)
        for j in range(seg): b = 2*math.pi*j/seg; q = major+rr*math.cos(b); v.append((q*math.cos(a), q*math.sin(a), rr*math.sin(b)))
    return obj(name, v, [(i*seg+j, (i+1)*seg+j, (i+1)*seg+(j+1) % seg, i*seg+(j+1) % seg) for i in range(n) for j in range(seg)], m)
tube("Rim", 0, 360, RIM, leather)
for a in (28, 152, 208, 332): tube("Seam", a-0.6, a+0.6, RIM+0.003, titan)
tube("Mark", 87.5, 92.5, RIM+0.003, accent)
for s in (1, -1):
    q = lambda pts, rr: (lambda z: z if s > 0 else z[::-1])(soft([(s*x, y) for x, y in pts], rr))
    plate("Spoke", q([(0.30, -0.13), (0.70, -0.085), (0.97, -0.085), (0.97, 0.10), (0.70, 0.13), (0.30, 0.20)], 0.10), 0.0, 0.06, piano, 0.022)
    plate("Lower", q([(0.17, -0.34), (0.36, -0.26), (0.665, -0.765), (0.545, -0.850)], 0.02), -0.01, 0.06, piano, 0.022)
    plate("Blade", q([(0.315, -0.405), (0.355, -0.380), (0.600, -0.780), (0.555, -0.805)], 0.01), 0.004, 0.03, titan, 0.008)
    slab("Keys", s*0.715, 0.018, 0.020, 0.27, 0.135, 0.04, 0.062, leather, 0.014)
    for k in (-1, 0, 1): lathe("Key", [(0.017, 0.0), (0.017, 0.012), (0, 0.014)], ink, (s*0.715+k*0.078, 0.018, 0.021), 24)
pad = [(0.40, 0.36), (-0.40, 0.36), (-0.53, 0.10), (-0.47, -0.30), (-0.30, -0.47), (0.30, -0.47), (0.47, -0.30), (0.53, 0.10)]
plate("PadEdge", soft([(x*1.025, y*1.03) for x, y in pad], 0.18, 14), 0.030, 0.07, titan, 0.015); plate("Pad", soft(pad, 0.18, 14), 0.048, 0.07, leather, 0.035)
# the horn button sits on the pad as its own picture (it stays upright while the wheel turns)
shot("hud_wheel.png", 512, 512, 2.32)
