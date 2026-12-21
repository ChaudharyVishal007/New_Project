# UI/UX Audit and Design Proposal (Premium UI brief, stage 1)

2026-12-20, branch `ui-audit-1`. **Audit and proposal only: no game UI was changed.** Large code changes wait for the
user's approval of the design direction and the architecture (section 5).

**Evidence:** `production/qa/evidence/ui-audit_2026-12-20/`, 13 real Game view captures at 1920 × 1080 (Editor, Play
Mode, console errors 0), made with `Tools/Graphics/UiAuditStates.cs`.

**Visual proposal:** the design canvas "Bharat Bus UI Proposal" (claude.ai artifact, private to the user). It has seven
boards, all on the same tokens:
- the design system;
- the main menu;
- the vehicle showroom;
- settings;
- routes and conditions;
- the driving HUD on a 20:9 phone with safe areas;
- pause with a confirmation step.

All data shown on the boards comes from the game:
- vehicle sizes, seats and powertrain;
- the real route line, stops and elevation profile;
- the settings that exist;
- the weather that exists.

## 1. What the UI is built with today (measured)

| Item | Finding |
|---|---|
| Framework | **uGUI only.** 23 UI scripts build their hierarchy in code at run time (no UI prefabs, no UXML). UI Toolkit (`com.unity.modules.uielements`) is installed but unused. |
| Text | TextMeshPro in 7 scripts, legacy `UnityEngine.UI.Text` in the others (MobileDash, PassengerPanel…); one font, `Fonts/NotoSans.ttf` |
| Canvases | 11 screen-space canvases, each with its own CanvasScaler set up in its own script; `UiScale` (P6-05) rescales all of them for text and touch size |
| Styling | **No shared style.** 8 separate button factories (`MakeButton`, …), 64 distinct colour literals in UI code, font sizes set per screen |
| Safe area | **None.** No script reads `Screen.safeArea`: on notched or gesture-bar phones, corner controls can sit under the cut-out |
| Input | Legacy Input Manager (`activeInputHandler: 0`); `KeyBindings` (P6-05) for keys; `BusInput` holds the mobile states (`mHandbrake`, `mSteerSlider`, …) |
| Scenes | One scene (HP_Kangra). TitleMenu is an overlay in it. `SceneLoader` (loading screen) exists, but only the old MainMenu / LocationSelect flow uses it, and that flow is not in the build |
| Settings / save | `SaveData` holds graphics profile, 5 audio volumes, steering mode, units, minimap, nav orientation, nav voice, career, vehicle choice, conditions; `UiScale` and `KeyBindings` use PlayerPrefs |
| Vehicles | `ModRegistry`: built-in HRTC Himsuta, Hill Ordinary (11 m, 50 seats), Hill Midi (9 m, 32 seats), and offline `.vehiclemod` imports, with size, axles, seats and powertrain per vehicle |
| Weather / time | `DayNightWeather`: Clear, Rain, Mist; six times (Dawn, Morning, Midday, Golden hour, Sunset, Night) |
| Camera | `BusCamera.Mode`: Chase, Cabin, Orbit, Door |

## 2. Screen by screen

Classes:
- **F**: existing and functional.
- **O**: existing but visually outdated.
- **P**: partially functional.
- **M**: missing.
- **R**: requires redesign.
- **I**: requires integration.

