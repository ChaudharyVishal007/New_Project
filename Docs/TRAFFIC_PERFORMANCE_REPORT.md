# Traffic Performance Report (Living Traffic, step 1)

Measured 2026-12-19 in the **Unity Editor on a Mac (Metal)** with `Tools/Audit/GraphicsBaseline.cs`: the bus parked
at 8 points of the real route, the same chase camera pose, each MobileQuality profile, Unity's own counters averaged
over 90 frames. Traffic **Off** and **Normal** (24 vehicles) in the same session; positions of the vehicles are random,
so the worst point moves by about ±0.5 % between runs. **These are not Android measurements**: device numbers are
UNMEASURED until a phone is tested.

Budget rule (`Docs/GRAPHICS_PERFORMANCE_BUDGETS.md`): a new feature may add at most +5 % batches and +5 % triangles at
any route point and profile.

## Result: within budget on every profile

| Profile | Worst batches | Worst triangles | Mean main-thread change (Editor, noisy) |
|---|---|---|---|
| Low (default density Light) | +2.9 % (150 m) | +0.5 % | +0.85 ms |
| Medium | +4.2 % (150 m) | +0.5 % | +0.38 ms |
| High | +4.3 % (150 m) | +0.8 % | +0.45 ms |
| Ultra | +2.6 % (150 m) | +0.4 % | +1.74 ms |

## How it got there (measured, not assumed)

| Run | Change | Worst batches |
|---|---|---|
| 1 | 30 vehicles, lamps in LOD0 and LOD1 | Low +7.3 %, Ultra +7.0 %, High +5.6 % — **over budget** |
| 2 | lamps only in LOD0 (4 submeshes = 4 batches), LOD0 range shortened | High +5.1 % (Light on Low +3.1 %) |
| 3 | two-wheeler riders merged into the body mesh | High +5.6 % (run-to-run spread) |
| 4 | Normal mix 30 → 24 vehicles (12 types) | **all ≤ +4.3 %** |

Evidence: `production/qa/evidence/traffic-living-1_2026-12-19/perf{,2,3,4}_{Off,Normal,Light}/baseline_editor.csv` and
the route captures beside them.

## Per vehicle

LOD0 3.0–7.9k triangles (wheels and lamps included), LOD1 1.8–4.9k, LOD2 0.3–0.9k (one merged mesh, one batch). One
shadow caster per vehicle (LOD0 body). Shared paint materials (no per-instance materials; SRP batcher), one 512 px
colour atlas per baked-colour vehicle (8 textures). Wheel spin and steering: transform updates only; lights change
materials only when their state changes (cached shared material arrays). Overtaking checks run once a second per
blocked vehicle.

## Memory and build size

Living traffic assets in the project: 4.5 MB of FBX + 8 colour atlases (512 px, compressed by Unity at build).
Build-size impact on the APK: not measured yet (needs an Android build).

## Full table (run 4)

| Point (m) | Profile | Batches off → on | Δ | Triangles off → on (M) | Δ | Main thread ms off → on |
|---|---|---|---|---|---|---|
| 150 | Low | 484 → 498 | +2.9 % | 1.21 → 1.21 | +0.3 % | 2.83 → 3.21 |
| 2000 | Low | 453 → 453 | +0.0 % | 1.04 → 1.04 | +0.0 % | 2.65 → 4.92 |
| 5000 | Low | 450 → 446 | -0.9 % | 1.45 → 1.45 | +0.0 % | 2.72 → 4.90 |
| 8000 | Low | 505 → 509 | +0.8 % | 1.43 → 1.43 | +0.0 % | 2.95 → 4.11 |
| 11000 | Low | 439 → 439 | +0.0 % | 1.25 → 1.25 | +0.0 % | 2.74 → 3.03 |
| 12400 | Low | 511 → 518 | +1.4 % | 1.02 → 1.03 | +0.5 % | 2.64 → 3.27 |
| 15000 | Low | 379 → 383 | +1.1 % | 0.74 → 0.74 | +0.0 % | 2.57 → 2.75 |
| 17900 | Low | 400 → 399 | -0.2 % | 0.80 → 0.80 | +0.0 % | 2.90 → 2.63 |
| 150 | Medium | 685 → 714 | +4.2 % | 1.57 → 1.57 | +0.4 % | 3.53 → 4.16 |
| 2000 | Medium | 658 → 659 | +0.2 % | 1.35 → 1.35 | +0.0 % | 3.33 → 3.66 |
| 5000 | Medium | 658 → 656 | -0.3 % | 1.97 → 1.97 | +0.0 % | 3.86 → 4.13 |
| 8000 | Medium | 653 → 671 | +2.8 % | 2.23 → 2.23 | +0.0 % | 3.66 → 4.85 |
| 11000 | Medium | 560 → 568 | +1.4 % | 1.95 → 1.95 | +0.0 % | 3.46 → 3.86 |
| 12400 | Medium | 706 → 716 | +1.4 % | 1.25 → 1.26 | +0.5 % | 3.23 → 3.53 |
| 15000 | Medium | 558 → 562 | +0.7 % | 0.95 → 0.95 | +0.0 % | 3.22 → 3.37 |
| 17900 | Medium | 492 → 493 | +0.2 % | 0.95 → 0.95 | +0.0 % | 3.32 → 3.10 |
| 150 | High | 875 → 913 | +4.3 % | 2.12 → 2.13 | +0.5 % | 4.41 → 6.20 |
| 2000 | High | 851 → 852 | +0.1 % | 1.72 → 1.72 | +0.0 % | 4.36 → 4.77 |
| 5000 | High | 807 → 807 | +0.0 % | 2.30 → 2.30 | +0.0 % | 4.29 → 4.73 |
| 8000 | High | 835 → 847 | +1.4 % | 2.96 → 2.96 | +0.0 % | 4.64 → 5.12 |
| 11000 | High | 640 → 649 | +1.4 % | 1.98 → 1.98 | +0.0 % | 3.64 → 4.37 |
| 12400 | High | 822 → 841 | +2.3 % | 1.45 → 1.46 | +0.8 % | 3.71 → 4.03 |
| 15000 | High | 692 → 696 | +0.6 % | 1.18 → 1.18 | +0.0 % | 4.22 → 3.99 |
| 17900 | High | 593 → 590 | -0.5 % | 1.21 → 1.21 | +0.0 % | 3.76 → 3.42 |
| 150 | Ultra | 2962 → 3039 | +2.6 % | 10.72 → 10.75 | +0.2 % | 12.42 → 16.78 |
| 2000 | Ultra | 2747 → 2753 | +0.2 % | 9.12 → 9.12 | +0.0 % | 10.36 → 12.64 |
| 5000 | Ultra | 2358 → 2369 | +0.5 % | 8.00 → 8.00 | +0.1 % | 7.97 → 11.57 |
| 8000 | Ultra | 2263 → 2282 | +0.8 % | 8.21 → 8.21 | +0.0 % | 8.14 → 11.41 |
| 11000 | Ultra | 1456 → 1455 | -0.1 % | 4.14 → 4.14 | +0.0 % | 5.92 → 5.64 |
| 12400 | Ultra | 2058 → 2100 | +2.0 % | 5.10 → 5.13 | +0.4 % | 5.74 → 6.94 |
| 15000 | Ultra | 1631 → 1633 | +0.1 % | 3.09 → 3.09 | +0.0 % | 6.50 → 5.69 |
| 17900 | Ultra | 1368 → 1370 | +0.1 % | 3.39 → 3.39 | +0.0 % | 5.52 → 5.81 |
