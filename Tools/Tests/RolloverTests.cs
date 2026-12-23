// Full steering lock at speed, every built-in bus (PLAY MODE): the tyres must let go before the bus tips over.
//   unity command script run --file Tools/Tests/RolloverTests.cs --entry RolloverTests.Run --timeout 400
// Same flat test ground and steps as CoachPhysicsTests 11, which covers the HRTC bus only. Editor checks only.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;

public static class RolloverTests
{
    static async Task Sim(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }
    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        Application.runInBackground = true; int pass = 0, fail = 0; var lines = new List<string>(); var host = VehicleHost.I; var bus = host.GetComponent<BusController>(); var rb = bus.GetComponent<Rigidbody>(); var inp = BusInput.I;
        int steer0 = SaveData.Current.steeringMode; SaveData.Current.steeringMode = 2; inp.sliderActive = true; string v0 = host.ActiveId; var p0 = bus.transform.position; var q0 = bus.transform.rotation;
        var ground = GameObject.CreatePrimitive(PrimitiveType.Cube); ground.name = "RolloverGround"; ground.transform.position = new Vector3(0, 1500.5f, 0); ground.transform.localScale = new Vector3(3000, 1, 3000); Physics.SyncTransforms();
        try
        {
            foreach (var id in new[] { ModSchema.BuiltInId }.Concat(ModRegistry.BuiltInProfiles))
            {
                host.Select(id); await Sim(0.5f); string got = ""; bool ok = true;
                // ride height: standing on level ground the hubs sit where the model has its wheel arches (body origin 0.12 m above the road)
                inp.mAccel = inp.mBrake = false; bus.ResetTo(new Vector3(0, 1501.05f, -1200f), Quaternion.identity); await Sim(3f); float ride = bus.transform.position.y - 1501f;
                bool sits = Mathf.Abs(ride - 0.12f) < 0.03f; if (sits) pass++; else fail++; lines.Add($"{(sits ? "PASS" : "FAIL")} {id} sits on its wheels: body {(ride - 0.12f) * 100f:+0.0;-0.0} cm from the model's ride height");
                foreach (float v in new[] { 30f, 50f, 70f, bus.maxSpeedKmh - 2f })   // the last one: this bus's own top speed
                {
                    inp.mAccel = inp.mBrake = inp.mHandbrake = false; inp.mSteerSlider = 0f; bus.ResetTo(new Vector3(0, 1501.6f, -1200f), Quaternion.identity); if (bus.Engine != BusController.EngineState.Running) bus.StartEngine(); await Sim(1.5f);
                    rb.linearVelocity = Vector3.forward * (v / 3.6f); bus.Manual?.MatchGear(v / 3.6f / bus.axles[1].left.radius); await Sim(0.4f); rb.linearVelocity = bus.transform.forward * (v / 3.6f); await Sim(0.1f); float reached = bus.SpeedKmh, t0; float roll = 0, lat = 0; t0 = Time.time;
                    while (Time.time - t0 < 4f) { inp.mAccel = false; inp.mSteerSlider = 1f; float r = Mathf.Abs(Mathf.DeltaAngle(0, bus.transform.eulerAngles.z)); roll = Mathf.Max(roll, r); lat = Mathf.Max(lat, Mathf.Abs(bus.LocalAccel.x)); await Task.Yield(); }
                    inp.mSteerSlider = 0f; await Sim(1f); bool up = Vector3.Dot(bus.transform.up, Vector3.up) > 0.99f; ok &= up && roll < 8f && reached > v - 4f; got += $"{reached:0} km/h roll {roll:0.0}° lat {lat / 9.81f:0.00} g{(up ? "" : " OVER")}; ";
                }
                if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {id} stays upright at full lock: {got}");
            }
        }
        finally { inp.mAccel = false; inp.mSteerSlider = 0f; inp.sliderActive = false; SaveData.Current.steeringMode = steer0; host.Select(v0); Object.Destroy(ground); bus.ResetTo(p0 + Vector3.up * 0.2f, q0); }
        return $"Rollover tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
