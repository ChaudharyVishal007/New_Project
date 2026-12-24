# Road realism, part 1: surface, edges, dust (2026-12-24, Unity Editor on the Mac; not measured on a phone)

- `before_after.jpg`, `road_*m_before|after.png`: same camera, same light (`Tools/Graphics/RoadLookCapture.cs`). `dust_spray_patch_in_play.jpg`: running game.
- Crack that repeated along every road: it was in the CC0 asphalt picture; now covered (`Tools/Art/make_clean_asphalt.py`).
- Worn layer (`Editor/RoadWear.cs`) on 39.2 km, all roads within 30 m of any route: broken edges, gravel, grass, 1,833 single marks. Edges follow the real road edges (DERIVED); where a patch or crack lies is an APPROXIMATION. No road, terrain or collision mesh changed.
- Atlas modelled and baked in Blender (`build_road_decals.py`), smoke puffs from a Blender volume (`build_smoke_puffs.py`); own work.
- `Bus/WheelEffects.cs`: dust only from a rear wheel on gravel or earth, spray only on a wet road, exhaust smoke under load (weaker on the Volvo). The exhaust position is an APPROXIMATION.
- Cost, layer on/off in the Editor: +4 to +5 batches, +2k to +5k triangles (limit 5 %); 6.5 MB of meshes for all routes, 4-9 pieces drawn at a time.
  Frame cost (`Tools/Graphics/RoadWearCost.cs`, median of 14 off-on-on-off swaps; control = same swaps with nothing changed), main-thread work:
  400 m +0.37 (control +0.40), 6 km +0.15 (+0.07), 13 km +0.78 (+0.55) and +0.48 (+0.47) ms: 0 to +0.23 ms above the control, limit 0.3. Render thread: up to +0.08 above it.
  An earlier run that only read Unity's "Main Thread" counter showed +1.20 / +0.65 ms at 13 km (control +0.08 / +0.04); spread is large, so 13 km should be watched.
  GPU time: NOT PROVEN, readings jump by 10 ms between swaps on this Mac. See-through layers cost fill rate on phones: check on the phone.
- Found on the way: the first builds left an empty second copy of the layer in the scene; the builder now removes every earlier layer and test 01b guards it.
- Tests: `Tools/Tests/RoadWearTests.cs`, 10 checks.
