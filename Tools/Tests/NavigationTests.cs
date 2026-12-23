// M8 navigation validation. Runs in Play mode (Kangra scene) with the real bus physics:
//   unity command script run --file Tools/Tests/NavigationTests.cs --entry NavigationTests.Run --args '[3]' --timeout 3000
// Arg = time scale for the driving parts. Every check prints PASS/FAIL with the measured value.
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEngine;
using BharatBus;

public static class NavigationTests
{
    static StringBuilder log; static int pass, fail;
    static NavigationManager N => NavigationManager.I;
    static BusController bus; static BusInput inp; static Rigidbody rb; static RoutePath route; static NavigationHUD hud;
    static readonly List<(NavCue cue, ManeuverType type, float s)> cues = new List<(NavCue, ManeuverType, float)>();
    static float maxMarkerErrPx, maxRotStepDeg, lastRotStep, lastReversalT = -9f; static int markerSamples, oscillations, rapidOsc;

    const string SaveKey = "bharatbus_save_v1"; static string saveMain, saveBackup;
    static void RestoreSave()
    {
        PlayerPrefs.SetString(SaveKey, saveMain);
        if (string.IsNullOrEmpty(saveBackup)) PlayerPrefs.DeleteKey(SaveKey + "_backup"); else PlayerPrefs.SetString(SaveKey + "_backup", saveBackup);
        PlayerPrefs.Save(); SaveData.Load();
    }

    static void Check(string name, bool ok, string detail)
    {
        if (ok) pass++; else fail++;
        log.AppendLine($"{(ok ? "PASS" : "FAIL")}  {name}: {detail}");
    }

