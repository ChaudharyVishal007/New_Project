# B4.2 proposal: mapping your Himsuta reference sheet onto the bus

**Status: proposal only. Nothing has been changed.**

**Images:**
- Your sheet, with each crop numbered: `Reference/B4_Volvo9600_Himsuta/mapping_reference_annotated.png`. A copy of your file is kept privately in `Reference/`, not shipped.
- Proposed result, to scale on our bus (12.0 × 2.6 m, roof 3.62 m, B4.1 door and windows): `Docs/Screenshots/B4/livery_mapping_proposal.png`

## How it will be applied
- **Redrawn, not pasted.** Your sheet is a flat texture laid out for a different, longer multi-axle body. Wrapping it directly would stretch the lettering and misplace the panels. Each element is redrawn in metres on our side, front and rear artwork (`hrtc_livery_9600.py`) and projected exactly as in B4/B4.1.
- **Lettering at fixed size.** Letters are drawn at a fixed height in metres, never stretched.
- **Hindi.** Rendered with proper conjunct shaping (CoreText). Verified on this Mac: "हिमसुता" and "हिमाचल रोड ट्रांसपोर्ट कारपोरेशन" render correctly. For shipped artwork I'll use **Noto Sans Devanagari** (SIL Open Font License) rather than a macOS system font.
- **Geometry.** Unchanged: B4.1 body, door, windows, lamps, B2 interior, B3 physics.

## Mapping

| # | Crop | Goes to | What is used |
|---|---|---|---|
| 7 | Side A: front on the right, English | **Driver side (bus right, −x)**. A viewer sees the front on the right, the same as the crop, so it is not mirrored. | **Black upper body:** the whole window band and the band above it, down to the waist. **Gold line** along the bottom edge of the black, dipping down at the front along the mint edge to the bumper. **Mint field** at the front quarter below the waist, breaking into feathers that trail rearward to about mid-body. **Dark-green lower body.** "**HIMACHAL ROAD TRANSPORT CORPORATION**" in white, rear half, lower body. "**HIMSUTA**" in white, angled up toward the front, on the mint/feather area. Small red "EMERGENCY EXIT" label at the rearmost window. Yellow fleet-number tag near the rear (fictional number). |
| 8 | Side B: front on the left, Hindi | **Door side (bus left, +x)**. Front on the left, the same as the crop. | The same black, gold, mint and dark-green layout, wrapping around our door. "**हिमसुता**" on the feathers. "**हिमाचल रोड ट्रांसपोर्ट कारपोरेशन**" along the rear half. Emblem on the panel between the door and the first window. Fleet tag. |
| 1 | Front | **Front artwork** | **Black upper:** visor and windscreen surround with "**HRTC**" across the top. Black band with the lamps and grille (B4.1 geometry). **Mint lower front** with "**GOVT. VEHICLE**". The garland, stickers and "दिल्ली शिमला" sticker inside the windscreen are interior decorations, so they are left out (they could become optional decals later). |
| 2 | Rear | **Rear artwork** | **Black rear** with "**HRTC**" and "**Himachal Parivahan**" in white. **Red/white conspicuity stripes** on both rear corners. Mint lower band. |
| 3 | Small dark panels / lamp graphic | — | Not used: these are texture-sheet filler and lamp art. Our lamps are real geometry. |
| 4 | Wheel hub | — | Not used: our wheels are modelled and baked (B1). |
| 5 | "VOLVO B11R" plate with a real-looking number | — | Not used: Volvo trademark and a real-format registration. Our plates stay fictional (HP 68 A 4021). |
| 6 | "MULTI AXLE" strip | — | Not used: our bus is two-axle, and it's a manufacturer marking. |

**Left out on every crop:**
- "VOLVO" wordmarks on the window band and "VOLVO 9700" on the rear (trademarks).
- The "EURO III" badge.

## Decisions I need from you
1. **Emblem.** Your sheet uses the corporation's official seal. I recommend keeping our **original placeholder roundel**: the game must not look like an official or licensed HRTC product. Real seal, or placeholder?
2. **Website text.** The rear says "FOR ONLINE BOOKING: WWW.HRTC.GOV.IN", HRTC's real site. I recommend **omitting** it. Omit, or keep?
3. **Upper body.** Fully **black above the waist**, as in your sheet, replacing B4's dark green above the windows. OK?
4. **Hindi font.** Download **Noto Sans Devanagari** (OFL, from Google's open-source font repository) once, for building the artwork only. The game stays offline. OK?

Once you approve, the work will:
1. Update the livery artwork (sides, front, rear).
2. Rebuild the textures.
3. Re-run the visual, physics and navigation tests and the full route.
4. Capture front, side and rear screenshots against your sheet.
5. Build the APK.

No geometry, interior or physics changes are planned.
