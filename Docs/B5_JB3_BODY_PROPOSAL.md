# B5 proposal: JB3 Antik 14.5-inspired body with the existing HRTC Himsuta livery

**Status: proposal only. The bus, generator, scene and APK are unchanged.**

**Images:**
- Current bus vs the JB3 body: `Reference/JB3_Antik_reference_renders/compare_current_vs_JB3.png` (private).
- Proposed design (scale elevations): `Docs/Screenshots/B4/JB3_proposed_design_concept.png`.
- JB3 reference renders (private, geometry only): `Reference/JB3_Antik_reference_renders/jb3_ref_*.png`.

## 1. What the mod file contains, and the licence check

**`~/Downloads/JB3_Antik_14.5.bussidmod` (41.6 MB):** a Bus Simulator Indonesia mod package.
- Four serialised .NET (MS-NRBF) streams: header, vehicle header, vehicle data, model.
- **Model:** 171 meshes, 175 objects, material definitions using BUSSID shaders, and 34 textures (KTX, ETC1, up to 2048²).
- **Header:** title "JB3 Antik 14.5"; description "MOD FREE USER / FULL VARIASI / Download: ModBussid.io"; author tag "ASXFM"; **thumbnail: none**.

**Licence or permission: none.** No licence, terms, credit or permission text anywhere in the package. Searched in English and Indonesian: licence/izin/dilarang/hak cipta/credit/reupload/terms.
- "MOD FREE USER" means free to download and use **inside BUSSID**. It is not a grant to reuse the model or textures in another game.
- JB3 is also a fan recreation of the Adiputro Jetbus 3, a real coach body.
- → **No direct reuse.** Nothing from the package is copied into the project or the APK.

**How it was viewed (reference only):**
- BUSSID is a mobile game and is not installed on this Mac.
- The package was decoded **in memory** by a small read-only parser (`MS-NRBF`, a public spec) and rendered in Blender in **neutral grey**, like screenshots.
- No mesh, texture or .blend file was written; only PNG renders, kept privately in `Reference/`.
- The mod's paint is **not** used. The body texture is plain base paint: BUSSID applies the livery, including painted window shapes, at runtime from a separate livery texture **not included in this file**. So the window outlines can't be taken from the mod. With your fully black Himsuta upper body that matters little.

## 2. JB3 body: what the references show

| Area | JB3 Antik 14.5 (from the renders) | Current bus (B4.2) |
|---|---|---|
| Size | 15.4 m body, 2.8 m wide, about 4.0 m tall, **4 wheel arches** (multi-axle) | 12.0 m, 2.6 m, about 3.84 m, 2 axles |
| Front, side view | **Strongly raked, faceted front** leaning back over the whole height (about 25–28°) into a flat roof with a small front step | near-vertical lower fascia, screen raked from 1.8 m, domed roof cap |
| Front face | broad flat face with **chamfered vertical corners**, large screen, small lamp clusters low at the corners, narrow bumper, mirror arms from the upper front corners | rounded nose, black V mask with bright bar, L-shaped lamps |
| Side | long straight body, luggage bays along the whole length, flat roof with a mid-roof AC unit, square rear top edge | similar bays and AC; rounded roof edges |
| Rear | tall square rear with **full-height curved "C" lamp blades** on both corners, a **wide oval bar** (logo position), **five horizontal slats** under it, a large plain hatch, dark band at the top | solid panel, tall clusters with round elements, two bright slots |

## 3. Proposed body changes (existing generator, chassis unchanged)

**Kept exactly:**
- 12.0 m length, 2.6 m width, 6.0 m wheelbase, axle and wheel positions, collider.
- B3 physics; M8 navigation.
- B1 lamp, door and indicator systems (same object names).
- The B2 cockpit and cabin.
- **The Himsuta livery as in B4.2:** black upper body, dark-green lower body, mint feathers, gold line, HIMSUTA, English and Hindi lettering, front and rear colour layouts.

**Front (remodel):**
1. **Raked, faceted front profile:** from about 1.0 m to the roof the front leans back about 0.75 m (B4.2: about 0.5 m from 1.8 m). The nose plan changes from rounded to **chamfered corners**.
2. **Large near-rectangular screen** following the faceted face, with its bottom edge near 1.25–1.32 m.
3. **Small lamp clusters low at the corners** (`Lamp_Head`/indicators kept), narrow bumper, neutral bright bar. No Adiputro or Volvo badges.
4. **Cockpit consequence:** the raked lower screen meets the dashboard. The B2 dashboard front, cluster, wheel and pedals must move about **0.15–0.2 m rearward**, with the driver eye and cockpit markers following. This changes cockpit geometry positions, not its function; the B2 tests must pass again.

**Side (adapt):** flatter roof with a small front step; square rear top edge; bays and arch trims kept. **2 axles kept**, so the bus is shorter than the 15.4 m JB3, by your instruction.

**Rear (remodel):**
1. Square rear face with **full-height curved C-shaped lamp blades** at both corners. They keep the `Lamp_Brake` / `Lamp_IndicatorL/R` / `Lamp_Reverse` groups via elements inside the blades.
2. Neutral **oval bar** (no logo) and **five horizontal slats** under it.
3. **Dark band at the top** (reads as rear glass or a display). It can be real glass if you want a rear window back; you chose "no rear window" in B4.2.

**Livery:** unchanged artwork. Only the projection limits are re-fitted to the new front and rear outlines so nothing stretches. The colour layout stays the same.

## 4. Risks
- The raked front needs a **cockpit re-fit** (dashboard about 0.15–0.2 m back).
- New boolean cuts on the new front need the same robustness checks as B4.2.
- The faceted front replaces the B4.1/B4.2 rounded nose, so the B4.2 9600-style face would be replaced by the JB3-style face. **These are two different designs.**

## 5. Decisions needed before implementation
1. **Body target:** replace the Volvo 9600-inspired body (B4.2) with the JB3-inspired body? Or keep B4.2 and only borrow JB3 rear details?
2. **Rear top band:** solid dark band (as in B4.2's no-rear-window decision) or real rear glass?
3. **Cockpit shift:** OK to move the B2 dashboard, wheel and pedals about 0.15–0.2 m back to fit the raked front? Function and tests unchanged.
4. **Length:** confirm 12.0 m with 2 axles (JB3 is 15.4 m multi-axle; matching it would change chassis and physics).
