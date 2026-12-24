#!/usr/bin/env bash
# Bharat Bus Simulator regression runner (project.yaml commands.test / build / smoke).
# Drives the OPEN Unity editor through the Unity Pipeline CLI. EDITOR results only — not Android device results.
#   bash Tools/Tests/run_all.sh                 all Editor suites (visual, coach physics, navigation, nav audio, settings, mod loader, mod driving)
#   bash Tools/Tests/run_all.sh --route         ... plus the full 18.15 km Kangra route autopilot (~30 min)
#   bash Tools/Tests/run_all.sh --smoke         fast subset: visual + mod package tests, console errors
#   bash Tools/Tests/run_all.sh --graphics      subset without the driving suites: mod package, visual, coach physics, navigation, nav audio, settings
#   bash Tools/Tests/run_all.sh --traffic       after a traffic vehicle or traffic material change: vehicle pipeline + the four traffic suites
#   bash Tools/Tests/run_all.sh --only 'name|file|Class.Entry|[json args]' ...   named Play suites only, each in a fresh Play Mode, with the save guard
#   bash Tools/Tests/run_all.sh --build-android AndroidBuilder build + APK permission and content checks
# Exit 0 only when every suite that ran reported 0 failures (a suite that could not run counts as a failure).
set -u
cd "$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)" || { echo "NOT RUN: cannot find the project root"; exit 2; }
U=${UNITY_CLI:-$HOME/.unity/bin/unity}
AAPT=/Applications/Unity/Hub/Editor/6000.0.85f2/PlaybackEngines/AndroidPlayer/SDK/build-tools/36.0.0/aapt
EX=$PWD/Examples/VehicleMods/example_midi_coach
mode=${1:-all}; fail=0; ran=0
log() { echo "$*"; }
suite() {   # name file entry [args]
  local name=$1 file=$2 entry=$3 args=${4:-}
  local out; ran=$((ran+1))
  if [[ -n $args ]]; then out=$($U command script run --file $file --entry $entry --args "$args" --timeout ${SUITE_TIMEOUT:-3600} 2>&1)
  else out=$($U command script run --file $file --entry $entry --timeout ${SUITE_TIMEOUT:-3600} 2>&1); fi
  local res=$(printf "%s\n" "$out" | grep -m1 -E "^result:" | cut -c9-)
  if [[ -z $res ]]; then log "NOT RUN  $name: $(printf "%s\n" "$out" | grep -m1 -i -E 'error|exception' | cut -c1-200)"; fail=$((fail+1)); return; fi
  if printf "%s\n" "$res" | grep -q -E "(^| )0 (FAIL|failed)|^PASS"; then log "PASS     $name: $res"; else log "FAIL     $name: $res"; failure_details "$out"; fail=$((fail+1)); fi
}
# Each failing check with the detail lines that follow it (before/after diffs), until the next check line.
failure_details() {
  printf "%s\n" "$1" | awk '/(PASS|FAIL) /{show = ($0 ~ /FAIL /)} show && n < 60 {print "         " $0; n++}'
}
# Play-mode suites each start from a freshly entered Play Mode, so no suite inherits another's state.
# Waits for the editor to REPORT the wanted state (fixed sleeps raced with slow play-mode exits: a suite then started in
# Edit Mode and its objects were destroyed when the queued Play Mode began).
editor_state() { $U command editor status 2>&1 | grep -m1 "^status:" | awk '{print $2}'; }
wait_state() {   # wanted state, seconds
  local want=$1 t=0
  while (( t < $2 )); do [[ $(editor_state) == "$want" ]] && return 0; sleep 2; t=$((t+2)); done
  return 1
}
fresh_play() {
  $U command editor.playmode stop >/dev/null 2>&1
  wait_state ready 90 || { log "NOT RUN: editor did not leave Play Mode"; return 1; }
  check_save
  $U command console clear >/dev/null 2>&1
  $U command editor.playmode start >/dev/null 2>&1
  wait_state playing 90 || { log "NOT RUN: editor did not enter Play Mode"; return 1; }
  sleep 12   # scene start-up (terrain, navigation data, quality profile)
  # suites stay deterministic: clear weather held (AutoWeatherTests hands it back); traffic off (TrafficTests turns it on itself); automatic gear selection on, because they drive with the pedals only (GearTests covers manual); the engine started, in the game the player does that (EngineStartTests)
  $U command script eval 'BharatBus.TitleMenu.Dismiss(); BharatBus.DayNightWeather.I?.SetWeather(BharatBus.DayNightWeather.Weather.Clear, true); BharatBus.BusController.OverrideGearAssist(true); BharatBus.BusController.StartEngineOnLoad(true); UnityEngine.Object.FindFirstObjectByType<BharatBus.BusController>()?.StartEngine(); BharatBus.TrafficSpawner.SetDensity(BharatBus.TrafficSpawner.Density.Off); UnityEngine.Object.FindFirstObjectByType<BharatBus.BusController>()?.Select(BharatBus.BusController.Selector.D); return 1;' --timeout 120 >/dev/null 2>&1
  sleep 8   # P6-01: the title held the scene paused until now; let the engine start-up and ambience settle
  [[ $(editor_state) == playing ]]
}
$U command editor status >/dev/null 2>&1 || { echo "NOT RUN: Unity editor not reachable (open the project in Unity 6000.0.85f2)"; exit 2; }

