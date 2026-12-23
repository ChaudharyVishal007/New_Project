# Vehicle model accuracy report

Real vehicles only. Each entry separates what the maker publishes, what was measured from photos, and what is estimated.

## 1. Volvo 9600 12.2 m 4x2 seater (HRTC Himsuta) — exterior master, 2026-12-22

Status: exterior, saloon and cockpit are **in the game** as the player's bus (2026-12-23, tested in the Editor only). The real engine, gearbox and top speed are still to do.
Builder `Tools/Blender/build_volvo_9600.py`, master `Tools/Vehicles/blend/volvo_9600_12m.blend`,
livery `Tools/Blender/hrtc_livery_9600_122.py`, renders `production/qa/evidence/volvo-9600-12m_2026-12-22/`.

| Item | Maker figure | Model | Basis |
|---|---|---|---|
| Length | 12.200 m | 12.232 m (lamps and strips proud of the skin) | VERIFIED [1] |
| Width | 2.600 m | 2.632 m including door visor and marker lamps | VERIFIED [1] |
| Height | 3.800 m | 3.800 m | VERIFIED [1] |
| Wheelbase | 6.200 m | 6.200 m | VERIFIED [1] |
| Tyres | 295/80 R22.5 | radius 0.522 m, width 0.295 m | VERIFIED size [1]; radius calculated |
| Track front / rear | not published for the 9600 | 2.054 / 1.837 m | 9400 B8R 12 m datasheet [2] |
| Overhang front / rear | not published | 2.645 / 3.355 m | ESTIMATED: photo ratio scaled to the official length |

Scale check of the side photo: using only the 6.2 m wheelbase it gives 3.78 m height (official 3.80) and about 11.97 m
length (official 12.20; the ends lie further from the lens than the wheels).

**Measured from photos:** side panels, window line, hatches, arches, grilles, driver window, emergency door (12.2 m photo);
windscreen, mask, bar, headlamps, fog lamps, intake (15 m photo, the upper screen reduced to the 12.2 m height);
passenger door (13.5 m photo); engine lid, slots, tail lamps, bumper (private 13.5 m and 15 m photos).

**Estimated:** plan curvature of nose and tail; the left window line of the 12.2 m (mirrored from the right side); roof plan;
livery colours and layout. No photo of the left side, rear or roof of the 12.2 m itself was found.

**Interior and cockpit (2026-12-22, Blender only):** `Tools/Blender/volvo_9600_interior.py`, artwork `volvo_9600_decals.py`, renders in
`interior/`. Read by eye from the maker's brochure: dash shape, burl band, driver-facing console, side console with the parking-brake lever,
cluster layout and dial scales, four-spoke wheel, seat shapes, racks, curtains. Verified: 43 seats, 0.50 m steering wheel (9400 sheet).
Estimated: floor heights 0.88 / 1.30 m, all depths, seat pitch 0.845 m, trim colours in HRTC's own buses (no HRTC interior photo found).
The brochure cockpit has the R-N-A-M selector of the automated gearbox; the published 12.2 m specification is a 6-speed manual, so the model
has a floor lever and a clutch pedal. Their shape and position are **estimated**: no photo of the manual 9600's lever was found.

**Operator:** sources agree that HRTC runs the 9600, but the June/July 2025 batch of 24 at 12.2 m comes from one uncited page.
The exact HRTC length still needs a primary source.

**Branding:** no maker badge or lettering is modelled; `Brand_*` empties mark the places. "HRTC", "Himsuta" and the corporation
name are in the livery art and need permission before commercial release. The roundel is a placeholder.

## Physics data found for the retune (not applied yet)

