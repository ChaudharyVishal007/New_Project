# `.vehiclemod` package format: version 1

The complete working example is `Examples/VehicleMods/example_midi_coach.vehiclemod` (sources in `Examples/VehicleMods/example_midi_coach/`).

A `.vehiclemod` file is a **ZIP archive** (Deflate or Store) with this layout:

```
manifest.json          required  package identity
vehicle.json           required  dimensions, wheels, physics, anchors (path given in the manifest)
model.glb              required  glTF 2.0 binary with embedded textures (path given in the manifest)
preview.png            optional  garage thumbnail (PNG or JPEG, ≤ 1024 × 1024)
LICENSE.txt            optional  shown in the garage
```

**Archive rules:**
- No other files are allowed.
- Every entry name is checked:
  - no absolute paths, `..`, backslashes, drive letters, or names above 128 characters;
  - only the extensions `.json .glb .png .jpg .jpeg .txt`.
- Unsupported entries reject the package.

**Coordinate frame (all positions in `vehicle.json`):** metres in the **vehicle frame**.
- +X = vehicle's right, +Y = up, +Z = forward.
- Origin is on the ground, centred in width and length.
- `model.glb` is placed in this frame after the optional `modelTransform`. glTF's own +Z (forward) maps to the game's +Z. **A Blender model with its front at −Y, exported with the default "+Y Up" option, needs no rotation** (`"rotationEuler": [0, 0, 0]`); a model whose front is at +Y needs `[0, 180, 0]`. See the creator guide.

## manifest.json

```json
{
  "formatVersion": 1,
  "vehicleId": "custom_coach_001",
  "displayName": "Custom Luxury Coach",
  "author": "Mod Creator",
  "version": "1.0.0",
  "description": "12 m two-axle intercity coach",
  "licence": "CC BY 4.0",
  "model": "model.glb",
  "vehicleConfig": "vehicle.json",
  "preview": "preview.png"
}
```

| Field | Rule |
|---|---|
| `formatVersion` | integer, must be `1` (newer versions are rejected with "update the game") |
| `vehicleId` | `^[a-z0-9_]{3,48}$`; unique (the built-in id `hrtc_himsuta` is reserved) |
| `displayName` | 1–40 characters |
| `author`, `version`, `description`, `licence` | optional, ≤ 60 / 16 / 200 / 60 characters |
| `model`, `vehicleConfig`, `preview` | entry names inside the package; must exist (`preview` optional) |

## vehicle.json

```json
{
  "formatVersion": 1,
  "dimensions": { "length": 12.0, "width": 2.6, "height": 3.8 },
  "modelTransform": { "position": [0, 0, 0], "rotationEuler": [0, 0, 0], "scale": 1.0 },
  "mass": 13500,
  "centreOfMass": [0, 0.95, -0.5],
  "axles": [
    { "z": 3.3,  "track": 2.1, "wheelRadius": 0.52, "steering": true,  "drive": false, "dual": false, "maxSteerDeg": 40 },
    { "z": -2.7, "track": 2.1, "wheelRadius": 0.52, "steering": false, "drive": true,  "dual": true }
  ],
  "suspension": { "travel": 0.28, "rideFrequencyFront": 1.35, "rideFrequencyRear": 1.45, "dampingRatio": 0.35,
                  "antiRollFront": 9000, "antiRollRear": 14000 },
  "bodyCollider": { "center": [0, 2.0, 0], "size": [2.55, 3.3, 11.9] },
  "driverEye": [-0.72, 2.0, 4.2],
  "wheels": { "useBuiltInWheels": true, "nodes": {} },
  "lights": { "headlights": ["Lamp_Head"], "brake": ["Lamp_Brake"], "reverse": ["Lamp_Reverse"],
              "indicatorLeft": ["Lamp_IndicatorL"], "indicatorRight": ["Lamp_IndicatorR"],
              "headlightBeams": [[-0.95, 0.8, 6.0], [0.95, 0.8, 6.0]] },
  "doors": [ { "node": "DoorLeaf", "openOffset": [-0.07, 0, -0.86], "openSeconds": 1.4 } ]
}
```

| Field | Required | Validation |
|---|---|---|
| `dimensions` | yes | length 6–15, width 2.0–2.6, height (ground to roof top) 2.5–4.3 m; checked when the vehicle is spawned: model length, width and roof height after `modelTransform` must match within ±10 % (catches wrong scale or orientation), and the lowest point must be within ±0.3 m of the ground |
| `modelTransform` | no | position ±5 m, rotation in degrees, scale 0.01–100 |
| `mass` | yes | 3,000–30,000 kg |
| `centreOfMass` | yes | inside the body box; height 0.4–2.0 m |
| `axles` | yes | **2 or 3**, listed front to rear (3rd = tag axle: no drive, no steering). Exactly one steering axle (the first) and it may not be driven; at least one drive axle; axle 1→2 ≥ 2.5 m apart, 2→3 ≥ 1.2 m; wheels (z ± radius) inside the length. Track 1.6–2.4 m; track/2 + 0.15 m must fit inside the body half-width (+0.05 m). Wheel radius 0.35–0.65 m. `maxSteerDeg` 20–50. `dual` is informational in version 1 |
| `suspension` | yes | travel 0.10–0.50 m; ride frequency 0.8–2.5 Hz; damping 0.2–0.8; anti-roll 0–60,000 |
| `bodyCollider` | yes | inside `dimensions` + 0.2 m; bottom ≥ 0.15 m above ground (clears the wheels) |
| `driverEye` | yes | inside the body box; 1.2–3.2 m high |
| (model size) | — | when driven, the model's measured size must match `dimensions`: length and roof height within 10 %; width from 90 % of the body width to the body width + 1.0 m (exterior mirrors) |
| `seats` | no | passenger seats, 8–90 (added 2026-12-17, P5-02; still format version 1). Missing = the game's default capacity (42). Sets how many passengers can board |
| `wheels.useBuiltInWheels` | yes | `true` = the game's own wheel models scaled to `wheelRadius`. `false` = `nodes` must name four (or six) model nodes `FL, FR, RL, RR, (TL, TR)` |
| `lights.*` | no | node names in the model; each missing group disables that function and shows a notice. `headlightBeams` = up to 2 spot-light positions |
| `doors` | no | up to 2; node must exist; open offset ≤ 1.5 m |
| `powertrain` | no | engine, automatic gearbox, retarder, service brakes and governor (added 2026-12-17, P5-04; still format version 1). Missing, or any field left out = the format's fixed standard values (1,400 Nm, 6-speed automatic, final drive 5.29, retarder 2,400 Nm, 80 km/h), so retuning the game's own bus never changes a mod's engine or gearbox. See the table below |
| `engine`, `audio` | reserved | accepted and ignored: the drivetrain is set by `powertrain`; imported vehicles use the built-in sounds |

