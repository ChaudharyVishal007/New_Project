// The Volvo 9600's real drivetrain on test ground (PLAY MODE): top speed, climbs, hill start, gear changes, turning circle.
//   unity command script run --file Tools/Tests/VolvoDriveTests.cs --entry VolvoDriveTests.Run --timeout 400
// Targets: Docs/VEHICLE_PHYSICS_CALIBRATION.md (calculated from published figures). Editor checks only.
using System.Collections.Generic;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;

public static class VolvoDriveTests
{
    static int pass, fail; static readonly List<string> lines = new List<string>(); static BusController bus; static Rigidbody rb; static BusInput inp; static GameObject pad;
    static void Check(string n, bool ok, string d) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {n}: {d}"); }
    static async Task Sim(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }

    /// <summary>Puts the bus on a long plane of this gradient, facing uphill.</summary>
    static async Task Place(float grade, float kmh)
    {
        inp.mAccel = inp.mBrake = inp.mHandbrake = false; inp.mSteerSlider = 0f;
        var q = Quaternion.Euler(-Mathf.Atan(grade) * Mathf.Rad2Deg, 0, 0);
        pad.transform.SetPositionAndRotation(new Vector3(0, 1500, 0), q); Physics.SyncTransforms();
        bus.ResetTo(q * new Vector3(0, 0.75f, -1500f) + new Vector3(0, 1500, 0), q); rb.linearVelocity = q * Vector3.forward * (kmh / 3.6f);
        if (bus.Engine != BusController.EngineState.Running) { bus.StartEngine(); await Sim(3f); }
        await Sim(0.3f); rb.linearVelocity = q * Vector3.forward * (kmh / 3.6f); bus.Manual?.MatchGear(kmh / 3.6f / 0.52f);
    }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        Application.runInBackground = true; lines.Clear(); pass = fail = 0;
        var host = VehicleHost.I; bus = host.GetComponent<BusController>(); rb = bus.GetComponent<Rigidbody>(); inp = BusInput.I; string v0 = host.ActiveId; host.Select(ModSchema.BuiltInId);
        var p0 = bus.transform.position; var q0 = bus.transform.rotation; int steer0 = SaveData.Current.steeringMode; SaveData.Current.steeringMode = 2; inp.sliderActive = true;
        var cond = bus.GetComponent<BusCondition>(); if (cond) cond.frozen = true; float dmg0 = GameManager.I.damage; GameManager.I.damage = 0;   // a damaged bus has less power
        pad = new GameObject("VolvoPad"); pad.AddComponent<BoxCollider>().size = new Vector3(400, 1, 9000);
        try
        {
            await Place(0f, 0f); inp.mAccel = true; float t0 = Time.time, t60 = -1; int gears = 0, last = 0; float lowRpm = 9999;
            while (Time.time - t0 < 30f) { if (bus.Gear > 0 && bus.Gear != last) { gears++; last = bus.Gear; } if (t60 < 0 && bus.SpeedKmh >= 60) t60 = Time.time - t0; if (bus.SpeedKmh > 15) lowRpm = Mathf.Min(lowRpm, bus.Rpm); await Task.Yield(); }
            Check("01 pulls away on the clutch and changes up through the gears", bus.Manual != null && t60 > 8f && t60 < 25f && gears >= 4 && lowRpm > 600f, $"0-60 km/h {t60:0.0} s, {gears} gears used, lowest engine speed {lowRpm:0} rpm");
            await Place(0f, 118f); inp.mAccel = true; await Sim(25f);
            Check("02 real top speed on the flat (target 125)", bus.SpeedKmh > 121f && bus.SpeedKmh < 128f && bus.Gear == 6, $"{bus.SpeedKmh:0.0} km/h in gear {bus.Gear} at {bus.Rpm:0} rpm");
            foreach (var (g, want) in new[] { (0.06f, 69f), (0.10f, 47f) })
            {
                await Place(g, want); inp.mAccel = true; await Sim(22f); float v1 = bus.SpeedKmh; await Sim(6f);
                Check($"03 climbs {g * 100:0} % at the calculated speed ({want:0} km/h, 13.5 t)", Mathf.Abs(bus.SpeedKmh - want) < 6f && Mathf.Abs(bus.SpeedKmh - v1) < 3f, $"{v1:0.0} then {bus.SpeedKmh:0.0} km/h, gear {bus.Gear}, {bus.Rpm:0} rpm");
            }
            await Place(0.12f, 0f); inp.mBrake = true; await Sim(0.35f); inp.mBrake = false; await Sim(1f); Vector3 s0 = bus.transform.position; float back = 0; inp.mAccel = true; t0 = Time.time;
            while (Time.time - t0 < 6f) { back = Mathf.Min(back, Vector3.Dot(bus.transform.position - s0, bus.transform.forward)); await Task.Yield(); }
            Check("04 hill start on 12 %", bus.SpeedKmh > 5f && back > -0.3f, $"{bus.SpeedKmh:0.0} km/h after 6 s, rolled back {-back:0.00} m");
            await Place(0f, 40f); inp.mBrake = true; t0 = Time.time; while (bus.SpeedKmh > 1f && Time.time - t0 < 8f) await Task.Yield(); inp.mBrake = false; await Sim(1f);
            Check("05 braking to a stop does not stall the engine", bus.Engine == BusController.EngineState.Running && bus.Rpm > 500f && bus.SpeedKmh < 1f, $"{bus.Engine}, {bus.Rpm:0} rpm, {bus.SpeedKmh:0.0} km/h");
            await Place(0f, 60f); await Sim(0.5f); float c0 = rb.linearVelocity.magnitude; bus.Select(BusController.Selector.N); await Sim(0.2f); c0 = rb.linearVelocity.magnitude; t0 = Time.time; await Sim(5f); float dec = (c0 - rb.linearVelocity.magnitude) / (Time.time - t0), cm = c0 - dec * 2.5f;
            float wantDec = bus.rollingResistance * 9.81f + bus.dragCoefficient * cm * cm / rb.mass; bus.Select(BusController.Selector.D);
            Check("06 coasting in neutral: only air and rolling resistance slow the bus", Mathf.Abs(dec - wantDec) < 0.04f, $"{dec:0.000} m/s2, calculated {wantDec:0.000}");
            await Place(0f, 6f); bus.ResetTo(bus.transform.position, bus.transform.rotation); await Sim(1f); bool idle = bus.Engine == BusController.EngineState.Running; await Place(0f, 90f); await Sim(1f); rb.linearVelocity = Vector3.zero; await Sim(1.5f);
            Check("07 a sudden stop at speed does not stall the engine (clutch aid)", idle && bus.Engine == BusController.EngineState.Running, $"{bus.Engine}, gear {bus.Gear}");
            await Place(0f, 6f); inp.mSteerSlider = 1f; await Sim(3f); var f = bus.axles[0]; float a = Mathf.Max(Mathf.Abs(f.left.steerAngle), Mathf.Abs(f.right.steerAngle)), b = Mathf.Min(Mathf.Abs(f.left.steerAngle), Mathf.Abs(f.right.steerAngle));
            float minX = 1e9f, maxX = -1e9f; var outer = f.left.transform; t0 = Time.time;      // full right lock: the left front wheel runs on the outside
            while (Time.time - t0 < 45f) { inp.mAccel = bus.SpeedKmh < 7f; minX = Mathf.Min(minX, outer.position.x); maxX = Mathf.Max(maxX, outer.position.x); await Task.Yield(); }
            float rad = (maxX - minX) * 0.5f;
            Check("08 turning radius at the outer front wheel (derived from 10.25 m)", rad > 9.5f && rad < 11.5f, $"{rad:0.00} m, wheels {a:0.0} / {b:0.0} deg");
        }
        finally { inp.mAccel = inp.mBrake = false; inp.mSteerSlider = 0f; inp.sliderActive = false; SaveData.Current.steeringMode = steer0; GameManager.I.damage = dmg0; if (cond) cond.frozen = false; Object.Destroy(pad); bus.ResetTo(p0 + Vector3.up * 0.2f, q0); if (v0 != ModSchema.BuiltInId) host.Select(v0); }
        return $"Volvo drive tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
