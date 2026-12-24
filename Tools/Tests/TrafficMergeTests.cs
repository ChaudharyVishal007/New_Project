// Pulling back in after an overtake (PLAY MODE, about 35 s).
//   unity command script run --file Tools/Tests/TrafficMergeTests.cs --entry TrafficMergeTests.Run --timeout 120
// Found 2026-12-24: LivingTrafficTests 08 failed once in five runs (-3.7 m, one vehicle inside another) because an overtaker
// never checked that its slot in the home lane was free. This sets that situation up directly, so it is the same every run.
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class TrafficMergeTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode (the editor is in Edit Mode)";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true; TitleMenu.Dismiss();
        var density0 = TrafficSpawner.Current; TrafficSpawner.SetDensity(TrafficSpawner.Density.Off); await Frames(3);
        var three = Object.FindObjectsByType<TrafficVehicle>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(v => v.kind != TrafficVehicle.Kind.Bike).OrderBy(v => v.name).Take(3).ToArray();
        Check("01 three vehicles to test with", three.Length == 3, string.Join(", ", three.Select(v => v.name)));
        if (three.Length == 3)
        {
            try
            {
                await PullIn("02 pass finished, another vehicle in the slot", three, false);
                await PullIn("03 pass given up, a follower has closed the gap", three, true);
                // speeds are random per vehicle, so force the awkward cases: a neighbour exactly as fast, level or a little ahead
                await PullIn("04 neighbour just as fast, level", three, false, 0f);
                await PullIn("05 neighbour just as fast, half a length ahead", three, false, 4f);
            }
            finally { foreach (var v in three) v.gameObject.SetActive(false); TrafficSpawner.SetDensity(density0); }
        }
        Debug.Log("[TrafficMergeTests]\n" + string.Join("\n", lines));
        return $"Traffic merge tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }

    /// <summary>a is in the overtaking lane with b right beside it in the home lane; c is the vehicle it overtakes.</summary>
    static async Task PullIn(string name, TrafficVehicle[] three, bool givenUp, float sameSpeedAhead = float.NaN)
    {
        var a = three[0]; var b = three[1]; var c = three[2]; var route = RoutePath.Main;
        float at = 1500f, home = route.laneOffsets[0], other = route.laneOffsets[Mathf.Min(1, route.laneOffsets.Length - 1)];
        foreach (var v in three) { v.gameObject.SetActive(true); v.sMin = 60f; v.sMax = route.Length - 60f; }
        c.Place(givenUp ? at + 22f : at - 40f, 1, home, 6f); b.Place(float.IsNaN(sameSpeedAhead) ? at : at + sameSpeedAhead, 1, home, 6f); a.Place(at, 1, home, 6f);
        var f = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic; var t = typeof(TrafficVehicle);
        t.GetField("laneNow", f).SetValue(a, other); a.lane = other; t.GetField("passTarget", f).SetValue(a, c); t.GetField("aborting", f).SetValue(a, givenUp);
        t.GetProperty("Passing", f).SetValue(a, givenUp ? TrafficVehicle.PassState.Back : TrafficVehicle.PassState.Alongside);
        // the overtaker may go 15 % over its own cruise speed: give the neighbour that much, so neither pulls ahead by itself
        var cr = t.GetField("cruise", f); float ca = (float)cr.GetValue(a), cb = (float)cr.GetValue(b);
        if (!float.IsNaN(sameSpeedAhead)) { cr.SetValue(a, 7f); cr.SetValue(b, 7f * 1.15f); }
        float worst = float.MaxValue, t0 = Time.time;
        float home0 = -1f;
        while (Time.time - t0 < 30f && (home0 < 0f || Time.time - home0 < 2f))   // until it has been back in its lane for 2 s
        {
            await Frames(1); if (home0 < 0f && a.Passing == TrafficVehicle.PassState.None) home0 = Time.time;
            foreach (var o in new[] { b, c }) if (Mathf.Abs(o.LaneNow - a.LaneNow) < 1.6f) worst = Mathf.Min(worst, Mathf.Abs(route.Delta(o.s, a.s)) - (o.length + a.length) * 0.5f);
        }
        cr.SetValue(a, ca); cr.SetValue(b, cb);
        Check(name + ": never on top of another vehicle", worst > 0.9f, $"smallest gap {worst:0.0} m");
        Check(name + ": does get back into its lane", a.Passing == TrafficVehicle.PassState.None && Mathf.Abs(a.LaneNow - home) < 0.1f, $"state {a.Passing}, lane {a.LaneNow:0.0}, home {home:0.0}, a {a.s:0} b {b.s:0} c {c.s:0}");
    }
}
