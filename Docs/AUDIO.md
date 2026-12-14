# Bus Audio

## Architecture

- **`Scripts/Audio/BusAudioManager.cs`** sits on the bus. It is the only place that plays bus sounds, and it only reads existing state:
  - **BusController:** engine state, RPM, throttle, load, gear, retarder, engine braking, reverse, braking, speed
  - **BusInput:** horn, lights, indicators, hazard, engine, camera, pause
  - **BusDoor:** `OnDoorChanged`
  - **BusLights:** `OnBlink`, which keeps the indicator ticks synced to the lamps
  - **BusCamera:** current mode, for the cabin and exterior mix
  - **RoutePath:** OSM surface and bridge information under the bus
- **`Scripts/Audio/BusAudioConfig.cs`** holds every volume, pitch range, distance and camera gain. The asset is `Audio/BusAudioConfig.asset`.
- **13 AudioSources**, all created once in `Awake` on 6 emitters. Nothing is created or destroyed during play, and nothing allocates per frame.

| Emitter | Position | Sources |
|---|---|---|
| EngineBay | rear engine compartment | idle, low, mid, high, engine-brake loops, plus the start one-shot. One low-pass filter for the cabin view. |
| RearAxle | rear axle | retarder |
| FrontHorn | front bumper | horn (3D, 10–350 m) |
| Tyres | centre, low | rolling (asphalt / gravel from OSM `surface`, brighter on bridges) |
| Wind | front roof | wind |
| Driver | driver's seat | cabin ambience (2D, cabin view only), and the one-shot channel (gear, air brake, doors, ticks, clicks) |
| ReverseBuzzer | rear | reverse buzzer |

**Engine:** four loops are rendered at 650, 1000, 1500 and 2050 RPM, crossfaded by RPM with equal-power weighting, and pitched as RPM ÷ reference RPM, clamped to 0.7–1.35.
- **Load:** volume follows engine load, which is heavier when climbing.
- **Engine braking:** dims the combustion layers and fades in the engine-brake loop.
- **Gear shifts:** duck the engine and play the shift sound once per change, driven by the existing gearbox.

**Engine state:** Off → Starting (1.6 s crank + 0.9 s catch) → Running → Stopping → Off.
- The engine starts automatically 0.6 s after the scene loads. The I key or the ENGINE button toggles it.
- No drive torque unless Running. The physics are otherwise unchanged.

**Volumes:**
- **Master:** `SaveData.masterVolume`, applied through `AudioListener.volume`.
- **Categories:** `SaveData.busVolume`, `environmentVolume` and `uiVolume`.
- `musicVolume` is reserved; the game has no music yet.
- There is no Unity AudioMixer asset, because Unity can't create one from script. If you create one in the editor, route the six emitters to its groups.

**Debug overlay:** press F3 (editor and development builds only). It shows RPM, gear, throttle, load, layer weights, engine brake, retarder, horn, door, indicator, camera, tyre surface and the number of playing sources.

## Sound assets

All files in `Assets/BharatBus/Audio/Bus/` are **generated placeholders**, made by `Tools/Audio/synth_bus_audio.py`. They are not recordings and not taken from any video.
- To use real audio, replace any file with a licensed recording of the same name: mono, 22.05 kHz or higher, and loops must loop seamlessly.
- No code changes are needed. Re-run "Prepare Kangra Scene For Mobile", which re-applies import settings and the config.

| File | What it is | Status |
|---|---|---|
| Engine_Start | starter motor cranking about 190 RPM, catch, settle to idle (4.6 s) | GENERATED / PLACEHOLDER |
| Engine_Idle / Low / Mid / High | 6-cylinder 4-stroke diesel firing pulses (RPM/60 × 3 Hz) with cylinder imbalance, combustion knock, gear-train whine, turbo whistle (higher layers) | GENERATED / PLACEHOLDER |
| Engine_Brake | overrun / exhaust-brake flutter with little combustion | GENERATED / PLACEHOLDER |
| Retarder | drive-line whine and hum | GENERATED / PLACEHOLDER |
| Gear_Shift | transmission clunk and short air whoosh | GENERATED / PLACEHOLDER |
| Horn | twin-tone air horn, 330 + 415 Hz, harmonics, seamless 1 s loop | GENERATED / PLACEHOLDER |
| Brake_Air | pneumatic release, also played higher-pitched for brake application | GENERATED / PLACEHOLDER |
| Door_Open / Door_Close | hiss, mechanism, thump | GENERATED / PLACEHOLDER |
| Indicator_Tick, Switch_Click | relay tick, switch click | GENERATED / PLACEHOLDER |
| Reverse_Beep | 1 kHz buzzer, 0.45 s on / 0.55 s off | GENERATED / PLACEHOLDER |
| Tyre_Roll / Tyre_Gravel / Wind / Cabin_Ambience | filtered-noise loops (gravel has crackle; cabin has rumble, rattles, electrical hum) | GENERATED / PLACEHOLDER |

**Mobile import settings:** mono, Vorbis quality 0.6, decompressed on load (all clips are short).
- That's 48 s of audio, about 2.1 MB of PCM in memory.

**Licensed recordings that would add the most realism**, most important first:
1. Engine loops from a real D8K-class or 9400-class coach
2. Engine start
3. Horn: HRTC buses use loud dual-tone pressure horns
4. Retarder
5. Door
6. Air brakes

YouTube footage (for example the HRTC Volvo references in the brief) may only be used to study how things sound, never shipped.

## Test checklist

All 25 steps are run in Play mode by `audiotest.cs` (scratch harness). Each step checks the system state, and the start and horn steps also measure the level at `AudioListener.GetOutputData`.

1. Start engine
2. Idle 30 s
3. Accelerate 0–80 km/h
4. RPM progression
5. Gears
6. Release throttle
7. Engine braking
8. Retarder
9. Brake air
10. Horn tap
11. Horn hold
12. Left indicator
13. Right indicator
14. Hazard
15. Headlights
16. Door open
17. Door close
18. Reverse
19. Cabin camera
20. Chase camera
21. Orbit camera
22. Uphill
23. Downhill
24. Stop engine
25. Restart engine
