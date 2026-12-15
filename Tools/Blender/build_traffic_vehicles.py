"""
Procedural traffic vehicles for Bharat Bus Simulator (P2-01). Original, project-owned geometry: generic Indian-road
vehicle TYPES with typical proportions, no copied models, no brand shapes, no logos or badges.

Run headless:
  blender -b -P Tools/Blender/build_traffic_vehicles.py -- <out_dir>

Writes <out_dir>/Traffic_<Name>.fbx for: Hatchback, Sedan, Utility, Tempo, Truck, Bus, Motorbike.
Each FBX root "<Name>" holds:
  Body       LOD0: submesh "TrafficPaint" (white, tinted per vehicle in Unity) + "TrafficDetail" (palette atlas)
  Body_LOD1  decimated body (~35 %)
  Wheel_*    one object per wheel, pivot at the hub, axle along local X (TrafficVehicle spins them about X)
  Front      empty at the front bumper (Unity orients the prefab with it), Size empty: (length, width, height)
Palette: <out_dir>/traffic_palette.png, 8 x 8 flat cells (detail UVs sit at cell centres; no texture seams).
Blender frame: front faces -Y, +X is the vehicle's left, ground at z = 0 (same as build_hrtc_volvo.py).
"""
import bpy, bmesh, math, os, sys
from mathutils import Vector, Matrix

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[0] if argv else "."
os.makedirs(OUT, exist_ok=True)

# ------------------------------------------------------------------ palette (8 x 8 cells)
PAL = {
    "glass": (0, 0, (28, 36, 44)), "trim": (1, 0, (30, 30, 32)), "tyre": (2, 0, (18, 18, 18)), "chrome": (3, 0, (170, 172, 176)),
    "head": (4, 0, (235, 235, 220)), "tail": (5, 0, (170, 20, 18)), "amber": (6, 0, (230, 140, 20)), "rim": (7, 0, (120, 122, 126)),
    "wood": (0, 1, (120, 82, 46)), "tarp": (1, 1, (40, 70, 120)), "tarp2": (2, 1, (150, 120, 40)), "seat": (3, 1, (35, 30, 28)),
    "skin": (4, 1, (150, 105, 80)), "shirt": (5, 1, (70, 90, 130)), "pants": (6, 1, (45, 45, 55)), "helmet": (7, 1, (180, 30, 30)),
    "plate": (0, 2, (225, 225, 210)), "under": (1, 2, (40, 38, 36)), "grille": (2, 2, (24, 24, 26)), "yellowplate": (3, 2, (230, 190, 30)),
    # people (build_people.py, P2-03)
    "skin2": (0, 3, (170, 125, 95)), "kameez": (1, 3, (140, 40, 70)), "salwar": (2, 3, (220, 205, 175)), "dupatta": (3, 3, (215, 110, 50)),
    "shawl": (4, 3, (120, 100, 80)), "cap": (5, 3, (40, 80, 55)), "uniform": (6, 3, (150, 180, 215)), "uniform_pants": (7, 3, (40, 50, 80)),
    "bag": (0, 4, (170, 35, 35)),
}
def make_palette():
    img = bpy.data.images.new("traffic_palette", 64, 64, alpha=False)
    px = [0.0] * (64 * 64 * 4)
    for name, (cx, cy, rgb) in PAL.items():
        for y in range(cy * 8, cy * 8 + 8):
            for x in range(cx * 8, cx * 8 + 8):
                i = ((63 - y) * 64 + x) * 4                 # image rows bottom-up: cell (0,0) is top-left
                px[i:i + 4] = [rgb[0] / 255, rgb[1] / 255, rgb[2] / 255, 1.0]
    img.pixels = px
    img.filepath_raw = os.path.join(OUT, "traffic_palette.png"); img.file_format = "PNG"; img.save()
def cell_uv(name):
    cx, cy, _ = PAL[name]
    return ((cx + 0.5) / 8, 1 - (cy + 0.5) / 8)

# ------------------------------------------------------------------ materials (names are remapped in Unity)
def mat(name, rgb):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.diffuse_color = (*rgb, 1); return m
PAINT = None; DETAIL = None

# ------------------------------------------------------------------ geometry helpers
def new_obj(name):
    me = bpy.data.meshes.new(name); ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob); return ob

