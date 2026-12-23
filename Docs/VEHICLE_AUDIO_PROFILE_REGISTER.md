# Vehicle audio profile register

What each vehicle sounds like in the game and where that sound comes from. Master quality directive 2026-12-23, priorities 4 and 5.
**Every engine sound here is SYNTHESISED** by `Tools/Audio/synth_engines.py`. None is a recording of the real vehicle.

| Vehicle | Set | Real basis | Not confirmed |
|---|---|---|---|
| Volvo 9600 (`hrtc_himsuta`) | `volvo_d8k` | Volvo D8K: inline 6, 7.7 l (maker data sheet); rear engine | Idle speed (600 rpm assumed) |
| Tata (`hill_ordinary`) | `tata_697` | Inline 6, 5.7 l, 130 hp (dealer listings); front engine | Exact engine version of this bus |
| Ashok Leyland (`shimla_ordinary`) | `leyland_h6` | H series, inline 6, 5.66 l (listings) or 5.76 l (maker page); front engine | Which of the two sizes |
| Hill Midi (`hill_midi`), imported vehicles | `midi_4cyl` | None: generic 4-cylinder turbo diesel | All of it (ESTIMATED) |

The number of cylinders and the engine speeds set the firing pitch. Body, exhaust, turbo, gear and clatter tones are chosen by ear and by spectrum, not measured.

**Each set:** four loops with the engine pulling, four with the engine turned by the road, one start. About 1.4 MB as WAV.

**Still shared by all vehicles:** horn, air brakes, compressor, doors, indicator, wipers, tyres, wind, retarder, reverse beeper.
**Not done:** traffic engine profiles; real recordings. 18 CC0 clips are proposed in `Docs/AUDIO_LICENSE_REGISTER.md` on branch `audio-cc0` and wait for a listening check.
