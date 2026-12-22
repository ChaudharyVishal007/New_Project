# AI 3D Tools: Technical and Licence Investigation

2026-12-22. Machine: Apple M1, 8 GPU cores, 16 GB memory, 98 GB free disk, macOS 27.0.1, no NVIDIA GPU.
**Nothing here was downloaded, installed or run, and no licence was accepted.** Sources: the projects' own code, README files, Hugging Face
file lists and licence texts, read today. This is a reading of the licences, not legal advice.

## 1. The two requested models

| Question | MapAnything (Apache version) | Hunyuan3D-2mini |
|---|---|---|
| Weights | https://huggingface.co/facebook/map-anything-apache | https://huggingface.co/tencent/Hunyuan3D-2mini |
| Code | https://github.com/facebookresearch/map-anything | https://github.com/Tencent-Hunyuan/Hunyuan3D-2 |
| Version | weights updated 2026-02-04 | subfolder `hunyuan3d-dit-v2-mini-turbo` (2025-03-19) |
| What it does | several photos of one place -> camera positions, depth, point cloud, GLB | one photo -> one closed mesh, the hidden sides invented |
| Runs on Apple Silicon | **Yes in the code**: Mac GPU (MPS) support merged 2026-03-23 (pull request 131), tested by its author on an unnamed Mac | README lists macOS, but the code defaults to `cuda`; a `device` setting exists, so `mps` or `cpu` can be passed. **Not verified** |
| CPU | yes, falls back automatically | possible through the same setting; not verified |
| CUDA-only parts | COLMAP and Gaussian extras are optional | texture painting (custom rasteriser); the `diso` mesh extractor, optional because plain marching cubes is available |
| Memory, official | no minimum published | 6 GB of video memory for shape, 16 GB with texture |
| Memory on this Mac | weights alone 4.9 GB; half precision may reduce this. **At risk: Unity alone fills the memory today** | weights about 4.3 GB; shape only is plausible, texture is not |
| Download | 4.91 GB | 4.23 GB (3.82 turbo + 0.41 decoder), **not** the full 25 GB repository |
| Installed size with packages | about 7-8 GB (estimate) | about 7-8 GB (estimate) |
| Time per asset on an M1 | **unknown, none published** | **unknown**. Nearest report: 344 s for the larger 2.1 model on an M4 Pro with 24 GB |
| Works offline afterwards | yes, once weights and the image encoder's code are cached (it loads through torch.hub) | yes; its image encoder is inside the weights |
| Export | GLB, COLMAP | GLB, OBJ; its own Blender add-on sends to a local server |
| Blender and Unity | yes, after clean-up | yes, after clean-up |
| Python packages | PyTorch, uniception, OpenCV, trimesh, rerun | PyTorch, diffusers, transformers, trimesh, pymeshlab, rembg |

## 2. Licences

| Item | Commercial use of results | In our Android game |
|---|---|---|
| MapAnything code and `map-anything-apache` | allowed (Apache 2.0) | **Yes**, if the input photos allow it |
| `facebook/map-anything` (the default weights) | **non-commercial** (CC BY-NC 4.0) | **No, avoid** |
| Hunyuan3D-2 / 2mini | allowed with conditions | **Only if the game is never offered in the EU, UK or South Korea** |

Hunyuan conditions found in its licence:
- Section 5c forbids using, distributing or displaying the **outputs** outside its territory, which excludes the EU, UK and South Korea.
- Products over 1 million monthly users need a separate licence from Tencent.
- The licence takes effect **by using it**, not only by clicking. Hong Kong law applies.
- Tencent claims no ownership of outputs, and leaves all responsibility for them with the user.

The input photo's own licence still applies. A mesh made from a CC BY-SA photo may count as an adaptation that must be shared under the same
licence; use our own photos for anything that ships. Real vehicle designs and logos stay protected whichever tool makes the mesh.

## 3. What each could do for us (expected, not tested)

| Subject | MapAnything | Hunyuan3D-2mini | Our measured Blender modelling |
|---|---|---|---|
| Himachali and slate-roof houses | good reference shape **if** we have many photos of one house | plausible front, invented rear, soft edges | clean walls, real openings, reusable parts |
| Modern houses, dhabas, shops | same; thin railings and wires are weak | soft, merged details | strong: straight edges suit it |
| Temples | useful for carved towers with our own photos | rough shape only | slow for carving |
| Cars, buses, trucks | weak on shiny paint and glass | recognisable blob; no separate wheels, glass or lamps | best route; the Alto shows it |
| Cockpits and dashboards | weak, cramped and shiny | not suitable | best route |
| Retaining walls, rocks | **good fit** | usable for rocks | fair |

## 4. Lighter alternatives

| Tool | Download | Apple Silicon | Licence | Verdict |
|---|---|---|---|---|
| **Apple Object Capture** | none, built into macOS | native | results are ours | **Best for real objects**; needs our own photos (60 or more) |
| COLMAP | small (Homebrew) | processor only | BSD | camera positions; slow dense step |
| Depth Anything 3, Base or Small | 0.54 / 0.14 GB | not stated | Apache 2.0 | **lightest multi-photo test**; Large is non-commercial |
| TripoSR | 1.68 GB | processor path documented; 6 GB | MIT | **cleanest licence** for one-photo tests; rough shapes |
| TripoSG | 7.95 GB | needs an 8 GB NVIDIA card | MIT; also fetches a background remover with its own licence | no |
| Stable Fast 3D | 4.0 GB | experimental; advises **CPU below 32 GB** | registration, revenue limit | no |
| VGGT Commercial | 5.0 GB | not stated | approval needed | no advantage |
| Apple SHARP | 2.8 GB | yes | **research only** | no |

## 5. Recommendation

1. **Do not use Hunyuan3D for this game.** The regional ban on outputs would follow every asset into the store listing.
2. **MapAnything (Apache) is worth one test**, but only with a real set of photos of one house, and with Unity closed.
3. For one-photo generation, **TripoSR (MIT)** answers the same question with a smaller download and no regional limit.
4. Keep measured Blender modelling as the main method.

## 6. Proposed test, if approved

Separate environment in `~/ai3d-lab` with its own Python 3.12 (outside this project and outside Unity and Blender).
Same subject for every method: the Pilot A house.

| Method | Input | Stop if |
|---|---|---|
| A. Manual modelling from references | photos, dimensions | - |
| B. Procedural Blender | the same specification | - |
| C. MapAnything Apache | 8, then 20 photos of one house | memory over 12 GB or 20 minutes |
| D. TripoSR instead of Hunyuan | one photo | the same limits |

Scored on: outline overlap, roof and opening accuracy, rear side, triangles, mesh errors, time, peak memory, licence.
No model, weight or Python package enters `Assets/` or the APK.
