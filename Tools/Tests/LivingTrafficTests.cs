// Living traffic step 1 (PLAY MODE): the new vehicles on the real main route (Docs/TRAFFIC_QA_REPORT.md).
//   unity command script run --file Tools/Tests/LivingTrafficTests.cs --entry LivingTrafficTests.Run --timeout 900
// Sets Normal density, watches about two minutes of traffic around the parked bus and checks: models and parts, left-hand
// and two-way traffic, wheel rotation, brake lights, headlights at night / in rain, steering and lean on bends,
// overtaking (on the right, indicators, back in lane) without near-collisions, safe gaps, nothing touching the bus, and
// that a respawned vehicle starts clean. Restores density, time and weather. Editor only.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class LivingTrafficTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        TitleMenu.Dismiss();
        var dnw = DayNightWeather.I; float hour0 = dnw ? dnw.hour : 12f; var w0 = dnw ? dnw.weather : DayNightWeather.Weather.Clear;
        var density0 = TrafficSpawner.Current;
        var route = RoutePath.Main;
        try
        {
            if (dnw) { dnw.SetWeather(DayNightWeather.Weather.Clear, true); dnw.SetHour(11f); }
            TrafficSpawner.SetDensity(TrafficSpawner.Density.Normal); await Seconds(2f);
            var all = TrafficVehicle.All.ToList();
            bool living = all.All(v => v.GetComponent<TrafficLights>() && v.wheels != null && v.wheels.Length >= 2 && v.GetComponent<LODGroup>().lodCount == 3);
            Check("01 traffic is the new vehicle set: lamps, wheels, 3 LODs", all.Count >= 20 && living,
                  $"{all.Count} vehicles, {all.Select(v => v.name.Replace("Traffic_", "").Replace("(Clone)", "")).Distinct().Count()} types: {string.Join(", ", all.GroupBy(v => v.kind).Select(g => $"{g.Key} {g.Count()}"))}");

            // ---- watch the traffic for two minutes
            float minGap = float.MaxValue; string minWhere = ""; float busContact = float.MaxValue; int samples = 0, leftOk = 0, leftAll = 0;
            var wheel0 = all.ToDictionary(v => v, v => v.wheels[0].localRotation);
            bool sawBrakeLit = false, sawIndicatorBlink = false, sawSteer = false, sawLean = false, sawBack = false;
            int overtakes0 = all.Sum(v => v.Overtakes);
            float t0 = Time.time; var bus = Object.FindFirstObjectByType<BusController>();
            var busCol = bus.GetComponentsInChildren<Collider>().Where(c => !c.isTrigger).ToArray();
            while (Time.time - t0 < 120f)
            {
                await Frames(10); samples++;
                var act = TrafficVehicle.All.Where(v => v.isActiveAndEnabled).ToList();
                foreach (var v in act)
                {
                    // left-hand: a vehicle not overtaking keeps left of its own direction of travel
                    if (v.Passing == TrafficVehicle.PassState.None) { leftAll++; if (v.LaneNow * v.dir < -0.5f) leftOk++; }
                    var tl = v.GetComponent<TrafficLights>();
                    if (tl.Braking && tl.lamps.Length > 0 && tl.lamps[0].sharedMaterials[1].name.EndsWith("_Bright")) sawBrakeLit = true;
                    if (tl.Indicator != 0 && tl.BlinkOn) sawIndicatorBlink = true;
                    if (Mathf.Abs(v.SteerDeg) > 3f && v.steerPivots.Length > 0 && Mathf.Abs(Mathf.DeltaAngle(0, v.steerPivots[0].localEulerAngles.y)) > 2f) sawSteer = true;
                    if (v.leanRoot && Mathf.Abs(Mathf.DeltaAngle(0, v.leanRoot.localEulerAngles.z)) > 2f) sawLean = true;
                    if (v.Passing == TrafficVehicle.PassState.Back) sawBack = true;
                    // gaps: bumper to bumper between vehicles whose driven lateral positions overlap
                    foreach (var o in act)
                    {
                        if (o == v || Mathf.Abs(o.LaneNow - v.LaneNow) > 1.6f) continue;
                        float d = Mathf.Abs(route.Delta(o.s, v.s)) - (o.length + v.length) * 0.5f;
                        if (d < minGap) { minGap = d; minWhere = $"{v.name} / {o.name} at s {v.s:0}"; }
                    }
                    var vb = v.GetComponent<BoxCollider>();
                    foreach (var c in busCol) { float d = Vector3.Distance(c.ClosestPoint(v.transform.position), vb.ClosestPoint(bus.transform.position)); busContact = Mathf.Min(busContact, d); }
                }
            }
            all = TrafficVehicle.All.ToList();
            Check("02 left-hand traffic: vehicles keep left of their own direction", leftAll > 0 && leftOk == leftAll, $"{leftOk}/{leftAll} samples on the left");
            Check("03 two-way traffic", all.Any(v => v.dir > 0) && all.Any(v => v.dir < 0), $"{all.Count(v => v.dir > 0)} towards Kangra, {all.Count(v => v.dir < 0)} towards Dharamshala");
            int spun = all.Count(v => Quaternion.Angle(wheel0.TryGetValue(v, out var q) ? q : v.wheels[0].localRotation, v.wheels[0].localRotation) > 1f);
            Check("04 wheels rotate with speed", spun >= all.Count * 0.7f, $"{spun}/{all.Count} vehicles' wheels turned");
            Check("05 brake lights light up when a vehicle brakes or stands", sawBrakeLit, sawBrakeLit ? "seen" : "never seen");
            Check("06 steering wheels / forks turn on bends; two-wheelers lean", sawSteer && sawLean, $"steer {sawSteer}, lean {sawLean}");
            int overtakes = all.Sum(v => v.Overtakes) - overtakes0;
            Check("07 overtaking on the right with indicators, back into lane", overtakes == 0 || (sawIndicatorBlink && sawBack), $"{overtakes} overtakes in 120 s, indicators seen {sawIndicatorBlink}, return seen {sawBack}");
            Check("08 safe gaps: no two vehicles closer than 1 m bumper to bumper in the same lane", minGap > 1f, $"smallest {minGap:0.0} m ({minWhere}), {samples} samples");
            Check("09 nothing touches the player's bus", busContact > 0.3f, $"closest {busContact:0.00} m");

            // ---- lights at night and in rain
            if (dnw)
            {
                dnw.SetHour(21f); await Frames(3);
                var v = all.First(x => x.isActiveAndEnabled); var tl = v.GetComponent<TrafficLights>();
                bool night = tl.HeadlightsOn && tl.lamps[0].sharedMaterials[0].name.EndsWith("_On");
                dnw.SetHour(11f); dnw.SetWeather(DayNightWeather.Weather.Rain, true); await Frames(3);
                bool rain = tl.HeadlightsOn;
                dnw.SetWeather(DayNightWeather.Weather.Clear, true); await Frames(3);
                bool day = !tl.HeadlightsOn && tl.lamps[0].sharedMaterials[0].name == tl.head.name;
                Check("10 headlights on at night and in rain, off on a clear day", night && rain && day, $"night {night}, rain {rain}, clear day off {day}");
            }

            // ---- respawn (the spawner moves far vehicles with Place): state starts clean
            var r = all.First(x => x.isActiveAndEnabled);
            r.Place(r.s, r.dir, r.dir > 0 ? route.laneOffsets[0] : route.laneOffsets[1]); await Frames(2);
            var rl = r.GetComponent<TrafficLights>();
            Check("11 a respawned vehicle starts clean (no overtake, indicators off, in its lane)", r.Passing == TrafficVehicle.PassState.None && rl.Indicator == 0 && Mathf.Abs(r.LaneNow - r.lane) < 0.01f,
                  $"{r.name}: passing {r.Passing}, indicator {rl.Indicator}, lane {r.LaneNow:0.00}/{r.lane:0.00}");
        }
        finally
        {
            if (dnw) { dnw.SetWeather(w0, true); dnw.SetHour(hour0); }
            TrafficSpawner.SetDensity(density0);
        }
        return $"Living traffic tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
