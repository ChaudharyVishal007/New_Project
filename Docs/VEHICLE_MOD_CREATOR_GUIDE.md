# Making a vehicle mod

This guide turns your own 3D bus into a `.vehiclemod` that Bharat Bus Simulator can drive, completely offline. The full specification is `VEHICLE_MOD_FORMAT.md`. A complete, working example (original, CC0) is in `Examples/VehicleMods/`:

- `example_midi_coach.vehiclemod`: the package.
- `example_midi_coach/`: its files.
- `Tools/Blender/build_example_vehiclemod.py`: the script that builds it.

## 0. Rights first

Only package models and textures **you made or have written permission to redistribute**. Put the licence in `manifest.json` (`licence`) and add a `LICENSE.txt`.

Converting another game's mods (for example BUSSID `.bussidmod` files) is not supported; see `VEHICLE_MOD_SECURITY.md` for why.

## 1. Model in Blender

| Rule | Why |
|---|---|
| Metres, real size. Origin **on the ground, centred** in width and length | The game places the model by its origin and checks its size against `vehicle.json` |
| Front of the bus at **−Y**, roof at +Z | Exports with no rotation needed |
| Openings for the wheels (wheel arches) | The game supplies the wheels, unless you choose your own (§4) |
| Lamps as separate objects or groups with clear names: `Lamp_Head`, `Lamp_Brake`, `Lamp_Reverse`, `Lamp_IndicatorL`, `Lamp_IndicatorR` | `vehicle.json` lists these node names. The game makes them glow |
| Each door leaf as a separate object, e.g. `DoorLeaf` | It slides by `openOffset` when the player opens the door |
| ≤ 300,000 triangles, ≤ 32 materials, textures ≤ 4096 px (2048 recommended for phones) | Import limits; phones need far less. Aim for 30–60k triangles |
| Principled BSDF materials: base colour (+ texture), metallic, roughness, normal map, emission, alpha | That is what glTF carries. Procedural or node-heavy shaders don't export, so bake them to textures |
| Optional LODs: empties `LOD0`, `LOD1`, `LOD2` with the detailed, medium and simple meshes under them | Becomes a LOD group in game |

**Vehicle left and right.** With the front at −Y, the **vehicle's left side is Blender +X**. India drives on the left, so the passenger door is on the vehicle's left (+X) and the driver sits on the vehicle's right (−X in Blender, +X in `vehicle.json`).

## 2. Export

**File → Export → glTF 2.0**:
- Format **glTF Binary (.glb)**.
- Include: selected or visible objects; no cameras or lights.
- Transform: **+Y Up** (default).
- Mesh: Apply Modifiers ✔, UVs ✔, Normals ✔.
- Material: Export; Images: Automatic (PNG or JPEG).
- Animation: off. Compression (Draco): **off**; not supported.

Name the file `model.glb`.

## 3. `vehicle.json`: measure, don't guess

All positions are in the **game's vehicle frame**: +X right, +Y up, +Z forward, origin on the ground at the centre.

To convert from Blender (front at −Y), use `game = (−blender.x, blender.z, −blender.y)`.

| Field | How to get it |
|---|---|
| `dimensions` | The bounding box of the whole model: length along the bus, overall width, height. Must match the model within ±10 % |
| `axles[].z` | Blender −Y of each wheel centre. Front axle positive |
| `axles[].track` | Distance between the left and right wheel centres |
| `axles[].wheelRadius` | Tyre radius (0.50–0.55 m for a coach) |
| `mass` | Kerb mass plus a typical load: 11,000–16,000 kg for a 12 m coach |
| `centreOfMass` | Roughly 0.9–1.1 m high, slightly behind the middle for a rear engine |
| `suspension` | Start from the example: ride frequency 1.35 Hz front and 1.45 Hz rear, damping 0.35 (the built-in coach's B3 values) |
| `bodyCollider` | A box a little smaller than the body. Its bottom must be at least 0.15 m above the ground |
| `driverEye` | The driver's eye point: about 1.9–2.1 m high, on the right-hand side, behind the windscreen |
| `lights.headlightBeams` | Where the two headlight spot lights sit (just ahead of the headlamps) |
| `doors[].openOffset` | How far the leaf slides when open: outward (−X for a left door) and rearward (−Z) |

## 4. Wheels

- `"useBuiltInWheels": true` (recommended): the game's own wheels and tyres, scaled to your `wheelRadius`.
- `false`: name your wheel objects in `wheels.nodes` (`FL`, `FR`, `RL`, `RR`, plus `TL`, `TR` for a tag axle). Each wheel's origin must be at its hub centre. The game spins and steers them.

## 5. Package

```
manifest.json   vehicle.json   model.glb   preview.png (16:9, ≤ 1024 px)   LICENSE.txt
```

Zip these five files **at the top level** (no folder inside the zip) and rename the `.zip` to `.vehiclemod`. The example script shows the same step in Python.

## 6. Install on a phone (offline)

- **In the game:** GARAGE → **Import file…** → choose the `.vehiclemod`. The system file picker gives the game one-time access to that file only, and the game copies it in.
- **Or by USB:** copy it to `Android/data/<game package>/files/Mods/`, then GARAGE → **Rescan folder**.

Successful imports appear in the list; failed files are moved to `Mods/Incoming/failed/` and the garage shows the first error.

## 7. Common import errors

| Message | Fix |
|---|---|
| "The model measures … but vehicle.json says …" | Wrong scale (centimetres?), or the model is rotated. Re-check §1 and `dimensions` |
| "The model's lowest point is …" | Move the origin to ground level |
| "Axle n … sticks out of the body" / "too close or out of order" | List axles front to rear; check the z values and signs |
| "references an external image" | Re-export as **glTF Binary** so textures are embedded |
| "requires the glTF extension …" | Turn off Draco/meshopt compression and KTX textures |
| "Light node 'X' is not in the model" (warning) | The object name differs from `vehicle.json`; that lamp stays dark |
