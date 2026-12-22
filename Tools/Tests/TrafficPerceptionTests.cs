// Traffic perception of the player's bus (PLAY MODE), stage T1 of Docs/TRAFFIC_SYSTEM_AUDIT.md (defects D2, D3, D4).
//   unity command script run --file Tools/Tests/TrafficPerceptionTests.cs --entry TrafficPerceptionTests.Run --timeout 200
// Editor checks only. Fixed random seed; one or two vehicles, the rest parked far away; about 45 s.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class TrafficPerceptionTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) await Frame(); }

    /// <summary>Metre where the route stays within maxTurn degrees for the next `len` metres (from `from` on).</summary>
    static float Straight(RoutePath r, float from, float len, float maxTurn)
    {
        float best = from, bestA = 999f;
        for (float s = from; s < r.Length - 1200f; s += 50f)
        {
            r.Sample(s, 0, out _, out var a); float worst = 0;
            for (float d = 20; d <= len; d += 20) { r.Sample(s + d, 0, out _, out var b); worst = Mathf.Max(worst, Vector3.Angle(a, b)); }
            if (worst < bestA) { bestA = worst; best = s; }
            if (worst < maxTurn) return s;
        }
        return best;
    }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true; Random.InitState(1234);
        var route = RoutePath.Main; var bus = Object.FindFirstObjectByType<BusController>(); var rb = bus.GetComponent<Rigidbody>(); var tr = RouteTracker.Player;
        var d0 = TrafficSpawner.Current; TrafficSpawner.SetDensity(TrafficSpawner.Density.Normal); await Frames(10);
        var spawner = Object.FindFirstObjectByType<TrafficSpawner>(); spawner.enabled = false;      // no respawning during the scenarios
        float left = route.laneOffsets[0];
        var all = TrafficVehicle.All.ToList();
        var car = all.First(v => v.canOvertake && !v.twoWheeler); var truck = all.First(v => v.kind == TrafficVehicle.Kind.HeavyTruck);
        foreach (var v in all) if (v != car && v != truck) v.gameObject.SetActive(false);
        async Task PutBus(float s, float lat, float yaw)
        {
            route.Sample(s, lat, out var p, out var f); f.y = 0; rb.isKinematic = false;
            bus.ResetTo(p + Vector3.up * 0.2f, Quaternion.LookRotation(f.normalized) * Quaternion.Euler(0, yaw, 0)); await Frames(15); tr.Refresh();
        }
        try
        {
            float S = Straight(route, 1500f, 560f, 10f);

            // P1 (D4): the bus stands ACROSS the road; its centre is in the other lane but its body blocks ours
            truck.gameObject.SetActive(false); await PutBus(S + 120f, 1.5f, 90f); rb.isKinematic = true; tr.Refresh();
            car.gameObject.SetActive(true); car.Place(S, 1, left, 10f);
            var busBoxes = bus.GetComponentsInChildren<Collider>().Where(c => !(c is WheelCollider) && !c.isTrigger).ToList(); var carBox = car.GetComponentInChildren<BoxCollider>();
            float t0 = Time.time; bool hit = false;
            while (Time.time < t0 + 16f && !hit)
            {
                await Frame();
                foreach (var c in busBoxes) if (Physics.ComputePenetration(carBox, carBox.transform.position, carBox.transform.rotation, c, c.transform.position, c.transform.rotation, out _, out _)) hit = true;
            }
            Check("P1 a vehicle stops for a bus standing across the road", !hit && car.Speed < 0.5f && car.s < S + 120f, $"{(hit ? "DROVE INTO THE BUS" : "no contact")}, car {S + 120f - car.s:0.0} m before the bus centre line, speed {car.Speed * 3.6f:0} km/h");

            // P2 (D3): the bus reverses toward a follower, which must read it as closing and keep more room than behind a parked bus
            await PutBus(S + 120f, left, 0f); car.Place(S + 60f, 1, left, 8f); float stopGap = -1; t0 = Time.time;
            while (Time.time < t0 + 12f && stopGap < 0)
            {
                var f = bus.transform.forward; rb.linearVelocity = new Vector3(-f.x * 2f, rb.linearVelocity.y, -f.z * 2f);
                await Frame();
                if (car.Speed < 0.3f) stopGap = tr.RouteS - car.s - (car.length + 12f) * 0.5f;
            }
            Check("P2 a follower keeps clear of a reversing bus", stopGap >= 6f, $"stopped {stopGap:0.0} m from the bus while it reversed at 7 km/h (need 6)");

            // P3 (D2): the bus appears, oncoming, while a car is pulling out to overtake: the car must abort
            await PutBus(S + 900f, left, 0f); truck.gameObject.SetActive(true); truck.Place(S + 25f, 1, left, 5f); car.Place(S, 1, left, 9f); t0 = Time.time;
            while (Time.time < t0 + 20f && car.Passing == TrafficVehicle.PassState.None) { truck.Stun(0.1f); await Frame(); if (truck.Speed < 1f) truck.Place(truck.s, 1, left, 5f); }
            if (car.Passing != TrafficVehicle.PassState.Out) Check("P3 an overtake is aborted for the oncoming bus", false, $"SETUP: no overtake started in 20 s (state {car.Passing}, s {car.s:0})");
            else
            {
                await PutBus(car.s + 110f, -left, 180f); float t1 = Time.time; float when = -1, closest = 999f;
                while (Time.time < t1 + 6f)
                {
                    var f = bus.transform.forward; rb.linearVelocity = new Vector3(f.x * 8f, rb.linearVelocity.y, f.z * 8f); await Frame();
                    if (when < 0 && car.Passing != TrafficVehicle.PassState.Out && car.Passing != TrafficVehicle.PassState.Alongside) when = Time.time - t1;
                    if (Mathf.Abs(car.LaneNow - tr.RouteLateral) < 2.3f) closest = Mathf.Min(closest, Mathf.Abs(tr.RouteS - car.s) - (car.length + 12f) * 0.5f);
                }
                Check("P3 an overtake is aborted for the oncoming bus", when >= 0 && when < 1.5f && closest > 1f, $"aborted after {(when < 0 ? "never" : when.ToString("0.0") + " s")}, closest in the same lane {closest:0.0} m");
            }
        }
        finally { rb.isKinematic = false; foreach (var v in all) if (v) v.gameObject.SetActive(true); spawner.enabled = true; TrafficSpawner.SetDensity(d0); }
        return $"Traffic perception tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
