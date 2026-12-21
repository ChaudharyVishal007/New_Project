// Air / fuel / coolant systems and gauges (P3-04).
//   unity command script run --file Tools/Tests/SystemsTests.cs --entry SystemsTests.Run --timeout 300
// 01-06 step VehicleSystemsModel with fixed inputs (deterministic, no scene); 07-10 need PLAY MODE (live bus).
// Model values are APPROXIMATIONS of a 12 m diesel coach; the checks test plausible ranges, not a real vehicle.
using System.Collections.Generic;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class SystemsTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }

    static VehicleSystemsModel.Inputs Idle(bool hb = false) => new VehicleSystemsModel.Inputs { engineRunning = true, rpm = 600f, load01 = 0.05f, handbrake = hb };
    static void Sim(VehicleSystemsModel m, VehicleSystemsModel.Inputs i, float seconds, float dt = 0.1f) { for (float t = 0; t < seconds; t += dt) m.Step(i, dt); }

    public static async Task<string> Run()
    {
        lines.Clear(); pass = fail = 0;

        // 01 compressor: fills to cut-out, then holds off until cut-in (governor hysteresis)
        var m = new VehicleSystemsModel(new VehicleSystemsConfig { airStart = 6f });
        float t = 0; while (m.AirBar < 8.09f && t < 300f) { m.Step(Idle(), 0.1f); t += 0.1f; }
        float atCutOut = m.AirBar; bool stopped; Sim(m, Idle(), 10f); stopped = !m.Compressing && m.AirBar < atCutOut;
        Check("01 compressor fills 6 → 8.1 bar at idle, then stops (cut-in 7.2)", t < 60f && stopped, $"{t:0} s to {atCutOut:0.00} bar; after 10 s {m.AirBar:0.00} bar, compressing {m.Compressing}");

        // 02 brakes: a full application uses air, releasing uses none; pumping the pedal empties the tank, low-air warns
        m = new VehicleSystemsModel(new VehicleSystemsConfig()); var off = new VehicleSystemsModel.Inputs { handbrake = true };
        float a0 = m.AirBar; off.brake01 = 1f; m.Step(off, 0.01f); float a1 = m.AirBar; off.brake01 = 0f; m.Step(off, 0.01f); float a2 = m.AirBar;
        for (int k = 0; k < 8; k++) { off.brake01 = 1f; m.Step(off, 0.01f); off.brake01 = 0f; m.Step(off, 0.01f); }
        Check("02 full brake application uses ~0.35 bar, release none; pumping with the engine off → LOW AIR", Mathf.Abs(a0 - a1 - 0.35f) < 0.01f && Mathf.Abs(a1 - a2) < 0.01f && m.LowAir,
              $"{a0:0.00} → {a1:0.00} (apply) → {a2:0.00} (release); after 8 more: {m.AirBar:0.00} bar, LowAir {m.LowAir}");

        // 03 parking brake release and a door movement cost air
        m = new VehicleSystemsModel(new VehicleSystemsConfig()); var i3 = new VehicleSystemsModel.Inputs { handbrake = true };
        a0 = m.AirBar; i3.handbrake = false; m.Step(i3, 0.01f); a1 = m.AirBar; i3.doorMoved = true; m.Step(i3, 0.01f); a2 = m.AirBar;
        Check("03 parking-brake release and door movement use air", a0 - a1 > 0.2f && a1 - a2 > 0.05f, $"release {a0 - a1:0.00} bar, door {a1 - a2:0.00} bar");

        // 04 fuel: idle 2 L/h; 50 km/h cruise at load 0.3 lands in a plausible coach range (APPROXIMATION)
        m = new VehicleSystemsModel(new VehicleSystemsConfig()); float f0 = m.FuelLitres; Sim(m, new VehicleSystemsModel.Inputs { engineRunning = true, rpm = 600f }, 3600f, 1f); float idleL = f0 - m.FuelLitres;
        m = new VehicleSystemsModel(new VehicleSystemsConfig()); f0 = m.FuelLitres;
        Sim(m, new VehicleSystemsModel.Inputs { engineRunning = true, rpm = 1400f, load01 = 0.3f, speedMs = 13.9f }, 3600f, 1f);
        float per100 = (f0 - m.FuelLitres) / 50f * 100f;
        Check("04 fuel: idle ~2 L/h; 50 km/h cruise 20-35 L/100 km", Mathf.Abs(idleL - 2f) < 0.05f && per100 > 20f && per100 < 35f, $"idle {idleL:0.00} L/h; cruise {per100:0.0} L/100 km; tank {m.cfg.tankLitres:0} L");

        // 05 coolant: warms at idle, settles near the thermostat, a long full-load climb does not overheat, off cools
        m = new VehicleSystemsModel(new VehicleSystemsConfig()); float tw = 0; while (m.CoolantC < 80f && tw < 1200f) { m.Step(Idle(), 1f); tw += 1f; }
        Sim(m, Idle(), 1800f, 1f); float idleC = m.CoolantC;
        Sim(m, new VehicleSystemsModel.Inputs { engineRunning = true, rpm = 1800f, load01 = 0.9f, speedMs = 7f }, 1800f, 1f); float climbC = m.CoolantC;
        Sim(m, new VehicleSystemsModel.Inputs(), 600f, 1f); float offC = m.CoolantC;
        Check("05 coolant: 60 → 80 °C in < 5 min idling; idle ~80-90; 30 min full-load climb < 100 (no overheat); off cools",
              tw < 300f && idleC > 80f && idleC < 90f && climbC < 100f && !m.Overheat && offC < climbC - 5f,
              $"warm-up {tw:0} s; idle {idleC:0.0} °C; climb {climbC:0.0} °C; 10 min off {offC:0.0} °C");

        // 06 empty tank: Empty, no further use; AddFuel clamps to the tank
        m = new VehicleSystemsModel(new VehicleSystemsConfig { fuelStart01 = 0.0001f }); Sim(m, Idle(), 60f);
        bool empty = m.Empty; float added = m.AddFuel(1000f);
        Check("06 empty tank flags Empty; refuel clamps to the tank", empty && Mathf.Abs(m.FuelLitres - m.cfg.tankLitres) < 0.01f, $"empty {empty}; added {added:0.0} L → {m.FuelLitres:0.0} L");

        if (!Application.isPlaying) { lines.Add("07-10 NOT RUN: need Play Mode"); return Summary(); }
        Application.runInBackground = true;

        // 07 live: systems on the bus, gauges show the model
        var bus = Object.FindFirstObjectByType<BusController>(); var sys = bus.GetComponent<BusSystems>(); var g = Object.FindFirstObjectByType<SystemsGauges>();
        await Seconds(0.5f);
        // cockpit: since brief 4 the cluster's centre display (ClusterDisplay) shows it, not SystemsGauges' old text line
        var cd = bus.GetComponent<ClusterDisplay>();
        bool cockpit = cd && cd.Built && Mathf.Abs(cd.FuelShown - sys.Model.Fuel01) < 0.02f;
        bool shows = sys && g && g.Readout.Contains($"AIR {sys.Model.AirBar:0.0} bar") && g.Readout.Contains($"FUEL {sys.Model.Fuel01 * 100f:0} %") && cockpit;
        Check("07 BusSystems on the bus; screen and cockpit gauges show it", shows, g ? $"{g.Readout}; cockpit display {(cd ? $"fuel {cd.FuelShown:0.00}" : "none")}" : "no gauges");
        if (!sys || !g) return Summary();

        // 08 live: the running engine burns fuel; a door movement uses air
        var model0 = sys.Model; float fuelA = sys.Model.FuelUsedLitres, airA = sys.Model.AirBar;
        var door = bus.GetComponent<BusDoor>(); door.Toggle(); await Seconds(2f); float airB = sys.Model.AirBar; door.Toggle(); await Seconds(1.5f);
        Check("08 live: engine burns fuel; the door uses air", sys.Model.FuelUsedLitres > fuelA && (airA - airB > 0.05f || sys.Model.Compressing),
              $"fuel used +{(sys.Model.FuelUsedLitres - fuelA) * 1000f:0.0} mL in 3.5 s; air {airA:0.00} → {airB:0.00} bar");

        // 09 live: low air turns the gauge red and the cockpit shows LOW AIR
        sys.Model = new VehicleSystemsModel(new VehicleSystemsConfig { airStart = 4f }); await Seconds(0.6f);
        // cockpit: since brief 4 the cluster's LOW AIR lamp (ClusterDisplay), not SystemsGauges' old text line
        string ck = cd ? string.Join(",", cd.LitLamps) : "no display";
        bool red = g.AirColor.r > 0.8f && g.AirColor.g < 0.4f;
        Check("09 low air: red on screen, LOW AIR in the cockpit", red && ck.Contains("LOW AIR"), $"'{g.Readout.Split('|')[0].Trim()}' colour {g.AirColor}; cockpit lamps '{ck}'");

        // 10 live: an empty tank stops the engine; refuelled, it restarts
        sys.Model = new VehicleSystemsModel(new VehicleSystemsConfig { fuelStart01 = 0f }); await Seconds(1.5f);
        var stoppedState = bus.Engine;
        sys.Model.AddFuel(100f); bus.StartEngine(); float ts = Time.time;
        while (Time.time < ts + 8f && bus.Engine != BusController.EngineState.Running) await Task.Yield();
        Check("10 out of fuel stops the engine; refuelled it restarts", stoppedState != BusController.EngineState.Running && bus.Engine == BusController.EngineState.Running,
              $"empty → {stoppedState}; refuelled → {bus.Engine} in {Time.time - ts:0.0} s");
        sys.Model = model0;
        return Summary();
    }

    static string Summary() => $"Systems tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
