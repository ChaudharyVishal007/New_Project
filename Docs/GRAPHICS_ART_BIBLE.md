# Graphics Art Bible — Bharat Bus Simulator

**Owner:** `art-director`.
**Status:** v1 (2026-12-14), written at framework adoption. Run `/art-bible` to formalise it into
`design/art/art-bible.md` when the first asset stories start.

**How to read it:** it states **art direction**. Regional facts about Kangra (species, building types, materials) are
direction to **verify against study photos** in `Reference/`, which stay private and are never shipped. They are not
surveyed data. Placement of every road, building and landmark comes from map data (CLAUDE.md rule 3).

## 1. Visual identity

**Grounded mobile realism of the Kangra valley.** It should be the Dhauladhar foothills on an ordinary working day,
seen from an HRTC driver's seat: worn asphalt that climbs and switches back, terraced slopes, chir pine on dry ridges,
plastered RCC houses stepping down the hillside, and snow on the range behind Dharamshala.

Three pillars, in priority order:
1. **Readable roads.** The driver must read lane, edge, gradient and bend at speed, on a phone screen, in any weather.
2. **Sense of altitude and distance.** Haze layers, ridge silhouettes and the snow line make the mountains feel big.
3. **Lived-in detail where the camera is.** Detail goes near the road and in town; distance is handled by atmosphere
   and silhouette, not polygons.

**Not the goal:**
- stylised, cel-shaded or saturated "game" colours;
- fantasy landscapes;
- photogrammetry-heavy desktop assets that break phone budgets;
- any proprietary branding.

## 2. Colour and light

| Element | Direction |
|---|---|
| Overall | Natural, slightly desaturated. Mid-day sun is warm-neutral; shadows cool blue-grey, never black-brown. ACES tonemapping kept; grade with a mild LUT per time of day |
| Asphalt | Mid-grey when dry, lighter in the wheel tracks, darker oil band at the lane centre, patches of fresh black repair. Wet: darker, with a specular sheen, not mirror-like |
| Earth | Kangra soil reads ochre to red-brown, with grey gravel on shoulders. Today's large, flat, dark-brown bands are to be replaced |
| Vegetation | Olive and grey-greens for chir pine, deep green for broadleaf, yellowed grass on dry south slopes in the dry season |
| Buildings | Plaster in off-white, cream, pale pink, pale blue and green, with weathering streaks under sills and roof edges; exposed brick and concrete on unfinished upper floors |
| Sky and atmosphere | Clear-day blue with layered aerial haze: ridges fade bluish with distance. Snow on the Dhauladhar where visible |
| Night | Sodium-orange and white LED street lights in towns; dark between towns; bus headlights carry the scene |

## 3. Environment rules

**Terrain**
- Blend by **slope** (grass → earth → exposed rock and scree on steep cuts) and **altitude** (lusher valley floor,
  drier ridges, and snow only on the scenery terrain's high range).
- Road cuttings show rock strata, not stretched stripes.
- Ground cover (low grass, shrubs, stones) only near the road and only in the profiles that can afford it.

**Roads**
- Asphalt with wear, patching and edge break-up.
- Shoulders of gravel or earth; concrete drains on the hill side; stone or concrete retaining walls on cuttings;
  parapets or crash barriers on the valley side.
- Markings follow the OSM road class: centre line where wide enough, edge lines on highways, zebra crossings in
  towns where mapped.
- Distance markers and signage in the existing style.

**Vegetation**
- Mixed by altitude and exposure: chir pine dominant on dry slopes; broadleaf trees, bamboo clumps and shrubs in
  valleys and near water; some eucalyptus along roads; tea bushes only where the data marks plantations.
- Verify the species mix against references before committing new models.

**Buildings**
- Plastered RCC frames with chajja sunshades over windows, parapet roofs carrying black water tanks, and stair
  "mumty" rooms. Some sloped tin (CGI) or slate roofs on older and hill houses.
- In bazaars: ground-floor shutters and shopfront signage (generic, no real brands).
- Floors step down the slope.

**Props**
- Electric poles and wires, milestone stones, bus shelters, walls with painted bands, crash barriers, bollards,
  dustbins.
- One shared atlas per prop family, instanced.

## 4. Vehicles

- **HRTC Himsuta bus (B5):** its livery and geometry are fixed by B4/B5. Graphics work only improves materials:
  paint clearcoat, glass with local reflection probes, rubber, chrome, dirt and grime that varies with weather.
- **Traffic:** the existing models and materials, upgraded to the same material standard. No real-brand logos.

## 5. Technical art rules (with technical-artist)

- **Materials:** URP Lit or Shader Graph (Simple Lit allowed in the distance).
  - Every material is SRP-Batcher compatible.
  - Atlases and texture arrays over unique textures.
  - Albedo ASTC 6×6; normal maps ASTC 5×5 or 6×6, checked visually; masks ASTC 8×8 where acceptable.
- **Texel density:** road surface ≈ 256 px/m near the camera; buildings ≈ 64–128 px/m; terrain detail layers tile at
  3–8 m and are mixed with macro variation to hide repetition.
- **Geometry:** every repeated asset has LODs. Silhouettes matter more than interior polygons. Meshes are non-readable
  unless code needs them.
- **Lighting:** one realtime sun. Baked or vertex AO for buildings; reflection probes along the route by zone, not
  everywhere.
- **Every new asset carries a licence record:** CC0, procedural or project-owned. It goes in `Docs/CREDITS.md`.

## 6. References

Study photos and renders are kept in `Reference/` (private, git-ignored, never in `Assets/`). New references are added
there with their source recorded in that folder's `SOURCES.md`. **Reference images are never traced, projected or used
as textures.**
