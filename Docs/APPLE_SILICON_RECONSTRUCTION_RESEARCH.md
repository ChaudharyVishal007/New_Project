# Vehicle reconstruction on Apple Silicon (M1, 16 GB): research

2026-12-22, for the brief's §5. Web searches of official documentation, model cards and community ports; nothing was
installed. "Verified" = stated in the project's own documentation; "community" = a third-party port or guide.

## Results

| Technology | Runs on this M1? | Input it needs | Licence | Fit for our vehicles |
|---|---|---|---|---|
| **Apple Object Capture** (RealityKit `PhotogrammetrySession`) | **Yes**: macOS 12+, Apple silicon (GPU with 4 GB+ and ray tracing; M1 qualifies) ([Apple](https://developer.apple.com/documentation/realitykit/realitykit-object-capture.md), [WWDC21](https://developer.apple.com/videos/play/wwdc2021/10076/)) | a series of well-lit photos of **one physical object** from many angles | Apple framework; the photos and model are ours if we take the photos | **Practical only with our own photo set** of a real, parked vehicle (for example 60-120 photos walking round an Alto). Internet photos of different cars do not work |
| **COLMAP** (+ OpenMVS) | **Yes, CPU**: Homebrew bottles for Apple Silicon ([brew](https://formulae.brew.sh/formula/colmap)); no Metal GPU path; OpenMVS builds from source with CUDA off | same: many overlapping photos of one object | BSD (COLMAP), AGPL (OpenMVS) | Same constraint; slower than Object Capture |
| **TripoSR** (single image to 3D) | community reports of MPS and a CoreML port (macOS 14+) ([CoreML port](https://huggingface.co/mickeyvanolst/triposr-coreml)); not confirmed in the official repo | one image | MIT | Produces a rough, smooth blob from one photo; not accurate enough to be a reference for a specific car |
| **Stable Fast 3D (SF3D)** | **experimental** MPS support with Metal texture baker, per its official README ([README](https://raw.githubusercontent.com/Stability-AI/stable-fast-3d/main/README.md)) | one image | Stability AI Community License: commercial use only under USD 1M revenue, registration and attribution; **gated download needing acceptance** ([Stability](https://stability.ai/news/introducing-stable-fast-3d)) | Same accuracy limit as TripoSR; licence acceptance is the user's decision |
| **Hunyuan3D 2.x** | 2mini: CUDA only in the official card; 2.1: **community** MPS ports ([port](https://raw.githubusercontent.com/VladimirTalyzin/hunyuan3d-2.1-mac/main/README.md)) | one or a few images | Tencent Hunyuan community licence, **not valid in the EU, UK or South Korea** ([licence](https://huggingface.co/tencent/Hunyuan3D-2/blob/main/LICENSE)) | Better shapes than TripoSR but still generated, not measured; licence limits |
| TRELLIS, TRELLIS.2, photo-to-mesh | **No** (NVIDIA CUDA) | — | — | see `Docs/AUTOMOTIVE_TOOLING_RESEARCH.md` |
| **Shape from silhouette / visual hull** | **Yes** (our code; the claude_blender bridge's `silhouette_mesh`) | calibrated outlines from known views | ours / MIT | **In use**: measured side outline from a rectified photo, scored by silhouette overlap |

## Conclusions

1. **No reconstruction technology turns the internet photos we have into accurate geometry.** They show different cars,
   in different light, from uncalibrated cameras. Single-image generators give plausible but inexact meshes; they could at
   most be a rough proportion check, and SF3D and Hunyuan carry licence conditions the user would have to accept.
2. **What works now on this Mac:** measured, reference-based surface modelling, which is the pipeline in use. Rectify
   photos with a perspective fit on known points (wheel centres, ground contacts), trace the outlines on metre grids,
   build the body from those curves, and score the result by silhouette overlap with the claude_blender bridge's
   `compare_to_reference`. For the Alto side view this moved the overlap from 0.892 to 0.976.
3. **The biggest possible step up: our own photo scans.** Apple Object Capture runs on this M1. If the user can photograph
   a real, parked vehicle (60-120 overlapping photos, overcast light, walking round it at two heights), the result is a
   true 3D scan to model against: exact surfaces, lamp shapes and proportions. The scan would be our own capture; the car's
   design still belongs to its maker (no logos, badges or names in the game). This needs the user to take the photos.
