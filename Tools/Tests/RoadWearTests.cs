// Worn road layer and wheel effects (PLAY MODE), road realism 2026-12-24.
//   unity command script run --file Tools/Tests/RoadWearTests.cs --entry RoadWearTests.Run --timeout 200
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class RoadWearTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name} | {detail}"); }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        var layer = Object.FindFirstObjectByType<RoadWearLayer>(); var bus = Object.FindFirstObjectByType<BusController>(); var fx = bus.GetComponent<WheelEffects>(); var sky = Object.FindFirstObjectByType<DayNightWeather>(); var route = RoutePath.Main;
        Check("01 worn road layer is in the scene", layer && layer.Count > 100, layer ? $"{layer.Count} pieces" : "missing"); if (!layer || !fx) { Check("wheel effects on the bus", fx, "missing"); return Summary(); }
        int layers = Object.FindObjectsByType<RoadWearLayer>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length, empty = layer.GetComponentsInChildren<MeshFilter>(true).Count(f => !f.sharedMesh);
        Check("01b exactly one layer, every piece has its mesh", layers == 1 && empty == 0, $"{layers} layers, {empty} pieces without a mesh");
        Check("02 it is looks only: no colliders, no shadows", layer.GetComponentsInChildren<Collider>(true).Length == 0 && layer.GetComponentsInChildren<MeshRenderer>(true).All(r => r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.Off), "");
        await Seconds(1f); Check("03 only pieces near the camera are drawn", layer.Shown > 0 && layer.Shown < layer.Count / 4, $"{layer.Shown} of {layer.Count}");

        // every corner of the layer lies on a road surface (sampled): never floating, never buried
        int n = 0, bad = 0, miss = 0; float worst = 0; var rnd = new System.Random(5); var hits = new RaycastHit[24];
        foreach (var f in layer.GetComponentsInChildren<MeshFilter>(true).Where((_, i) => i % 3 == 0))
        {
            using var md = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(f.sharedMesh); using var v = new Unity.Collections.NativeArray<Vector3>(md[0].vertexCount, Unity.Collections.Allocator.TempJob); md[0].GetVertices(v);
            for (int k = 0; k < 12; k++)
            {
                var p = f.transform.TransformPoint(v[rnd.Next(v.Length)]); int c = Physics.RaycastNonAlloc(p + Vector3.up * .5f, Vector3.down, hits, 1.2f, ~0, QueryTriggerInteraction.Ignore); float gap = 99; for (int i = 0; i < c; i++) if (hits[i].collider.name.StartsWith("Road_")) gap = Mathf.Min(gap, Mathf.Abs(p.y - hits[i].point.y));
                if (gap > 90) { miss++; continue; } n++; worst = Mathf.Max(worst, gap); if (gap > .06f) bad++;
            }
        }
        Check("04 the layer lies on the road", n > 500 && bad <= n / 100 && miss <= n / 50, $"{n} corners checked, {bad} more than 6 cm off, {miss} without a road, worst {worst * 100:0.0} cm");

        // what is under the wheels, along the route: middle of the lane = asphalt, shoulder = loose
        int asphalt = 0, loose = 0, tested = 0;
        for (float s = 1000; s < route.Length - 500; s += 700)
        {
            route.Sample(s, 0f, out var a, out var fw); var right = Vector3.Cross(Vector3.up, fw).normalized; var info = route.RoadAt(s); float half = (info != null && info.widthM > 1 ? info.widthM : 6.4f) * .5f; tested++;
            Vector3 G(float x) { var p = a + right * x; return Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var h, 6f, ~0, QueryTriggerInteraction.Ignore) ? h.point : p; }
            if (WheelEffects.Read(G(-half * .5f)) == WheelEffects.Ground.Asphalt) asphalt++; if (WheelEffects.Read(G(-half - .6f)) == WheelEffects.Ground.Loose || WheelEffects.Read(G(half + .6f)) == WheelEffects.Ground.Loose) loose++;
        }
        Check("05 lane reads as asphalt, shoulder as gravel", asphalt >= tested * .95f && loose >= tested * .75f, $"asphalt {asphalt}, gravel {loose} of {tested} places");

        // drive: spray only when the road is wet, no dust on asphalt
        bus.StartEngine(); sky.SetWeather(DayNightWeather.Weather.Clear, true); await Seconds(3f); var rb = bus.GetComponent<Rigidbody>();
        async Task Drive(float s, float side, float secs) { route.Sample(s, 0f, out var p, out var f); var right = Vector3.Cross(Vector3.up, f).normalized; bus.ResetTo(p + right * side, Quaternion.LookRotation(f)); await Seconds(1.2f); float t = Time.time + secs; while (Time.time < t) { rb.linearVelocity = bus.transform.forward * 10f + Vector3.up * rb.linearVelocity.y; await Task.Yield(); } }
        float at = 0; for (float s = 1500; s < 16000 && at == 0; s += 50) { route.Sample(s, 0f, out var p, out var f); route.Sample(s + 45, 0f, out var q, out var g); if (Vector3.Angle(f, g) < 2f && Mathf.Abs(q.y - p.y) < 1.5f) at = s; }
        await Drive(at, -1.6f, 1.5f); Check("06 dry asphalt: no dust, no spray", fx.WheelRate < .01f && fx.Under(0) == WheelEffects.Ground.Asphalt, $"rate {fx.WheelRate:0.0}/s, under {fx.Under(0)}/{fx.Under(1)} at {at:0} m, {bus.SpeedKmh:0} km/h");
        sky.SetWeather(DayNightWeather.Weather.Rain, true); await Drive(at, -1.6f, 1.5f); Check("07 wet road: spray behind the wheels", fx.WheelRate > 5f && fx.WheelParticles > 5, $"rate {fx.WheelRate:0.0}/s, {fx.WheelParticles} particles");
        sky.SetWeather(DayNightWeather.Weather.Clear, true); route.Sample(at, 0f, out _, out _); var ri = route.RoadAt(at); float hw = (ri != null && ri.widthM > 1 ? ri.widthM : 6.4f) * .5f;
        await Drive(at, -(hw - .55f), 1.5f); Check("08 gravel shoulder: dust from the wheel on it only", fx.WheelRate > 3f && (fx.Under(0) == WheelEffects.Ground.Loose) != (fx.Under(1) == WheelEffects.Ground.Loose), $"rate {fx.WheelRate:0.0}/s, under {fx.Under(0)}/{fx.Under(1)}, {fx.WheelParticles} particles");
        rb.linearVelocity = Vector3.zero; await Seconds(3.5f); Check("09 it stops with the bus", fx.WheelParticles == 0, $"{fx.WheelParticles} particles");
        return Summary();
    }
    static string Summary() => $"road wear tests: {pass} passed, {fail} failed\n" + string.Join("\n", lines);
}
