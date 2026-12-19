# Accessibility: Text Size, Touch Button Size, Keyboard Remapping (P6-05)

Status: **APPROVED in scope 2026-12-18** by the user: UI text size, keyboard remapping and touch button size (a
colour-safe HUD was not chosen).

## 1. Overview

Three per-device settings: **Text size** (100 / 125 / 150 %) enlarges every game UI (HUD, panels, menus, tips);
**Touch buttons** (100 / 125 / 150 %) enlarges the on-screen driving controls; **Keyboard keys** lets PC players
rebind every driving and panel key. All three are stored in `PlayerPrefs` on the device (display and input
preferences, like the tips flag), not in `SaveData`, so the save format does not change.

## 2. Player Fantasy

"I can read it and reach it": a player on a small phone, with weaker eyesight or a non-QWERTY keyboard drives the same
bus with the same information, at a comfortable size and on the keys they choose.

## 3. Detailed Rules

1. **Text size** scales every screen-space UI canvas except the touch controls: each `CanvasScaler`'s reference
   resolution is divided by the scale (fonts, buttons and pixel offsets grow; panels anchored to screen fractions keep
   their place). Applied on scene start and immediately when changed.
2. **Touch buttons** scales only the touch-controls canvas (`MobileUI`) the same way.
3. **Keyboard keys**: a panel opened from Settings lists every action (steer left / right, accelerate, brake,
   handbrake, doors, horn, camera, lights, weather, indicators left / right, hazards, engine, pause, wipers, garage,
   shifts, settings, time of day) with its key. Pick an action, press a key: it is bound; if another action had that
   key, the two swap (no action is ever left without a key). Escape cancels a pick. Reset to defaults restores all.
4. **Fixed keys** (not remappable, always active as well): arrow keys for steering and pedals, Escape for pause, F2 /
   F3 (debug overlays). Mouse buttons and gamepad buttons cannot be bound.
5. The first-run tips and every key hint show the current bindings.
6. Settings rows grow from 8 to 10 (Text size, Touch buttons); a **Keyboard keys** button sits beside **Show tips
   again**.

## 4. Formulas

`referenceResolution = baseReference / scale` for `ScaleWithScreenSize` canvases; `scaleFactor = baseScaleFactor ×
scale` for `ConstantPixelSize` canvases. Scales: 1.0, 1.25, 1.5.

## 5. Edge Cases

- A canvas created after the scene started (a panel's first open): the scale is applied again each time a setting
  changes and once per second for new canvases (cheap: a list of scalers, no allocation when nothing changed).
- 150 % text in a full panel: rows are anchored to fractions of the panel; text that would not fit wraps (the tests
  check no text overflows its box at 16:9).
- A key bound to an action that a panel also uses (e.g. binding Garage to E): the swap rule keeps one key per action.
- Unknown or corrupt bindings in `PlayerPrefs`: ignored; the default is used.

## 6. Dependencies

`BusInput` (driving keys), `GarageMenu`, `ShiftSelectPanel`, `GameSettingsPanel`, `BusWipers`, `DayNightWeather`
(panel and toggle keys), `FirstRunTips` (key names), every UI canvas (`CanvasScaler`), `MobileControlsLayout`
(touch canvas).

## 7. Tuning Knobs

| Knob | Value | Safe range | Affects |
|------|-------|------------|---------|
| Text sizes | 100 / 125 / 150 % | 90 – 175 % | readability vs space on screen |
| Touch sizes | 100 / 125 / 150 % | 80 – 175 % | reach vs view of the road |

## 8. Acceptance Criteria

1. Text size 125 / 150 % enlarges every UI canvas except the touch controls; Touch buttons enlarges only those.
2. Both settings persist across a scene reload and an app restart.
3. At 150 % text, no text in the HUD, settings, pause, title, tips, shifts or garage panels overflows its box (16:9).
4. A key rebind works, swaps on conflict, persists, and Reset restores the defaults; tips show the new key.
5. Captures of the settings panel at 150 %, the HUD at 150 %, and the keyboard panel; existing suites pass.
