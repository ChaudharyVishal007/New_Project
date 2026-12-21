# Cockpit implementation audit (brief 4, phase 1)

2026-12-21, branch `cockpit-audit`. Read-only inspection of the code and docs; nothing was changed. Control-by-control status is in `Docs/COCKPIT_FUNCTIONALITY_MATRIX.md`, sources in `Docs/COCKPIT_REFERENCE_RESEARCH.md`.

## 1. What exists (keep)

| Area | Implementation | Notes |
|---|---|---|
| Cockpit geometry | `Tools/Blender/hrtc_interior.py` (run by `build_hrtc_volvo.py`), B2 (`Docs/B2_BUS_INTERIOR.md`) | Original geometry. Wraparound dash, driver pod, cluster with two dials + centre gear display + 7-lamp strip, 3-spoke 0.49 m wheel with column, stalks, left console with D/N/R buttons and a parking-brake valve, rocker-switch rows, vents, visor, suspension seat, moving pedals. Baked atlases `HRTC_Cockpit` / `HRTC_Tell` (emissive). Brand-neutral, simplified (B2 §6). |
| Cluster driver | `Scripts/Bus/CockpitInstruments.cs` | Speed and RPM needles, gear text, steering wheel from the real road-wheel angle × 18, pedals from input, 7 tell-tales, dial backlight and cabin lights. Its own comment says fuel, temperature and air are not shown: that was true at B2; **they are simulated now** (P3-04) but still not on the 3D cluster. |
| Vehicle systems | `VehicleSystemsModel.cs` + `BusSystems.cs` (P3-04) | One air reservoir (compressor 7.2–8.1 bar with governor, use per brake/door/park release, leak, warning < 5.5 bar), fuel (consumption from rpm and load, empty tank stops the engine), coolant temperature (warning). **Brakes are not weakened at low air** (B3 physics untouched by design). Values shown on the 2D HUD (`SystemsGauges`), not on the 3D cluster. |
| Powertrain | `BusController.cs` (B3, P5-04) | Engine states Off/Starting/Running/Stopping, 6-speed automatic with torque converter lock-up, retarder (automatic), engine braking, reverse by holding brake at standstill (arcade), throttle blocked while doors are open, `brakeFactor`/`engineFactor` hooks. |
| Lights | `BusLights.cs` | Headlights on/off (real Lights), brake and reverse lamps, indicators and hazard with a blink event (audio and lamps synced). No high beam, fog or parking-light state. |
| Wipers | `BusWipers.cs` (P1-05) | Two animated wipers, modes Auto (while raining) / On / Off, rain film on the windscreen cleared per blade pass. No intermittent / low / high speeds. |
| Doors | `BusDoor.cs` | Animated leaves, open/close event, throttle interlock, passenger boarding integration (`PassengerManager`). |
| Horn | `BusAudioManager.cs` | One horn clip (generated placeholder), held while the key is down, scares animals (`OnHorn` event, `AnimalAI`), traffic has its own horns (`TrafficVehicle`). |
| Camera | `BusCamera.cs` | Chase, Cabin (driver's seat on the right), Orbit, Door. Cabin head motion is visual only. No mirror views. |
| Input | `BusInput.cs`, `KeyBindings.cs` (20 rebindable keys), touch (`HudTouchLayout`, UI stage 7) | Keyboard and touch both reach the same events. |
| Tests | `PowertrainTests`, `SystemsTests`, `BusVisualTests`, `WeatherCabinTests` (use `CockpitInstruments`), `HudTests` | No suite dedicated to the cockpit cluster. |

## 2. Gaps against the brief

1. **3D cluster lacks fuel, coolant and air gauges and their warnings**, although the values exist (P3-04). Highest value for least work.
2. **Air brakes have no consequence.** Low air only warns. The brief asks for meaningful behaviour; real coaches apply the spring (parking) brakes as pressure falls. Needs a decision: it changes driving behaviour (B3 hooks exist: `brakeFactor`, handbrake torque).
3. **One air reservoir**, not primary/secondary circuits.
4. **One horn.** The brief asks for several profiles with different sounds and controls. Needs licensed sounds (CC0 only, decision 2026-12-21); the audio brief is sourcing them.
5. **No high beam, fog lights or parking lights**; no wiper speeds; no cluster lamps for them.
6. **Gearbox controls**: the console D/N/R buttons are visual only; reverse is "hold brake at standstill". Real 9600: I-Shift 12F/4R AMT (research). The brief says keep the automatic; D/N/R selection would be a control change.
7. **No startup lamp check / sweep**, no shutdown behaviour on the cluster beyond needles at 0.
8. **No mirror views** (performance), no interior mirror.
9. **No cockpit-specific test suite.**
10. **Geometry realism**: simplified, brand-neutral dash (B2 §6). No CC0 coach cockpit model was found (Blendswap 24696 is a CC-BY transit bus: not allowed, reference only).

## 3. Constraints that apply

- Preserve B3 physics, 12 m two-axle body, wheel colliders, M8 navigation, traffic, offline Android.
- Licences: CC0 / procedural / project-owned only. GPL projects (digital_dashboard, icsim) are study-only.
- Mobile: every new control needs a touch path; the touch HUD (stage 7) has no free slots on the right without a redesign.
- Measure, don't claim: all air, fuel and temperature numbers are APPROXIMATIONS (no manufacturer data).