| Screen / part | Class | Observations (from the captures) |
|---|---|---|
| Title (`TitleMenu`) | F, O, R | Works (Drive, Career, Free drive, Garage, Settings, Quit). A flat dark panel over the live scene; no vehicle/route/weather summary; no CONTINUE; plain buttons |
| HUD cluster (`HUD`, `SystemsGauges`) | F, O | Speed, gear, RPM, AIR/FUEL/TEMP readable; small labels (16–18 px); no indicator, headlight or parking-brake lamps on screen |
| Navigation card and minimap (`NavigationHUD`, `NavigationMapView`) | F | Good content (distance, manoeuvre, road, ETA, next stop). The minimap overlaps the bottom bar; the full-screen map state was not reachable from the capture script (to check) |
| Passenger and fare panel (`PassengerPanel`) | F, O | Works. Shows **₹ −68,041** in red: the money balance went negative in Editor test runs (data, not a UI bug); the screen has no explanation for a negative balance |
| Top bar buttons (GARAGE, II, SHIFTS, SETTINGS) | F, R | Text-only, small, in the top-right corner, under any cut-out on phones; driving-time access to Garage and Shifts is questionable |
| Pause (`PauseMenu`) | F, O | Resume, Restart duty, Settings, Menu. A plain warning line, no confirmation dialog; no camera or route options |
| Settings (`GameSettingsPanel`) | F, O, P | 10 working stepper rows. No categories; only the profile for graphics (render scale, shadows, MSAA etc. exist in `MobileQuality` but are not exposed); no Apply/Revert; volume is master only (4 more volumes exist in SaveData without UI) |
| Key bindings (`KeyBindingsPanel`) | F | Works; desktop only |
| Shifts (`ShiftSelectPanel`) | F, O | Career and Free-drive tabs work; a plain list with no map, distance, conditions preview or locked-state explanation beyond "Level 4" |
| Garage (`GarageMenu`) | F, P, R | Vehicle list, paint stepper, service, import and rescan work. **The 3D preview area is empty** (a black rectangle); the panel is see-through, so the HUD shows through and the text overlaps; a long file path is shown to the player |
| Service (`GarageMenu` service) | F, O | Repair rows work; good data |
| First-run tips (`FirstRunTips`) | F, O | Works; a large empty panel with two lines of text |
| Trip results (`PassengerPanel.ShowResult`) | F | Not reached by the capture script (needs a scored trip); captured earlier in `p4-03_2026-12-16/` |
| Mobile controls (`MobileDash`, `MobileButton`, `SteeringWheelUI`, `MobileControlsLayout`) | F, O, I | Work on phones (B5M5 Android validation); not visible in Editor captures; legacy Text; no safe-area offsets |
| Loading screen (`SceneLoader`) | P | Exists with real progress, but the build's one-scene flow never shows it |
| Vehicle showroom, route selection screen, driver profile, toasts, confirmation dialogs | M | — |

## 3. Reference research (licences checked 2026-12-20, GitHub API; nothing imported)

