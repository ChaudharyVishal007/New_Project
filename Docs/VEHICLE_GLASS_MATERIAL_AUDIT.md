# Vehicle glass audit (2026-12-23)

Brief: master quality directive 2026-12-23, priorities 1 and 2. Everything here was checked in the Unity Editor on the Mac, not on a phone.

## The fault: windows looked like empty holes

Reproduced with `Tools/Graphics/GlassCapture.cs`; before and after: `production/qa/evidence/vehicle-glass_2026-12-23/compare_before_after.jpg`.

| # | Cause | Where | Fix |
|---|---|---|---|
| 1 | The coach's whole interior was switched off in the chase view (performance change H5 of 2026-12-22, wrongly judged invisible) | Volvo 9600 | `Saloon_Far`, a light interior made from the real one (68,972 to 8,808 triangles), stands in whenever the detailed one is skipped |
| 2 | Only outward faces of panes were drawn: from outside the far windows had no glass, so light passed one pane, not two | all buses, cars | both faces drawn |
| 3 | General URP Lit surface: about 4 % reflection straight on, too weak to notice by day | all | Fresnel for both surfaces of a pane, 8 % straight on and rising at shallow angles |
| 4 | Windscreens 38 to 45 % opaque in front of a cabin lit almost like the open air | all buses | cabin shade when seen from outside (APPROXIMATION of a dark cabin) |
| 5 | Two-sided panes reflected the sky towards the driver (foggy windscreen) | Hill Midi | reflections and tint reduced from the driver's seat |
| 6 | No glass drawn at all from the driver's seat | Tata, Leyland | both faces drawn, clear inside |

## Glass types (`Assets/BharatBus/Editor/VehicleGlass.cs`, shader `BharatBus/VehicleGlass`)

| Type | Opacity per pane, outside / from inside | Used by |
|---|---|---|
| Luxury coach side and rear | 0.80 / 0.38 | Volvo 9600 |
| Coach windscreen | 0.34 / 0.04 | Volvo 9600 |
| Hill bus windows, windscreen | 0.72 / 0.32, 0.38 / 0.05 | Tata 1613, Ashok Leyland (their own tints) |
| Hill Midi, one shared type | 0.50 / 0.05 | Hill Midi |
| Car and truck windows | 0.58 / 0.30 | Alto-type hatchback |
| Clear headlamp cover | 0.06 | Alto-type hatchback |

All tints are ESTIMATED from photos; no manufacturer light-transmission figure has been found for any of these vehicles.

## Cost (Editor, chase view, `Tools/Graphics/GlassCost.cs`)

+17,616 rendered triangles (+0.17 %), +2 batches. Main thread 18.2 ms before, 18.9 ms after, with 17.4 ms in the case between them: the noise is as
large as the change, so the time cost is NOT established. Phone cost not measured.

## Still open

- Older low-detail traffic vehicles have windows painted on as flat dark colour, with no pane and no interior.
- Not yet separate types: truck cabs, sunroofs, tail-lamp lenses, instrument covers, mirrors. Windscreen and side windows share one type on cars and on the Hill Midi.
- Rain on the windscreen exists only on the Volvo and only from the driver's seat. No wet look on outside glass.
- Reflections come from the sky and the fixed zone probes, with a simple land band below the horizon: passing buildings are not mirrored.
- Dawn, fog and the garage lighting have not been looked at.