**Unknown fields** are ignored, with a warning in the import log.

### `powertrain` (P5-04)

```json
"powertrain": {
  "engine": { "torqueCurve": [[650, 350], [1200, 640], [1800, 640], [2600, 460], [2750, 0]],
              "idleRpm": 650, "maxRpm": 2600, "engineBrakeNm": 300 },
  "gearbox": { "type": "automatic", "ratios": [3.49, 1.86, 1.41, 1.00, 0.75], "reverseRatio": 3.8,
               "finalDrive": 6.2, "shiftTime": 0.4 },
  "retarderNm": 0, "brakeTorque": 13400, "maxSpeedKmh": 80
}
```

| Field | Validation |
|---|---|
| `engine.torqueCurve` | 3–16 `[rpm, Nm]` points, rpm strictly increasing, 300–4,000 rpm, 0–4,000 Nm; must cover `idleRpm` to `maxRpm`. Needs `idleRpm` and `maxRpm` |
| `engine.idleRpm` / `maxRpm` | 400–1,000 / 1,500–4,000 rpm; `maxRpm` ≥ `idleRpm` + 500 |
| `engine.engineBrakeNm` | 0–1,500 Nm (exhaust brake and engine drag) |
| `gearbox.type` | `"automatic"` only (torque converter, lock-up from 2nd, kick-down) |
| `gearbox.ratios` | 4–8 forward ratios, each 0.4–8, strictly decreasing |
| `gearbox.reverseRatio` / `finalDrive` / `shiftTime` | 2–8 / 2–10 / 0.2–1.5 s |
| `retarderNm` | 0–6,000 Nm driveline retarder (0 = none) |
| `brakeTorque` | 5,000–60,000 Nm service-brake torque (per wheel, before the 55 / 45 axle split). Rule of thumb `≈ mass × 6.5 × wheelRadius / 2` for about 6.5 m/s² at full pedal |
| `maxSpeedKmh` | 40–100 km/h governor |

A powertrain that cannot reach 60 km/h on the flat is accepted with a warning. The garage shows the result as
"640 Nm · 5-speed automatic · exhaust brake"; a vehicle without `powertrain` shows "(standard drivetrain)".

**Reserved vehicle ids:** `hrtc_himsuta`, `hill_midi` and `hill_ordinary` belong to the vehicles that ship with the game (the last two are built-in `.vehiclemod` packages, P5-02). A mod using one of them is refused; built-in vehicles cannot be removed.

## Differences from the layout proposed in the B5 brief

The brief suggested `textures/`, `materials.json` and `audio/` alongside the model. Version 1 deliberately does not use them:

| Proposed | Version 1 | Reason |
|---|---|---|
| `textures/` | Textures **embedded in `model.glb`** | A GLB already carries its PNG/JPEG textures and their material bindings. Loose texture files would need a second, error-prone binding scheme, and every extra file is extra attack surface (names, paths, sizes) |
| `materials.json` | glTF PBR materials in `model.glb` | glTF's metallic-roughness model maps directly onto URP Lit (base colour + texture, metallic, roughness, normal map, emission, alpha mode, double-sided). Anything Blender exports is understood without a custom file |
| `audio/` | Reserved (`engine`, `audio` keys accepted and ignored) | Imported vehicles use the built-in diesel coach sounds. Custom audio needs its own limits (length, sample rate, decode memory) and is left for format version 2 |

## Supported glTF subset

- glTF 2.0 **binary** (`.glb`) with one embedded buffer; no external or `data:` URIs.
- Triangle primitives; `POSITION`, `NORMAL`, `TEXCOORD_0`, `TANGENT`, `COLOR_0`; 8/16/32-bit indices.
- Node hierarchy with TRS or matrix transforms. Node names are how `vehicle.json` finds lamps, doors and wheels.
- Materials: base colour factor + texture, metallic and roughness **factors** (a metallic-roughness texture is ignored with a warning), normal map, emissive factor + texture, `OPAQUE` / `MASK` / `BLEND`, double-sided.
- Not supported: animations, skins, morph targets, cameras, lights, sparse accessors, Draco/meshopt/KTX2 or any extension listed in `extensionsRequired` (rejected).
- Optional LODs: child nodes named `LOD0`, `LOD1`, `LOD2` under the root become a LODGroup.
