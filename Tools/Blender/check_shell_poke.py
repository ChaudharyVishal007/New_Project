"""Does any interior part show through the closed body? Casts rays from outside (12 directions x 3 heights) and lists interior objects that are hit first.
  blender -b <bus.blend> -P Tools/Blender/check_shell_poke.py      exit 1 if any (interior parts are the ones with a "grp" property)"""
import bpy, math, sys
from mathutils import Vector
bpy.context.view_layer.update(); dg = bpy.context.evaluated_depsgraph_get(); sc = bpy.context.scene; bad = {}; rays = 0
for a in range(12):
    for h in (.6, 1.7, 4.0):
        t = math.radians(a * 30 + 7); o = Vector((14 * math.cos(t), 14 * math.sin(t), h)); at = Vector((0, 0, 1.4)); f = (at - o).normalized(); u = f.cross(Vector((0, 0, 1))).normalized(); w = u.cross(f)
        for i in range(-90, 91):
            for j in range(-36, 37):
                d = (f * 14 + u * i * .053 + w * j * .053).normalized(); ok, p, n, k, ob, _ = sc.ray_cast(dg, o, d); rays += 1
                if ok and "grp" in ob: bad.setdefault(ob.name.split(".")[0], []).append(tuple(round(c, 2) for c in p))
print("RAYS", rays, "POKING", sum(map(len, bad.values())))
for k, v in sorted(bad.items(), key=lambda x: -len(x[1])): print("  ", k, len(v), v[0], v[len(v) // 2])
sys.stdout.flush(); sys.exit(1 if bad else 0)
