#!/bin/zsh
# B5M5 physical-device validation helper. Everything is local: adb over USB, no network.
# Usage (phone connected with USB debugging on):
#   Tools/Android/device_validation.sh preflight            device, Android version, SoC, APK permissions
#   Tools/Android/device_validation.sh install              install / update the APK, timed
#   Tools/Android/device_validation.sh launch vulkan|gles   cold start with a forced graphics API; waits for the scene, checks for crashes
#   Tools/Android/device_validation.sh snapshot <label>     screenshot + memory + thermal + recent [DevPerf]/[ModPerf] lines
#   Tools/Android/device_validation.sh pushmod <file>       copy a .vehiclemod into the app's Mods/Incoming (the USB route; then press Rescan in GARAGE)
#   Tools/Android/device_validation.sh mods                 list the managed Mods folder and registry.json on the phone
#   Tools/Android/device_validation.sh session <minutes>    sample FPS, memory, battery and thermal status every 30 s while you drive
#   Tools/Android/device_validation.sh logs                 save the full Unity log of this run
set -u
ROOT=$(cd "$(dirname "$0")/../.." && pwd)
SDK=/Applications/Unity/Hub/Editor/6000.0.85f2/PlaybackEngines/AndroidPlayer/SDK
ADB=$SDK/platform-tools/adb
AAPT=$SDK/build-tools/36.0.0/aapt
APK=${APK:-$HOME/Downloads/BharatBusSimulator.apk}
PKG=com.bharatbus.simulator
ACT=com.unity3d.player.UnityPlayerGameActivity
OUT=${OUT:-$ROOT/Docs/AndroidValidation/$(date +%Y-%m-%d)}
mkdir -p $OUT
LOG=$OUT/report.txt
say() { echo "$*" | tee -a $LOG; }
need_device() { [[ $($ADB get-state 2>/dev/null) == device ]] || { echo "No Android device: connect a phone, enable USB debugging, accept the prompt"; exit 2; } }
unity_log() { $ADB logcat -d -s Unity:V 2>/dev/null; }

case ${1:-help} in
preflight)
  need_device
  say "== preflight $(date '+%F %T')"
  say "device: $($ADB shell getprop ro.product.manufacturer) $($ADB shell getprop ro.product.model) ($($ADB shell getprop ro.product.device))"
  say "android: $($ADB shell getprop ro.build.version.release) (SDK $($ADB shell getprop ro.build.version.sdk)), build $($ADB shell getprop ro.build.display.id)"
  say "soc: $($ADB shell getprop ro.soc.manufacturer) $($ADB shell getprop ro.soc.model) / $($ADB shell getprop ro.board.platform); abi $($ADB shell getprop ro.product.cpu.abi)"
  say "ram: $($ADB shell cat /proc/meminfo | head -1)"
  say "vulkan: $($ADB shell getprop ro.hardware.vulkan) level $($ADB shell pm list features | grep -i 'vulkan.level' | tr '\n' ' ')"
  say "gles: $($ADB shell dumpsys SurfaceFlinger | grep -m1 GLES)"
  say "apk: $APK $(stat -f %z $APK) bytes, $(stat -f '%Sm' $APK)"
  say "apk permissions:"; $AAPT dump permissions $APK | sed 's/^/  /' | tee -a $LOG
  if $AAPT dump permissions $APK | grep -q -E "permission.INTERNET|READ_EXTERNAL|WRITE_EXTERNAL|MANAGE_EXTERNAL|READ_MEDIA"; then say "RESULT permissions: FAIL (network or storage permission present)"; else say "RESULT permissions: PASS (no INTERNET, no storage permission)"; fi
  ;;
install)
  need_device
  s=$(date +%s); r=$($ADB install -r -g $APK 2>&1 | tail -1); e=$(date +%s)
  say "== install: $r in $((e-s)) s"
  say "installed: $($ADB shell dumpsys package $PKG | grep -m1 versionName) ; granted runtime permissions: $($ADB shell dumpsys package $PKG | grep 'granted=true' | tr -s ' ' | tr '\n' ' ')"
  ;;
