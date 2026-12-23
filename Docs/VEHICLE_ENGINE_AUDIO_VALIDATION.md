# Vehicle engine audio validation

Editor results on the development Mac, 2026-12-23. No phone test. Behaviour is tested. **The user listened to the in-game recordings and approved the engine sounds on 2026-12-23.**
The first, synthesised engines were rejected by the user on 2026-12-23 and replaced by loops from real recordings (`VEHICLE_AUDIO_PROFILE_REGISTER.md`). The related suites below ran with the first set; the code did not change.

| Check (`Tools/Tests/VehicleAudioTests.cs`) | Result |
|---|---|
| Every playable bus uses its own complete set of 9 clips | PASS, 4 of 4 |
| Engine is heard from its real place: Volvo rear, others front | PASS, 4 of 4 |
| Pulling loops rise under load, overrun loops take over with the foot off, engine speed follows | PASS, 4 of 4 |
| No two buses share a set | PASS |
| A vehicle without its own set gets the generic one | PASS |

Also passing after the change: horn, navigation audio, ambience, weather cabin, settings, condition, built-in bus, showroom, bus visual, Volvo drive.

The first run failed for the Tata and Leyland because the test held the foot brake at a standstill, which selects reverse after 0.45 s (gear assist). The test now uses the handbrake and also requires a standing bus at idle speed.

**Recordings of the game's own output:** `Tools/Audio/RecordBuses.cs` drives each bus on a flat pad through start, idle, full throttle, coasting and braking, outside and from the driver's seat.

**Open:** CPU cost of 8 engine loops on a phone; the ignition key and air build-up sounds per vehicle.
