# Vehicle reference research (fleet brief, phases 2–4)

2026-12-22. Research only: nothing was downloaded into the project and no vehicle was changed. Public pages were read with a generic user agent. **Verified** = read on the source itself; **secondary** = a listing or press site; **unknown** = not found (not guessed).

Project licence rule (CLAUDE.md rule 4): only CC0, procedural or project-owned assets ship. CC-BY, non-commercial and "unknown" sources are reference-only at most. No brand shapes, badges or official liveries.

## 1. The six sources named in the brief

| Source | What it actually contains (inspected) | 3D geometry | Blueprints | Licence | Usable in the game |
|---|---|---|---|---|---|
| [Gbh17/blueprint2blend](https://github.com/Gbh17/blueprint2blend) | 9 files: a Python/HTML tool that builds a Blender scene with a bounding cube at a car's real size and the four blueprint views as reference planes. No blueprints or models included; it expects drawings from sites such as the-blueprints.com | none | none (user-supplied) | **PolyForm Noncommercial 1.0.0** (LICENSE file) | **No** (commercial use forbidden). The workflow is simple to reproduce in our own Blender scripts |
| [kukuruza/CADillac](https://github.com/kukuruza/CADillac) | 40 files: render scripts; the models are a separate dataset at [KiltHub (CMU)](https://kilthub.cmu.edu/articles/dataset/CADillac/8262593): >1,000 vehicles as .blend, 3.56 GB, with dimensions metadata | yes (dataset) | none | code: **no licence** (all rights reserved); dataset: **CC BY 4.0**, with models originally from another source (description truncated; provenance not verified) | **No** (CC-BY not allowed; provenance unclear). Generic Western cars; reference only |
| [haskaomni/blueprint](https://github.com/haskaomni/blueprint) | 25 files: a Three.js "engineering blueprint" viewer; the only models are two SpaceX Starship .glb files | Starship only | none | MIT | Not relevant (no road vehicles) |
| [David Jakubec low-poly pack](https://davidjakubec.itch.io/3d-low-poly-vehicle-pack) | 21 low-poly vehicles (2 buses, 5 cars, tuk-tuk, scooter, 3 trucks, van, taxi …), .blend + FBX, placeholder textures | yes | none | **CC BY 4.0** (itch.io page) | **No** (CC-BY). Generic, toy-like proportions |
| [poly.pizza Transport](https://poly.pizza/explore/Transport) | Mixed catalogue (Quaternius/Kenney/Google Poly era): generic cars, buses, trucks; some branded names (e.g. "Nissan GTR") | yes | none | **per model**: CC0 1.0 and CC-BY 3.0 mixed; searches for bus / truck / lorry / rickshaw returned mostly CC-BY 3.0 | Only individual CC0 models, after checking each; none Indian-specific found |
| [toolbenchdev CC0 kit](https://toolbenchdev.com/gamedev/cc0-game-assets/low-poly-vehicles-kit/) | 11 vehicles (7 cars, pickup, van, bus, box truck), FBX / glTF / OBJ, separate wheels, 568–796 triangles each | yes | none | **CC0 1.0** (page: commercial use and resale allowed, no credit) | **Yes**, but generic Western shapes; candidates only for very distant LOD3 traffic or impostor sources |

Already assessed in 2026-12-19 (`Docs/VEHICLE_LICENSE_REGISTER.md`): tevy CC0 vehicles (**in use**, 16 traffic vehicles), mintdotgg (AI-generated, not used), RoadwayVR IndianAssets (licence unclear, not used), OSMTrafficSim (GPL, code reference only).

**Conclusion:** none of the named sources gives legally usable, accurate Indian vehicles or four-view blueprints. Blueprint sites (the-blueprints.com and similar) are copyrighted drawings: they may be studied privately in `Reference/` but not shipped. Indian vehicles will have to be **original models** built from published dimensions and studied (not traced) photographs.

## 2. Indian vehicle dimensions (phase 3)

Overall length × width × height and wheelbase, mm. Variants differ; the figure used is stated.

| Vehicle (class) | L × W × H | Wheelbase | Source | Status |
|---|---|---|---|---|
| **Volvo 9600 12.2 m** (premium coach) | 12,200 × 2,600 × 3,800 | 6,200 | [Volvo Buses India specifications](https://www.volvobuses.com/in/coaches/products/volvo-9600/specifications.html) (GVW 18,000 kg; 43+1+1 seats 2×2; D8K 221 kW @ 2,200 rpm, 1,200 Nm @ 1,200 rpm) | **verified** |
| HRTC ordinary (Tata LP / LPO 1512 chassis) | unknown | 4,225 / 5,195 / 5,545 / 5,845 (chassis options); tracks 1,926 / 1,821 | [trucksbuses.com](https://trucksbuses.com/buses/chassis/inter-city/tata-lp-1512-tc-bsiv/specifications) | secondary; body dimensions **unknown** (body builder) |
| Ashok Leyland Viking (state bus class) | 10,699 or 11,187 long; W, H unknown | 5,334 / 5,639 | AL leaflet via [Scribd](https://www.scribd.com/document/520777475/AL-Viking-Leaflet) | secondary |
| Maruti Alto K10 | 3,530 × 1,490 × 1,520 | 2,380 | [Maruti Suzuki](https://marutisuzuki.com/alto-k10/alto-k10-vxi-cng) | **verified** |
| Maruti WagonR | 3,655 × 1,620 × 1,675 | 2,435 | [Maruti Suzuki](https://marutisuzuki.com/wagonr) | **verified** |
| Maruti Swift (current) | 3,860 × 1,735 × 1,500–1,520 | 2,450 | [CarWale](https://carwale.com/news/new-maruti-swift-dimensions-revealed) | secondary |
| Maruti Dzire | 3,995 × 1,735 × 1,525 | 2,450 | [Bajaj General](https://www.bajajgeneralinsurance.com/blog/motor-insurance-articles/maruti-suzuki-dzire-dimensions.html) | secondary, to confirm |
| Hyundai Grand i10 Nios | 3,815 × 1,680 × 1,520 | 2,450 | [Hyundai India](https://www.hyundai.com/in/en/find-a-car/grand-i10-nios/highlights.html) | **verified** |
| Tata Nexon | 3,995 × 1,804 × 1,620 | 2,498 | [Spinny](https://www.spinny.com/blog/tata-nexon-dimensions-explained/) | secondary |
| Mahindra Bolero (Neo figures) | 3,995 × 1,795 × 1,817 | 2,680 | [MyCarJunction](https://mycarjunction.com/news/mahindra-bolero-neo-dimensions) | secondary; classic Bolero **unknown** |
| Mahindra Scorpio-N | 4,662 × 1,917 × 1,857 | 2,750 | [Bajaj Finserv](https://www.bajajfinserv.in/mahindra-scorpio-n-specifications) | secondary |
| Mahindra Thar (3-door) | unknown | unknown | — | **unknown** (only Thar Roxx found: 4,428 × 1,870 × 1,923, WB 2,850, [Autocar India](https://www.autocarindia.com/auto-features/mahindra-thar-roxx-vs-rivals-dimensions-specs-and-prices-compared-432578)) |
| Toyota Innova Crysta | 4,735 × 1,830 × 1,795 | 2,750 | [Spinny](https://www.spinny.com/blog/toyota-innova-crysta-dimensions-ex) | secondary |
| Tata Ace Gold (diesel) | 3,800 × 1,500 × 1,845 | 2,100 | [Tata Motors](https://smalltruckstest.tatamotors.com/tata-ace-gold-diesel) (CNG: 4,075 × 1,500 × 1,850, WB 2,250) | **verified** |
| Tata LPT 1613 (medium truck) | unknown (tipper LPK 1613: 6,365 × 2,468 × 3,285) | 4,225 / 4,830 / 4,855 / 5,195 | [trucksbuses.com](https://www.trucksbuses.com/trucks/cargo-truck/tata-lpt-1613-bsiv/specifications) | secondary; cargo body **unknown** |
| Eicher Pro, Ashok Leyland 1616, multi-axle trucks, water tankers | unknown | unknown | not found | **unknown** |
| Bajaj RE (auto-rickshaw) | 2,658 × 1,300 × unknown | 2,000 | [CarDekho Trucks](https://trucks.cardekho.com/en/trucks/bajaj/compact-4s/specifications) | secondary; height **unknown** |
| Motorcycles, scooters, ambulances, police vehicles | not researched yet | — | — | **unknown** |

## 3. Four-view blueprint availability (phase 4)

| Vehicle | Front | Rear | Left | Right | Top | Front ¾ photo | Rear ¾ photo |
|---|---|---|---|---|---|---|---|
| Volvo 9600 | no licensed orthographic drawing found | no | no | no | no | many press photos (copyrighted, study only) | **none usable found** (B4 assessment: "no usable photo of a 9600 rear") |
| Indian cars / SUVs above | blueprint sites only (copyrighted) | same | same | same | same | press photos (copyrighted) | same |
| Trucks, auto-rickshaw, buses | not found | — | — | — | — | photos (copyrighted) | — |

**Consequence:** no legally usable four-view blueprints exist for any target vehicle. Proportions must come from the **published dimensions** in §2 (length, width, height, wheelbase, tracks where known) and from studying photographs for shapes, which is how the existing HRTC body was built (B4 assessment). Perspective photos are never used as if orthographic.

## 4. What is verified vs assumed

- **Verified:** the licences in §1 (read on each source), the Volvo 9600, Alto K10, WagonR, Grand i10 Nios and Tata Ace figures.
- **Secondary:** the other dimensions in §2 (press and listing sites; good enough for class proportions, to be confirmed before an accurate remodel).
- **Unknown:** HRTC ordinary body dimensions, classic Bolero and Thar, most trucks, two-wheelers, Indian ambulance and police vehicle dimensions, the 9600's rear design.