launch)
  need_device
  api=${2:-vulkan}; flag=-force-vulkan; [[ $api == gles ]] && flag=-force-gles
  $ADB shell am force-stop $PKG; $ADB logcat -c
  say "== launch $api $(date '+%T')"
  say "$($ADB shell am start -W -S -n $PKG/$ACT -e unity "$flag" | grep -E 'Status|TotalTime|WaitTime' | tr '\n' ' ')"
  for i in {1..120}; do unity_log | grep -q "\[DevPerf\] scene" && break; sleep 2; done
  unity_log | grep -E "\[DevInfo\]|\[DevPerf\] scene" | sed 's/^.*Unity *: //' | tee -a $LOG
  pid=$($ADB shell pidof $PKG)
  crash=$($ADB logcat -d -b crash 2>/dev/null | grep -c -E "FATAL|$PKG")
  if [[ -z $pid ]]; then say "RESULT launch $api: FAIL (process not running)"; elif (( crash > 0 )); then say "RESULT launch $api: FAIL (crash buffer has $crash lines)"; $ADB logcat -d -b crash > $OUT/crash_$api.txt;
  elif unity_log | grep -q "\[DevPerf\] scene"; then say "RESULT launch $api: PASS (pid $pid)"; else say "RESULT launch $api: FAIL (scene did not report ready in 240 s)"; fi
  api_used=$(unity_log | grep -o "api [A-Za-z0-9]*" | head -1); say "graphics API in use: ${api_used:-unknown}"
  ;;
snapshot)
  need_device
  label=${2:-snap}
  $ADB exec-out screencap -p > $OUT/$label.png
  say "== snapshot $label $(date '+%T')"
  $ADB shell dumpsys meminfo $PKG | grep -E "TOTAL PSS|TOTAL RSS|Native Heap|Graphics|GL mtrack|EGL mtrack" | sed 's/^/  /' | tee -a $LOG
  say "  battery temp: $(( $($ADB shell dumpsys battery | grep temperature | tr -dc '0-9') / 10.0 )) °C; thermal status: $($ADB shell dumpsys thermalservice 2>/dev/null | grep -m1 'Thermal Status' )"
  unity_log | grep -E "\[DevPerf\] t|\[ModPerf\]|\[Mods\]|Exception|Error" | tail -8 | sed 's/^.*Unity *: /  /' | tee -a $LOG
  ;;
pushmod)
  need_device
  f=${2:?file}; dest=/sdcard/Android/data/$PKG/files/Mods/Incoming
  $ADB shell mkdir -p $dest && $ADB push "$f" $dest/ | tail -1 | tee -a $LOG
  say "pushed $(basename $f) -> $dest (press GARAGE > Rescan folder on the phone)"
  ;;
mods)
  need_device
  say "== Mods folder on the phone $(date '+%T')"
  $ADB shell ls -laR /sdcard/Android/data/$PKG/files/Mods 2>&1 | sed 's/^/  /' | tee -a $LOG
  $ADB shell cat /sdcard/Android/data/$PKG/files/Mods/registry.json 2>/dev/null | sed 's/^/  /' | tee -a $LOG
  ;;
session)
  need_device
  mins=${2:-15}; say "== driving session $mins min, sampling every 30 s (drive the bus now)"
  say "time,fps_line,battery_C,thermal_status,pss_kb"
  for i in $(seq 1 $((mins*2))); do
    sleep 30
    fps=$(unity_log | grep "\[DevPerf\] t" | tail -1 | sed 's/^.*\[DevPerf\] //')
    t=$($ADB shell dumpsys battery | grep temperature | tr -dc '0-9')
    th=$($ADB shell dumpsys thermalservice 2>/dev/null | grep -m1 'Thermal Status' | tr -dc '0-9')
    pss=$($ADB shell dumpsys meminfo $PKG | grep "TOTAL PSS" | awk '{print $3}')
    say "$(date '+%T'),\"$fps\",$((t/10.0)),$th,$pss"
  done
  ;;
logs)
  need_device
  unity_log > $OUT/unity_log_$(date +%H%M%S).txt; say "saved Unity log ($(wc -l < $OUT/unity_log_*.txt | tail -1) lines)"
  ;;
*) sed -n '2,13p' $0 ;;
esac