| Item | Value | Source |
|---|---|---|
| Engine | D8K, 7.7 l, 6 cyl; 221 kW at 2200 rpm; 1200 Nm at 1200–1600 rpm | [1], [2] |
| Gearbox | 6F + 1R synchromesh **manual**, hydrodynamic retarder (integrated, available) | [1], [2] |
| GVW; axle loads front / rear | 18,000 kg [1]; 6,500 / 11,500 kg | [2] for axles |
| Ground clearance; turning radius | 0.209 m; 10.25 m | [2], 9400 12 m |
| Gradeability | 14.5 degrees | [2] |
| Suspension | electronic air: 2 bellows front, 4 rear, anti-roll bars both axles | [2] |
| Brakes | discs front and rear, EBS, ABS, EVSC, hill start aid | [1], [2] |
| Not found | gear and axle ratios, kerb weight, spring and damper rates, centre of gravity | to be estimated and labelled |

The game's Himsuta currently has an automatic gearbox; the published 12.2 m specification is manual.

[1] https://www.volvobuses.com/in/coaches/products/volvo-9600/specifications.html (read 2026-12-22)
[2] https://www.volvobuses.com/content/dam/volvo-buses/markets/india/Datasheet%20-coach-BS6_V3.pdf (9400 B8R 12.0 m, BS VI)

# HRTC ordinary hill bus: Tata LPO 1613, ACGL body (2026-12-22)

Status: exterior approved by the user 2026-12-22; interior and cockpit approved the same day; in the game as Hill Ordinary since 2026-12-23. Builder `Tools/Blender/build_tata_1613.py`, master
`Tools/Vehicles/blend/tata_1613_acgl.blend`, renders `production/qa/evidence/tata-1613-hill-bus_2026-12-22/`.

| Item | Model | Basis |
|---|---|---|
| Identity | Tata 1613, ACGL body | read from the badges in the photos |
| Wheelbase | 4.225 m | MEASURED 4.06 and 4.02 m from two photos with known camera data; matched to Tata's listed 4,225 mm option |
| Length | 7.95 m with bumpers and ladder | MEASURED ratios scaled to the wheelbase; about +/- 0.3 m |
| Width | 2.50 m | ESTIMATED (typical); it also sets the scale of the front and rear |
| Height | about 2.88 m roof, 3.14 m carrier | MEASURED, two photos agree within a few cm |
| Front, driver's side, rear | traced | photos HRTC_Bus_at_Parashar_01, Rohru_Transport, HRTC_Kullu (private references) |
| Door side | arranged as on sister HRTC buses | ESTIMATED: no photo of this body's door side |
| Track, plan curves, tyre size 9.00/10.00 R20 | 1.93 / 1.82 m, 0.51 m radius | ESTIMATED |

Listing data (secondary, for the longer 1613/58): 130 hp at 2500 rpm, 410 Nm at 1250-1500 rpm, 5F+1R, GVW 16,200 kg, 94 km/h.
Sources: trucksbuses.com and motorfloor.com pages for "Tata LPO 1613/58" (search results, 2026-12-22). Maker badges are not modelled.

### Interior and cockpit (`Tools/Blender/tata_1613_interior.py`, 2026-12-22)

| Item | Basis |
|---|---|
| 2+2 blue seats, grey moulded backs, recessed handle, black top handle | PHOTO: HRTC_bus_from_inside_in_rural_Himachal (another HRTC bus; body builder not identified) |
| Tube luggage racks, black poles, bracketed grab rails, white ceiling, green posts, step to the front | PHOTO: same, and A_Local_Bus_in_Himachal_Pradesh |
| Framed glass partition behind the driver, guard rail | PHOTO: Inside_HRTC |
| Analogue cluster, power steering, 5 forward + reverse | LISTED for the LP 1512 / LPO 1613 family |
| Dashboard shape, dials, switches, engine cover, gear lever position | ESTIMATED: no usable photo of a Tata 1613 cockpit was found |
| Floor 0.95 m, front platform 1.10 m, ceiling 2.79 m | ESTIMATED from the window sill, tyre and roof heights |
| 27 seats | DERIVED from the layout (2+2, two left doors, rear bench of five); the real count is not known |

Overlap check (`Tools/Blender/check_shell_poke.py`, rays from 36 outside positions): 4 of 475,668 rays reach an interior part first, all floor-level parts seen from low angles; the first interior version failed it (15,948 of 1,311,156 in a denser scan) and was corrected.