class Builder:
    """Accumulates boxes/prisms/cylinders into one bmesh; material slot 0 = paint, 1 = detail."""
    def __init__(self): self.bm = bmesh.new(); self.uv = self.bm.loops.layers.uv.new("UVMap")
    def _finish(self, faces, slot, part):
        for f in faces:
            f.material_index = slot
            for l in f.loops:
                if slot == 1: l[self.uv].uv = cell_uv(part)
                else: l[self.uv].uv = (l.vert.co.x * 0.25 + 0.5, l.vert.co.z * 0.25)
    def box(self, c, size, slot=0, part="trim", taper_top=(1.0, 1.0), bevel=0.0):
        """Box centred at c (x, y, z) with size (sx, sy, sz); taper_top scales the top face in x and y."""
        cx, cy, cz = c; sx, sy, sz = size
        vs = []
        for z, k in ((cz - sz / 2, (1, 1)), (cz + sz / 2, taper_top)):
            for x, y in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
                vs.append(self.bm.verts.new((cx + x * sx / 2 * k[0], cy + y * sy / 2 * k[1], z)))
        idx = [(0, 3, 2, 1), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
        faces = [self.bm.faces.new([vs[i] for i in q]) for q in idx]
        self._finish(faces, slot, part); return faces
    def side_prism(self, profile, x0, x1, slot=0, part="trim"):
        """Profile in the (y, z) plane (list of points, counter-clockwise seen from +x), extruded from x0 to x1."""
        a = [self.bm.verts.new((x0, y, z)) for y, z in profile]
        b = [self.bm.verts.new((x1, y, z)) for y, z in profile]
        n = len(profile); faces = [self.bm.faces.new(list(reversed(a))), self.bm.faces.new(b)]
        for i in range(n):
            j = (i + 1) % n
            faces.append(self.bm.faces.new([a[i], a[j], b[j], b[i]]))
        self._finish(faces, slot, part); return faces
    def cyl_x(self, c, r, w, sides=12, slot=1, part="tyre"):
        cx, cy, cz = c; a, b = [], []
        for i in range(sides):
            t = 2 * math.pi * i / sides
            a.append(self.bm.verts.new((cx - w / 2, cy + r * math.cos(t), cz + r * math.sin(t))))
            b.append(self.bm.verts.new((cx + w / 2, cy + r * math.cos(t), cz + r * math.sin(t))))
        faces = [self.bm.faces.new(list(reversed(a))), self.bm.faces.new(b)]
        for i in range(sides):
            j = (i + 1) % sides; faces.append(self.bm.faces.new([a[i], a[j], b[j], b[i]]))
        self._finish(faces, slot, part); return faces
    def to_object(self, name):
        ob = new_obj(name)
        bmesh.ops.recalc_face_normals(self.bm, faces=self.bm.faces)
        self.bm.to_mesh(ob.data); self.bm.free()
        ob.data.materials.append(PAINT); ob.data.materials.append(DETAIL)
        return ob

def wheel(name, pos, r, w, sides=14):
    b = Builder()
    b.cyl_x((0, 0, 0), r, w, sides, 1, "tyre")
    b.cyl_x((0, 0, 0), r * 0.62, w * 1.02, sides, 1, "rim")
    ob = b.to_object(name); ob.location = pos
    return ob

def glass_band(b, x_half, y0, y1, z0, z1, inset=0.01):
    """Side window strips on both sides and front/rear glass (detail 'glass')."""
    for s in (1, -1):
        b.box((s * (x_half + inset), (y0 + y1) / 2, (z0 + z1) / 2), (0.02, (y1 - y0), (z1 - z0)), 1, "glass")

def lamps(b, x_half, y_front, y_rear, z, w=0.28, h=0.14):
    for s in (1, -1):
        b.box((s * (x_half - w * 0.8), y_front - 0.01, z), (w, 0.03, h), 1, "head")
        b.box((s * (x_half - w * 0.8), y_rear + 0.01, z), (w, 0.03, h), 1, "tail")

def plates(b, y_front, y_rear, z, yellow=False):
    part = "yellowplate" if yellow else "plate"
    b.box((0, y_front - 0.02, z), (0.5, 0.02, 0.12), 1, part)
    b.box((0, y_rear + 0.02, z), (0.5, 0.02, 0.12), 1, part)

# ------------------------------------------------------------------ vehicle recipes (front = -Y)
def car(name, L, W, H, hood=0.85, trunk=0.55, cabin_taper=0.82, ground=0.18, wheel_r=0.30, yellow_plate=False, roof_rack=False):
    b = Builder(); hw = W / 2
    lower_h = H * 0.48
    # lower body (paint)
    b.box((0, 0, ground + lower_h / 2), (W, L, lower_h), 0)
    # cabin: side profile from the bonnet line to the boot, tapered top (paint frame + glass)
    y_front, y_rear = -L / 2, L / 2
    cab_y0, cab_y1 = y_front + hood + 0.15, y_rear - trunk
    zb, zt = ground + lower_h, H
    prof = [(cab_y0 - 0.35, zb), (cab_y1 + 0.1, zb), (cab_y1 - 0.15, zt), (cab_y0 + 0.35, zt)]
    b.side_prism(prof, -hw * 0.96, hw * 0.96, 0)
    # glass: windscreen, rear glass, side windows (slightly proud of the cabin)
    b.side_prism([(cab_y0 - 0.32, zb + 0.06), (cab_y0 - 0.26, zb + 0.06), (cab_y0 + 0.36, zt - 0.05), (cab_y0 + 0.30, zt - 0.05)], -hw * 0.86, hw * 0.86, 1, "glass")
    b.side_prism([(cab_y1 + 0.06, zb + 0.06), (cab_y1 + 0.12, zb + 0.06), (cab_y1 - 0.13, zt - 0.05), (cab_y1 - 0.19, zt - 0.05)], -hw * 0.86, hw * 0.86, 1, "glass")
    for s in (1, -1):
        b.side_prism([(cab_y0 + 0.02, zb + 0.08), (cab_y1 - 0.02, zb + 0.08), (cab_y1 - 0.2, zt - 0.08), (cab_y0 + 0.4, zt - 0.08)],
                     s * hw * 0.965 - 0.005, s * hw * 0.965 + 0.005, 1, "glass")
    # bumpers, grille, lamps, plates, mirrors, wheel arches (dark)
    b.box((0, y_front - 0.02, ground + 0.14), (W * 1.01, 0.12, 0.22), 1, "trim")
    b.box((0, y_rear + 0.02, ground + 0.14), (W * 1.01, 0.12, 0.22), 1, "trim")
    b.box((0, y_front - 0.005, ground + lower_h * 0.72), (W * 0.42, 0.02, 0.14), 1, "grille")
    lamps(b, hw, y_front, y_rear, ground + lower_h * 0.75)
    plates(b, y_front - 0.06, y_rear + 0.06, ground + 0.28, yellow_plate)
    for s in (1, -1):
        b.box((s * (hw + 0.08), cab_y0 + 0.05, zb + 0.12), (0.12, 0.06, 0.1), 1, "trim")
    b.box((0, 0, ground + 0.02), (W * 0.9, L * 0.86, 0.04), 1, "under")
    if roof_rack:
        b.box((0, (cab_y0 + cab_y1) / 2, zt + 0.04), (W * 0.7, (cab_y1 - cab_y0) * 0.7, 0.05), 1, "chrome")
    body = b.to_object("Body")
    wb = L * 0.62
    wheels = [wheel(f"Wheel_{n}", (s * (hw - 0.09), y, wheel_r), wheel_r, 0.2) for n, s, y in
              (("FL", 1, -wb / 2), ("FR", -1, -wb / 2), ("RL", 1, wb / 2), ("RR", -1, wb / 2))]
    return finish(name, body, wheels, L, W, H)

def utility(name):   # boxy utility SUV / jeep type
    L, W, H, ground, wr = 4.2, 1.75, 1.95, 0.25, 0.36
    b = Builder(); hw = W / 2; y_front, y_rear = -L / 2, L / 2
    lower_h = 0.85
    b.box((0, 0, ground + lower_h / 2), (W, L, lower_h), 0)
    zb, zt = ground + lower_h, H
    b.side_prism([(y_front + 1.15, zb), (y_rear - 0.05, zb), (y_rear - 0.05, zt), (y_front + 1.45, zt)], -hw * 0.97, hw * 0.97, 0)
    b.side_prism([(y_front + 1.18, zb + 0.05), (y_front + 1.24, zb + 0.05), (y_front + 1.5, zt - 0.05), (y_front + 1.44, zt - 0.05)], -hw * 0.88, hw * 0.88, 1, "glass")
    for s in (1, -1):
        b.side_prism([(y_front + 1.3, zb + 0.08), (y_rear - 0.25, zb + 0.08), (y_rear - 0.25, zt - 0.1), (y_front + 1.55, zt - 0.1)], s * hw * 0.975 - 0.005, s * hw * 0.975 + 0.005, 1, "glass")
    b.box((0, y_rear + 0.01, zb + 0.45), (W * 0.7, 0.02, 0.5), 1, "glass")
    b.box((0, y_rear + 0.15, zb + 0.15), (0.75, 0.22, 0.75), 1, "tyre")             # spare wheel on the tailgate
    b.box((0, y_front - 0.03, ground + 0.2), (W * 1.04, 0.14, 0.24), 1, "trim")
    b.box((0, y_front - 0.005, ground + 0.58), (W * 0.6, 0.02, 0.28), 1, "grille")
    lamps(b, hw, y_front, y_rear, ground + 0.62, 0.22, 0.2)
    plates(b, y_front - 0.08, y_rear + 0.26, ground + 0.35)
    b.box((0, 0, ground + 0.02), (W * 0.9, L * 0.86, 0.04), 1, "under")
    body = b.to_object("Body")
    wb = 2.55
    wheels = [wheel(f"Wheel_{n}", (s * (hw - 0.11), y, wr), wr, 0.24) for n, s, y in
              (("FL", 1, -wb / 2 - 0.1), ("FR", -1, -wb / 2 - 0.1), ("RL", 1, wb / 2 - 0.1), ("RR", -1, wb / 2 - 0.1))]
    return finish(name, body, wheels, L, W, H)

def tempo(name):     # small goods carrier: cab + open bed with drop sides
    L, W, H, ground, wr = 3.8, 1.5, 1.9, 0.22, 0.27
    b = Builder(); hw = W / 2; y_front, y_rear = -L / 2, L / 2
    cab_len = 1.25
    b.box((0, y_front + cab_len / 2, ground + 0.75), (W, cab_len, 1.1), 0, taper_top=(0.96, 0.9))
    b.box((0, y_front + 0.02, ground + 1.0), (W * 0.84, 0.03, 0.5), 1, "glass")
    for s in (1, -1): b.box((s * (hw + 0.005), y_front + 0.62, ground + 1.0), (0.01, 0.6, 0.45), 1, "glass")
    b.box((0, y_front + cab_len / 2, ground + 1.36), (W * 0.9, cab_len * 0.85, 0.06), 0)
    bed_y0 = y_front + cab_len + 0.05
    b.box((0, (bed_y0 + y_rear) / 2, ground + 0.42), (W, y_rear - bed_y0, 0.08), 1, "wood")
    for s in (1, -1): b.box((s * hw, (bed_y0 + y_rear) / 2, ground + 0.7), (0.05, y_rear - bed_y0, 0.5), 0)
    b.box((0, y_rear - 0.03, ground + 0.7), (W, 0.05, 0.5), 0)
    b.box((0, bed_y0, ground + 0.95), (W, 0.05, 1.0), 1, "trim")                    # headboard
    b.box((0, y_front - 0.02, ground + 0.2), (W * 1.02, 0.1, 0.2), 1, "trim")
    lamps(b, hw, y_front, y_rear, ground + 0.55, 0.2, 0.14)
    plates(b, y_front - 0.06, y_rear + 0.02, ground + 0.32, True)
    body = b.to_object("Body")
    wheels = [wheel(f"Wheel_{n}", (s * (hw - 0.08), y, wr), wr, 0.18) for n, s, y in
              (("FL", 1, y_front + 0.55), ("FR", -1, y_front + 0.55), ("RL", 1, y_rear - 0.75), ("RR", -1, y_rear - 0.75))]
    return finish(name, body, wheels, L, W, H)

def truck(name):     # medium goods truck: cab + high wooden body under a tarp
    L, W, H, ground, wr = 7.8, 2.45, 3.35, 0.3, 0.5
    b = Builder(); hw = W / 2; y_front, y_rear = -L / 2, L / 2
    cab_len = 1.9
    b.box((0, y_front + cab_len / 2, ground + 1.35), (W, cab_len, 2.1), 0, taper_top=(0.97, 0.92))
    b.box((0, y_front + 0.02, ground + 1.75), (W * 0.86, 0.03, 0.7), 1, "glass")
    for s in (1, -1): b.box((s * (hw + 0.005), y_front + 0.8, ground + 1.75), (0.01, 0.7, 0.6), 1, "glass")
    b.box((0, y_front + 0.01, ground + 0.9), (W * 0.7, 0.03, 0.45), 1, "grille")
    b.box((0, y_front - 0.05, ground + 0.32), (W * 1.02, 0.14, 0.26), 1, "trim")
    b.box((0, y_front + cab_len / 2, ground + 2.52), (W * 0.6, cab_len * 0.7, 0.25), 0)   # cab-top luggage box
    body_y0 = y_front + cab_len + 0.1
    b.box((0, (body_y0 + y_rear) / 2, ground + 0.95), (W, y_rear - body_y0, 0.15), 1, "under")
    b.box((0, (body_y0 + y_rear) / 2, ground + 1.75), (W, y_rear - body_y0, 1.45), 1, "wood")
    b.box((0, (body_y0 + y_rear) / 2, ground + 2.7), (W * 0.98, (y_rear - body_y0) * 0.98, 0.45), 1, "tarp", taper_top=(0.85, 0.97))
    for s in (1, -1): b.box((s * (hw + 0.005), (body_y0 + y_rear) / 2, ground + 1.75), (0.01, y_rear - body_y0 - 0.2, 1.2), 0)   # painted side panels
    lamps(b, hw, y_front, y_rear, ground + 0.6, 0.24, 0.18)
    plates(b, y_front - 0.13, y_rear + 0.01, ground + 0.55, True)
    body = b.to_object("Body")
    wheels = []
    for n, s, y in (("FL", 1, y_front + 1.1), ("FR", -1, y_front + 1.1), ("RL", 1, y_rear - 1.7), ("RR", -1, y_rear - 1.7)):
        wheels.append(wheel(f"Wheel_{n}", (s * (hw - 0.14), y, wr), wr, 0.3))
    return finish(name, body, wheels, L, W, H)

def bus(name):       # private hill-route bus: tall body, window band
    L, W, H, ground, wr = 10.0, 2.5, 3.15, 0.3, 0.5
    b = Builder(); hw = W / 2; y_front, y_rear = -L / 2, L / 2
    b.box((0, 0, ground + (H - ground) / 2), (W, L, H - ground), 0, taper_top=(0.98, 0.99))
    glass_band(b, hw, y_front + 1.4, y_rear - 0.4, ground + 1.6, ground + 2.45)
    b.box((0, y_front - 0.01, ground + 1.95), (W * 0.9, 0.02, 1.0), 1, "glass")
    b.box((0, y_rear + 0.01, ground + 2.05), (W * 0.8, 0.02, 0.6), 1, "glass")
    b.box((hw + 0.01, y_front + 0.8, ground + 1.2), (0.02, 0.9, 1.9), 1, "glass")          # front door (left)
    b.box((0, y_front - 0.03, ground + 0.35), (W * 1.02, 0.1, 0.3), 1, "trim")
    b.box((0, y_rear + 0.03, ground + 0.35), (W * 1.02, 0.1, 0.3), 1, "trim")
    b.box((0, 0, H + 0.08), (W * 0.8, L * 0.5, 0.16), 1, "trim")                          # roof carrier
    lamps(b, hw, y_front, y_rear, ground + 0.75, 0.24, 0.18)
    plates(b, y_front - 0.08, y_rear + 0.08, ground + 0.55, True)
    body = b.to_object("Body")
    wheels = [wheel(f"Wheel_{n}", (s * (hw - 0.15), y, wr), wr, 0.32) for n, s, y in
              (("FL", 1, y_front + 2.2), ("FR", -1, y_front + 2.2), ("RL", 1, y_rear - 2.6), ("RR", -1, y_rear - 2.6))]
    return finish(name, body, wheels, L, W, H)

def motorbike(name): # commuter motorcycle with a rider (helmet)
    L, W, H, wr = 2.0, 0.7, 1.62, 0.3
    b = Builder()
    b.box((0, -0.15, 0.62), (0.28, 0.75, 0.32), 0, taper_top=(0.8, 0.85))              # tank + side panels (paint)
    b.box((0, 0.35, 0.78), (0.3, 0.6, 0.1), 1, "seat")
    b.box((0, -0.72, 0.85), (0.12, 0.12, 0.35), 1, "chrome")                            # fork top / headlamp housing
    b.box((0, -0.79, 0.9), (0.16, 0.04, 0.14), 1, "head")
    b.box((0, -0.72, 1.05), (0.7, 0.05, 0.04), 1, "trim")                               # handlebar
    b.box((0, 0.2, 0.42), (0.22, 0.6, 0.22), 1, "under")                                # engine
    b.box((0.18, 0.55, 0.42), (0.08, 0.6, 0.08), 1, "chrome")                           # exhaust
    b.box((0, 0.88, 0.7), (0.14, 0.04, 0.08), 1, "tail")
    # rider: torso, head with helmet, legs, arms
    b.box((0, 0.22, 1.13), (0.38, 0.26, 0.6), 1, "shirt", taper_top=(0.85, 0.9))
    b.box((0, 0.17, 1.55), (0.24, 0.26, 0.26), 1, "helmet")
    for s in (1, -1):
        b.box((s * 0.15, 0.0, 0.75), (0.13, 0.5, 0.13), 1, "pants")
        b.box((s * 0.2, -0.3, 1.13), (0.1, 0.55, 0.1), 1, "shirt")
    body = b.to_object("Body")
    wheels = [wheel("Wheel_F", (0, -0.68, wr), wr, 0.09, 16), wheel("Wheel_R", (0, 0.68, wr), wr, 0.11, 16)]
    return finish(name, body, wheels, L, W, H)

# ------------------------------------------------------------------ LOD, markers, export
def finish(name, body, wheels, L, W, H):
    # soften the box construction: 2-segment angle-limited bevel (applied at export; LOD1 decimates the bevelled body)
    bv = body.modifiers.new("bevel", "BEVEL"); bv.width = 0.045 if L > 2.5 else 0.015; bv.segments = 2
    bv.limit_method = "ANGLE"; bv.angle_limit = math.radians(35); bv.harden_normals = False
    lod1 = body.copy(); lod1.data = body.data.copy(); lod1.name = "Body_LOD1"
    bpy.context.scene.collection.objects.link(lod1)
    d = lod1.modifiers.new("dec", "DECIMATE"); d.ratio = 0.35
    root = bpy.data.objects.new(name, None); bpy.context.scene.collection.objects.link(root)
    for o in [body, lod1] + wheels: o.parent = root
    front = bpy.data.objects.new("Front", None); front.location = (0, -L / 2, 0.5); front.parent = root
    size = bpy.data.objects.new("Size", None); size.location = (L, W, H); size.parent = root
    for e in (front, size): bpy.context.scene.collection.objects.link(e)
    return root

def export(root):
    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    for c in root.children: c.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, f"Traffic_{root.name}.fbx"), use_selection=True,
                             object_types={"EMPTY", "MESH"}, apply_scale_options="FBX_SCALE_ALL",
                             axis_forward="-Z", axis_up="Y", mesh_smooth_type="FACE", use_mesh_modifiers=True,
                             add_leaf_bones=False, bake_anim=False)

