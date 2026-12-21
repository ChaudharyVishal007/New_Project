# Cockpit functionality matrix (brief 4)

Status from code inspection, 2026-12-21 (before any cockpit change). FUNCTIONAL = drives or shows real simulation state; PARTIAL = works with limits noted; VISUAL = geometry only; MISSING = no geometry and no system. "Touch" = reachable on Android today.

## Instruments (phase 4)

| Item | Status | Source of truth | Touch | Note |
|---|---|---|---|---|
| Speedometer | FUNCTIONAL | `BusController.SpeedKmh` | n/a | 3D needle, 0–120 |
| Tachometer | FUNCTIONAL | `BusController.Rpm`, 0 when engine off | n/a | 0–3000, red > 2250 |
| Gear position | FUNCTIONAL | `Gear` / `Reverse`, N while shifting | n/a | centre display |
| Fuel level | PARTIAL | `VehicleSystemsModel.FuelLitres` | n/a | simulated; HUD only, not on 3D cluster |
| Coolant temperature | PARTIAL | `CoolantC` | n/a | HUD only |
| Primary air pressure | PARTIAL | `AirBar` (one reservoir) | n/a | HUD only; no second circuit |
| Secondary air pressure | MISSING | — | — | needs a second circuit in the model |
| Battery / charging lamp | PARTIAL | engine not running | n/a | shown as "engine" lamp |
| Engine warning | MISSING | — | — | no fault model |
| Oil-pressure warning | MISSING | — | — | could be derived: engine off/starting |
| Parking-brake lamp | FUNCTIONAL | `BusInput.Handbrake` | yes | |
| ABS warning | MISSING | — | — | ABS not modelled separately |
| Indicators L/R | FUNCTIONAL | `BusLights` blink event | yes | synced with audio tick |
| High-beam lamp | MISSING | — | — | no high beam |
| Fog-light lamp | MISSING | — | — | no fog lights |
| Door-open warning | FUNCTIONAL | `BusDoor` | yes | |
| Low-fuel warning | PARTIAL | `LowFuel` | n/a | HUD lamp + toast, not on 3D cluster |
| Over-temperature warning | PARTIAL | `Overheat` | n/a | HUD + toast |
| Low-air warning | PARTIAL | `LowAir` | n/a | HUD + toast; no consequence |
| Retarder lamp | FUNCTIONAL | `RetarderOn` | n/a | automatic retarder |
| Startup / shutdown sequence | MISSING | — | — | needles drop to 0 only |
| Dial backlight | FUNCTIONAL | headlights on | — | |

## Controls (phases 5–10)

| Control | Status | Touch | Note |
|---|---|---|---|
| Steering wheel rotation | FUNCTIONAL | yes | follows real road-wheel angle × 18 |
| Steering-wheel horn | PARTIAL | yes | one horn, generated sound |
| Separate air horn / profiles | MISSING | — | needs sounds (CC0) |
| Accelerator pedal | FUNCTIONAL | yes | moves with input; RPM and audio respond |
| Brake pedal | FUNCTIONAL | yes | moves; brake lamps; air use per application |
| Air-brake consequence (low air) | MISSING | — | warning only by design (B3) |
| Parking brake | FUNCTIONAL | yes | held input (Space / P BRAKE) |
| Gear selector D/N/R | VISUAL | no | reverse = hold brake at standstill |
| Engine start/stop | FUNCTIONAL | yes | states Off/Starting/Running/Stopping |
| Headlights | FUNCTIONAL | yes | on/off, real lights on the road |
| High beam / fog / parking lights | MISSING | — | |
| Indicators, hazard | FUNCTIONAL | yes | |
| Brake / reverse lamps | FUNCTIONAL | — | |
| Wipers | PARTIAL | settings only | Auto/On/Off; no intermittent/low/high; V key |
| Doors | FUNCTIONAL | yes | animation, interlock, passengers |
| Interior lights | FUNCTIONAL | — | emissive, at night with headlights; bright with doors open |
| HVAC | VISUAL | — | vents only; no climate model |
| Mirrors (side, interior) | VISUAL | — | geometry; no views |
| Cabin camera | FUNCTIONAL | yes | eye 2.12 m, see B2 |
| Rocker switches (dash) | VISUAL | — | labels only |

## Audio (phase 11)

All bus sounds are generated placeholders today (Docs/AUDIO.md). CC0 replacements are in progress on branch `audio-cc0`, waiting for the user's listening check.
