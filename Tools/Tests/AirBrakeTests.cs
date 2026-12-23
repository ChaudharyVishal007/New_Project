// Brief 4: dual-circuit air brakes and spring brakes (VehicleSystemsModel, BusSystems → BusController brake torque).
//   unity command script run --file Tools/Tests/AirBrakeTests.cs --entry AirBrakeTests.Run --timeout 600
// 01-04 step the model with fixed inputs (deterministic, no scene). 05-07 need PLAY MODE: the live bus with models
// started in fixed air states. Thresholds are APPROXIMATIONS (VehicleSystemsConfig); the checks test the behaviour
// the user chose on 2026-12-21: spring brakes at low air, one circuit failing leaves the other axle braking.
using System.Collections.Generic;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class AirBrakeTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static VehicleSystemsModel.Inputs Idle(bool stopped = true) => new VehicleSystemsModel.Inputs { engineRunning = true, rpm = 600f, load01 = 0.05f, stationary = stopped };
    static void Sim(VehicleSystemsModel m, VehicleSystemsModel.Inputs i, float seconds, float dt = 0.1f) { for (float t = 0; t < seconds; t += dt) m.Step(i, dt); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t0 = Time.time; while (Time.time - t0 < s) await Frames(1); }

    public static async Task<string> Run()
    {
        lines.Clear(); pass = fail = 0;

        // 01 both circuits fill; the warning watches the lower one
        var m = new VehicleSystemsModel(new VehicleSystemsConfig { airStart = 6f });
        Sim(m, Idle(), 60f);
        Check("01 the compressor fills both circuits; AirBar is the lower circuit", m.PrimaryBar > 7.9f && m.SecondaryBar > 7.9f && Mathf.Approximately(m.AirBar, Mathf.Min(m.PrimaryBar, m.SecondaryBar)),
              $"primary {m.PrimaryBar:0.00}, secondary {m.SecondaryBar:0.00}, AirBar {m.AirBar:0.00}");

        // 02 one circuit fails: that axle loses its service brakes, the other keeps them; no spring brakes
        m = new VehicleSystemsModel(new VehicleSystemsConfig()); m.primaryExtraLeak = 0.5f;
        Sim(m, new VehicleSystemsModel.Inputs { stationary = false }, 20f);   // engine off: no refill
        Check("02 primary circuit leaking: rear service brakes fade, front stay, LOW AIR on, spring brakes off (fed by the secondary)",
              m.RearService01 < 0.05f && m.FrontService01 > 0.99f && m.LowAir && !m.SpringApplied,
              $"primary {m.PrimaryBar:0.0}, secondary {m.SecondaryBar:0.0} bar; rear {m.RearService01:0.00}, front {m.FrontService01:0.00}, spring {m.Spring01:0.00}");

        // 03 both circuits lose air: spring brakes come on progressively, fully at the bottom
        var cfg = new VehicleSystemsConfig();
        m = new VehicleSystemsModel(new VehicleSystemsConfig { airStart = 3.5f });
        m.Step(new VehicleSystemsModel.Inputs { stationary = false }, 0.01f); float mid = m.Spring01;
        m = new VehicleSystemsModel(new VehicleSystemsConfig { airStart = 2.2f });
        m.Step(new VehicleSystemsModel.Inputs { stationary = false }, 0.01f); float full = m.Spring01;
        Check("03 spring brakes: partly on at 3.5 bar, fully on at 2.2 bar (release 4.5, full 2.5)", mid > 0.3f && mid < 0.7f && full > 0.99f, $"3.5 bar → {mid:0.00}, 2.2 bar → {full:0.00}");

        // 04 applied at a standstill, they stay on until the air is back above the reset pressure
        m = new VehicleSystemsModel(new VehicleSystemsConfig { airStart = 3.0f });
        m.Step(Idle(), 0.1f); bool on = m.SpringApplied;
        float t = 0f, releasedAt = -1f; while (t < 120f) { m.Step(Idle(), 0.1f); t += 0.1f; if (!m.SpringApplied) { releasedAt = Mathf.Max(m.PrimaryBar, m.SecondaryBar); break; } }
        Check("04 after a stop with low air the spring brakes hold until the compressor refills above 5.0 bar", on && releasedAt >= cfg.springResetAbove,
              $"applied {on}, released at {releasedAt:0.00} bar after {t:0} s at idle");

        // 04b a stab of one frame uses only the air that reached the chambers (stabs used to cost a full application each and locked the spring brakes)
        float Stabs(float fill) { var q = new VehicleSystemsModel(new VehicleSystemsConfig { chamberFillSeconds = fill }); float before = q.AirBar; for (int k = 0; k < 10; k++) { var u = new VehicleSystemsModel.Inputs { brake01 = 1f, handbrake = true }; q.Step(u, 0.02f); u.brake01 = 0f; q.Step(u, 0.02f); } return before - q.AirBar; }
        float now = Stabs(cfg.chamberFillSeconds), old = Stabs(0.01f);
        Check("04b ten one-frame stabs of the pedal use less air than one full application", now < cfg.brakeFullApplication && old > cfg.brakeFullApplication * 9f, $"{now:0.00} bar (charged at once, as before: {old:0.00} bar)");

        if (!Application.isPlaying) { lines.Add("05-07 NOT RUN: need Play Mode"); return Summary(); }
        TitleMenu.Dismiss(); await Frames(3);
        var bus = Object.FindFirstObjectByType<BusController>(); var sys = bus ? bus.GetComponent<BusSystems>() : null; var inp = BusInput.I;
        if (!bus || !sys || !inp) { lines.Add("05-07 NOT RUN: no bus"); return Summary(); }
        var model0 = sys.Model;
        try
        {
            if (bus.Engine != BusController.EngineState.Running) { bus.StartEngine(); await Seconds(3f); }
            inp.mBrake = true; await Seconds(1.5f); inp.mBrake = false; await Seconds(0.3f);

            // 05 no air: the bus cannot pull away
            sys.Model = new VehicleSystemsModel(new VehicleSystemsConfig { airStart = 2.0f }); await Frames(3);
            inp.mAccel = true; await Seconds(3f); float vLow = bus.SpeedKmh; inp.mAccel = false;
            Check("05 with the spring brakes on (2 bar) full throttle cannot move the bus", sys.Model.SpringApplied && vLow < 1.5f && bus.springBrake01 > 0.99f, $"{vLow:0.0} km/h after 3 s, spring {bus.springBrake01:0.00}");

            // 06 normal air: it pulls away
            sys.Model = model0; await Frames(3);
            inp.mAccel = true; await Seconds(3f); float vOk = bus.SpeedKmh; inp.mAccel = false;
            Check("06 with normal air the same throttle pulls away", !sys.Model.SpringApplied && vOk > 3f && bus.springBrake01 < 0.01f, $"{vOk:0.0} km/h after 3 s");

            // 07 front circuit empty: on a flat stretch of the route (autopilot steering, as PowertrainTests 05), a full-pedal stop
            // 40 → 5 km/h is clearly weaker than with both circuits, but the rear axle still brakes
            var route = RoutePath.Main; float flat = FindFlat(route, 700f);
            sys.Model = model0; float both = await BrakeTest(bus, inp, route, flat);
            var frontGone = new VehicleSystemsModel(new VehicleSystemsConfig()); frontGone.secondaryExtraLeak = 50f;
            sys.Model = frontGone; float rearOnly = await BrakeTest(bus, inp, route, flat);
            Check("07 with the front (secondary) circuit empty the bus still brakes, but clearly less", rearOnly > 2f && rearOnly < both * 0.8f && sys.Model.FrontService01 < 0.01f,
                  $"both circuits {both:0.00} m/s², rear only {rearOnly:0.00} m/s² (front service {sys.Model.FrontService01:0.00})");
        }
        finally
        {
            sys.Model = model0; inp.mAccel = false; inp.mBrake = true; await Seconds(2f); inp.mBrake = false;
        }
        return Summary();
    }

    static async Task Frame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); }
    static Task Wait(float s) => Seconds(s);
    static float H(RoutePath r, float s) { r.Sample(s, 0f, out var p, out _); return p.y; }
    static float FindFlat(RoutePath r, float len)
    {
        float best = -1, bestG = 99;
        for (float s = 200f; s + len < r.Length - 200f; s += 50f)
        {
            float g = 0; for (float u = s; u < s + len; u += 25f) g = Mathf.Max(g, Mathf.Abs(H(r, u + 25f) - H(r, u)) / 25f * 100f);
            if (g < bestG) { bestG = g; best = s; }
            if (g < 1.5f) return s;
        }
        return best;
    }
    static float Lane(RoutePath r, float s) { var info = r.RoadAt(s); float w = info != null && info.widthM > 1f ? info.widthM : 6.4f; return w < 5.5f ? 0f : -Mathf.Min(1.7f, w * 0.5f - 1.5f); }

    /// <summary>Powered run-up to 42 km/h on the flat, then full pedal: mean deceleration from 40 to 5 km/h (m/s²).</summary>
    static async Task<float> BrakeTest(BusController bus, BusInput inp, RoutePath route, float s0)
    {
        int steer0 = SaveData.Current.steeringMode; SaveData.Current.steeringMode = 2; inp.sliderActive = true;
        route.Sample(s0, Lane(route, s0), out var p, out var f); f.y = 0;
        bus.ResetTo(p + Vector3.up * 0.4f, Quaternion.LookRotation(f.normalized));
        if (bus.Engine != BusController.EngineState.Running) bus.StartEngine();
        await Wait(2f);
        int hint = -1; float t0 = Time.time, tA = -1, tB = -1; bool braking = false;
        while (Time.time - t0 < 60f)
        {
            float s = route.Project(bus.transform.position, ref hint, out _, out _);
            route.Sample(s + 8f + bus.SpeedKmh * 0.18f, Lane(route, s), out var tgt, out _);
            var local = bus.transform.InverseTransformPoint(tgt);
            inp.mSteerSlider = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * 2.2f, -1f, 1f);
            if (!braking && bus.SpeedKmh >= 42f) braking = true;
            inp.mAccel = !braking; inp.mBrake = braking; inp.mBrakeAmount = 1f;
            await Frame();
            float v = bus.SpeedKmh;
            if (braking && tA < 0 && v <= 40f) tA = Time.time;
            if (braking && tA > 0 && v <= 5f) { tB = Time.time; break; }
        }
        inp.mBrake = false; inp.mSteerSlider = 0f; SaveData.Current.steeringMode = steer0;   // released before automatic reverse engages
        return tA > 0 && tB > tA ? (35f / 3.6f) / (tB - tA) : -1f;
    }

    static string Summary() => $"Air brake tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
