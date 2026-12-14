# Product Vision — Bharat Bus Simulator

**Status:** official product document, v1.0 (2026-12-14), from the product owner's blueprint.
**Detail:** `Docs/GAME_FEATURE_SPECIFICATION.md`, `Docs/DEVELOPMENT_ROADMAP.md`, `Docs/RELEASE_ACCEPTANCE_CRITERIA.md`.

## What we are building

A **premium, offline, open-world Indian bus simulation game for Android**. Players live the life of an Indian bus
driver:
- operating realistic buses;
- driving through geographically recognisable places;
- carrying passengers on routes;
- progressing through a career.

The first playable region is **Kangra Valley and Dharamshala, Himachal Pradesh**; the showcase route is
Dharamshala ISBT → Kangra.

| Attribute | Decision |
|---|---|
| Genre | Bus simulation / open-world driving |
| Platform | Android first |
| Engine | Unity 6 + URP |
| Business model | Premium paid game; no compulsory ads |
| Connectivity | Offline-first: no login, no server, no INTERNET permission |
| Initial region | Himachal Pradesh (Kangra / Dharamshala) |
| Driving style | Realistic but accessible |
| Audience | Bus-simulator fans, Indian driving enthusiasts |
| Expansion | More Himachal routes, then other Indian states |

## Differentiators

1. **Recognisable Indian geography:** real roads, terrain, regional architecture and landmarks, built from data.
2. **Authentic Indian transport:** HRTC-inspired buses (no official marks), bus stands, regional route operations.
3. **Immersive driving:** functional cockpit, air brakes, retarder, engine behaviour, navigation, handling.
4. **Complete transport simulation:** passengers, stops, ticketing, traffic, schedules, fuel, career.
5. **Premium mobile experience:** beautiful scalable graphics, stable performance, fully offline.

## Design principles

| Principle | Meaning |
|---|---|
| Realism before quantity | a few excellent routes before many unfinished ones |
| Performance before visual excess | never trade stable FPS for an effect |
| Gameplay before decoration | every major system improves the player's experience |
| Authenticity before generic design | keep Indian and Himachali identity |
| Offline by design | no cloud dependency for essential gameplay |
| Modular development | buses, routes and regions are added without rewriting core systems |
| Measurable quality | features pass tests and performance gates |

## The golden rule

A feature is not complete because it works in the Unity Editor. It must also:
- work in the Android build;
- work without internet;
- preserve existing functionality;
- meet its performance budget;
- pass its tests;
- be validated on real hardware before it is called device-ready.

## Version 1.0 scope

- **Region:** one polished Kangra Valley region; the Dharamshala–Kangra showcase route plus additional validated routes.
- **Vehicles:** a premium HRTC-inspired coach, additional tested buses, a working garage.
- **Simulation:** realistic controls, passengers and ticketing, traffic, weather and day/night, fuel and basic
  maintenance.
- **Gameplay:** career, free drive, driving school, route challenges, progression and rewards.
- **Technology:** offline navigation, local saves, graphics profiles, custom vehicle import, stable Android builds.

**Postponed to 2.0 or later:**
- multiplayer and online leaderboards;
- an India-wide map;
- complex seasons;
- destruction;
- expensive real-time reflections and GI;
- cinematic extras.

## Product commitment

> Bharat Bus Simulator will be known for the quality of its Indian roads, its immersive bus-driving experience and
> its believable world — not for the number of features listed on its store page.
