// Every bus has its own working cockpit, checked where the driver sees it: on screen.
//   unity command script run --file Tools/Tests/GarageCockpitTests.cs --entry GarageCockpitTests.Run --timeout 120      (Play Mode)
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;

public static class GarageCockpitTests
{
    static readonly List<string> log = new List<string>(); static int fails;
    static void Check(string n, bool ok, string d) { log.Add($"{(ok ? "PASS" : "FAIL")} {n} | {d}"); if (!ok) fails++; }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) await Awaitable.NextFrameAsync(); }

    /// <summary>Where a needle points on screen: degrees clockwise from straight up.</summary>
    static float OnScreen(Transform t)
    {
        var mf = t.GetComponentInChildren<MeshFilter>(); var cam = Camera.main;
        Vector3 tip = mf.transform.TransformPoint(mf.sharedMesh.bounds.center);      // the long side of the needle; vertices are not readable on every bus
        Vector2 d = cam.WorldToScreenPoint(tip) - cam.WorldToScreenPoint(t.position); return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
    }

    public static async Task<string> Run()
    {
        log.Clear(); fails = 0;
        var host = VehicleHost.I; var bus = Object.FindFirstObjectByType<BusController>(); var cam = Object.FindFirstObjectByType<BusCamera>(); var inp = BusInput.I;
        string id0 = host.ActiveId; var mode0 = cam.mode; float slider0 = inp.mSteerSlider; bool active0 = inp.sliderActive; var steer0 = SaveData.Current.steeringMode; inp.sliderActive = true; SaveData.Current.steeringMode = 2;
        try
        {
            if (bus.Engine != BusController.EngineState.Running) bus.StartEngine();
            while (cam.mode != BusCamera.Mode.Cabin) cam.Next();
            var dialPlaces = new List<Vector3>();
            foreach (var id in new[] { ModSchema.BuiltInId, "hill_ordinary", "shimla_ordinary", "hill_midi" })
            {
                host.Select(id); inp.mSteerSlider = 0f; float t0 = Time.time; await Frames(5);
                while (Time.time < t0 + 5f && (bus.Engine != BusController.EngineState.Running || Time.time < t0 + 1.5f)) await Frames(1);
                var ci = bus.GetComponent<CockpitInstruments>(); float s0 = Time.time; while (host.IsBuiltIn && ci.needleSweep01 >= 0f && Time.time < s0 + 5f) await Frames(1); await Frames(60);
                Transform needle = host.IsBuiltIn ? ci.speedNeedle : host.Cockpit ? host.Cockpit.SpeedNeedle : null, wheel = host.IsBuiltIn ? ci.steeringWheel : host.Cockpit ? host.Cockpit.SteeringWheel : null;
                if (!needle || !wheel) { Check($"{id}: has its own dials and steering wheel", false, "missing"); continue; }
                var vp = Camera.main.WorldToViewportPoint(needle.position); dialPlaces.Add(bus.transform.InverseTransformPoint(needle.position));
                Check($"{id}: its own speedometer is inside the driver's view", vp.z > 0 && vp.x > 0.1f && vp.x < 0.9f && vp.y > 0.06f && vp.y < 0.6f, $"screen {vp.x:0.00},{vp.y:0.00}");
                float shown = OnScreen(needle);
                Check($"{id}: standing still, the speed needle points at zero (lower left)", bus.SpeedKmh < 1f && shown < -90f && shown > -150f, $"{bus.SpeedKmh:0.0} km/h, needle {shown:0}° clockwise from up");
                // steer right: the top of the wheel must move to the right
                Vector3 top = wheel.InverseTransformPoint(wheel.position + Camera.main.transform.up * 0.2f); float x0 = Camera.main.WorldToScreenPoint(wheel.TransformPoint(top)).x;
                inp.mSteerSlider = 0.15f; await Frames(40); float x1 = Camera.main.WorldToScreenPoint(wheel.TransformPoint(top)).x, road = bus.axles[0].left.steerAngle; inp.mSteerSlider = 0f;
                Check($"{id}: steering right turns the wheel to the right", road > 0.5f && x1 > x0 + 5f, $"road wheels {road:0.0}°, top of the wheel moved {x1 - x0:0} px");
            }
            Check("each bus has its own dashboard, not a shared one", dialPlaces.Count == 4 && Enumerable.Range(0, 4).All(i => Enumerable.Range(0, i).All(j => (dialPlaces[i] - dialPlaces[j]).magnitude > 0.05f)), string.Join(" ", dialPlaces.Select(p => p.ToString("0.00"))));
        }
        finally { inp.mSteerSlider = slider0; inp.sliderActive = active0; SaveData.Current.steeringMode = steer0; host.Select(id0); for (int i = 0; i < 4 && cam.mode != mode0; i++) cam.Next(); }
        return $"GARAGE COCKPIT TESTS: {log.Count - fails} PASS, {fails} FAIL\n" + string.Join("\n", log);
    }
}
