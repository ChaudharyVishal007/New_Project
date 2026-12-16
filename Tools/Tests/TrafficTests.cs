// Traffic on the Kangra route (PLAY MODE), P2-02.
//   unity command script run --file Tools/Tests/TrafficTests.cs --entry TrafficTests.Run --timeout 400
// Editor checks only. Restores the traffic density at the end.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
// (07 places the bus mid-route; run in a fresh Play Mode)
using BharatBus;
using UnityEngine;

public static class TrafficTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    /// <summary>Smallest gap between two active vehicles in the same lane and direction (metres, bumper to bumper).</summary>
    static float MinSameLaneGap(out string where)
    {
        var v = TrafficVehicle.All.Where(x => x && x.isActiveAndEnabled).ToList(); float best = float.MaxValue; where = "";
        for (int i = 0; i < v.Count; i++)
            for (int j = i + 1; j < v.Count; j++)
            {
                if (v[i].dir != v[j].dir || Mathf.Abs(v[i].lane - v[j].lane) > 0.5f) continue;
                float g = Mathf.Abs(v[i].s - v[j].s) - (v[i].length + v[j].length) * 0.5f;
                if (g < best) { best = g; where = $"{v[i].name} s={v[i].s:0} / {v[j].name} s={v[j].s:0}"; }
            }
        return best;
    }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        await Frames(10);
        var spawner = Object.FindFirstObjectByType<TrafficSpawner>();
        Check("01 traffic spawner in the scene", spawner, spawner ? "ok" : "missing");
        if (!spawner) return Summary();
        var d0 = TrafficSpawner.Current;
        TrafficSpawner.SetDensity(TrafficSpawner.Density.Normal); await Frames(3);
        float gap = MinSameLaneGap(out string where);
        Check("02 spawned vehicles do not overlap in a lane", gap > 2f, $"smallest same-lane gap {gap:0.0} m ({where}), {TrafficVehicle.All.Count} vehicles");

        var route = RoutePath.Main; var all = spawner.GetComponentsInChildren<TrafficVehicle>(true);
        int nNormal = all.Count(v => v.gameObject.activeSelf);
        TrafficSpawner.SetDensity(TrafficSpawner.Density.Light); await Frames(2);
        int nLight = all.Count(v => v.gameObject.activeSelf);
        TrafficSpawner.SetDensity(TrafficSpawner.Density.Off); await Frames(2);
        int nOff = all.Count(v => v.gameObject.activeSelf);
        TrafficSpawner.SetDensity(TrafficSpawner.Density.Normal); await Frames(2);
        Check("03 density Off / Light / Normal", nOff == 0 && nLight > 0 && nLight < nNormal && nNormal == all.Length, $"off {nOff}, light {nLight}, normal {nNormal} of {all.Length}");

        bool inSpan = all.All(v => v.s >= spawner.endMargin - 1f && v.s <= route.Length - spawner.endMargin + 1f);
        Check("04 traffic stays out of both bus stations", inSpan, $"s range {all.Min(v => v.s):0}..{all.Max(v => v.s):0} m of {route.Length:0} (margin {spawner.endMargin} m)");

        int grounded = 0; string off = "";
        foreach (var v in all)
        {
            if (Physics.Raycast(v.transform.position + Vector3.up * 3f, Vector3.down, out var hit, 8f, 1, QueryTriggerInteraction.Ignore) && Mathf.Abs(hit.point.y - v.transform.position.y) < 0.4f) grounded++;
            else if (off.Length < 100) off += $"{v.name}@{v.s:0} ";
        }
        Check("05 vehicles sit on the road surface", grounded == all.Length, $"{grounded}/{all.Length} {off}");

        // drive 15 s: everyone moves, nobody overlaps
        var s0 = all.ToDictionary(v => v, v => v.s);
        float t0 = Time.time; while (Time.time < t0 + 15f) await Frames(1);
        float moved = all.Average(v => Mathf.Abs(v.s - s0[v]));
        gap = MinSameLaneGap(out where);
        Check("06 traffic moves and keeps its gaps", moved > 40f && gap > 1f, $"average {moved:0} m in 15 s ({moved / 15f * 3.6f:0} km/h), smallest gap {gap:0.0} m ({where})");

        // a car behind a stopped bus stops behind it and never shoves it
        var bus = Object.FindFirstObjectByType<BusController>(); var rb = bus.GetComponent<Rigidbody>(); var tr = RouteTracker.Player;
        float sBus = route.Length * 0.4f;
        route.Sample(sBus, route.laneOffsets[0], out var pb, out var fb); fb.y = 0;
        bus.ResetTo(pb + Vector3.up * 0.3f, Quaternion.LookRotation(fb.normalized)); await Frames(20);
        rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; tr.Refresh();
        var car = all.First(v => v.kind == TrafficVehicle.Kind.Car || v.kind == TrafficVehicle.Kind.Taxi);
        foreach (var v in all) if (v != car && v.dir == 1 && Mathf.Abs(v.s - sBus) < 250f) v.Place(Mathf.Clamp(sBus + 600f, spawner.endMargin, route.Length - spawner.endMargin), v.dir, v.lane);   // clear the stretch
        car.Place(sBus - 120f, 1, route.laneOffsets[0]);
        Vector3 busPos = bus.transform.position;
        t0 = Time.time; while (Time.time < t0 + 25f) { await Frames(1); }
        float carGap = (sBus - car.s) - (car.length + 12f) * 0.5f, shove = Vector3.Distance(bus.transform.position, busPos);
        Check("07 traffic stops behind a stopped bus without touching it", carGap > 0.5f && carGap < 30f && shove < 0.3f && car.Speed < 0.5f,
              $"gap {carGap:0.0} m, car speed {car.Speed * 3.6f:0.0} km/h, bus moved {shove:0.00} m");

        Check("08 Low profile defaults to Light traffic (budget), others Normal",
              TrafficSpawner.DefaultFor(MobileQuality.Profile.Low) == TrafficSpawner.Density.Light && TrafficSpawner.DefaultFor(MobileQuality.Profile.Medium) == TrafficSpawner.Density.Normal,
              $"Low {TrafficSpawner.DefaultFor(MobileQuality.Profile.Low)}, Medium {TrafficSpawner.DefaultFor(MobileQuality.Profile.Medium)}");
        // 09 regression: a vehicle turning round at the end of the route must not appear on top of one in the other lane
        //    (the P3-04 gate once measured a 0.9 m gap at s≈265, by the start of the route)
        {
            var A = all.First(v => v.kind == TrafficVehicle.Kind.Car || v.kind == TrafficVehicle.Kind.Taxi);
            var B = all.First(v => v != A && v.kind != TrafficVehicle.Kind.Bike);
            float aMin = A.sMin, aMax = A.sMax, bMin = B.sMin, bMax = B.sMax;
            float end = spawner.endMargin; A.sMin = end; A.sMax = route.Length; B.sMin = 0f; B.sMax = route.Length;   // A turns round at `end`
            foreach (var v in all) if (v != A && v != B && Mathf.Abs(v.s - end) < 150f) v.Place(route.Length * 0.6f, v.dir, v.lane);   // clear the end
            float laneFwd = route.laneOffsets[0];
            // the player near this end of the route (as at the start of a run), so the spawner keeps A and B here
            route.Sample(end + 300f, laneFwd, out var p9, out var f9); f9.y = 0;
            bus.ResetTo(p9 + Vector3.up * 0.3f, Quaternion.LookRotation(f9.normalized)); await Frames(10);
            rb.linearVelocity = Vector3.zero; tr.Refresh();
            B.Place(end + 4f, 1, laneFwd);                    // just beyond the turn point, in the lane A turns into
            A.Place(end + 8f, -1, -laneFwd);                  // arriving at the end, about to turn round
            float worst = float.MaxValue; float t9 = Time.time;
            while (Time.time < t9 + 4f)
            {
                await Frames(1);
                if (A.dir == B.dir && Mathf.Abs(A.lane - B.lane) < 0.5f)
                    worst = Mathf.Min(worst, Mathf.Abs(A.s - B.s) - (A.length + B.length) * 0.5f);
            }
            A.sMin = aMin; A.sMax = aMax; B.sMin = bMin; B.sMax = bMax;
            // following keeps >= 4 m bumper to bumper (minGap = half lengths + 4 m); allow 1 m of slack
            Check("09 turning round at the route end waits for a clear lane (regression)", worst > 3f,
                  worst == float.MaxValue ? $"A waited (dir {A.dir}, s {A.s:0.0}); B at s {B.s:0.0}" : $"smallest gap after the turn {worst:0.0} m (A s {A.s:0.0}, B s {B.s:0.0})");
        }

        // 10 regression: a fast vehicle closing on a stopped one in its lane must stop short of it
        //    (the P4-04 gate measured a 0.8 m gap: a motorbike at s≈250 behind a sedan; braking is limited to 7 m/s²)
        {
            var B = all.First(v => v.isActiveAndEnabled && (v.kind == TrafficVehicle.Kind.Car || v.kind == TrafficVehicle.Kind.Taxi));
            var A = all.FirstOrDefault(v => v != B && v.isActiveAndEnabled && v.kind == TrafficVehicle.Kind.Bike) ?? all.First(v => v != B && v.isActiveAndEnabled);
            float laneFwd = route.laneOffsets[0];
            route.Sample(3000f, laneFwd, out var p10, out var f10); f10.y = 0;   // the player here so the spawner keeps A and B
            bus.ResetTo(p10 + Vector3.up * 0.3f, Quaternion.LookRotation(f10.normalized)); await Frames(10);
            rb.linearVelocity = Vector3.zero; tr.Refresh();
            float s10 = 3200f;
            foreach (var v in all) if (v != A && v != B && Mathf.Abs(v.s - s10) < 200f) v.Place(route.Length * 0.6f, v.dir, v.lane);
            B.Place(s10, 1, laneFwd, 0f); B.Stun(6f);                  // stopped ahead
            A.Place(s10 - 20f, 1, laneFwd, 20f);                         // 72 km/h, 20 m behind (centre to centre)
            float worst10 = float.MaxValue, t10 = Time.time;
            while (Time.time < t10 + 4f) { await Frames(1); worst10 = Mathf.Min(worst10, (B.s - A.s) - (A.length + B.length) * 0.5f); }
            Check("10 closing fast on a stopped vehicle stops short of it (regression)", worst10 > 1f,
                  $"smallest bumper gap {worst10:0.0} m ({A.kind} {A.length:0.0} m behind {B.kind} {B.length:0.0} m; A at {A.Speed * 3.6f:0} km/h after 4 s)");
        }

        TrafficSpawner.SetDensity(d0);
        return Summary();
    }

    static string Summary() => $"Traffic tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
