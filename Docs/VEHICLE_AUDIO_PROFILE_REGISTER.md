# Vehicle audio profile register

What each vehicle sounds like in the game and where that sound comes from. Master quality directive 2026-12-23, priorities 4 and 5.
**Engine sounds are cut from real CC0 recordings** (user decision 2026-12-23: the synthesised engines were rejected). Built by `Tools/Audio/build_real_engines.py`.
No video-site audio is used: it belongs to its uploader.

| Vehicle | Set | What was recorded | Match to the real bus |
|---|---|---|---|
| Volvo 9600 (`hrtc_himsuta`) | `volvo_d8k` | THACO Bluesky 120S on Volvo B8R, pulling through its gears; a Volvo bus idling and pulling away | Good: B8R uses the 7.7 l D8K family. Model of the idling bus not stated |
| Tata (`hill_ordinary`) | `tata_697` | An old manual diesel bus pulling away (Mexico); a coach idling | Character only. NOT a confirmed Tata |
| Ashok Leyland (`shimla_ordinary`) | `leyland_h6` | Inside buses in India (two) and Nepal (one) | Region only. NOT a confirmed Leyland |
| Hill Midi (`hill_midi`), imported vehicles | `midi_4cyl` | An old truck pulling away; a bus idling | No real counterpart exists |

| Freesound | Author | Title | Used for | SHA-256 of the preview |
|---|---|---|---|---|
| [846043](https://freesound.org/s/846043/) | ElevatorFan2020 | Bus Ride 2 - Highway | Volvo 1300-1850 rpm | `aad40867766e3996...` |
| [173006](https://freesound.org/s/173006/) | ninebilly | Bus Volvo.wav | Volvo idle, upper band | `721f655cb877ec18...` |
| [831721](https://freesound.org/s/831721/) | pnwheeler | Diesel bus pulling away | Tata 1100-1900 rpm | `06cf66b16b8a241f...` |
| [453415](https://freesound.org/s/453415/) | kyles | bus coach ext diesel truck engine idle throaty | Tata idle | `f968dfc102d516ff...` |
| [508875](https://freesound.org/s/508875/) | SoundEnsemble | ATMO BUS sleeper stops at junction (Delhi-Jaipur road) | Leyland idle | `0de436b0e9147154...` |
| [525293](https://freesound.org/s/525293/) | nithala | Bus 2.wav (inside an Indian bus) | Leyland 1100, 1800 rpm | `03f18f4667a10301...` |
| [818467](https://freesound.org/s/818467/) | soundandmelodies | BusInterior, Pokhara, Nepal | Leyland 2150 rpm | `d2eafe74145d122a...` |
| [438083](https://freesound.org/s/438083/) | craigsmith | G14-14-Old Truck Start and Out | Midi 1300-2100 rpm | `908a05f04802a6a9...` |
| [418436](https://freesound.org/s/418436/) | CraftyIndividual | chugging diesel (bus) and rev | Midi idle | `2b8f4785adb8aeb4...` |
| [379386](https://freesound.org/s/379386/) | 13FPanska_Sychra_Petr | bus_engine_start_inside | Starter, all buses | `7db08e8d1628f1e3...` |

All ten are CC0 1.0 (checked on each sound's own page).
DERIVED: engine speeds are read from the firing note, assuming a six-cylinder four-stroke (rpm = Hz x 20); every loop is warped to one constant speed; overrun loops are the pulling loops, quieter and duller; the starter is one recording under four different idles; inside recordings are brightened above 450 Hz.

**Still shared by all vehicles:** horn, air brakes, compressor, doors, indicator, wipers, tyres, wind, retarder, reverse beeper.
**Not done:** traffic engine profiles; real recordings. 18 CC0 clips are proposed in `Docs/AUDIO_LICENSE_REGISTER.md` on branch `audio-cc0` and wait for a listening check.
