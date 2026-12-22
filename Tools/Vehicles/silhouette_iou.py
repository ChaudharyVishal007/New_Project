"""
Silhouette score of a built vehicle against a traced reference cut-out, using the claude_blender bridge's reference
tools headlessly (Tools/External/claude-blender-integration, MIT): set_reference places the cut-out (lowest point on the
ground, height in metres, centred), compare_to_reference renders the model orthographically over the same area and
returns the silhouette IoU (1.0 = identical outline) and where the widths differ most.
  blender -b -P Tools/Vehicles/silhouette_iou.py -- <model.fbx> <cutout.png> <view> <height_m> <out.png> [objects...]
"""
import bpy, sys, os, json, base64
argv = sys.argv[sys.argv.index("--") + 1:]
fbx, cutout, view, height, out = argv[0], argv[1], argv[2], float(argv[3]), argv[4]
only = argv[5:]
here = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(here, "..", "External", "claude-blender-integration", "addon"))
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.abspath(fbx))
for o in bpy.data.objects:                        # score the game LOD0 only
    if "LOD1" in o.name or "LOD2" in o.name: o.hide_set(True); o.hide_render = True
import claude_blender
from claude_blender.handlers import reference as ref
r1 = ref.set_reference(os.path.abspath(cutout), view=view, height=height, base_z=0.0)
objs = only or [o.name for o in bpy.context.scene.objects if o.type == "MESH" and o.visible_get()]
r2 = ref.compare_to_reference(view=view, objects=objs, resolution=900)
open(out, "wb").write(base64.b64decode(r2.pop("png_base64")))
print("IOU " + json.dumps({k: v for k, v in r2.items() if k not in ("png_base64",)})[:900])
