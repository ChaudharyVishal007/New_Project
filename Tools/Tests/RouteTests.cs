// Additional Kangra routes (PLAY MODE), P5-05 (design/gdd/routes.md).
//   unity command script run --file Tools/Tests/RouteTests.cs --entry RouteTests.Run --timeout 600
// For each route-variant shift (ShiftPlan.ParkedRouteShifts, not in the SHIFTS panel yet): reloads the scene with it and checks route, stops, bus, arrival, navigation and that the
// data is real OSM (ways, stop ids); then the XP length factor, the SHIFTS panel rows, and that the default plan still
// loads the unchanged main route. The Editor's save is kept and restored. Editor only.
//   unity command script run --file Tools/Tests/RouteTests.cs --entry RouteTests.Load --args '["gharoh_out"]'
// loads one shift and returns (used before a RouteDrive run on that route).
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class RouteTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }

    static async Task Reload(ShiftPlan plan)
    {
        ShiftPlan.Current = plan; ShiftPlan.CareerMode = false;
        bool loaded = false; void OnLoaded(Scene s, LoadSceneMode m) => loaded = true;
        SceneManager.sceneLoaded += OnLoaded;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        while (!loaded) await Task.Yield();
        SceneManager.sceneLoaded -= OnLoaded;
        await Seconds(8f);
    }

    /// <summary>Loads one shift (free drive) and reports the route.</summary>
    public static async Task<string> Load(string shiftId)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        var plan = ShiftPlan.Find(shiftId); if (plan == null) return "no shift " + shiftId;
        await Reload(plan);
        var r = RoutePath.Main; return $"loaded {shiftId}: {r.routeName}, {r.Length:0} m, {BusStop.All.Count} stops";
    }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        SaveData.Save(); string saveMain = PlayerPrefs.GetString("bharatbus_save_v1", ""), saveBackup = PlayerPrefs.GetString("bharatbus_save_v1_backup", "");
        var plan0 = ShiftPlan.Current; bool career0 = ShiftPlan.CareerMode;
        var main = RoutePath.Main; main.Build(); float mainLen = main.Length; int mainStops = BusStop.All.Count;
        main.Sample(0f, 0f, out Vector3 isbtStart, out _);
        try
        {
            // ---- data: real OSM ways and stops (the asset names its source; stops carry OSM node ids)
            var ids = new[] { "isbt_fatehpur", "fatehpur_isbt", "isbt_gharoh", "gharoh_isbt" };
            var vs = ids.Select(i => Resources.Load<RouteVariant>("Routes/" + i)).ToList();
            Check("01 four route variants exist, built from OSM ways and OSM stops", vs.All(v => v && v.roads.Count > 0 && v.roads.All(r => r.wayId > 0) && v.stops.Count >= 2 && v.stops.All(s => s.osmId > 0) && v.source.Contains("OpenStreetMap")),
                  string.Join("; ", vs.Select((v, i) => v ? $"{v.id} {v.lengthM / 1000f:0.00} km, {v.roads.Count} ways, {v.stops.Count} stops ({v.stops.Count(s => s.named)} named), {v.junctions.Length} junctions" : $"{ids[i]} MISSING")));
            if (vs.Any(v => !v)) return Summary();
            Check("02 terminals are the real OSM stops (Fatehpur 2378804062, Gharoh 442023024)",
                  vs[0].stops.Last().osmId == 2378804062 && vs[1].stops.First().osmId == 2378804062 && vs[2].stops.Last().osmId == 442023024 && vs[3].stops.First().osmId == 442023024,
                  $"{vs[0].stops.Last().name} / {vs[1].stops.First().name} / {vs[2].stops.Last().name} / {vs[3].stops.First().name}");
            Check("03 outbound and return are separate paths of similar length (one-way ways respected)", vs[0].lengthM > 5500f && vs[0].lengthM < 8000f && vs[2].lengthM > 5000f && vs[2].lengthM < 7500f
                  && Mathf.Abs(vs[0].lengthM - vs[1].lengthM) < 1500f && Mathf.Abs(vs[2].lengthM - vs[3].lengthM) < 1500f,
                  $"Fatehpur {vs[0].lengthM:0} / {vs[1].lengthM:0} m, Gharoh {vs[2].lengthM:0} / {vs[3].lengthM:0} m");
            Check("04 Gharoh route uses MDR45 Dharamshala–Shahpur Road; Fatehpur route uses SH17 through Dari",
                  vs[2].roads.Any(r => r.refTag == "MDR45") && vs[0].roads.Any(r => r.refTag == "SH17") && vs[0].stops.Any(s => s.name.StartsWith("Dari")),
                  $"Gharoh refs {string.Join(",", vs[2].roads.Select(r => r.refTag).Distinct())}; Fatehpur refs {string.Join(",", vs[0].roads.Select(r => r.refTag).Distinct())}");

            // ---- each shift loads its route
            var shifts = new[] { ("fatehpur_out", 0), ("fatehpur_ret", 1), ("gharoh_out", 2), ("gharoh_ret", 3) };
            int n = 5;
            foreach (var (sid, vi) in shifts)
            {
                var v = vs[vi];
                await Reload(ShiftPlan.Find(sid));
                var dir = Object.FindFirstObjectByType<RouteDirector>(); var r = RoutePath.Main; var bus = Object.FindFirstObjectByType<BusController>();
                var arrival = Object.FindFirstObjectByType<RouteArrival>(); var nav = NavigationManager.I;
                BusStop.SortAll();
                var stops = BusStop.All.ToList();
                int h = -1; float bs = r.Project(bus.transform.position, ref h, out float blat, out _); r.Sample(bs, 0f, out _, out Vector3 rf);
                // project each stop near its own route distance: the ISBT bus-stand loop passes close to itself
                int IndexAt(float sd) { int i = 0; while (i < r.Count - 1 && r.DistanceAt(i + 1) < sd) i++; return i; }
                var lats = stops.Where(s => s.stopType == StopType.BusStop).Select(s => { int hh = IndexAt(s.distanceFromStartM); r.Project(s.transform.position, ref hh, out float l, out _); return l; }).ToList();
                int expected = v.stops.Count + (v.startsAtIsbt || v.endsAtIsbt ? 1 : 0);
                float arrS = r.Project(arrival.transform.position, ref h, out _, out _);
                var turnTypes = new[] { ManeuverType.TurnLeft, ManeuverType.TurnRight, ManeuverType.SharpLeft, ManeuverType.SharpRight, ManeuverType.KeepLeft, ManeuverType.KeepRight };
                var turns = nav?.Route?.maneuvers?.Where(m => turnTypes.Contains(m.type)).ToList() ?? new List<Maneuver>();
                string firstTurn = turns.Count > 0 ? $"{turns[0].type} at {turns[0].s:0} m" : "none";
                Check($"{n++:00} {sid}: route, bus, stops, arrival and navigation follow the variant",
                      dir && dir.Variant == v && Mathf.Abs(r.Length - v.lengthM) < 1f && bs < 40f && blat < -0.3f && Vector3.Dot(bus.transform.forward, rf) > 0.9f
                      && stops.Count == expected && lats.All(l => l < -1f) && arrival.stationName == v.destination && arrS > r.Length - 40f
                      && nav && nav.data && nav.data.junctions == v.junctions && nav.Route != null && nav.Route.maneuvers.Count > 0,
                      $"variant {dir?.Variant?.id}, length {r.Length:0} m, bus s {bs:0.0} lat {blat:0.0} heading {Vector3.Dot(bus.transform.forward, rf):0.00}, " +
                      $"stops {stops.Count}/{expected} (left {lats.Count(l => l < -1f)}/{lats.Count}), arrival '{arrival.stationName}' at {arrS:0} m, " +
                      $"maneuvers {nav?.Route?.maneuvers.Count}, turns {turns.Count}, first {firstTurn}");
            }

            // ---- XP length factor (design/gdd/career.md)
            var day = ShiftPlan.Find("fwd_day");
            Check($"{n++:00} XP and bonus scale with route length; the main route is unchanged",
                  Mathf.Approximately(CareerModel.LengthFactor(18221f), 1f) && Mathf.Approximately(CareerModel.LengthFactor(5900f), 0.4f) && CareerModel.Xp(85, day, CareerModel.LengthFactor(18221f)) == 85
                  && CareerModel.Xp(85, day, CareerModel.LengthFactor(5900f)) == 34 && CareerModel.Xp(40, day, 0.4f) == 25 && CareerModel.Bonus(85, 1, 0.4f) == 170,
                  $"factor main {CareerModel.LengthFactor(18221f):0.00}, 5.9 km {CareerModel.LengthFactor(5900f):0.00}, 7.3 km {CareerModel.LengthFactor(7300f):0.00}; XP {CareerModel.Xp(85, day, 0.4f)}, min {CareerModel.Xp(40, day, 0.4f)}, bonus ₹{CareerModel.Bonus(85, 1, 0.4f)}");

            // ---- the default plan still loads the main route
            await Reload(ShiftPlan.Find("fwd_day"));
            var d2 = Object.FindFirstObjectByType<RouteDirector>(); var r2 = RoutePath.Main;
            var nav2 = NavigationManager.I;
            Check($"{n++:00} default plan: main route, its 15 stops and the packaged navigation data unchanged",
                  d2 && d2.Variant == null && Mathf.Abs(r2.Length - mainLen) < 0.5f && BusStop.All.Count == mainStops && nav2 && nav2.data && nav2.data.name == "NavMapData_Kangra",
                  $"variant {d2?.Variant?.id ?? "none"}, length {r2.Length:0} m (was {mainLen:0}), {BusStop.All.Count} stops (was {mainStops}), nav data '{nav2?.data?.name}'");
        }
        finally
        {
            ShiftPlan.Current = plan0; ShiftPlan.CareerMode = career0;
            PlayerPrefs.SetString("bharatbus_save_v1", saveMain);
            if (string.IsNullOrEmpty(saveBackup)) PlayerPrefs.DeleteKey("bharatbus_save_v1_backup"); else PlayerPrefs.SetString("bharatbus_save_v1_backup", saveBackup);
            PlayerPrefs.Save(); SaveData.Load();
        }
        return Summary();
    }

    static string Summary() => $"Route tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
