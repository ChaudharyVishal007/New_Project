# Vehicle mod security and stability

Every `.vehiclemod` is **untrusted input**. A bad package must never crash the game, corrupt save data or affect the built-in bus.

## Threat model and defences

| Threat | Defence |
|---|---|
| Code execution | Packages contain **data only**. No scripts, DLLs, native libraries, asset bundles or serialised .NET objects are accepted. glTF is parsed by the game's own small GLB reader (`GlbLoader`), which only reads numbers, names and images and never calls a networking API. Only the `.json .glb .png .jpg .jpeg .txt` extensions are allowed. Unknown extensions reject the package |
| Path traversal / zip slip | Entry names with `..`, absolute paths, `\`, `:` or names above 128 characters are rejected. Every target is resolved and **checked to stay inside** `Mods/<vehicleId>/` before writing |
| Zip bombs | Package ≤ 100 MB; total uncompressed ≤ 250 MB; ≤ 16 entries; per entry: compression ratio ≤ 100 and declared size checked against the bytes actually inflated (streaming stops at the limit) |
| Huge models | Pre-scan of the GLB JSON chunk **before** loading: vertices ≤ 400,000, triangles ≤ 300,000, meshes ≤ 256, materials ≤ 32, nodes ≤ 2,000. While loading, every accessor, buffer view, index and node reference is bounds-checked; NaN / huge vertex values, node cycles and hierarchies deeper than 64 are rejected |
| Huge textures | Image headers (PNG IHDR / JPEG SOF) are read from the GLB without decoding. Each image ≤ 4096 × 4096; total ≤ 64 megapixels; ≤ 32 images. Preview ≤ 1024 × 1024 and ≤ 2 MB |
| Malformed JSON | JSON ≤ 256 KB; parse errors become an import error; every numeric field is range-checked (see the format document). No defaults are silently assumed for physics or wheel positions |
| Bad physics | Axle count, positions, radii, track, mass, centre of mass, suspension, collider and eye are validated against each other. A mod can't place wheels outside its body or the centre of mass outside the collider |
| Unsupported materials | glTF PBR materials only, created from two shipped URP Lit template materials (so their shader variants are in the APK). Required extensions are rejected; unsupported features are warnings |
| Duplicate ids | A package whose `vehicleId` already exists is rejected, unless it is the **same id from a newer import replacing the old one** (explicit "Replace"). The built-in id is reserved |
| Corrupt archive | ZIP read errors are caught; the import fails with a message; temporary files are deleted |
| Save corruption | `Mods/registry.json` is written atomically (temp file + replace); an unreadable registry is treated as empty, and entries whose folder vanished are dropped. Installs unpack into `<id>.importing` first and only then replace the old folder. An unknown or broken `selectedVehicleId` falls back to the built-in bus at startup |
| Built-in safety | Removal only touches `Mods/<vehicleId>/`. Built-in assets are never in that folder. If an imported vehicle fails to apply at runtime, the built-in profile is re-applied |
| Permissions | No INTERNET permission. No storage permission: the managed folder is app-specific and the file picker grants one-file access |
| Network-free loader | glTFast was evaluated (6.21.0 supports Unity 6000.0) but depends on `com.unity.modules.unitywebrequest`. With *Internet Access: Auto*, Unity adds the INTERNET permission when networking APIs are referenced, so the game uses its own loader instead |

## Why BUSSID `.bussidmod` packages are not imported

The user's `JB3_Antik_14.5.bussidmod` was inspected read-only (see `Docs/B5_JB3_BODY_PROPOSAL.md`).

1. **Permission.** The package has no licence or permission text. "MOD FREE USER" means free for BUSSID players, not reuse elsewhere. A BUSSID importer would invite players to load third-party content (often recreations of real coach bodies) into another game without permission.
2. **Format.** `.bussidmod` is a private format of another commercial game: .NET `BinaryFormatter` object graphs (`ModFile.*`, `VehicleData`, `ModelFile.MF*`). Reading them safely is possible with a hand-written MS-NRBF reader that never instantiates types, as done for the reference renders. But the semantics are undocumented: BUSSID shaders, runtime-applied livery textures, part types, wheel and door placement done by BUSSID's code. A converter would be guesswork and would break with each BUSSID update.
3. **Security.** The obvious implementation, .NET `BinaryFormatter`, is unsafe by design and is never used here.

**Decision:** the game supports only the documented `.vehiclemod` format. Creators who own their models can export them to glTF (see the creator guide).

**How the boundary is enforced (B5M5).** A file is treated as a BUSSID mod if:
- its name ends in `.bussidmod`, **or**
- it starts with the .NET BinaryFormatter (MS-NRBF) stream header `00 01 00 00 00 FF FF FF FF 01 00 00 00`. This is needed because files chosen in the Android picker arrive renamed.

Such files are refused before any parsing, with the message:

> BUSSID mods are not directly supported. Import a compatible Bharat Bus Simulator vehicle mod instead.

The drop-folder rescan also reports `.bussidmod` files instead of ignoring them, and moves them to `Mods/Incoming/failed/`. Nothing from such a file is extracted, converted or stored. Tests: `ModLoaderTests` 16–16d.