## HRTC ordinary bus, Ashok Leyland (exterior, 2026-12-22, Blender only)

**Status:** exterior shown for approval. No interior, no physics, not in the game.
**Target:** the HRTC bus with plate HP72 0173 ("Ashok Leyland" on its front), photographed at Shimla. Our plate number is made up.

| Item | Value | Basis |
|---|---|---|
| Front: screen, grille, lamps, bumper, destination box, wipers | see script | Measured from one 640 x 480 photo; camera solved on the body; body width 2.50 m assumed as the scale (about +-5 %) |
| Front overhang | 1.30 m | Measured (1.26-1.33 m in two solves) |
| Wheelbase | 4.20 m | Measured 4.1-4.4 m; 4,200 mm is listed by one dealer site for a Leyland Cheetah. **Exact chassis variant not confirmed** |
| Body length without bumpers | 7.85 m | Estimated (at least 7.4 m visible) |
| Cut-corner wheel arches | shape | Seen on HP72 0173 and HP38A 3712 |
| Front door position | +-0.2 m | Estimated from a partly hidden side |
| Driver's side, rear, roof carrier, second door | - | Estimated from other HRTC buses, mainly HP38A 3712, whose chassis maker is not visible |
| Mirrors | - | Estimated |

The Jahu bus stand photo was rejected as Leyland evidence: its solved front overhang (about 1.0 m) suggests a different chassis.
Not modelled: maker name and badge (plain parts mark the places). Hindi lettering: Noto Sans Devanagari (OFL).

### Ashok Leyland cockpit and saloon (2026-12-22, Blender only)

**Status:** exterior and interior approved by the user on 2026-12-22; in the game as Shimla Ordinary since 2026-12-23.
- From photos of other HRTC ordinary buses: seats, black rack tubes, metal ceiling with ribs, green window posts, steel poles, green metal boxes, steel front rail, route board, sun strip read backwards from inside.
- **Estimated:** the whole dashboard (no usable photo of a Leyland dashboard was found), dial scales, engine box, floor heights, 29 passenger seats. The game's real physics limits, not the dial scale, will set the speed.
- Outside ray check (`check_shell_poke.py`): 0 of 475,668 rays reach an interior part (292 at first; causes: front platform inside the wheel arches, then a 15 mm slit behind the arch lip).
- Game package: 123,797 triangles, 31 draws, 14,452 and 12,697 triangles at distance (before wheels, doors and lamps), 3.1 MB. Torque and power are one dealer site's listing for the 160 hp Cheetah (550 Nm, 158 hp); that site does not list a 4,200 mm wheelbase. **Estimated:** gear ratios, final drive, 87 km/h top speed, 9,400 kg mass.

## In the game: Tata 1613 (Hill Ordinary) and Ashok Leyland (Shimla Ordinary), 2026-12-23

Editor on an M1 Mac, not a phone. Pictures: `production/qa/evidence/hill-buses-in-game_2026-12-23/`.

- Built-in bus 17/17, powertrain 9/9, showroom 8/8, menu 15/15, passenger 7/7, paint 14/14, condition 15/15, lights and wipers 7/7,
  mod driving 19/19; console errors 0. The built-in bus suite was repeated after the wheel fix below, the others were not.
- Tyre to road: every wheel 1.4 to 1.7 cm into the surface on all four buses, so no bus floats. The contact shadow is weak on all of them.
- Scene from one pose: main HRTC bus 4,935,100 triangles and 1,981 batches; Tata 5,088,518 and 1,983; Leyland 5,113,371 and 1,972.
- Fault found in the game and fixed: far wheels were open at the back; a closed brake drum was added in `export_hill_bus.py`.
- Known limits: pedals, gear lever and needles do not move (vehicle format v1); the driver's view cuts off the lower half of the dials;
  the Tata destination board is blank; the Leyland carrier boards are grey, not white.