if [[ $mode == --build-android ]]; then
  $U command script eval 'UnityEditor.SceneManagement.EditorSceneManager.SaveOpenScenes(); BharatBus.EditorTools.AndroidBuilder.BuildMenu(); return "build done";' --timeout 3600 >/dev/null 2>&1
  r=$(grep -a "\[Android\] BUILD" ~/Library/Logs/Unity/Editor.log | tail -1); log "$r"
  apk=$HOME/Downloads/BharatBusSimulator.apk; log "APK $(stat -f '%z bytes %Sm' $apk)"
  perms=$($AAPT dump permissions $apk); printf "%s\n" "$perms"
  if printf "%s\n" "$perms" | grep -q -E "permission.INTERNET|_EXTERNAL_STORAGE|READ_MEDIA"; then log "FAIL permissions: network or storage permission present"; exit 1; fi
  printf "%s\n" "$r" | grep -q SUCCEEDED || exit 1
  log "PASS build: no INTERNET / storage permission"; exit 0
fi

if [[ $mode != --only ]]; then
$U command console clear >/dev/null 2>&1
$U command script run --file Tools/Tests/ModLoaderTests.cs --entry ModLoaderTests.Run --args "[\"$EX\"]" --timeout 900 >/tmp/bbs_mod_run.txt 2>&1
res=$(grep -m1 "^result:" /tmp/bbs_mod_run.txt | cut -c9-); ran=$((ran+1))
if [[ $res == *" 0 failed"* ]]; then log "PASS     mod package tests (Edit Mode): $res"; else log "FAIL     mod package tests: ${res:-not run}"; grep "FAIL " /tmp/bbs_mod_run.txt | head; fail=$((fail+1)); fi
$U command script run --file Tools/Tests/JunctionHeightTests.cs --entry JunctionHeightTests.Run --timeout 300 >/tmp/bbs_jh_run.txt 2>&1
res=$(grep -m1 "^result:" /tmp/bbs_jh_run.txt | cut -c9-); ran=$((ran+1))
if [[ $res == *" 0 FAIL"* ]]; then log "PASS     junction height tests (Edit Mode): $res"; else log "FAIL     junction height tests: ${res:-not run}"; grep "FAIL " /tmp/bbs_jh_run.txt | head; fail=$((fail+1)); fi

suite "vehicle pipeline tests (Edit Mode)" Tools/Tests/VehiclePipelineTests.cs VehiclePipelineTests.Run
suite "ground draw tests (Edit Mode)" Tools/Tests/GroundDrawTests.cs GroundDrawTests.Run
fi

