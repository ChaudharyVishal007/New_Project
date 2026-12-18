# Title Menu, Pause Menu and First-Run Tips (P6-01)

Status: **APPROVED 2026-12-18** by the user: a title overlay inside the Kangra scene (no second scene), first-run
tips, and a pause menu with Resume, Restart duty, Settings and Menu.

## 1. Overview

The game opens on a title menu drawn over the Kangra scene: the scene loads once (no extra scene, no second load on
Android) and a slow camera circles the bus at Dharamshala ISBT while the game is paused. From the title the player
starts driving, picks a career or free-drive shift, opens the garage or settings, or quits. During a drive, Esc / P
or a HUD pause button opens a pause menu (Resume, Restart duty, Settings, Menu). On the first drive, six short tip
cards explain the controls; they can be shown again from Settings.

## 2. Player Fantasy

"Clocking in at the depot": the bus is waiting at the ISBT, the valley behind it; one tap and the duty starts. Nothing
in the way of driving, and nothing a new player has to guess.

## 3. Detailed Rules

1. **When the title shows:** on the first load of the scene in an app session, and after **Menu** in the pause menu.
   Not after choosing a shift or restarting a duty (those reload the scene straight into the drive).
2. **While the title shows:** the game is paused (`GameManager.SetPaused(true)`), the driving camera is replaced by a
   slow orbit around the bus (unscaled time), and the HUD is covered.
3. **Title buttons:**
   - **Drive**: closes the title and starts the drive of the current shift (`ShiftPlan.Current`, by default
     Dharamshala → Kangra in career mode).
   - **Career** / **Free drive**: open the SHIFTS panel on that tab; choosing a shift reloads into the drive.
   - **Garage**, **Settings**: open the existing panels; closing them returns to the title.
   - **Quit**: saves and quits (`Application.Quit`; no effect in the Editor).
   The title also shows the driver's level, title and money, and the map-data credits.
4. **Pause menu** (Esc / P on keyboard, a HUD pause button for touch): Resume; Restart duty (reloads the current
   shift); Settings (existing panel); Menu (back to the title; reloads the scene). A career trip left by Restart or
   Menu earns nothing (career GDD §3.2: quitting before arrival gives no XP, bonus or reputation); money already earned
   stays. Esc / P again resumes.
5. **Tips:** six cards on the first drive after the title is closed: steering, pedals and reverse, doors and stops,
   indicators / horn / lights, navigation, garage and shifts. Next / Skip; shown once (stored in `PlayerPrefs`
   `bharatbus_tips_seen_v1`, not in `SaveData`), and again after **Show tips again** in Settings.
6. **Never in the way:** the title, pause menu and tips use the existing UI style (code-built uGUI, legacy font,
   dark panels, mint / gold accents), stay inside the screen at 16:9 to 21:9, and use buttons ≥ 80 px tall at
   1080p reference for touch.

## 4. Formulas

Title camera orbit: `angle(t) = angle0 + 6°/s × t_unscaled`, radius 18 m, height 6 m above the bus, looking at
the bus centre + 1.5 m. No other numeric rules.

## 5. Edge Cases

- A sub-panel open when Drive is pressed: not possible (the title hides while a sub-panel is open).
- Pause pressed while the title, SHIFTS, garage, settings or trip results are open: ignored (those already pause).
- Restart / Menu during a career trip: no XP (rule 4).
- Tips while the pause menu opens: the tips stay; resuming continues them.
- Tests and automation (Editor): `TitleMenu.Dismiss()` closes the title and suppresses the tips for the session, so
  the existing test suites start in the drive as before.

## 6. Dependencies

`GameManager` (pause), `BusInput.OnPause`, `BusCamera` (disabled while the title shows), `ShiftSelectPanel`,
`GarageMenu`, `GameSettingsPanel` (Open / Close / IsOpen; Settings gains Show tips again), `ShiftPlan` /
`SceneLoader` (reloads), `CareerModel` (level line), `TripRecorder` (no XP on leaving: unchanged behaviour).

## 7. Tuning Knobs

| Knob | Value | Safe range | Affects |
|------|-------|------------|---------|
| Orbit speed | 6 °/s | 3 – 12 | calm vs busy title |
| Orbit radius / height | 18 m / 6 m | 14 – 25 / 4 – 10 | how much of the ISBT shows |
| Tip cards | 6 | 4 – 8 | onboarding length |

## 8. Acceptance Criteria

1. A fresh Play / app start shows the title, the game paused, the camera orbiting; Drive starts the drive (unpaused,
   driving camera back).
2. Choosing a shift or Restart duty reloads straight into the drive (no title); Menu in the pause menu shows the
   title again.
3. Career / Free drive / Garage / Settings open their panels from the title and return to it when closed.
4. Esc / P and the HUD pause button open and close the pause menu; the game is paused while it is open.
5. Tips appear on the first drive only, Skip works, Show tips again brings them back.
6. Captures of the title, pause menu and one tip card at 16:9; existing suites pass (console errors 0).
