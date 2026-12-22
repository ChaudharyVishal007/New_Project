# Vendored from proyecto26/blender-ai-plugin (MIT, see LICENSE)

Source: https://github.com/proyecto26/blender-ai-plugin (main, fetched 2026-12-22), unmodified:
- `topology_report.py` (skills/retopology/scripts): quads/tris/n-gons, poles, non-manifold edges; used for the vehicle
  pipeline's topology gate (Gate B).
- `bevel_stack.py` (skills/hard-surface/scripts): bevel + Weighted Normal (keep sharp) finishing stack; its weighted-normal
  technique is applied to vehicle bodies in `Tools/Blender/vehicle_kit.py`.
Development tools only; nothing here ships in the game.
