# Cockpit functionality matrix (brief 4)

Status from code inspection, 2026-12-21; rows updated as steps land (step 1 cluster, step 2 air brakes, step 3 gears, step 4 lights and wipers, step 5 horns, step 6 mirrors, step 7 clean view and dash map). FUNCTIONAL = drives or shows real simulation state; PARTIAL = works with limits noted; VISUAL = geometry only; MISSING = no geometry and no system. "Touch" = reachable on Android today.

## Instruments (phase 4)

| Item | Status | Source of truth | Touch | Note |
|---|---|---|---|---|
| Speedometer | FUNCTIONAL | `BusController.SpeedKmh` | n/a | 3D needle, 0–120 |
| Tachometer | FUNCTIONAL | `BusController.Rpm`, 0 when engine off | n/a | 0–3000, red > 2250 |
| Gear position | FUNCTIONAL | `Gear` / `Reverse`, N while shifting | n/a | centre display |
| Fuel level | FUNCTIONAL | `VehicleSystemsModel.FuelLitres` | n/a | cluster bar + HUD (step 1) |
| Coolant temperature | FUNCTIONAL | `CoolantC` | n/a | cluster bar + HUD |
| Primary air pressure | FUNCTIONAL | `PrimaryBar` (rear axle circuit) | n/a | cluster AIR 1 (step 2) |
| Secondary air pressure | FUNCTIONAL | `SecondaryBar` (front axle circuit) | n/a | cluster AIR 2 |
| Battery / charging lamp | PARTIAL | engine not running (no electrical model) | n/a | cluster BATT lamp |
| Engine warning | MISSING | — | — | no fault model |
| Oil-pressure warning | PARTIAL | engine not running (no oil model) | n/a | cluster OIL lamp |
| Parking-brake lamp | FUNCTIONAL | `BusInput.Handbrake` | yes | |
| ABS warning | MISSING | — | — | ABS not modelled separately |
| Indicators L/R | FUNCTIONAL | `BusLights` blink event | yes | synced with audio tick |
| High-beam lamp | FUNCTIONAL | `BusLights.HighBeam` | yes | cluster HIGH (blue), step 4 |
| Fog-light lamp | FUNCTIONAL | `BusLights.FogLights` | yes | cluster FOG; also SIDE lamp for parking/side lamps |
| Door-open warning | FUNCTIONAL | `BusDoor` | yes | |
| Low-fuel warning | FUNCTIONAL | `LowFuel` | n/a | cluster lamp + HUD + toast |
| Over-temperature warning | FUNCTIONAL | `Overheat` | n/a | cluster TEMP + STOP lamps |
| Low-air warning | FUNCTIONAL | `LowAir` (lower circuit) | n/a | cluster LOW AIR + STOP; spring brakes act (step 2) |
| Retarder lamp | FUNCTIONAL | `RetarderOn` | n/a | automatic retarder |
| Startup / shutdown sequence | FUNCTIONAL | `EngineState` | — | lamp check + needle sweep while cranking; OIL/BATT lamps with the engine stopped |
| Dial backlight | FUNCTIONAL | headlights on | — | |

## Controls (phases 5–10)

| Control | Status | Touch | Note |
|---|---|---|---|
| Steering wheel rotation | FUNCTIONAL | yes | follows real road-wheel angle × 18 |
| Steering-wheel horn | FUNCTIONAL | yes | H / HORN; Electric or Dual tone (Settings → Controls); one looping source, no overlap; 3D (350 m); animals react (40 m). Sounds: GENERATED PLACEHOLDERS |
| Separate air horn / profiles | FUNCTIONAL | yes | T / AIR (hold); own roof source (600 m), animals react at 80 m; needs ≥ 2.5 bar air. Sound: GENERATED PLACEHOLDER (Tools/Audio/synth_horns.py) until a licensed recording |
| Accelerator pedal | FUNCTIONAL | yes | moves with input; RPM and audio respond |
| Brake pedal | FUNCTIONAL | yes | moves; brake lamps; air use per application |
| Air-brake consequence (low air) | FUNCTIONAL | — | per-axle service brakes fade; spring brakes apply < 4.5 bar, full < 2.5, latched until > 5.0 (AirBrakeTests) |
| Parking brake | FUNCTIONAL | yes | held input (Space / P BRAKE) |
| Gear selector D/N/R | FUNCTIONAL | yes | step 3: real D/N/R with interlocks (R and D↔R at standstill, D/R need the engine, starter only in N); keys F/B; touch D/N/R column; gear assist (default) keeps auto-D and hold-brake-for-R. The 3D console buttons do not light (baked mesh) |
| Engine start/stop | FUNCTIONAL | yes | states Off/Starting/Running/Stopping |
| Headlights | FUNCTIONAL | yes | L / LIGHTS: Off → Parking (side + tail) → Low beam; real Lights on the road |
| High beam / fog / parking lights | FUNCTIONAL | yes | K / HIGH: range ×1.7, aim +2.5°; U / FOG: shorter, wider, lower beams + brighter rear lamps (APPROXIMATION: no separate fog lamp lights, for mobile cost) |
| Indicators, hazard | FUNCTIONAL | yes | |
| Brake / reverse lamps | FUNCTIONAL | — | |
| Wipers | FUNCTIONAL | yes | V / WIPER: Off → Intermittent (4 s pause) → Low (1.25 s) → High (0.8 s) → Auto (Low in rain; no rain-intensity data) |
| Doors | FUNCTIONAL | yes | animation, interlock, passengers |
| Interior lights | FUNCTIONAL | — | emissive, at night with headlights; bright with doors open |
| HVAC | VISUAL | — | vents only; no climate model |
| Mirrors (side, interior) | PARTIAL | — | step 6: both side mirrors show a live, flipped view in the cabin camera (192×384, alternating every 4th frame, 60 m, interior skipped); Graphics setting to turn off. Cost (Editor, cabin view): Low +1.7 % batches, +3.9 % triangles, −0.02 ms; High +2.2 %, +2.3 %, +0.13 ms. Not head-tracked (APPROXIMATION). No interior mirror |
| Cabin camera | FUNCTIONAL | yes | eye 2.12 m, see B2 |
| Rocker switches (dash) | VISUAL | — | labels only |
| Dashboard map screen | FUNCTIONAL | — | step 7b (user's reference): M8 map on a 0.20 × 0.13 m dash screen in the cabin view; the HUD minimap steps aside (one map at a time) |
| Clean view (HUD panels) | FUNCTIONAL | yes | step 7a (user's reference): HUD button hides the information panels; pause and touch controls stay |

## Audio (phase 11)

All bus sounds are generated placeholders today (Docs/AUDIO.md). CC0 replacements are in progress on branch `audio-cc0`, waiting for the user's listening check.
