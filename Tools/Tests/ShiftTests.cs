// Shifts and the reverse-direction trip (PLAY MODE), P4-02.
//   unity command script run --file Tools/Tests/ShiftTests.cs --entry ShiftTests.Run --timeout 400
// Reloads the scene with the "Kangra → Dharamshala, night mist" shift, checks route, stops, bus, navigation, weather and
// arrival, then reloads with the default plan and checks the forward route is unchanged; then the SHIFTS panel (P4-02b):
// career locks at level 1, free drive, and a real choice that reloads with peak crowds. Editor only.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ShiftTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }

    static async Task Reload(ShiftPlan plan)
    {
        ShiftPlan.Current = plan;
        bool loaded = false; void OnLoaded(Scene s, LoadSceneMode m) => loaded = true;
        SceneManager.sceneLoaded += OnLoaded;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        while (!loaded) await Task.Yield();
        SceneManager.sceneLoaded -= OnLoaded;
        await Seconds(8f);
    }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        int money0 = SaveData.Current.money;
        // check 08 completes a scored career trip (P4-03) and exiting Play saves: keep the Editor's real save
        SaveData.Save(); string saveMain = PlayerPrefs.GetString("bharatbus_save_v1", ""), saveBackup = PlayerPrefs.GetString("bharatbus_save_v1_backup", "");

        void RestoreSave()
        {
            PlayerPrefs.SetString("bharatbus_save_v1", saveMain);
            if (string.IsNullOrEmpty(saveBackup)) PlayerPrefs.DeleteKey("bharatbus_save_v1_backup"); else PlayerPrefs.SetString("bharatbus_save_v1_backup", saveBackup);
            PlayerPrefs.Save(); SaveData.Load(); SaveData.Current.money = money0;
        }

        // forward reference points from the scene as loaded now
        var r0 = RoutePath.Main; r0.Build();
        r0.Sample(0f, 0f, out Vector3 fwdStart, out _); r0.Sample(r0.Length, 0f, out Vector3 fwdEnd, out _);
        float fwdLen = r0.Length;

        try
        {
            await Reload(ShiftPlan.Find("rev_night_mist"));
            var dir = Object.FindFirstObjectByType<RouteDirector>(); var r = RoutePath.Main;
            var bus = Object.FindFirstObjectByType<BusController>(); var rb = bus.GetComponent<Rigidbody>();
            var nav = NavigationManager.I; var arrival = Object.FindFirstObjectByType<RouteArrival>();

            Check("01 reverse shift trims the route to its two-way stretch", dir && dir.Reversed && r.Length > 17600f && r.Length < 17950f,
                  dir ? $"reversed {dir.Reversed}, kept forward {dir.KeptFromM:0}–{dir.KeptToM:0} m, length {r.Length:0} m (forward {fwdLen:0})" : "no RouteDirector");
            r.Sample(0f, 0f, out Vector3 s0, out _); r.Sample(r.Length, 0f, out Vector3 s1, out _);
            Check("02 starts at the Kangra end, ends at the ISBT end", Vector3.Distance(s0, fwdEnd) < 150f && Vector3.Distance(s1, fwdStart) < 400f,
                  $"start {Vector3.Distance(s0, fwdEnd):0} m from Kangra end, end {Vector3.Distance(s1, fwdStart):0} m from ISBT end");

            int h = -1; float bs = r.Project(bus.transform.position, ref h, out float blat, out _);
            r.Sample(bs, 0f, out _, out Vector3 rf);
            Check("03 bus at the new start, left lane, facing the new direction", bs < 60f && blat < -0.5f && Vector3.Dot(bus.transform.forward, rf) > 0.9f,
                  $"s {bs:0.0} m, lateral {blat:0.00} m, heading dot {Vector3.Dot(bus.transform.forward, rf):0.00}");

            BusStop.SortAll();
            var stops = BusStop.All.Where(s => s.stopType == StopType.BusStop).ToList();
            var lats = stops.Select(s => { int hh = -1; r.Project(s.transform.position, ref hh, out float l, out _); return l; }).ToList();
            Check("04 stops on the kept stretch, all on the left of the new direction", stops.Count == 12 && lats.All(l => l < -1f),
                  $"{stops.Count} stops, lateral {lats.Min():0.0}..{lats.Max():0.0} m");
            Check("05 stop order is reversed (Kangra side first, ISBT side last)", stops.Count > 0 && stops[0].name.StartsWith("BusStop_14") && stops[stops.Count - 1].name.StartsWith("BusStop_03"),
                  stops.Count > 0 ? $"first {stops[0].name}, last {stops[stops.Count - 1].name}" : "none");
            Check("06 navigation follows the reverse route", nav && nav.Ready && nav.DestinationName == dir.reverseDestination && nav.NextStop == stops[0],
                  nav ? $"ready {nav.Ready}, destination '{nav.DestinationName}', next stop {nav.NextStop?.name}" : "no navigation");
            var dnw = DayNightWeather.I;
            Check("07 shift weather and time applied", dnw && dnw.weather == DayNightWeather.Weather.Mist && Mathf.Abs(dnw.hour - 22f) < 0.2f,
                  dnw ? $"{dnw.weather}, {dnw.hour:0.0} h" : "no DayNightWeather");

            var zone = arrival.GetComponent<BoxCollider>(); int ha = -1; float as_ = r.Project(zone.bounds.center, ref ha, out _, out _);
            bus.ResetTo(zone.bounds.center + Vector3.up * 0.5f, arrival.transform.rotation); await Frames(30); rb.linearVelocity = Vector3.zero;
            float ta = Time.time; while (Time.time < ta + 5f && !arrival.Completed) await Frames(3);
            Check("08 arrival zone at the new end completes the trip", arrival.Completed && as_ > r.Length - 60f && arrival.stationName == dir.reverseDestination,
                  $"completed {arrival.Completed}, zone at {as_:0} of {r.Length:0} m, '{arrival.stationName}', stops {arrival.StopsServed}/{arrival.StopsTotal}");
        }
        finally
        {
            await Reload(new ShiftPlan());
        }

        var d2 = Object.FindFirstObjectByType<RouteDirector>(); var r2 = RoutePath.Main;
        Check("09 default plan: forward route unchanged", d2 && !d2.Reversed && Mathf.Abs(r2.Length - fwdLen) < 0.5f && BusStop.All.Count == 15,
              $"reversed {d2?.Reversed}, length {r2.Length:0} m, {BusStop.All.Count} stops");
        r2.Sample(0f, 0f, out Vector3 f0, out _);
        Check("10 default plan: bus at the ISBT start", Vector3.Distance(Object.FindFirstObjectByType<BusController>().transform.position, f0) < 40f,
              $"{Vector3.Distance(Object.FindFirstObjectByType<BusController>().transform.position, f0):0.0} m from the route start");

        // ---- P4-02b: the SHIFTS panel
        var panel = Object.FindFirstObjectByType<ShiftSelectPanel>();
        int gaggalMax = BusStop.All.First(x => x.stopName == "Gaggal").maxWaiting;
        if (!panel) { Check("11 shift panel in the scene", false, "missing"); RestoreSave(); return Summary(); }
        var levelSrc0 = ShiftSelectPanel.LevelSource; ShiftSelectPanel.LevelSource = () => 1;   // a new driver, whatever the Editor save holds
        panel.Open(); panel.SetTab(true); await Frames(2);
        var rs = panel.RowStates;
        Check("11 career tab at level 1: first shift current, the rest locked with their level",
              rs.Count == 9 && rs[0].EndsWith("current") && rs.Skip(1).All(x => x.Contains("locked")) && rs[1].EndsWith("locked 2") && rs[8].EndsWith("locked 5"),
              string.Join(" / ", rs.Select(x => x.Split('|')[1].Trim())));
        ShiftPlan got = null; bool gotCareer = true; panel.OnChosen = (pl, c) => { got = pl; gotCareer = c; };
        panel.Choose(1);
        Check("12 a locked career shift cannot be chosen", got == null, got == null ? "ignored" : $"chose {got.id}");
        panel.SetTab(false); await Frames(2);
        panel.Choose(6);
        Check("13 free drive: every shift open, choosing one is a free-drive request", panel.RowStates.All(x => !x.Contains("locked")) && got != null && got.id == "rev_peak" && !gotCareer,
              $"locked {panel.RowStates.Count(x => x.Contains("locked"))}, chose {got?.id}, career {gotCareer}");
        panel.OnChosen = null; ShiftSelectPanel.LevelSource = levelSrc0;
        panel.Choose(6);   // the real path: reloads the scene with the plan
        await Seconds(1f); float tw = Time.time; while (Time.time < tw + 30f && !(Object.FindFirstObjectByType<RouteDirector>()?.Reversed ?? false)) await Task.Yield();
        await Seconds(8f);
        var gg = BusStop.All.FirstOrDefault(x => x.stopName == "Gaggal");
        Check("14 choosing loads the shift: reverse, free drive, peak crowds ×1.5", ShiftPlan.Current.id == "rev_peak" && !ShiftPlan.CareerMode && gg && gg.maxWaiting == Mathf.CeilToInt(gaggalMax * 1.5f)
              && !(Object.FindFirstObjectByType<ShiftSelectPanel>()?.IsOpen ?? true) && !GameManager.I.Paused && Mathf.Approximately(Time.timeScale, 1f),
              $"plan {ShiftPlan.Current.id}, career {ShiftPlan.CareerMode}, Gaggal max waiting {gaggalMax} → {gg?.maxWaiting}, paused {GameManager.I?.Paused}, timeScale {Time.timeScale}");

        ShiftPlan.CareerMode = true; await Reload(new ShiftPlan());
        RestoreSave();
        return Summary();
    }

    static string Summary() => $"Shift tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