def tris(o):
    me = o.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    return sum(len(p.vertices) - 2 for p in me.polygons)

bpy.ops.wm.read_factory_settings(use_empty=True)
make_palette()
PAINT = mat("TrafficPaint", (0.9, 0.9, 0.9)); DETAIL = mat("TrafficDetail", (0.3, 0.3, 0.3))
recipes = [
    lambda: car("Hatchback", 3.7, 1.65, 1.52, hood=0.75, trunk=0.25),
    lambda: car("Sedan", 4.35, 1.72, 1.48, hood=0.95, trunk=0.75),
    lambda: utility("Utility"),
    lambda: tempo("Tempo"),
    lambda: truck("Truck"),
    lambda: bus("Bus"),
    lambda: motorbike("Motorbike"),
]
for make in recipes:
    for o in list(bpy.context.scene.objects): bpy.data.objects.remove(o, do_unlink=True)
    root = make()
    body = next(c for c in root.children if c.name == "Body"); lod1 = next(c for c in root.children if c.name == "Body_LOD1")
    wheels = [c for c in root.children if c.name.startswith("Wheel")]
    export(root)
    print(f"TRAFFIC {root.name}: body {tris(body)} tris, LOD1 {tris(lod1)}, wheels {len(wheels)} x {tris(wheels[0])}")
print("done")
