# Himachali building generation pipeline

1. **Design** in `Tools/Blender/build_kangra_houses.py`: one function per base family, real sizes in metres.
2. **Parts kit** `Tools/Blender/building_kit.py`: thick walls with real openings, uneven plaster, joinery, individually laid slates.
3. **Blender (Cycles) bake**: CC0 materials, stains and contact shade into one colour and one normal map (2K). One material per house.
4. **Three detail levels**: LOD1 swaps laid slates for flat slopes using the same texture; LOD2 also drops railings and small joinery.
5. **Unity** `Tools/Graphics/PilotHouses.cs`: `Import` makes the material, LOD group, collider and prefab; `Shots` photographs test positions.

Build: `blender -b -P Tools/Blender/build_kangra_houses.py -- A <out> [--renders 0]`

| Pilot | LOD0 | LOD1 | LOD2 | Texture density |
|---|---|---|---|---|
| A mud house | 3,664 | 996 | 386 | 84 px/m |
| B Gaddi house and court | 6,480 | 1,376 | 539 | 52 px/m |
| C concrete house | 3,038 | 2,204 | **875** (limit 800) | 61 px/m |

Walls and plinths continue 1.2 m below ground so a house can stand on a slope without a gap.
The existing map-footprint buildings (`KangraBuildingGenerator.cs`) are unchanged. Families beyond these three wait for approval.

**Before mass use:** one 2K texture pair per house is too much memory for 60-100 variants. Families must share trim sheets or a common atlas first.
