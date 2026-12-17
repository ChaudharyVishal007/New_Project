// Bus maintenance, wear and damage (PLAY MODE), P5-03: design/gdd/maintenance.md §8.
//   unity command script run --file Tools/Tests/ConditionTests.cs --entry ConditionTests.Run --timeout 900
// 01–03 formulas and prices with fixed inputs; 04–06 effects on the brakes, tyres and engine; 07–09 real driving wears the
// parts, standing still and a teleport do not, hard braking wears more; 10 per-bus records across a vehicle switch;
// 11 crash damage kept per bus; 12–13 the garage SERVICE panel repairs and charges; 14 old / damaged saves; 15 warnings.
// The Editor's real save is snapshotted and restored. Editor only.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;
using UnityEngine.UI;

public static class ConditionTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Wait(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    const string Key = "bharatbus_save_v1", BackupKey = "bharatbus_save_v1_backup";
    static bool Near(float a, float b, float tol = 0.001f) => Mathf.Abs(a - b) <= tol;

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        SaveData.Save();
        string realMain = PlayerPrefs.GetString(Key, ""), realBackup = PlayerPrefs.GetString(BackupKey, "");
        var host = VehicleHost.I; var bus = host.GetComponent<BusController>(); var rb = bus.GetComponent<Rigidbody>();
        var cond = host.GetComponent<BusCondition>(); var gm = GameManager.I; var inp = BusInput.I;
        int steer0 = SaveData.Current.steeringMode;
        try
        {
            if (!cond) { Check("01 BusCondition on the bus", false, "missing"); return Summary(); }
            // ---- formulas (fixed inputs, §4)
            Check("01 wear formulas", Near(ConditionModel.BrakeWear(1000f, 0f), 0.02f) && Near(ConditionModel.BrakeWear(1000f, 1f), 3.02f) && Near(ConditionModel.TyreWear(1000f, 1f), 0.15f)
                  && Near(ConditionModel.TyreWear(1000f, -4f), 1.75f) && Near(ConditionModel.EngineWear(1000f, 1f, 0.5f), 0.1f) && Near(ConditionModel.EngineWear(0f, 10f, 0.95f), 0.1f),
                  $"brakes 1 km {ConditionModel.BrakeWear(1000f, 0f):0.000}/{ConditionModel.BrakeWear(1000f, 1f):0.000} %, tyres {ConditionModel.TyreWear(1000f, 1f):0.000}/{ConditionModel.TyreWear(1000f, -4f):0.000} %, engine {ConditionModel.EngineWear(1000f, 1f, 0.5f):0.000} %, over-rev 10 s {ConditionModel.EngineWear(0f, 10f, 0.95f):0.000} %");
            Check("02 effect floors", Near(ConditionModel.BrakeFactor(0f), 0.55f) && Near(ConditionModel.GripFactor(0f), 0.70f) && Near(ConditionModel.EngineFactor(0f), 0.75f)
                  && Near(ConditionModel.BrakeFactor(100f), 1f) && Near(ConditionModel.EngineFactor(50f), 0.875f),
                  $"at 0 %: {ConditionModel.BrakeFactor(0f)} / {ConditionModel.GripFactor(0f)} / {ConditionModel.EngineFactor(0f)}");
            var ex = new SaveData.VehicleCondition { vehicleId = "x", brakes = 50, tyres = 50, engine = 50, damage = 20 };
            Check("03 prices: the §4 example service is ₹ 9,450", ConditionModel.ServiceCost(ex) == 9450 && ConditionModel.RepairCost(ex, ConditionModel.Part.Body) == 1200,
                  $"service ₹{ConditionModel.ServiceCost(ex)}, body ₹{ConditionModel.RepairCost(ex, ConditionModel.Part.Body)}");

            // ---- effects
            var c = cond.Current; var wheel = bus.axles[0].left;
            c.brakes = 100f; c.tyres = 100f; c.engine = 100f; cond.Apply(); float stiff100 = wheel.sidewaysFriction.stiffness;
            c.brakes = 0f; c.tyres = 0f; c.engine = 0f; cond.Apply(); float stiff0 = wheel.sidewaysFriction.stiffness;
            Check("04 worn-out brakes: wheel brake torque 55 % of new", Near(bus.brakeFactor, 0.55f), $"brake factor {bus.brakeFactor:0.00}");
            Check("05 worn-out tyres: friction stiffness 70 % of new", Near(stiff0 / stiff100, 0.70f, 0.002f), $"sideways stiffness {stiff100:0.000} → {stiff0:0.000}");
            Check("06 worn-out engine: engine torque 75 %", Near(bus.engineFactor, 0.75f), $"engine factor {bus.engineFactor:0.00}");
            c.brakes = 100f; c.tyres = 100f; c.engine = 100f; cond.Apply();

            // ---- real driving (1 km at 40 km/h on the Kangra route, gentle braking at the end)
            var c0 = Snap(c); float km0 = c.km;
            await Drive(bus, 12400f, 13400f, 40f, 0.35f);
            var c1 = Snap(c);
            Check("07 driving 1 km wears all three parts and adds to the odometer", c1.brakes < c0.brakes && c1.tyres < c0.tyres && c1.engine < c0.engine && c.km - km0 > 0.9f && c.km - km0 < 1.3f,
                  $"brakes −{c0.brakes - c1.brakes:0.000} %, tyres −{c0.tyres - c1.tyres:0.000} %, engine −{c0.engine - c1.engine:0.000} %, +{c.km - km0:0.00} km");
            await Wait(2f); var c2 = Snap(c);
            RoutePath.Main.Sample(14000f, -1.5f, out var tp, out var tf); tf.y = 0; bus.ResetTo(tp + Vector3.up * 0.4f, Quaternion.LookRotation(tf.normalized)); await Wait(2f); var c3 = Snap(c);
            Check("08 standing still and a teleport do not wear", Near(c2.brakes, c1.brakes, 0.002f) && Near(c3.tyres, c2.tyres, 0.01f) && Near(c3.engine, c2.engine, 0.01f),
                  $"after 2 s stopped: brakes {c1.brakes - c2.brakes:0.0000} %; after a 600 m teleport: tyres {c2.tyres - c3.tyres:0.0000} %, engine {c2.engine - c3.engine:0.0000} %");
            float gentle = await BrakeFrom(bus, 40f, 0.25f, c), hard = await BrakeFrom(bus, 40f, 1f, c);
            Check("09 hard braking from 40 km/h wears the brakes more than gentle braking", hard > gentle * 1.5f && gentle > 0f, $"gentle {gentle:0.0000} %, hard {hard:0.0000} %");

            // ---- per-bus records
            c.brakes = 61f; c.damage = 12f; gm.damage = 12f;
            host.Select("hill_midi"); await Frames(3); var midi = cond.Current;
            bool midiNew = midi != c && midi.vehicleId == "hill_midi" && Near(gm.damage, midi.damage) && Near(bus.brakeFactor, ConditionModel.BrakeFactor(midi.brakes));
            midi.brakes = 40f; cond.Apply();
            host.Select(ModSchema.BuiltInId); await Frames(3);
            SaveData.Save(); SaveData.Load(); var back = SaveData.Current.ConditionOf(ModSchema.BuiltInId); var midiBack = SaveData.Current.ConditionOf("hill_midi");
            Check("10 condition is per bus and survives a vehicle switch and a save / load", midiNew && Near(back.brakes, 61f) && Near(back.damage, 12f) && Near(midiBack.brakes, 40f),
                  $"HRTC brakes {back.brakes:0} damage {back.damage:0}; midi brakes {midiBack.brakes:0}");
            host.RestoreSavedSelection(); await Frames(3);   // re-binds the reloaded records
            cond = host.GetComponent<BusCondition>(); c = cond.Current;

            // ---- crash damage
            float d0 = gm.damage; gm.ReportCrash(10f, "Test wall"); await Frames(3);
            Check("11 crash damage goes to this bus's record", Near(c.damage, d0 + 16f, 0.01f), $"damage {d0:0} → {c.damage:0} (impact 10 m/s × 1.6)");

            // ---- garage SERVICE
            c.brakes = 50f; c.tyres = 80f; c.engine = 90f; cond.Apply();
            var garage = Object.FindFirstObjectByType<GarageMenu>(); garage.Open(); await Frames(2);
            garage.OpenService(); await Frames(2);
            int money0 = SaveData.Current.money; int cost = ConditionModel.RepairCost(c, ConditionModel.Part.Brakes);
            garage.GetComponentsInChildren<Button>(true).First(b => b.name == "Repair_Brakes").onClick.Invoke(); await Frames(2);
            Check("12 SERVICE: repairing the brakes restores them and charges exactly the cost", Near(c.brakes, 100f) && SaveData.Current.money == money0 - cost && Near(bus.brakeFactor, 1f) && cost == 1500
                  && garage.ServiceText.Contains("Brakes") && garage.ServiceText.Contains("100 %"),
                  $"brakes {c.brakes:0} %, paid ₹{money0 - SaveData.Current.money} (cost ₹{cost}): {garage.ServiceText.Replace("\n", " / ")}");
            int all = ConditionModel.ServiceCost(c); money0 = SaveData.Current.money;
            garage.GetComponentsInChildren<Button>(true).First(b => b.name == "ServiceAll").onClick.Invoke(); await Frames(2);
            Check("13 SERVICE ALL: every part new, body repaired, one charge", Near(c.tyres, 100f) && Near(c.engine, 100f) && Near(c.damage, 0f) && Near(gm.damage, 0f) && SaveData.Current.money == money0 - all,
                  $"paid ₹{money0 - SaveData.Current.money} of ₹{all}, damage {c.damage:0}");
            garage.CloseService(); garage.Close(); await Frames(1);

            // ---- old and damaged saves
            var old = JsonUtility.FromJson<SaveData>("{\"money\":500,\"careerXp\":10}");
            var bad = JsonUtility.FromJson<SaveData>("{\"conditions\":[{\"vehicleId\":\"a\",\"brakes\":-20,\"tyres\":400,\"engine\":50,\"damage\":-3,\"km\":-1},{\"vehicleId\":\"\"}]}");
            typeof(SaveData).GetMethod("Sanitize", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(bad, null);
            var nb = old.ConditionOf("hrtc_himsuta");
            Check("14 an old save has no records: buses are new; out-of-range values are clamped", old.conditions.Count == 1 && Near(nb.brakes, 100f) && bad.conditions.Count == 1
                  && Near(bad.conditions[0].brakes, 0f) && Near(bad.conditions[0].tyres, 100f) && Near(bad.conditions[0].damage, 0f) && Near(bad.conditions[0].km, 0f),
                  $"old → {old.conditions.Count} record (new), damaged → {bad.conditions.Count} record, brakes {bad.conditions[0].brakes} tyres {bad.conditions[0].tyres}");

            // ---- warnings once per threshold
            var msgs = new List<string>(); System.Action<string, MsgKind> h = (m, k) => msgs.Add(m); gm.OnMessage += h;
            c.brakes = 30.02f; await Drive(bus, 12400f, 12520f, 30f, 0.9f);
            c.brakes = 15.02f; await Drive(bus, 12400f, 12520f, 30f, 0.9f);
            await Drive(bus, 12400f, 12520f, 30f, 0.9f);
            gm.OnMessage -= h;
            int soon = msgs.Count(m => m.StartsWith("Brakes at")), worn = msgs.Count(m => m.StartsWith("Brakes worn out"));
            Check("15 warnings: once below 30 %, once below 15 %", soon == 1 && worn == 1, $"'service soon' {soon}, 'worn out' {worn}: {string.Join(" | ", msgs.Where(m => m.StartsWith("Brakes")))}");
        }
        finally
        {
            inp.mAccel = inp.mBrake = false; inp.mSteerSlider = 0f; SaveData.Current.steeringMode = steer0;
            if (host.ActiveId != ModSchema.BuiltInId) host.Select(ModSchema.BuiltInId);
            PlayerPrefs.SetString(Key, realMain);
            if (string.IsNullOrEmpty(realBackup)) PlayerPrefs.DeleteKey(BackupKey); else PlayerPrefs.SetString(BackupKey, realBackup);
            PlayerPrefs.Save(); SaveData.Load(); host.RestoreSavedSelection();
        }
        return Summary();
    }

    static SaveData.VehicleCondition Snap(SaveData.VehicleCondition c) => new SaveData.VehicleCondition { brakes = c.brakes, tyres = c.tyres, engine = c.engine, damage = c.damage, km = c.km };
    static string Summary() => $"Condition tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);

    /// <summary>Brakes from <paramref name="kmh"/> to a stop with a fixed pedal on a straight piece of the route; returns the brake wear (%).</summary>
    static async Task<float> BrakeFrom(BusController bus, float kmh, float pedal, SaveData.VehicleCondition c)
    {
        var rb = bus.GetComponent<Rigidbody>(); var inp = BusInput.I;
        RoutePath.Main.Sample(12400f, -1.5f, out var p, out var f); f.y = 0; bus.ResetTo(p + Vector3.up * 0.4f, Quaternion.LookRotation(f.normalized)); await Wait(2f);
        inp.mAccel = false; inp.mBrake = false;
        for (int k = 0; k < 5; k++) { rb.linearVelocity = bus.transform.forward * kmh / 3.6f; int fz = Time.frameCount; while (Time.frameCount == fz) await Task.Yield(); }
        float b0 = c.brakes; inp.mBrake = true; inp.mBrakeAmount = pedal;
        float t0 = Time.time; while (bus.SpeedKmh > 0.5f && Time.time - t0 < 20f) await Task.Yield();
        inp.mBrake = false; inp.mBrakeAmount = 1f;
        return b0 - c.brakes;
    }

    static float Lane(RoutePath r, float s)
    {
        var info = r.RoadAt(s); float w = info != null && info.widthM > 1f ? info.widthM : 6.4f;
        return w < 5.5f ? 0f : -Mathf.Min(1.7f, w * 0.5f - 1.5f);
    }
    /// <summary>Follows the route from s0 to s1 at kmh, then brakes to a stop with the given pedal.</summary>
    static async Task Drive(BusController bus, float s0, float s1, float kmh, float pedal)
    {
        var route = RoutePath.Main; var inp = BusInput.I;
        SaveData.Current.steeringMode = 2; inp.sliderActive = true;
        route.Sample(s0, Lane(route, s0), out var p, out var f); f.y = 0;
        bus.ResetTo(p + Vector3.up * 0.4f, Quaternion.LookRotation(f.normalized));
        if (bus.Engine != BusController.EngineState.Running) bus.StartEngine();
        await Wait(2f);
        int hint = -1; float s = s0, t0 = Time.time;
        while (s < s1 && Time.time - t0 < 240f)
        {
            s = route.Project(bus.transform.position, ref hint, out _, out float dist);
            route.Sample(s + 8f + bus.SpeedKmh * 0.18f, Lane(route, s), out var tgt, out _);
            var local = bus.transform.InverseTransformPoint(tgt);
            inp.mSteerSlider = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * 2.2f, -1f, 1f);
            inp.mAccel = bus.SpeedKmh < kmh - 1f; inp.mBrake = false;
            int fr = Time.frameCount; while (Time.frameCount == fr) await Task.Yield();
            if (dist > 12f) break;
        }
        inp.mAccel = false; inp.mBrake = true; inp.mBrakeAmount = pedal;
        float tb = Time.time; while (bus.SpeedKmh > 0.3f && Time.time - tb < 15f) await Task.Yield();
        inp.mBrake = false; inp.mBrakeAmount = 1f; inp.mSteerSlider = 0f;
    }
}
