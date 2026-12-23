// Brief 4 (PLAY MODE): the instrument cluster shows live vehicle state (ClusterDisplay + CockpitInstruments).
//   unity command script run --file Tools/Tests/CockpitTests.cs --entry CockpitTests.Run --timeout 300
// The systems model is swapped for models started in fixed states (low air, low fuel, hot) to check the gauges and
// lamps follow it; the engine is stopped and restarted to check the oil / charge lamps and the start-up lamp check.
// A control passes only when its display follows the simulation value, not because something animates.
// State is restored afterwards (model, parking brake, engine running).
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class CockpitTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Until(System.Func<bool> c, float seconds) { float t0 = Time.realtimeSinceStartup; while (!c() && Time.realtimeSinceStartup - t0 < seconds) await Frames(1); }
    static string Lit(ClusterDisplay d) => string.Join(",", d.LitLamps);

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        TitleMenu.Dismiss(); await Frames(3);
        var bus = Object.FindFirstObjectByType<BusController>(); var ci = bus ? bus.GetComponent<CockpitInstruments>() : null;
        var d = bus ? bus.GetComponent<ClusterDisplay>() : null; var sys = bus ? bus.GetComponent<BusSystems>() : null;
        if (!bus || !ci || !d || !sys) return "NOT RUN: cockpit parts missing";
        var model0 = sys.Model;
        try
        {
            if (bus.Engine != BusController.EngineState.Running) { bus.StartEngine(); await Until(() => bus.Engine == BusController.EngineState.Running, 8f); }
            await Frames(10);

            // 01 the display sits between the dials and faces the driver's eye
            var screen = d.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "Screen");
            var eye = bus.transform.Find("CabinEye") ?? bus.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "CabinEye");
            bool between = false; float facing = 0f;
            if (screen && ci.speedNeedle && ci.rpmNeedle && eye)
            {
                Vector3 a = ci.rpmNeedle.position, b = ci.speedNeedle.position, p = screen.transform.position;
                float t = Vector3.Dot(p - a, b - a) / (b - a).sqrMagnitude; between = t > 0.4f && t < 0.6f;
                facing = Vector3.Dot(-screen.transform.forward, (eye.position - p).normalized);   // the quad is seen from its -z side
            }
            Check("01 the centre display is built between the dials and faces the driver", d.Built && between && facing > 0.5f, $"built {d.Built}, between {between}, facing {facing:0.00}");

            // 02 bars follow the live model
            var m = sys.Model; await Frames(3);
            bool live = Mathf.Abs(d.AirShown - m.PrimaryBar / 10f) < 0.02f && Mathf.Abs(d.Air2Shown - m.SecondaryBar / 10f) < 0.02f && Mathf.Abs(d.FuelShown - m.Fuel01) < 0.02f && Mathf.Abs(d.TempShown - Mathf.InverseLerp(40f, 120f, m.CoolantC)) < 0.02f;
            Check("02 air, fuel and coolant bars show the simulated values", live, $"air {m.AirBar:0.0} bar → {d.AirShown:0.00}, fuel {m.Fuel01:0.00} → {d.FuelShown:0.00}, coolant {m.CoolantC:0} °C → {d.TempShown:0.00}");

            // 03-05 warnings from fixed states
            sys.Model = new VehicleSystemsModel(new VehicleSystemsConfig { airStart = 4f }); await Frames(4);
            Check("03 low air: the AIR bar drops, LOW AIR and STOP light", d.AirShown < 0.45f && d.LitLamps.Contains("LOW AIR") && d.LitLamps.Contains("STOP"), $"air {sys.Model.AirBar:0.0} bar, lit {Lit(d)}");
            sys.Model = new VehicleSystemsModel(new VehicleSystemsConfig { fuelStart01 = 0.05f }); await Frames(4);
            Check("04 low fuel: the FUEL bar drops and LOW FUEL lights (no STOP)", d.FuelShown < 0.08f && d.LitLamps.Contains("LOW FUEL") && !d.LitLamps.Contains("STOP"), $"fuel {sys.Model.Fuel01:0.00}, lit {Lit(d)}");
            var hot = new VehicleSystemsConfig(); hot.coolantStart = hot.overheatWarning + 4f;
            sys.Model = new VehicleSystemsModel(hot); await Frames(4);
            Check("05 overheating: TEMP and STOP light", d.LitLamps.Contains("TEMP") && d.LitLamps.Contains("STOP"), $"coolant {sys.Model.CoolantC:0} °C, lit {Lit(d)}");
            sys.Model = model0; await Frames(4);
            Check("06 normal state: no warning lamps while running", !d.LitLamps.Any(), $"lit '{Lit(d)}'");

            // 07 parking brake lamp follows the real input
            BusInput.I.mHandbrake = true; await Frames(3); bool pOn = d.LitLamps.Contains("PARK");
            BusInput.I.mHandbrake = false; await Frames(3); bool pOff = !d.LitLamps.Contains("PARK");
            Check("07 the P lamp follows the parking brake", pOn && pOff, $"on {pOn}, off {pOff}");

            // 08 tachometer follows the engine RPM
            await Frames(20);
            float want = ci.NeedleAngle(bus.Rpm / ci.rpmMax) * (ci.rpmSweepDeg > 0f ? ci.rpmSweepDeg / ci.sweepDeg : 1f);   // the 9600 dials have different sweeps
            Check("08 the tachometer needle shows the engine RPM", Mathf.Abs(ci.RpmNeedleDeg - want) < 4f, $"rpm {bus.Rpm:0}, needle {ci.RpmNeedleDeg:0.0}° vs {want:0.0}°");

            // 09 engine off: oil and charge lamps; restart: lamp check with needle sweep, then they go out
            bus.StopEngine(); await Until(() => bus.Engine == BusController.EngineState.Off, 8f); await Frames(4);
            bool offLamps = d.LitLamps.Contains("OIL") && d.LitLamps.Contains("CHARGE");
            bus.StartEngine(); await Frames(3);
            bool check = false; int maxLit = 0; float maxSweep = 0f; float t1 = Time.realtimeSinceStartup;
            while (bus.Engine == BusController.EngineState.Starting && Time.realtimeSinceStartup - t1 < 8f)
            { await Frames(1); if (d.LampCheck) check = true; maxLit = Mathf.Max(maxLit, d.LitLamps.Count()); maxSweep = Mathf.Max(maxSweep, ci.needleSweep01); }
            await Frames(10);
            bool after = !d.LitLamps.Contains("OIL") && !d.LitLamps.Contains("CHARGE") && ci.needleSweep01 < 0f;
            Check("09 engine off lights OIL and CHARGE; starting runs a lamp check (all lamps, needle sweep); running clears them",
                  offLamps && check && maxLit == d.LampCount && maxSweep > 0.9f && after, $"off lamps {offLamps}, check {check}, max lit {maxLit}/{d.LampCount}, sweep {maxSweep:0.00}, after start '{Lit(d)}'");

            // 10 old text line gone; dials backlit by day
            var sg = Object.FindFirstObjectByType<SystemsGauges>();
            var old = bus.GetComponentsInChildren<TextMesh>(true).FirstOrDefault(t => t.name == "SystemsText");
            var mpb = new MaterialPropertyBlock(); if (ci.dialPrint) ci.dialPrint.GetPropertyBlock(mpb);
            var lights = bus.GetComponent<BusLights>(); bool night = lights && lights.HeadlightsOn;
            float back = mpb.GetColor("_EmissionColor").maxColorComponent;
            Check("10 the old text line is gone and the dials are backlit (also by day)", (!sg || sg.cockpitText == null) && (!old || !old.gameObject.activeInHierarchy) && back > 0.5f,
                  $"old line {(old ? old.gameObject.activeInHierarchy.ToString() : "none")}, backlight {back:0.00} (headlights {night})");
        }
        finally
        {
            sys.Model = model0;
            if (BusInput.I) BusInput.I.mHandbrake = false;
            if (bus.Engine == BusController.EngineState.Off || bus.Engine == BusController.EngineState.Stopping) bus.StartEngine();
        }
        return $"Cockpit tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