# Save guard: suites that complete a trip are scored by TripRecorder and saved (P4-03). Snapshot the Editor's real save
# before the Play suites and restore it at the end; name any suite after which the career part of the save changed.
SG_EVAL() { $U command script eval "$1" --timeout 120 2>/dev/null | tail -1; }
save_career() { SG_EVAL 'var s = UnityEngine.PlayerPrefs.GetString("bharatbus_save_v1", ""); int i = s.IndexOf("\"careerXp\""), j = s.IndexOf("\"bestScores\""); return i < 0 || j < i ? "none" : s.Substring(i, j - i);'; }
save_snapshot() { SG_EVAL 'BharatBus.SaveData.Save(); UnityEngine.PlayerPrefs.SetString("bharatbus_gate_snapshot", UnityEngine.PlayerPrefs.GetString("bharatbus_save_v1", "")); UnityEngine.PlayerPrefs.SetString("bharatbus_gate_snapshot_backup", UnityEngine.PlayerPrefs.GetString("bharatbus_save_v1_backup", "")); UnityEngine.PlayerPrefs.Save(); return "ok";'; }
save_restore() { SG_EVAL 'if (!UnityEngine.PlayerPrefs.HasKey("bharatbus_gate_snapshot")) return "no snapshot"; UnityEngine.PlayerPrefs.SetString("bharatbus_save_v1", UnityEngine.PlayerPrefs.GetString("bharatbus_gate_snapshot")); var b = UnityEngine.PlayerPrefs.GetString("bharatbus_gate_snapshot_backup", ""); if (b == "") UnityEngine.PlayerPrefs.DeleteKey("bharatbus_save_v1_backup"); else UnityEngine.PlayerPrefs.SetString("bharatbus_save_v1_backup", b); UnityEngine.PlayerPrefs.DeleteKey("bharatbus_gate_snapshot"); UnityEngine.PlayerPrefs.DeleteKey("bharatbus_gate_snapshot_backup"); UnityEngine.PlayerPrefs.Save(); BharatBus.SaveData.Load(); return "restored";'; }
prev_suite=""; career0=""
check_save() {   # after a Play session ended (exiting Play saves the game): did the previous suite change the career save?
  [[ -z $prev_suite || -z $career0 ]] && return 0
  local c=$(save_career); [[ $c == "$career0" ]] && return 0
  log "         SAVE CHANGED after $prev_suite: ${c:0:80} (was ${career0:0:80})"; fail=$((fail+1)); career0=$c
}
errs_total=0
console_errors() { $U command console status 2>&1 | grep -o '"consoleErrors":[0-9]*' | cut -d: -f2; }
play_suite() {
  if ! fresh_play; then ran=$((ran+1)); fail=$((fail+1)); log "NOT RUN  $1: could not start a fresh Play Mode"; return; fi
  suite "$@"; prev_suite=$1; local e=$(console_errors); errs_total=$((errs_total + ${e:-1}))
  if [[ ${e:-1} != 0 ]]; then   # name the suite that left errors, with the first message
    log "         console errors after $1: ${e:-unknown}: $($U command console get --level error 2>/dev/null | grep -o '"message":"[^"]*' | head -1 | cut -c12-200)"
  fi
}
$U command editor.playmode stop >/dev/null 2>&1; wait_state ready 90; [[ $(save_snapshot) == ok ]] && career0=$(save_career) || log "         save snapshot failed: the Editor save is not protected in this run"
if [[ $mode == --only ]]; then
  shift; for spec in "$@"; do IFS="|" read -r n f e a <<< "$spec"; play_suite "$n" "$f" "$e" "$a"; done
elif [[ $mode == --traffic ]]; then
  play_suite "traffic tests" Tools/Tests/TrafficTests.cs TrafficTests.Run
  play_suite "living traffic tests" Tools/Tests/LivingTrafficTests.cs LivingTrafficTests.Run
  play_suite "traffic merge tests" Tools/Tests/TrafficMergeTests.cs TrafficMergeTests.Run
  play_suite "traffic lamp tests" Tools/Tests/TrafficLampTests.cs TrafficLampTests.Run
  play_suite "traffic rider tests" Tools/Tests/TrafficRiderTests.cs TrafficRiderTests.Run
  fresh_play && $U command script run --file Tools/Graphics/VehiclePerfAB.cs --entry VehiclePerfAB.Run --args '["Hatchback2","HatchSmallA"]' --timeout 200 2>&1 | grep -E "EDITOR|batches|NOT RUN|rror"
else
  play_suite "bus visual tests" Tools/Tests/BusVisualTests.cs BusVisualTests.Run
fi
if [[ $mode != --smoke && $mode != --traffic && $mode != --only ]]; then
  play_suite "coach physics tests" Tools/Tests/CoachPhysicsTests.cs CoachPhysicsTests.Run
  play_suite "navigation tests" Tools/Tests/NavigationTests.cs NavigationTests.Run '[3]'
  play_suite "navigation audio tests" Tools/Tests/NavAudioTests.cs NavAudioTests.Run
  play_suite "settings panel tests" Tools/Tests/SettingsPanelTests.cs SettingsPanelTests.Run '[""]'
  play_suite "road wear tests" Tools/Tests/RoadWearTests.cs RoadWearTests.Run
  play_suite "weather cabin tests" Tools/Tests/WeatherCabinTests.cs WeatherCabinTests.Run '[""]'
  play_suite "automatic weather tests" Tools/Tests/AutoWeatherTests.cs AutoWeatherTests.Run
  play_suite "vegetation tests" Tools/Tests/VegetationTests.cs VegetationTests.Run
  play_suite "traffic tests" Tools/Tests/TrafficTests.cs TrafficTests.Run
  play_suite "people tests" Tools/Tests/PeopleTests.cs PeopleTests.Run '[""]'
  play_suite "ambience tests" Tools/Tests/AmbienceTests.cs AmbienceTests.Run
  play_suite "passenger tests" Tools/Tests/PassengerTests.cs PassengerTests.Run
  play_suite "passenger panel tests" Tools/Tests/PassengerPanelTests.cs PassengerPanelTests.Run
  play_suite "systems tests" Tools/Tests/SystemsTests.cs SystemsTests.Run
  play_suite "shift tests" Tools/Tests/ShiftTests.cs ShiftTests.Run
  play_suite "career tests" Tools/Tests/CareerTests.cs CareerTests.Run
  play_suite "trip results tests" Tools/Tests/TripResultsTests.cs TripResultsTests.Run
  play_suite "paint tests" Tools/Tests/PaintTests.cs PaintTests.Run
  play_suite "built-in bus tests" Tools/Tests/BuiltInBusTests.cs BuiltInBusTests.Run
  play_suite "condition tests" Tools/Tests/ConditionTests.cs ConditionTests.Run
  play_suite "powertrain tests" Tools/Tests/PowertrainTests.cs PowertrainTests.Run "[\"$EX\"]"
  play_suite "route tests" Tools/Tests/RouteTests.cs RouteTests.Run
  play_suite "menu tests" Tools/Tests/MenuTests.cs MenuTests.Run
  play_suite "accessibility tests" Tools/Tests/AccessibilityTests.cs AccessibilityTests.Run
  play_suite "living traffic tests" Tools/Tests/LivingTrafficTests.cs LivingTrafficTests.Run
  play_suite "traffic merge tests" Tools/Tests/TrafficMergeTests.cs TrafficMergeTests.Run
  play_suite "traffic lamp tests" Tools/Tests/TrafficLampTests.cs TrafficLampTests.Run
  play_suite "traffic rider tests" Tools/Tests/TrafficRiderTests.cs TrafficRiderTests.Run
  play_suite "ui kit tests" Tools/Tests/UiKitTests.cs UiKitTests.Run
  play_suite "title screen tests" Tools/Tests/TitleScreenTests.cs TitleScreenTests.Run
  play_suite "showroom tests" Tools/Tests/ShowroomTests.cs ShowroomTests.Run
  play_suite "routes screen tests" Tools/Tests/RoutesScreenTests.cs RoutesScreenTests.Run
  play_suite "pause screen tests" Tools/Tests/PauseScreenTests.cs PauseScreenTests.Run
  play_suite "HUD tests" Tools/Tests/HudTests.cs HudTests.Run
  play_suite "cockpit tests" Tools/Tests/CockpitTests.cs CockpitTests.Run
  play_suite "air brake tests" Tools/Tests/AirBrakeTests.cs AirBrakeTests.Run
  play_suite "workshop tests" Tools/Tests/WorkshopTests.cs WorkshopTests.Run
  play_suite "garage cockpit tests" Tools/Tests/GarageCockpitTests.cs GarageCockpitTests.Run
  play_suite "engine start tests" Tools/Tests/EngineStartTests.cs EngineStartTests.Run
  play_suite "gear tests" Tools/Tests/GearTests.cs GearTests.Run
  play_suite "rollover tests" Tools/Tests/RolloverTests.cs RolloverTests.Run
  play_suite "Volvo drive tests" Tools/Tests/VolvoDriveTests.cs VolvoDriveTests.Run
  play_suite "lights and wipers tests" Tools/Tests/LightsWipersTests.cs LightsWipersTests.Run
  play_suite "vehicle audio tests" Tools/Tests/VehicleAudioTests.cs VehicleAudioTests.Run
  play_suite "horn tests" Tools/Tests/HornTests.cs HornTests.Run
  play_suite "mirror tests" Tools/Tests/MirrorTests.cs MirrorTests.Run
  play_suite "dash map tests" Tools/Tests/DashMapTests.cs DashMapTests.Run
  play_suite "loading screen tests" Tools/Tests/LoadingScreenTests.cs LoadingScreenTests.Run   # last: reloads the scene
  [[ $mode != --graphics ]] && play_suite "mod driving tests" Tools/Tests/ModLoaderTests.cs ModLoaderTests.Drive "[\"$EX\"]"
  [[ $mode == --route ]] && SUITE_TIMEOUT=5400 play_suite "full Kangra route" Tools/Tests/RouteDrive.cs RouteDrive.Run '[60, 18150, 60]'
fi
errs=$errs_total
$U command editor.playmode stop >/dev/null 2>&1; wait_state ready 90
check_save
[[ -n $career0 ]] && log "Editor save: $(save_restore) (snapshot taken before the Play suites)"
log "console errors: ${errs:-unknown}"; [[ ${errs:-1} == 0 ]] || fail=$((fail+1))
log "== $ran suites run, $fail failing (Editor only)"
exit $(( fail > 0 ))
