# Garage workshop, part 2 (2026-12-24, Unity Editor on the Mac; not measured on a phone)

- `tabs.jpg`: Paint, Seats, Horn and Wheels tabs on the Himsuta and the Shimla Ordinary.
- Paint and seat covers: the bus's own texture is recoloured once when chosen (first measurement: 142 ms on the Himsuta, 49 ms on the ordinaries, 7 ms on the midi), GPU-compressed; 2.7 MB per 2048² texture. Nothing extra per frame.
- Horns: three loops cut from Freesound 174819 (goose278, "air horn close and loud", CC0 1.0, https://freesound.org/people/goose278/sounds/174819/, preview MP3, SHA-256 bf23b4cb1185e56952f5c6f54b40cbda7470c13c2b5f052418cb1e2f34e6a602).
  Deep = the recording lowered 20 %; two-tone and musical = DERIVED from it (own phrase, not a known tune). `Tools/Audio/build_workshop_horns.py`.
- Tyre rings and letters: own Blender parts laid on the measured side wall; look only, grip unchanged.
- Fixed: a bus changed in the paused garage hung in the air, 0.5 m more per change (412 cm after 8 changes → 1 cm); wheel covers sat 6.6 cm too deep on the Hill Midi.
- Suites: workshop 20, paint 14, horn 9, garage cockpit 13, built-in bus 17, showroom 8; console errors 0.