    static async Task Frame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); }
    static async Task Sim(float seconds) { float t0 = Time.time; while (Time.time - t0 < seconds) await Frame(); }

    static float Lane(float s)
    {
        var info = route.RoadAt(s); float w = info != null && info.widthM > 1f ? info.widthM : 6.4f;
        return w < 5.5f ? 0f : -Mathf.Min(1.7f, w * 0.5f - 1.5f);
    }

    static void Place(float s, float lat = float.NaN, bool backwards = false, float kmh = 0f)
    {
        if (float.IsNaN(lat)) lat = Lane(s);
        route.Sample(s, lat, out var p, out var f); f.y = 0;
        if (backwards) f = -f;
        bus.ResetTo(p + Vector3.up * 0.6f, Quaternion.LookRotation(f.normalized));
        rb.linearVelocity = f.normalized * (kmh / 3.6f); rb.angularVelocity = Vector3.zero;
        if (bus.Engine != BusController.EngineState.Running) bus.StartEngine();
        inp.mAccel = inp.mBrake = inp.mHandbrake = false; inp.mSteerSlider = 0;
    }

    static float CurveKmh(float s)
    {
        float v = 999f;
        for (float a = 0; a <= 40f; a += 10f)
        {
            route.Sample(s + a, 0, out _, out var f0); route.Sample(s + a + 20f, 0, out _, out var f1);
            float ang = Vector3.Angle(new Vector3(f0.x, 0, f0.z), new Vector3(f1.x, 0, f1.z)) * Mathf.Deg2Rad;
            if (ang > 1e-3f) v = Mathf.Min(v, Mathf.Sqrt(1.6f * 20f / ang) * 3.6f);
        }
        return Mathf.Max(8f, v);
    }

    /// <summary>Simple autopilot along the route (or against it). onTick runs every frame.</summary>
    static async Task Drive(float toS, float kmh, float maxSim, Func<float, float> laneFn = null, Action onTick = null, bool against = false)
    {
        float t0 = Time.time; int hint = -1; lastRot = float.NaN; int warm = 0;
        while (Time.time - t0 < maxSim)
        {
            float s = route.Project(bus.transform.position, ref hint, out _, out _);
            if (!against && s >= toS || against && s <= toS) break;
            float lane = laneFn != null ? laneFn(s) : Lane(s);
            float look = 8f + bus.SpeedKmh * 0.18f;
            route.Sample(against ? s - look : s + look, against ? -lane : lane, out var tgt, out _);
            var local = bus.transform.InverseTransformPoint(tgt);
            inp.mSteerSlider = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * 2.2f, -1f, 1f);
            float lim = Mathf.Min(kmh, against ? kmh : CurveKmh(s));
            inp.mAccel = bus.SpeedKmh < lim - 2f; inp.mBrake = bus.SpeedKmh > lim + 4f;
            await Frame(); if (++warm > 10) SampleMarker(); onTick?.Invoke();
        }
        inp.mAccel = false;
    }

    static async Task StopBus(float maxSim = 15f)
    {
        float t0 = Time.time; inp.mAccel = false; inp.mBrake = true;
        while (bus.SpeedKmh > 0.5f && Time.time - t0 < maxSim) await Frame();
        inp.mBrake = false; inp.mHandbrake = true; await Sim(0.5f); inp.mHandbrake = false;
    }

    /// <summary>Marker sync: the bus marker must sit where the map draws the bus's world position.</summary>
    static float lastRot = float.NaN;
    static float drawnErrPx = float.NaN;
    /// <summary>
    /// Runs just before the canvases are drawn, so bus and marker belong to the same frame. Read from Update, the marker is still the last
    /// frame's: that measured how far the bus moved in one frame (2.50 px in a 300 ms frame at 3x time) and not a marker error (0.00 px).
    /// </summary>
    static void MeasureDrawnMarker()
    {
        var map = hud ? hud.Map : null;
        if (!map || !map.BusMarker || !map.WorldNode || !map.isActiveAndEnabled) return;
        var bp = bus.transform.position;
        drawnErrPx = Vector2.Distance(map.WorldNode.TransformPoint(new Vector3(bp.x, bp.z, 0f)), map.BusMarker.position);      // overlay canvas: screen pixels
    }
    static void SampleMarker()
    {
        var map = hud ? hud.Map : null;
        if (!map || !map.BusMarker || !map.WorldNode || !map.isActiveAndEnabled) return;
        if (!float.IsNaN(drawnErrPx)) { maxMarkerErrPx = Mathf.Max(maxMarkerErrPx, drawnErrPx); markerSamples++; } drawnErrPx = float.NaN;
        float rot = map.WorldNode.parent.eulerAngles.z;
        if (!float.IsNaN(lastRot))
        {
            float step = Mathf.DeltaAngle(lastRot, rot);
            maxRotStepDeg = Mathf.Max(maxRotStepDeg, Mathf.Abs(step));
            if (Mathf.Abs(step) > 0.3f && Mathf.Abs(lastRotStep) > 0.3f && Mathf.Sign(step) != Mathf.Sign(lastRotStep))
            {
                oscillations++;
                if (Time.unscaledTime - lastReversalT < 0.5f) rapidOsc++;      // back-and-forth within half a second = jitter
                lastReversalT = Time.unscaledTime;
            }
            if (Mathf.Abs(step) > 0.3f) lastRotStep = step;
        }
        lastRot = rot;
    }

    public static async Task<string> Run(float timeScale)
    {
        log = new StringBuilder(); pass = fail = 0; cues.Clear();
        Application.runInBackground = true;
        bus = UnityEngine.Object.FindFirstObjectByType<BusController>(); inp = BusInput.I; rb = bus.GetComponent<Rigidbody>();
        route = RoutePath.Main; hud = UnityEngine.Object.FindFirstObjectByType<NavigationHUD>();
        if (!N || !N.Ready || !hud) return "navigation not running";
        // the route-completion check finishes a scored trip (P4-03) and exiting Play saves: keep the Editor's real save
        SaveData.Save(); saveMain = PlayerPrefs.GetString(SaveKey, ""); saveBackup = PlayerPrefs.GetString(SaveKey + "_backup", "");
        SaveData.Current.steeringMode = 2; inp.sliderActive = true;
        N.OnCue += (c, m) => cues.Add((c, m.type, N.S));
        var R = N.Route; float L = R.Length;
        Canvas.willRenderCanvases += MeasureDrawnMarker;
        try
        {
            Time.timeScale = 1f;
            // ---------------------------------------------------------------- 1 start
            Place(60f); N.ResetTrip(); await Sim(1.5f);
            Check("1 start: progress", Mathf.Abs(N.S - 60f) < 3f && Mathf.Abs(N.Progress01 - 60f / L) < 0.001f, $"S {N.S:0.0} m (bus placed at 60 m), {N.Progress01 * 100f:0.00} %, remaining {N.Remaining:0} of {L:0} m");
            Check("1 start: next maneuver ahead", N.NextManeuver.s >= N.S - 10f, $"{N.NextManeuver.text} at {N.NextManeuver.s:0} m, in {N.DistanceToManeuver:0} m");
            Check("1 start: destination", N.DestinationName == "Kangra", $"'{N.DestinationName}', next stop {(N.NextStop ? N.NextStop.stopName : "-")}");
            float yaw = bus.transform.eulerAngles.y; await Sim(1f);
            float mk = hud.Map.BusMarker.localEulerAngles.z;
            Check("1 start: heading (heading-up marker points up)", Mathf.Abs(Mathf.DeltaAngle(mk, 0f)) < 4f && Mathf.Abs(Mathf.DeltaAngle(hud.Map.WorldNode.parent.localEulerAngles.z, yaw)) < 4f, $"marker {Mathf.DeltaAngle(mk, 0):0.0}°, map rotation {hud.Map.WorldNode.parent.localEulerAngles.z:0.0}° vs bus yaw {yaw:0.0}°");
            hud.Map.ToggleOrientation(); await Sim(1f);
            float mkN = hud.Map.BusMarker.localEulerAngles.z;
            Check("1 start: heading (north-up marker = -yaw)", Mathf.Abs(Mathf.DeltaAngle(mkN, -bus.transform.eulerAngles.y)) < 4f, $"marker {mkN:0.0}° vs {-bus.transform.eulerAngles.y:0.0}°");
            hud.Map.ToggleOrientation();

            // ---------------------------------------------------------------- 2 halfway
            Place(L * 0.5f); await Sim(1f);
            Check("2 halfway: progress", Mathf.Abs(N.Progress01 - 0.5f) < 0.002f, $"{N.Progress01 * 100f:0.00} % at S {N.S:0} m, remaining {N.Remaining:0} m, ETA {N.EtaSeconds / 60f:0.0} min");

            Time.timeScale = timeScale;
            // ---------------------------------------------------------------- 3 major junction (real turn onto a named road)
            Maneuver j = default; int jIdx = -1;
            for (int i = 1; i < R.maneuvers.Count; i++)
            {
                var m = R.maneuvers[i];
                if (m.junction >= 0 && (m.type == ManeuverType.TurnRight || m.type == ManeuverType.TurnLeft) && m.s - R.maneuvers[i - 1].s > 650f) { j = m; jIdx = i; break; }
            }
            Place(j.s - 620f); N.ResetTrip(); cues.Clear(); await Sim(1f);
            float prevD = N.DistanceToManeuver, worstRise = 0; bool tracking = true; int idx0 = jIdx;
            await Drive(j.s + 40f, 45f, 120f, null, () => { if (tracking && N.NextManeuverIndex == idx0) { worstRise = Mathf.Max(worstRise, N.DistanceToManeuver - prevD); prevD = N.DistanceToManeuver; } else tracking = false; });
            var seq = new List<NavCue>(); foreach (var c in cues) if (c.type == j.type && (c.cue == NavCue.Prepare || c.cue == NavCue.Approach || c.cue == NavCue.Now)) seq.Add(c.cue);
            Check("3 junction: maneuver", jIdx >= 0 && cues.Exists(c => c.type == j.type), $"'{j.text}' at {j.s:0} m (OSM junction node), turn {j.angle:0}°");
            Check("3 junction: distance decreases", worstRise < 2f, $"largest increase between updates {worstRise:0.00} m");
            Check("3 junction: cues prepare→approach→now", string.Join(",", seq) == "Prepare,Approach,Now", string.Join(",", seq));
            await Drive(j.s + 60f, 40f, 30f);
            Check("3 junction: next maneuver after passing", N.NextManeuverIndex > idx0, $"now '{N.NextManeuver.text}' at {N.NextManeuver.s:0} m");

            // ---------------------------------------------------------------- 4/5 bus stop
            BusStop stop = null; foreach (var st in N.Stops) if (st.stopName == "Gaggal") stop = st;
            Place(stop.RouteS - 320f); N.ResetTrip(); cues.Clear(); await Sim(1f);
            int h = -1; route.Project(stop.transform.position, ref h, out float stopLat, out _);
            bool nextOk = true; float lastStopD = N.DistanceToStop + 1f, stopRise = 0;
            await Drive(stop.RouteS - 5f, 30f, 120f, s => stop.RouteS - s < 70f ? Mathf.Clamp(stopLat, -2.2f, 2.2f) : Lane(s), () =>
            {
                if (N.NextStop != stop) nextOk = false;
                stopRise = Mathf.Max(stopRise, N.DistanceToStop - lastStopD); lastStopD = N.DistanceToStop;
            });
            await StopBus(); await Sim(1.5f);
            Check("4 approaching stop: next stop + distance", nextOk && stopRise < 2f, $"next stop stayed '{stop.stopName}', largest increase {stopRise:0.00} m");
            bool inside = stop.Contains(bus.transform.position);
            Check("4 at stop: ARRIVED state", N.AtStop == inside && inside, $"bus in stop zone {inside}, AtStop {N.AtStop}, stops completed {N.Trip.stopsCompleted}, cue ArrivedStop {cues.Exists(c => c.cue == NavCue.ArrivedStop)}");
            await Drive(stop.RouteS + 80f, 30f, 60f);
            BusStop expectNext = null; for (int i = 0; i < N.Stops.Count - 1; i++) if (N.Stops[i] == stop) expectNext = N.Stops[i + 1];
            Check("5 leaving stop: advances", N.NextStop == expectNext, $"next stop now '{(N.NextStop ? N.NextStop.stopName : "-")}' ({(N.NextStop ? N.NextStop.RouteS : 0):0} m), expected '{expectNext.stopName}'");

            // ---------------------------------------------------------------- 8 wrong direction
            Place(5000f, 1.7f, backwards: true); N.ResetTrip(); cues.Clear(); await Sim(1f);
            await Drive(4880f, 25f, 25f, s => 1.7f, null, against: true);
            Check("8 wrong direction", N.WrongWay && cues.Exists(c => c.cue == NavCue.WrongWay), $"WrongWay {N.WrongWay} at {N.SpeedKmh:0} km/h, cue {cues.Exists(c => c.cue == NavCue.WrongWay)}");
            await StopBus();

            // ---------------------------------------------------------------- 9 temporary off-route
            Place(8000f); await Sim(1f); float sBefore = N.S;
            route.Sample(8000f, 0, out var rp, out var rf); var off = rp + Vector3.Cross(Vector3.up, rf.normalized) * 45f;
            if (Physics.Raycast(off + Vector3.up * 200f, Vector3.down, out var hit, 400f)) off.y = hit.point.y;
            bus.ResetTo(off + Vector3.up * 1f, bus.transform.rotation); cues.Clear();
            await Sim(3f);
            bool held = Mathf.Abs(N.S - sBefore) < 20f;
            Check("9 off-route: detected, progress held", N.OffRoute && held && cues.Exists(c => c.cue == NavCue.OffRoute), $"OffRoute {N.OffRoute} at {N.DistanceFromRoute:0} m, S {N.S:0} (was {sBefore:0})");
            Place(8000f); await Sim(1.5f);
            Check("9 off-route: back on route", !N.OffRoute && cues.Exists(c => c.cue == NavCue.BackOnRoute), $"OffRoute {N.OffRoute}, S {N.S:0}");

            // ---------------------------------------------------------------- 10 reversing
            Place(10000f); await Sim(1.5f); float sR = N.S;
            inp.mBrake = true; float t0 = Time.time; bool sawReversing = false, sawWrong = false;
            while (Time.time - t0 < 8f) { await Frame(); if (N.Reversing) sawReversing = true; if (N.WrongWay) sawWrong = true; }
            inp.mBrake = false; inp.mAccel = false; await StopBus();
            Check("10 reversing", bus.Reverse && sawReversing && !sawWrong && N.S < sR - 1f, $"reverse gear {bus.Reverse}, Reversing seen {sawReversing}, WrongWay seen {sawWrong}, S {sR:0.0} → {N.S:0.0}");
            inp.mAccel = true; await Sim(0.6f); inp.mAccel = false; await StopBus();   // back to forward gear

            // ---------------------------------------------------------------- 11 stopping (ETA stays sensible), 12 high speed, 13 low speed
            Place(12200f); N.ResetTrip(); await Sim(1f);
            float arrivalDrift = 0, firstArr = float.NaN, maxTickJump = 0, prevArr = float.NaN, preBrake = float.NaN, postBrake = float.NaN;
            bool braked = false; float brakeEnd = -1f;
            await Drive(13600f, 60f, 200f, null, () =>
            {
                if (N.S < 12500f) return;
                float arr = Time.time + N.EtaSeconds;
                if (float.IsNaN(firstArr)) firstArr = arr; else arrivalDrift = Mathf.Max(arrivalDrift, Mathf.Abs(arr - firstArr));
                if (!float.IsNaN(prevArr)) maxTickJump = Mathf.Max(maxTickJump, Mathf.Abs(arr - prevArr));
                prevArr = arr;
                // momentary hard braking 55 → ~25 km/h, then carry on
                if (!braked && N.S > 13000f && N.SpeedKmh > 45f) { braked = true; preBrake = arr; brakeEnd = Time.time + 2.5f; }
                if (braked && Time.time < brakeEnd) { inp.mAccel = false; inp.mBrake = true; }
                else if (braked && float.IsNaN(postBrake) && Time.time > brakeEnd + 12f) postBrake = arr;
            });
            Check("12 high speed: no ETA jumps", maxTickJump < 3f, $"largest change of predicted arrival between two 0.1 s updates {maxTickJump:0.00} s");
            Check("12 high speed: momentary braking does not swing ETA", !float.IsNaN(postBrake) && Mathf.Abs(postBrake - preBrake) < 20f, $"hard brake for 2.5 s: predicted arrival {postBrake - preBrake:+0;-0} s 12 s later (info: drift over the 1.1 km run incl. start-up {arrivalDrift:0} s)");
            await StopBus();
            float etaStop0 = N.EtaSeconds; await Sim(20f); float etaStop1 = N.EtaSeconds;
            Check("11 stopping: ETA steady", Mathf.Abs(etaStop1 - etaStop0) < 0.03f * etaStop0 + 1f, $"stopped 20 s: ETA {etaStop0 / 60f:0.0} → {etaStop1 / 60f:0.0} min");
            float eta0 = N.EtaSeconds; float pace0 = N.PaceRatio; float worstJump = 0, prevEta = N.EtaSeconds;
            await Drive(14100f, 14f, 300f, null, () => { worstJump = Mathf.Max(worstJump, Mathf.Abs(N.EtaSeconds - prevEta)); prevEta = N.EtaSeconds; });
            Check("13 low speed: ETA adapts smoothly", N.PaceRatio > pace0 && worstJump < 20f, $"500 m at ≤14 km/h: pace {pace0:0.00} → {N.PaceRatio:0.00}, ETA {eta0 / 60f:0.0} → {N.EtaSeconds / 60f:0.0} min, largest step {worstJump:0.0} s");
            await StopBus();

            // ---------------------------------------------------------------- 6/7 destination and completion
            Place(L - 320f); N.ResetTrip(); cues.Clear(); await Sim(1f);
            await Drive(L - 15f, 25f, 90f);
            await StopBus();
            Check("7 no premature completion (route not driven)", !N.Trip.complete, $"at {N.Remaining:0} m from the end after a teleport: complete {N.Trip.complete} (checkpoints {N.Trip.checkpoints}/20)");
            N.ResetTrip();
            for (int k = 0; k < 20; k++) { Place(L * k / 20f + 5f); await Sim(0.25f); }
            Place(L - 320f); await Sim(1f); cues.Clear();
            bool premature = false;
            await Drive(L - 15f, 25f, 90f, null, () => { if (N.Trip.complete && N.Remaining > N.destinationRadius + 1f) premature = true; });
            await StopBus(); await Sim(1f);
            Check("6 near destination: distance", N.Remaining < 70f, $"remaining {N.Remaining:0} m, card '{N.NextManeuver.text}'");
            Check("7 route completion", N.Trip.complete && !premature && cues.Exists(c => c.cue == NavCue.Arrived), $"complete {N.Trip.complete}, premature {premature}, checkpoints {N.Trip.checkpoints}/20, Arrived cue {cues.Exists(c => c.cue == NavCue.Arrived)}");

            // ---------------------------------------------------------------- 14-16 night / rain / fog
            var dnw = UnityEngine.Object.FindFirstObjectByType<DayNightWeather>();
            if (dnw)
            {
                float h0 = dnw.hour; dnw.hour = 22f; await Sim(0.5f);
                Check("14 night theme (DayNightWeather)", hud.CurrentTheme == NavigationHUD.Theme.Night, $"hour 22 → {hud.CurrentTheme}");
                dnw.hour = h0;
            }
            else
            {
                hud.SetTheme(2); await Sim(0.3f);
                bool night = hud.CurrentTheme == NavigationHUD.Theme.Night && hud.Map.background.r < 0.2f;
                hud.SetTheme(1); await Sim(0.3f); bool sunset = hud.CurrentTheme == NavigationHUD.Theme.Sunset;
                hud.SetTheme(-1); await Sim(0.3f);
                Check("14 night/sunset themes", night && sunset && hud.CurrentTheme == NavigationHUD.Theme.Day, "scene has no DayNightWeather yet (M3): themes driven by the override; automatic switching by hour is untested until M3");
            }
            {
                bool fog0 = RenderSettings.fog; float fd0 = RenderSettings.fogDensity; var fm0 = RenderSettings.fogMode;
                RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.03f; await Sim(0.5f);
                var cv = hud.GetComponent<Canvas>();
                Check("16 heavy fog: navigation readable", cv.renderMode == RenderMode.ScreenSpaceOverlay && hud.isActiveAndEnabled && N.Ready, $"fog density 0.03 (≈ 60 m visibility); navigation canvas is screen-space overlay, drawn after fog/post-processing (see screenshot)");
                RenderSettings.fog = fog0; RenderSettings.fogDensity = fd0; RenderSettings.fogMode = fm0;
            }
            log.AppendLine("N/A   15 rain: the scene has no rain/weather system yet (M4) — not testable; nothing in navigation depends on weather");

            // ---------------------------------------------------------------- performance: GC + CPU (Editor measurements)
            Time.timeScale = 1f;
            Place(13000f); await Sim(1f);
            var tick = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Navigation.Tick", 600);
            var hudR = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Navigation.HUD", 600);
            var mapR = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "Navigation.Map", 600);
            long a0 = GC.GetAllocatedBytesForCurrentThread(); int f0 = Time.frameCount;
            await Drive(13600f, 50f, 60f);
            long navOn = GC.GetAllocatedBytesForCurrentThread() - a0; int framesOn = Time.frameCount - f0;
            double Avg(ProfilerRecorder r) { double s = 0; int n = r.Count; for (int i = 0; i < n; i++) s += r.GetSample(i).Value; return n > 0 ? s / n / 1e6 : 0; }
            double tickMs = Avg(tick), hudMs = Avg(hudR), mapMs = Avg(mapR);
            tick.Dispose(); hudR.Dispose(); mapR.Dispose();
            await StopBus();
            Place(13000f); await Sim(1f);
            N.enabled = false; hud.enabled = false; hud.Map.enabled = false;
            a0 = GC.GetAllocatedBytesForCurrentThread(); f0 = Time.frameCount;
            await Drive(13600f, 50f, 60f);
            long navOff = GC.GetAllocatedBytesForCurrentThread() - a0; int framesOff = Time.frameCount - f0;
            N.enabled = true; hud.enabled = true; hud.Map.enabled = true;
            float perFrame = (navOn / (float)Mathf.Max(1, framesOn)) - (navOff / (float)Mathf.Max(1, framesOff));
            Check("GC: navigation allocations per frame", perFrame < 256f, $"{perFrame:0} B/frame attributable to navigation (on {navOn / Mathf.Max(1, framesOn)} B/f, off {navOff / Mathf.Max(1, framesOff)} B/f; strings only when a shown value changes)");
            Check("CPU (Editor): navigation cost", tickMs + hudMs + mapMs < 0.5, $"Tick {tickMs:0.000} ms (10 Hz), HUD {hudMs:0.000} ms (10 Hz), map {mapMs:0.000} ms/frame — Editor, not a phone");
            float minutes = markerSamples / 60f / 60f;
            Check("UI: marker matches bus", markerSamples > 1000 && maxMarkerErrPx < 2f, $"{markerSamples} driving frames: marker vs drawn bus position max {maxMarkerErrPx:0.00} px");
            // jitter = rapid back-and-forth of the map; single reversals minutes apart are the bus's own steering corrections
            Check("UI: no map jitter", rapidOsc == 0, $"oscillations (2 reversals > 0.3° within 0.5 s): {rapidOsc}; single direction reversals: {oscillations} over {minutes:0.0} min of driving (largest single-frame turn {maxRotStepDeg:0.0}°, smoothing 0.25 s)");
            await StopBus();
        }
        catch (Exception e) { log.AppendLine("EXCEPTION " + e); fail++; }
        finally { Canvas.willRenderCanvases -= MeasureDrawnMarker; Time.timeScale = 1f; inp.mAccel = inp.mBrake = false; RestoreSave(); }
        return $"Navigation tests: {pass} PASS, {fail} FAIL\n" + log;
    }
}
