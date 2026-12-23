// Powertrain variants and brake tuning (PLAY MODE), P5-04: design/gdd/powertrain.md §8.
//   unity command script run --file Tools/Tests/PowertrainTests.cs --entry PowertrainTests.Run --args '["<abs path>/Examples/VehicleMods/example_midi_coach"]' --timeout 1500
// 01–02 vehicle.json 'powertrain' parses and validates; 03 each built-in bus gets its powertrain, the HRTC bus its own back;
// 04 a mod without 'powertrain' gets the format's standard values; 05 full-pedal stop 40 → 5 km/h on the flat, every bus 6.0–7.0 m/s²;
// 06 0–40 km/h on the flat (midi faster than ordinary); 07 each reaches 60 km/h on the flat; 08 each climbs the steepest
// stretch of the Kangra route from a standstill; 09 garage shows the engine and gearbox. Real save snapshotted and restored.
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;
using UnityEngine.UI;

public static class PowertrainTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Wait(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }
    static async Task Frame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); }
    const string Key = "bharatbus_save_v1", BackupKey = "bharatbus_save_v1_backup";
    static readonly string[] Buses = { ModSchema.BuiltInId, "hill_midi", "hill_ordinary", "shimla_ordinary" };

    const string GoodPt = @"{""engine"": {""torqueCurve"": [[650, 330], [1200, 600], [1800, 600], [2600, 430], [2750, 0]], ""idleRpm"": 650, ""maxRpm"": 2600, ""engineBrakeNm"": 300},
        ""gearbox"": {""type"": ""automatic"", ""ratios"": [3.49, 1.86, 1.41, 1.0, 0.75], ""reverseRatio"": 3.8, ""finalDrive"": 6.8, ""shiftTime"": 0.4},
        ""retarderNm"": 0, ""brakeTorque"": 14000, ""maxSpeedKmh"": 80}";

    static string With(string baseJson, string pt) { var t = baseJson.TrimEnd(); return t.Substring(0, t.Length - 1).TrimEnd() + ",\n\"powertrain\": " + pt + "\n}"; }

    public static async Task<string> Run(string exampleDir)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        SaveData.Save();
        string realMain = PlayerPrefs.GetString(Key, ""), realBackup = PlayerPrefs.GetString(BackupKey, "");
        var host = VehicleHost.I; var bus = host.GetComponent<BusController>(); var inp = BusInput.I;
        var cond = host.GetComponent<BusCondition>(); if (cond) cond.frozen = true;   // no wear during the measurements
        string tmp = Path.Combine(Path.GetTempPath(), "bbs_powertrain_" + System.DateTime.UtcNow.Ticks);
        try
        {
            // ---- parsing and validation
            string exJson = File.ReadAllText(Path.Combine(exampleDir, "vehicle.json"));
            var e0 = new List<string>(); var w0 = new List<string>();
            var plain = ModSchema.ParseVehicle(exJson, e0, w0);
            var e1 = new List<string>(); var w1 = new List<string>();
            var good = ModSchema.ParseVehicle(With(exJson, GoodPt), e1, w1);
            var bad = new (string what, string from, string to)[]
            {
                ("ratios not decreasing", "[3.49, 1.86, 1.41, 1.0, 0.75]", "[3.49, 1.86, 1.91, 1.0, 0.75]"),
                ("3 gears", "[3.49, 1.86, 1.41, 1.0, 0.75]", "[3.49, 1.41, 1.0]"),
                ("curve of 2 points", "[[650, 330], [1200, 600], [1800, 600], [2600, 430], [2750, 0]]", "[[650, 330], [2750, 0]]"),
                ("idle above max", @"""idleRpm"": 650", @"""idleRpm"": 900, ""x"": 0"),
                ("curve short of maxRpm", @"[2600, 430], [2750, 0]", @"[2400, 430], [2500, 0]"),
                ("brake torque 100 Nm", @"""brakeTorque"": 14000", @"""brakeTorque"": 100"),
                ("manual gearbox", @"""type"": ""automatic""", @"""type"": ""manual"""),
                ("ratio as text", "[3.49, 1.86, 1.41, 1.0, 0.75]", @"[3.49, ""x"", 1.41, 1.0, 0.75]"),
            };
            var refused = new List<string>();
            foreach (var b in bad)
            {
                var pt = GoodPt.Replace(b.from, b.to); if (pt == GoodPt) { refused.Add(b.what + ": PATTERN MISSING"); continue; }
                if (b.what == "idle above max") pt = pt.Replace(@"""maxRpm"": 2600", @"""maxRpm"": 1300");
                var e = new List<string>(); ModSchema.ParseVehicle(With(exJson, pt), e, new List<string>());
                refused.Add(e.Count > 0 ? $"{b.what}: refused ({e[0]})" : $"{b.what}: ACCEPTED");
            }
            Check("01 'powertrain' parses; a vehicle without it has none; each bad value is refused",
                  e0.Count == 0 && plain.powertrain == null && e1.Count == 0 && good.powertrain != null && good.powertrain.gearRatios.Length == 5
                  && Mathf.Approximately(good.powertrain.finalDrive.Value, 6.8f) && good.powertrain.torqueCurve.Length == 5 && refused.All(r => r.Contains("refused")),
                  $"plain errors {e0.Count}; good errors {string.Join(" ", e1)}; " + string.Join(" | ", refused.Select(r => r.Length > 90 ? r.Substring(0, 90) : r)));
            var e2 = new List<string>(); var partial = ModSchema.ParseVehicle(With(exJson, @"{""brakeTorque"": 15000}"), e2, new List<string>());
            var hrtc = host.BuiltInPowertrain; var std = PowertrainConfig.FormatDefaults; var over = partial.powertrain?.Over(std);
            Check("02 a partial powertrain takes the format's standard values for what it leaves out", e2.Count == 0 && over != null && over.brakeTorque == 15000 && over.finalDrive == std.finalDrive && !over.manual
                  && over.gearRatios.SequenceEqual(std.gearRatios) && Mathf.Approximately(over.PeakNm, std.PeakNm) && over.retarderNm == std.retarderNm,
                  $"brake {over?.brakeTorque}, fd {over?.finalDrive} (standard {std.finalDrive}), gears {over?.gearRatios.Length}, peak {over?.PeakNm:0} Nm, retarder {over?.retarderNm}");

            // ---- built-in buses
            var got = new Dictionary<string, BusController.Powertrain>();
            foreach (var id in new[] { "hill_midi", "hill_ordinary", "shimla_ordinary", ModSchema.BuiltInId }) { host.Select(id); await Wait(0.5f); got[id] = bus.GetPowertrain(); }
            var m = got["hill_midi"]; var o = got["hill_ordinary"]; var l = got["shimla_ordinary"]; var h = got[ModSchema.BuiltInId];
            Check("03 each built-in bus gets its powertrain; the HRTC bus gets its own back",
                  Mathf.Approximately(m.PeakNm, 640) && m.gearRatios.Length == 5 && Mathf.Approximately(m.finalDrive, 6.2f) && m.retarderNm == 0
                  && Mathf.Approximately(o.PeakNm, 410) && o.gearRatios.Length == 5 && Mathf.Approximately(o.finalDrive, 5.11f) && Mathf.Approximately(o.maxSpeedKmh, 94f)
                  && Mathf.Approximately(l.PeakNm, 550) && l.gearRatios.Length == 5 && Mathf.Approximately(l.maxSpeedKmh, 87f) && l.retarderNm == 0 && o.retarderNm == 0
                  && Mathf.Approximately(h.PeakNm, hrtc.PeakNm) && h.gearRatios.Length == 6 && h.finalDrive == hrtc.finalDrive && Mathf.Approximately(h.PeakNm, 1200) && Mathf.Approximately(h.maxSpeedKmh, 125f) && h.manual && !m.manual && !o.manual && !l.manual && h.retarderNm == hrtc.retarderNm && h.brakeTorque == hrtc.brakeTorque,
                  $"midi {Sum(m)}; ordinary {Sum(o)}; Leyland {Sum(l)}; HRTC {Sum(h)}");

            // ---- a mod without powertrain (temporary mod folder; the real one is untouched)
            Directory.CreateDirectory(tmp); ModRegistry.SetRootForTests(Path.Combine(tmp, "Mods"));
            string pkg = Path.Combine(tmp, "ex.vehiclemod");
            using (var fs = new FileStream(pkg, FileMode.CreateNew)) using (var z = new ZipArchive(fs, ZipArchiveMode.Create))
                foreach (var f in Directory.GetFiles(exampleDir)) { var en = z.CreateEntry(Path.GetFileName(f)); using var s = en.Open(); var b = File.ReadAllBytes(f); s.Write(b, 0, b.Length); }
            var imp = ModRegistry.Import(pkg); bool sel = imp.ok && host.Select(imp.vehicleId); await Wait(0.5f);
            var x = bus.GetPowertrain();
            Check("04 a mod without 'powertrain' drives with the format's standard powertrain", sel && !x.manual && x.finalDrive == std.finalDrive && x.gearRatios.SequenceEqual(std.gearRatios) && x.brakeTorque == std.brakeTorque && Mathf.Approximately(x.PeakNm, std.PeakNm),
                  $"{imp.vehicleId} selected {sel}: {Sum(x)}");
            host.Select(ModSchema.BuiltInId); ModRegistry.SetRootForTests(null); await Wait(0.5f);

            // ---- measurements on the real route
            var route = RoutePath.Main;
            float flat = FindFlat(route, 700f), climb = FindClimb(route, 300f, out float climbPct);
            lines.Add($"INFO flat stretch from s {flat:0} m (700 m, |grade| < 1.5 %); steepest 300 m climb from s {climb:0} m, mean {climbPct:0.0} %");
            var decel = new Dictionary<string, float>(); var accel = new Dictionary<string, float>(); var top = new Dictionary<string, float>(); var hill = new Dictionary<string, string>(); var hillOk = new Dictionary<string, bool>();
            foreach (var id in Buses)
            {
                host.Select(id); await Wait(1f);
                // 0–40 km/h and top speed on the flat, then the full-pedal stop
                var r = await Drive(bus, inp, route, flat, flat + 700f, 200f, measureFrom: 0f);
                accel[id] = r.t40; top[id] = r.maxKmh;
                decel[id] = await BrakeTest(bus, inp, route, flat);
                // the steepest climb from a standstill at full throttle
                var c = await Drive(bus, inp, route, climb, climb + 300f, 200f, measureFrom: 0f, timeout: 120f);
                hillOk[id] = c.reached && !c.offRoute; hill[id] = $"{(c.reached ? "made it" : "STALLED")} in {c.time:0} s, min {c.minKmhAfterStart:0} km/h, end {c.endKmh:0} km/h";
                inp.mAccel = false; inp.mBrake = true; await Wait(3f); inp.mBrake = false;
            }
            Check("05 full-pedal stop 40 → 5 km/h on the flat: every bus 6.0–7.0 m/s²", Buses.All(b => decel[b] >= 6.0f && decel[b] <= 7.0f),
                  string.Join(", ", Buses.Select(b => $"{b} {decel[b]:0.00} m/s²")));
            Check("06 0–40 km/h on the flat: the midi is quicker than the ordinary bus", accel["hill_midi"] > 0 && accel["hill_ordinary"] > 0 && accel["hill_midi"] < accel["hill_ordinary"],
                  string.Join(", ", Buses.Select(b => $"{b} {accel[b]:0.0} s")));
            Check("07 each bus reaches 60 km/h on the flat (700 m)", Buses.All(b => top[b] >= 60f), string.Join(", ", Buses.Select(b => $"{b} top {top[b]:0} km/h")));
            Check($"08 each bus climbs the steepest 300 m of the route ({climbPct:0.0} %) from a standstill", Buses.All(b => hillOk[b]), string.Join("; ", Buses.Select(b => $"{b} {hill[b]}")));

            // ---- garage text
            var garage = Object.FindFirstObjectByType<GarageMenu>(); garage.Open(); for (int i = 0; i < 3; i++) await Frame();
            string Info() => garage.Details;   // UI stage 3: the details summary the showroom shows as spec cards
            async Task Pick(string label) { garage.GetComponentsInChildren<Button>(true).First(b => (b.GetComponentInChildren<Text>()?.text ?? "").Contains(label)).onClick.Invoke(); for (int i = 0; i < 3; i++) await Frame(); }
            await Pick("HRTC"); string hrtcInfo = Info();   // the garage opens on the bus last driven
            await Pick("Hill Midi");
            string midiInfo = Info(); garage.Close();
            Check("09 garage shows each bus's engine and gearbox", hrtcInfo.Contains("1,200 Nm · 6-speed manual · retarder") && midiInfo.Contains("640 Nm · 5-speed automatic · exhaust brake"),
                  $"'{hrtcInfo.Replace("\n", " / ")}' | '{midiInfo.Replace("\n", " / ")}'");
        }
        finally
        {
            inp.mAccel = inp.mBrake = false; inp.mSteerSlider = 0f;
            ModRegistry.SetRootForTests(null);
            if (host.ActiveId != ModSchema.BuiltInId) host.Select(ModSchema.BuiltInId);
            if (cond) cond.frozen = false;
            PlayerPrefs.SetString(Key, realMain);
            if (string.IsNullOrEmpty(realBackup)) PlayerPrefs.DeleteKey(BackupKey); else PlayerPrefs.SetString(BackupKey, realBackup);
            PlayerPrefs.Save(); SaveData.Load();
            try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { }
        }
        return $"Powertrain tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }

    static string Sum(BusController.Powertrain p) => $"{p.PeakNm:0} Nm, {p.gearRatios.Length} gears, fd {p.finalDrive}, retarder {p.retarderNm}, brake {p.brakeTorque}";

    // ---- route geometry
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
    static float FindClimb(RoutePath r, float len, out float pct)
    {
        float best = 200f; pct = -99;
        for (float s = 200f; s + len < r.Length - 200f; s += 25f) { float g = (H(r, s + len) - H(r, s)) / len * 100f; if (g > pct) { pct = g; best = s; } }
        return best;
    }
    static float Lane(RoutePath r, float s) { var info = r.RoadAt(s); float w = info != null && info.widthM > 1f ? info.widthM : 6.4f; return w < 5.5f ? 0f : -Mathf.Min(1.7f, w * 0.5f - 1.5f); }

    struct Run1 { public bool reached, offRoute; public float t40, maxKmh, time, minKmhAfterStart, endKmh; }

    /// <summary>Full throttle from a standstill at s0 along the route (autopilot steering) until s1; target speed caps the throttle.</summary>
    static async Task<Run1> Drive(BusController bus, BusInput inp, RoutePath route, float s0, float s1, float kmh, float measureFrom, float timeout = 90f)
    {
        var res = new Run1 { t40 = -1, minKmhAfterStart = 999 };
        int steer0 = SaveData.Current.steeringMode; SaveData.Current.steeringMode = 2; inp.sliderActive = true;
        route.Sample(s0, Lane(route, s0), out var p, out var f); f.y = 0;
        bus.ResetTo(p + Vector3.up * 0.4f, Quaternion.LookRotation(f.normalized));
        if (bus.Engine != BusController.EngineState.Running) bus.StartEngine();
        await Wait(2f);
        int hint = -1; float s = s0, t0 = Time.time;
        while (s < s1 && Time.time - t0 < timeout)
        {
            s = route.Project(bus.transform.position, ref hint, out _, out float dist);
            route.Sample(s + 8f + bus.SpeedKmh * 0.18f, Lane(route, s), out var tgt, out _);
            var local = bus.transform.InverseTransformPoint(tgt);
            inp.mSteerSlider = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * 2.2f, -1f, 1f);
            inp.mAccel = bus.SpeedKmh < kmh; inp.mBrake = false; inp.mHandbrake = false;
            await Frame();
            float v = bus.SpeedKmh; res.maxKmh = Mathf.Max(res.maxKmh, v);
            if (res.t40 < 0 && v >= 40f) res.t40 = Time.time - t0;
            if (Time.time - t0 > 8f) res.minKmhAfterStart = Mathf.Min(res.minKmhAfterStart, v);
            if (dist > 12f) { res.offRoute = true; break; }
        }
        res.reached = s >= s1; res.time = Time.time - t0; res.endKmh = bus.SpeedKmh;
        inp.mAccel = false; inp.mSteerSlider = 0f; SaveData.Current.steeringMode = steer0;
        return res;
    }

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
}
