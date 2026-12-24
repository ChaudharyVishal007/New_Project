"""Four soft smoke/dust puffs for the bus's dust, spray and exhaust (own work, 2026-12-24): real volumes, lit from above, rendered with Cycles.
  blender -b -t 4 -P Tools/Blender/build_smoke_puffs.py -- Assets/BharatBus/Resources/Effects/smoke_puffs.png
Writes a 512 x 512 RGBA sheet, 2 x 2 (white; the game tints it)."""
import bpy, sys
bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; col = sc.collection
for i in range(4):
    bpy.ops.mesh.primitive_uv_sphere_add(radius=.98, location=((i % 2) * 2 - 1, 0, (i // 2) * 2 - 1)); o = bpy.context.object
    m = bpy.data.materials.new("puff%d" % i); m.use_nodes = True; nt = m.node_tree; nt.nodes.clear(); N = nt.nodes.new; L = nt.links.new
    tc = N("ShaderNodeTexCoord"); ln = N("ShaderNodeVectorMath"); ln.operation = "LENGTH"; L(tc.outputs["Object"], ln.inputs[0])
    n = N("ShaderNodeTexNoise"); n.noise_dimensions = "4D"; n.inputs["W"].default_value = i * 5.3 + 1; n.inputs["Scale"].default_value = 1.9; n.inputs["Detail"].default_value = 7; n.inputs["Roughness"].default_value = .58; L(tc.outputs["Object"], n.inputs["Vector"])
    a = N("ShaderNodeMath"); a.operation = "MULTIPLY_ADD"; a.inputs[1].default_value = 1.5; a.inputs[2].default_value = -.75; L(n.outputs["Fac"], a.inputs[0])
    s = N("ShaderNodeMath"); s.operation = "ADD"; L(ln.outputs["Value"], s.inputs[0]); L(a.outputs[0], s.inputs[1])
    r = N("ShaderNodeMapRange"); r.interpolation_type = "SMOOTHSTEP"; r.inputs[1].default_value = .82; r.inputs[2].default_value = .15; r.inputs[3].default_value = 0; r.inputs[4].default_value = 5; L(s.outputs[0], r.inputs[0])
    e = N("ShaderNodeMapRange"); e.interpolation_type = "SMOOTHSTEP"; e.inputs[1].default_value = .95; e.inputs[2].default_value = .6; L(ln.outputs["Value"], e.inputs[0]); q = N("ShaderNodeMath"); q.operation = "MULTIPLY"; L(r.outputs[0], q.inputs[0]); L(e.outputs[0], q.inputs[1])
    v = N("ShaderNodeVolumePrincipled"); v.inputs["Color"].default_value = (.95, .95, .95, 1); L(q.outputs[0], v.inputs["Density"]); out = N("ShaderNodeOutputMaterial"); L(v.outputs[0], out.inputs["Volume"]); o.data.materials.append(m)
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True; w.node_tree.nodes["Background"].inputs[1].default_value = .75
l = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN")); l.data.energy = 2.2; l.rotation_euler = (.5, .3, 0); col.objects.link(l)
c = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); c.data.type = "ORTHO"; c.data.ortho_scale = 4; c.location = (0, -6, 0); c.rotation_euler = (1.5708, 0, 0); col.objects.link(c); sc.camera = c
sc.render.engine = "CYCLES"; sc.cycles.samples = 96; sc.cycles.use_denoising = True; sc.cycles.volume_bounces = 3; sc.render.film_transparent = True; sc.render.resolution_x = sc.render.resolution_y = 512; sc.view_settings.view_transform = "Standard"
sc.render.image_settings.color_mode = "RGBA"; sc.render.filepath = sys.argv[sys.argv.index("--") + 1]; bpy.ops.render.render(write_still=True); print("PUFFS done")