| Reference | Licence | Use |
|---|---|---|
| [unitycoder/unity-ui-document-design-system](https://github.com/unitycoder/unity-ui-document-design-system) | MIT | UI Toolkit (UXML/USS) design system for Unity 6: tokens, components, dark theme, touch. Ideas for the token structure; USS cannot be used by uGUI directly. Code may be adapted with the MIT notice |
| [Tritone1/3ddriving](https://github.com/Tritone1/3ddriving) | **no licence** (all rights reserved) | Study only: garage, vehicle list, mobile HUD layout. No code or assets copied |
| [NovaUI-Unity/MobileSettingsSample](https://github.com/NovaUI-Unity/MobileSettingsSample) | CC0 | Settings structure (pages, toggles, sliders, dropdowns). It depends on the Nova UI framework (a separate package), so it is a pattern reference, not drop-in code |
| Unity "Dragon Crashers" UI Toolkit sample | Unity Companion Licence (Asset Store); the GitHub copies are unofficial re-uploads | Study only from Unity's own material: screen manager, modal dialogs, safe areas |

## 4. Architecture recommendation (needs approval: architecture decision)

**Keep uGUI and upgrade it in place. No UI Toolkit migration now.** Why:
1. Every screen and the mobile controls are uGUI; they work, are tested (MenuTests, AccessibilityTests, …) and were
   validated on a phone.
2. UI Toolkit on Unity 6.0 has no world-space UI and would mean rewriting all 23 scripts and their tests at once.
3. The problems found are missing style and safe areas, not the framework.

**Proposed structure:**
- **`UiTheme` ScriptableObject:** colour, type, spacing, radius and motion tokens, the one source of style.
- **`UiKit` (static factory, code-built like today):** primary, secondary, icon and danger buttons; nav item; tabs; stepper; slider;
  toggle; card; spec card; info panel; modal; toast; progress bar; vehicle preview panel. Each is built from `UiTheme`.
  The 8 button factories and 64 colour literals are replaced screen by screen, keeping behaviour and tests.
- **`SafeAreaFitter`** on every root canvas panel (reads `Screen.safeArea`, re-applies on change).
- **`UiScreens`:** a small screen stack (push, pop, modal) so screens stop opening each other directly.
  `TitleMenu`, `PauseMenu` and the panels become screens; the gameplay links (`SaveData`, `MobileQuality`,
  `DayNightWeather`, `TrafficSpawner`, `ModRegistry`, `ShiftSelectPanel` plans) stay where they are.
- **Showroom preview:** a dedicated camera and a light rig rendering the selected vehicle into a RenderTexture. It is
  only active while the screen is open, so it costs nothing during driving.
- **Fonts:** Barlow Condensed (headings, numbers) and Inter (text), SIL Open Font Licence, as TMP font assets, with Noto
  Sans kept as the fallback. Downloading them is an external call: approval needed.

## 5. Decisions needed before stage 2

1. The visual direction shown on the canvas (tokens, layouts).
2. The architecture in section 4 (keep uGUI plus UiTheme/UiKit/SafeArea/screen stack).
3. Downloading the two OFL fonts (Google Fonts, about 1 MB) into `Assets/BharatBus/Fonts/`.
4. Stage order. Proposed:
   1. design system and safe areas;
   2. title/main menu;
   3. showroom (garage);
   4. settings (categories, Apply/Revert, the real graphics parameters);
   5. routes and conditions;
   6. pause and confirmations;
   7. HUD and mobile controls;
   8. motion and polish;
   9. Android test.

## 6. Honest limits

- Captures are from the Editor at 1920 × 1080. Phone layouts (20:9, notches) are designed on the canvas but not yet
  tested on a device.
- Items the brief asks for that the game does not have are not drawn as working. Each comes with its own feature work:
  - Cloudy and Thunderstorm weather;
  - interior and accessory customisation;
  - a driver avatar;
  - vehicle categories other than buses (cars, trucks and the rest are AI traffic, not drivable).

## 7. Stage log

### Stage 1: design system (2026-12-20, branch `ui-stage1-kit`): done in the Editor

Approved 2026-12-20: the direction, keeping uGUI, and the font download.

**Fonts.** Barlow Condensed (Medium, SemiBold, Bold) and Inter, OFL. They are in `Assets/BharatBus/Fonts/` with
`FONTS.md` (sources and sha256) and the OFL texts, and are credited in `Docs/CREDITS.md`. Inter is the variable file;
Unity uses its Regular instance (bold text uses Unity's font style).

**Code** (`Assets/BharatBus/Scripts/UI/Kit/`):
- `UiTheme`: tokens in `Resources/UI/UiTheme.asset`, with defaults if the asset is missing. Also a reduced-motion
  preference.
- `UiKit`:
  - canvas with a safe-area root;
  - layout helpers;
  - generated 9-slice rounded shapes;
  - panels and text styles;
  - primary, secondary, ghost and danger buttons;
  - stepper, switch, slider, tabs, progress bar, card;
  - confirmation dialog and toast (topmost overlay, unscaled time, Cancel selected first for keyboard and gamepad);
  - press feedback.
- `SafeAreaFitter`: follows `Screen.safeArea`, re-applies on change, and can be simulated for tests.
- Existing screens are unchanged. Each one moves onto the kit in its own stage.

**Tests:** `Tools/Tests/UiKitTests.cs`, 15/15 (in the gate). Menu 15/15, Accessibility 9/9 and Settings panel 11/11 pass
unchanged, with 0 console errors.

**Evidence:** in `production/qa/evidence/ui-stage1_2026-12-20/`:
- the component sheet rendered by the game (`UiKitSheet.cs`) at 1920 × 1080 and 2400 × 1080;
- the confirmation dialog and toast over it.

Two defects found in those captures were fixed: a stretched slider knob, and the dialog drawn under other canvases.

**Known gaps:**
- **No localisation system:** UI strings are English literals, as in the existing screens. That needs its own task.
- **Icons:** icons are text glyphs (‹ › ◀ ▶) until a CC0 or project-made icon set is added.

### Stage 2: main menu / title (2026-12-20, branch `ui-stage2-title`): done in the Editor

`TitleMenu` keeps its behaviour, API and `TitleCanvas/TitlePanel` names; only its look changed.

**Layout:**
- **Left column:** the brand, **CONTINUE** (the one mint primary action, with the duty and level under it), Routes &
  shifts, Free drive, Vehicles & garage, Settings and Quit. There is no Driver profile button, because the game has no
  such screen yet.
- **Driver chip (top right):** level, title, XP and money from the save. The money turns red when the balance is
  negative.
- **Next-duty card (bottom right):** the shift title, the selected vehicle's name and length (built-in or mod), route
  length and stop count from the scene, and the plan's weather and time.
- **Backdrop:** the live 3D scene with the orbiting camera, darkened at the left and bottom. Credits and version
  (`Application.version`) run along the bottom.

**Fixed while building it:**
- The panels' own in-game opener buttons (GARAGE, II, SHIFTS, SETTINGS) showed over the title. They now hide while
  the title shows and come back on Drive.
- The shading curve used `Mathf.SmoothStep`, which is not GLSL smoothstep.

**Tests:**

| Suite | Result |
|---|---|
| `TitleScreenTests` (new, in the gate) | 6/6 |
| MenuTests | 15/15 |
| AccessibilityTests (text overflow on the title) | 9/9 |
| UiKitTests | 15/15 |

Console errors: 0.

**Evidence:** `production/qa/evidence/ui-stage2_2026-12-20/`: `before_title.png`, then
`title_1920x1080.png`, `title_2400x1080.png` and `title_1280x720.png`.

**Known issue (camera polish stage):** the title's orbit camera passes through station lamp posts
(`title_1280x720.png`).

### Stage 3: vehicles showroom / garage (2026-12-20, branch `ui-stage3-showroom`): done in the Editor

`GarageMenu` keeps every action unchanged: drive, built-in bus, remove, paint, service, import, rescan, and the Android
picker. Its look was rebuilt on UiKit.

**Live 3D showroom.** The empty preview box is gone. `ShowroomCamera` frames the real bus that is loaded in the scene:
- views: Front ¾, Side, Rear, and Cockpit (the bus camera's own cabin view);
- drag to orbit, pinch or wheel to zoom;
- unscaled time, so it works while the game is paused;
- it stops short of obstacles on every layer;
- it gives the bus camera back exactly as it was.

The Side preset shows the driver's side, because at the ISBT bay the platform canopy, which has no collider, blocks the
door side. A vehicle that is selected but not loaded shows its preview picture, if the mod has one, or "Shown live once
loaded".

**Layout:**
- the vehicle cards scroll sideways (name, BUILT-IN / IMPORTED / DRIVING kicker, length and seats);
- the details column holds the kind, the name, spec cards (size, axles, seats, powertrain from the vehicle's own data),
  a condition line, the paint row, Service / Import / Rescan / Remove, and the HRTC bus and DRIVE THIS BUS actions;
- the driving HUD and all opener buttons hide while the garage is open.

**Tests:**
- `ShowroomTests` (new, in the gate): 8/8.
- BuiltInBusTests and PowertrainTests now read the details from `GarageMenu.Details` and the cards' texts instead of
  the old free-text box; what they check is unchanged.
- Full gate: 28 suites, 0 failing, console errors 0.

**Evidence:** `production/qa/evidence/ui-stage3_2026-12-20/`:
- `before_garage.png`;
- `showroom_view0..3.png` (front ¾, side, rear, cockpit);
- `showroom_2400.png` (20:9);
- `tests_graphics.txt`.

**Known:** street lamp posts have no colliders, so one can still stand in front of the bus in a view; free orbit gets
around it.

### Stage 4: settings (2026-12-20, branch `ui-stage4-settings`): done in the Editor

`GameSettingsPanel` was rebuilt on UiKit with five categories (Graphics, Audio, Controls, Gameplay & navigation,
Accessibility). The `Rows` / `Step` API and every earlier row are kept. Every row drives the real system.

**Graphics overrides** (approved 2026-12-20; saved in the new `SaveData.graphics` field, and older saves load with no
overrides):
- render scale, shadow distance, anti-aliasing (FXAA, MSAA 2× or 4×), bloom, SSAO, vegetation density, and a 30/60 fps
  limit for phones;
- `MobileQuality.Effective(profile, overrides)` is pure, so with no overrides the values are exactly the profile's;
- overrides preview live and are marked "custom";
- **Apply** saves and makes the values the new starting point; **Revert** returns to the opened or last-applied
  values; Close keeps and saves;
- choosing a profile clears the overrides.

**New rows for things that already worked:**
- **Audio:** bus and engine, environment, and interface volumes. These save fields were already read live by
  `BusAudioManager`. Music has no source, so it stays hidden.
- **Gameplay & navigation:** minimap, map orientation (applied to the live minimap).
- **Accessibility:** reduced motion (UiTheme).

**Restore defaults** asks first and does not touch career, money or vehicles. The keyboard-keys button shows on desktop
only.

**Shared fixes:**
- `HudHider` (new) hides the driving HUD and the opener buttons under full-screen menus; settings and the garage both
  use it.
- Disabled buttons are grey: alpha alone still read as active in linear colour.

**Tests:** SettingsPanelTests extended from 11 to 17 checks:
- the earlier "ten rows" count is replaced by a check that every earlier row is present and every category has rows;
- new checks: overrides change the URP asset at once, Revert, Apply, toggles, profile clearing, Restore defaults, and
  the category tabs.

Full gate: 29 suites, 0 failing, console errors 0.

**Evidence:** `production/qa/evidence/ui-stage4_2026-12-20/`:
- `before_settings.png`;
- `settings_0..4_*.png` (every category) and `settings_0b_Graphics_custom.png`;
- `settings_2400.png`;
- `tests_graphics.txt`.

### Stage 5: routes & conditions (2026-12-20, branch `ui-stage5-routes`): done in the Editor

`ShiftSelectPanel` was rebuilt as the routes screen. Its API is kept: `Open`, `Close`, `SetTab`, `Choose`, `RowStates`,
`OnChosen` and `LevelSource`.

**Layout:**
- **Left:** Career / Free drive tabs and the shift cards (title, the shift's conditions, and a LOCKED · LEVEL n /
  DRIVING NOW / SELECTED tag). Tapping a card selects it; it no longer starts the shift.
- **Middle:**
  - a north-up map drawn from the scene's real `RoutePath` and every `BusStop`, using the new `UiLine` graphic (no
    texture, no online map);
  - start and end elevations from the route surface plus the navigation elevation datum (1,345 m and 705 m);
  - an elevation profile in driving order;
  - descent or climb, and length and stop count.
- **Right:**
  - the shift's own weather, time and crowds (conditions belong to the shift; free drive offers every combination);
  - the required level (or "Open in free drive") and whether the shift is scored;
  - START DUTY, which is disabled with the level shown when the shift is locked, and reads RESTART THIS DUTY for the
    current one.

The HUD hides while the screen is open.

**Tests:**

| Suite | Result |
|---|---|
| `RoutesScreenTests` (new, in the gate) | 8/8 |
| ShiftTests | 14/14 |
| CareerTests | 15/15 |
| MenuTests | 15/15 |
| AccessibilityTests | 9/9 |

Console errors: 0. The full gate was not rerun: the change is contained in the routes screen plus `UiLine`.

**Evidence:** `production/qa/evidence/ui-stage5_2026-12-20/`: `before_shifts.png`, `routes_career.png`,
`routes_free_night.png` (a reverse shift), `routes_2400.png` and `tests_rerun.txt`.

### Stage 6: pause & confirmations (2026-12-20, branch `ui-stage6-pause`): done in the Editor

- `PauseMenu` rebuilt on UiKit. Opening it pauses the simulation and hides the driving HUD and the opener buttons (`HudHider`); Resume puts back exactly what was hidden and unpauses.
- **Left:** "DUTY PAUSED", the shift title, career / free-drive status, then RESUME (primary, 112 px), Settings, Restart duty, and End duty (danger style).
- **Right, "Trip so far":** live game data only.
  - Route progress and km to go, and the next stop with its distance (`NavigationManager`).
  - Passengers boarded, on board now, fares + tips, stops served and average ride comfort (`PassengerManager`).
  - Collisions and speeding seconds (`TripRecorder`).
- **Confirmations:** Restart duty and End duty open `UiKit.Confirm` with Cancel selected by default. The dialog text says what is lost (career: no XP or bonus; money already earned stays). Esc / P while the dialog is up closes only the dialog.
- **API kept:** `Toggle`, `Resume`, `OpenSettings`, `RestartDuty`, `MainMenuButton`. The last two still act immediately (MenuTests 11/12); the on-screen buttons call `RequestRestart` / `RequestEndDuty`.
- **Left out on purpose:** camera and route-map buttons from the proposal.
  - The chase camera smooths with game time, so changing view while paused would show nothing until resume.
  - The full map lives in the hidden HUD.
  - Both come back with the HUD stage (7) if they can be made real; no fake controls.
- **Evidence** (`production/qa/evidence/ui-stage6_2026-12-20/`): `pause_1920.png`, `pause_2400.png`, `pause_confirm_end.png`, `pause_tests.txt`, `tests_rerun.txt`.
- **Tests (Editor):** console errors 0 for each suite.

  | Suite | Result |
  |---|---|
  | New PauseScreenTests (added to `run_all.sh`) | 7/7 |
  | Menu | 15/15 |
  | Accessibility (150 % overflow includes the pause screen) | 9/9 |
  | Showroom | 8/8 |
  | Title | 6/6 |

  No full gate was run for this stage.
- **Not tested:** on a phone (stage 9).

### Stage 7: HUD & mobile controls (2026-12-21, branch `ui-stage7-hud`): done in the Editor

Follows the approved HUD proposal (design canvas, "Driving HUD"). The four HUD canvases and the touch canvas now share one look (UiKit glass panels, mint accent, Barlow/Inter) and every element sits inside the safe area.

**Cluster, top left** (`SystemsGauges`, now the whole cluster; the scene's old dash card is hidden, MobileDash keeps its toast):
- speed, gear (amber in reverse), the posted limit (red when more than 2 km/h over), the RPM bar and the gradient;
- lamps: retarder, left/right indicators (blink with the bus lights), headlights, parking brake;
- air / fuel / coolant gauges.

**Navigation, top centre and right column** (`NavigationHUD`):
- The theme palette replaces the old blue accent; the map keeps its own cartographic colours.
- The 300 px minimap and the route card (destination, km, ETA, progress) form a column at the right edge of the safe area, 400 units above the bottom so they clear the pedals.
- The full map is unchanged.
- The next-stop line moved to the passenger card, so it is no longer shown twice.

**Passenger card, top right** (`PassengerPanel`):
- passengers / capacity and comfort, with its bar;
- the next stop with its distance, waiting and getting-off counts;
- the balance (red, with no invented explanation, when negative).
- The stop hint moved to the top centre, under the navigation card.
- The trip summary / results screen is not restyled yet (stage 8).

**Pause button:** an 88 px glass button with two bars. It is the only item left in the top row.
- GARAGE, SHIFTS and SETTINGS no longer show while driving. The pause menu gained Vehicles & garage, Routes & shifts and Reset to road; Reset asks first because it counts as a collision.
- The pause menu steps aside while a screen it opened is showing; the garage canvas sits below it.
- The title, keys and the screens' own APIs are unchanged.

**Touch controls** (`HudTouchLayout`, new): restyles and places the Android builder's scene controls at runtime. Their components and wiring are untouched, and the scene file is not modified.
- **Bottom left:** the steering wheel (360 px) or the arrows or the tilt hint; next to it ◀ ▶ / HORN / DOORS in an 88 px grid.
- **Bottom right:** the BRAKE (176 × 220) and ACCEL (148 × 300, mint) pedals, and a grid of LIGHTS / HAZARD / CAMERA / ENGINE / P BRAKE.
- **Lit state:** switches light up (solid mint, dark text) from the real state: headlights, hazard, indicators (blinking), engine running, doors open, parking brake held.
- **Removed from the HUD:** RESET, GFX and steering mode. The pause menu and Settings have them.

**Not built, and why:** WIPERS and a D / N / R selector from the proposal have no function in the game (the gearbox is automatic; there are no wipers), so they are left out rather than faked. The proposal's round minimap stays a rounded square: masking the vector map is a separate change.

**Evidence** (`production/qa/evidence/ui-stage7_2026-12-21/`):

| Capture | What it shows |
|---|---|
| `before_touch_2400.png` | the old touch layout, with overlaps |
| `hud_1920.png`, `hud_2400.png` | desktop |
| `hud_touch_1920.png`, `hud_touch_2400.png` | touch controls on |
| `hud_touch_cutout_2400_*.png` | simulated 20:9 cut-out and gesture bar, headlights on |
| `pause_stage7_2400.png` | the pause menu |

**Tests (Editor):**
- New `HudTests`: 8/8, added to `run_all.sh`. With the touch controls on and a simulated cut-out, all 18 HUD items are inside the safe area, with no overlaps, and every touch target is at least 88 units.
- `PassengerPanelTests` and `ShowroomTests` were updated for the new card text and the single opener.
- Full gate (`run_all.sh --graphics`, Editor only, `tests_graphics.txt`): 32 suites, 30 PASS, 2 FAIL, console errors 0.
  - Menu 08/09 failed: the test found the pause button by its text "II", and the stage 7 button is an icon with no text (09 failed because of 08). `MenuTests.ButtonIn` now also matches the object name. The button itself was working (HudTests 02 presses it).
  - Navigation "marker matches bus" failed once: max 2.54 px against the 2 px limit, over 12,990 driving frames. The map and marker code were not changed in this stage. On the rerun it passed; the limit was not changed.
  - Rerun after the fix (`tests_rerun_after_gate.txt`): Menu 15/15, Navigation 30/30, console errors 0.
  - Open: the navigation marker check may fail on slow Editor frames. Watch it in later gates.
- Not tested: on a phone (stage 9).

## Stage 8 log: motion and polish (2026-12-21, branch `ui-stage8-polish`)

Editor only. Evidence: `production/qa/evidence/ui-stage8_2026-12-21/`.

1. **Title orbit camera** (`TitleMenu.Update`). It used to pass through poles, roofs and trees. It now sphere-casts from above the bus, pulls in at once when something is in the way and eases back out. With reduced motion it holds still. `TitleScreenTests` 07/08: over one full turn, 50 of 269 frames pulled in, the bus was never hidden, the camera was never inside an object.
   - Limit: a pole near the camera can still cross the edge of the picture; the check only covers the line to the bus.
2. **Trip summary and results** (`PassengerPanel.BuildSummary`). Rebuilt on UiKit: a sheet over a scrim, route as the title, distance and time under it, "Your trip" and "Score" columns, gold for progression, "Continue driving" and "Next shift" at 88 units. The sheet fits the safe area (narrower on 4:3). It fades in. Same data, test hooks and button names. Money popups use the theme font.
   - Screenshots `summary_*.png` show the screen opened without a real trip (zeros on the left) with the fixed test results from `TripResultsTests`.
3. **Loading screen** (`SceneLoader`). The scene had no loader, so restart duty and shift changes froze the last frame during the reload. The loader now builds itself in code after the first scene loads (sort order 3000, DontDestroyOnLoad), fades in before the load and out after, and shows the title, the real load progress and a tip.
   - Tips only describe things the game does. The cows-and-monkeys tip was dropped: `AnimalAI` exists but no animals are placed in the Kangra scene.
   - `LoadingScreenTests` (new, 3 checks) does a real reload of the scene.
4. **Screen fades** (`UiFade.Open`). Routes, settings, garage and the title fade in on open (screen time 0.28 s, unscaled, instant with reduced motion). Closing stays instant so the next screen and the HUD come back at once. `UiKitTests` 16.

Not done in this stage: the round minimap (deferred), localisation (no system yet; strings are English and hard-coded).

Tests before the gate (Editor, console errors 0): UiKit 16/16, Title 8/8, Routes 8/8, Showroom 8/8, Settings 17/17, Menu 15/15, Accessibility 9/9, Pause 7/7, Trip results 10/10, Passenger panel 6/6, Loading screen 3/3.

Full gate (`run_all.sh --graphics`, Editor only, `tests_graphics.txt`): 33 suites, 33 PASS, console errors 0. The navigation marker check that failed once in the stage 7 gate passed. Not tested: on a phone (stage 9).

## Stage 9 log: Android build (2026-12-21, branch `ui-stage9-android`), PARTIAL

- APK built with `AndroidBuilder.BuildMenu` (IL2CPP ARM64): `~/Downloads/BharatBusSimulator.apk`, 452,198,413 bytes (the 2026-12-14 build, before the UI work, was 440,205,831 bytes and is kept as `BharatBusSimulator_2026-12-14.apk`).
- `aapt dump permissions`: only `com.bharatbus.simulator.DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION` (added by Android itself). **No INTERNET permission.**
- Builder bug found and fixed: `ApplyAndroidTextureSettings` raised `road_wear_v2.png` from its deliberate Android cap of 1024 (P1-06) to 2048 on every build. It now keeps a smaller Android cap that is already set. Rebuilt; the cap stays 1024.
- The build prepared the scene again (touch controls rebuilt, 22 texture overrides: traffic textures that were uncompressed on Android are now ASTC 6×6; reflection probes get Android overrides). UI suites on the prepared scene (Editor, console errors 0): HUD 8/8, Menu 15/15, Accessibility 9/9, Title 8/8, Pause 7/7, Passenger panel 6/6, Loading screen 3/3.
- **Not done: on a phone.** No Android device was connected (`adb devices` empty). HUD and touch controls on a real screen, safe areas around a real cut-out, touch comfort, loading time and frame rate are UNMEASURED.
