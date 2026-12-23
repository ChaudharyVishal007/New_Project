// Master quality directive 2026-12-23, priorities 4-5 (PLAY MODE): every bus has its own engine sound that follows engine speed and load.
//   unity command script run --file Tools/Tests/VehicleAudioTests.cs --entry VehicleAudioTests.Run --timeout 300
// The sounds are SYNTHESISED (Tools/Audio/synth_engines.py): this checks behaviour, not how real they sound.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;

public static class VehicleAudioTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Sim(float s) { float t0 = Time.time; while (Time.time - t0 < s) await Frames(1); }

    /// <summary>Stops and holds the bus on the handbrake: the foot brake held at a standstill selects reverse (gear assist).</summary>
    static async Task Stand(BusController bus, BusInput inp)
    {
        inp.mBrake = true; float t0 = Time.time; while (bus.SpeedKmh > 0.5f && Time.time - t0 < 8f) await Frames(1); inp.mBrake = false; inp.mHandbrake = true; await Sim(0.5f);
    }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; TitleMenu.Dismiss(); await Frames(3);
        var host = VehicleHost.I; var bus = host.GetComponent<BusController>(); var am = host.GetComponent<BusAudioManager>(); var inp = BusInput.I;
        string v0 = host.ActiveId; var p0 = bus.transform.position; var q0 = bus.transform.rotation; float vol0 = SaveData.Current.busVolume; SaveData.Current.busVolume = 1f;
        try
        {
            var sets = new Dictionary<string, VehicleAudioProfile>();
            foreach (var id in new[] { ModSchema.BuiltInId }.Concat(ModRegistry.BuiltInProfiles))
            {
                host.Select(id); await Frames(5); var e = am.Engine; sets[id] = e;
                var clips = e.load.Concat(e.coast).Append(e.start).ToArray();
                Check($"01 {id}: complete engine set in use", clips.All(c => c) && clips.Distinct().Count() == 9 && Enumerable.Range(0, 8).All(i => am.EngineLayers[i].clip == clips[i]) && am.StartSource.clip == e.start, $"{e.name}, {clips.Count(c => c)} of 9 clips");
                float z = am.StartSource.transform.localPosition.z; bool rear = id == ModSchema.BuiltInId;
                Check($"02 {id}: engine heard from where it sits", rear ? z < -3f : z > 1.5f, $"{(rear ? "rear" : "front")} engine at z {z:0.0} m");
                if (bus.Engine == BusController.EngineState.Off) bus.ToggleEngine();
                float t0 = Time.time; while (bus.Engine != BusController.EngineState.Running && Time.time - t0 < 8f) await Frames(1);
                inp.mAccel = false; await Stand(bus, inp); await Sim(1.5f);
                float pull0 = am.EngineLayers.Take(4).Sum(s => s.volume), rpm0 = bus.Rpm; bool stands = bus.SpeedKmh < 1f && bus.Selected == BusController.Selector.D && rpm0 < bus.idleRpm + 100f, steps = am.EngineLayers.All(s => s.isPlaying);
                inp.mHandbrake = false; inp.mAccel = true; float pull1 = 0, rpm1 = 0; t0 = Time.time;
                while (Time.time - t0 < 4f) { await Frames(1); pull1 = Mathf.Max(pull1, am.EngineLayers.Take(4).Sum(s => s.volume)); rpm1 = Mathf.Max(rpm1, bus.Rpm); }
                inp.mAccel = false; await Sim(.8f); float over = am.EngineLayers.Skip(4).Sum(s => s.volume), pull2 = am.EngineLayers.Take(4).Sum(s => s.volume);
                Check($"03 {id}: sound follows load", stands && steps && pull1 > pull0 * 1.5f && over > pull2 && rpm1 > rpm0 + 150f, $"pulling loops {pull0:0.00} standing, {pull1:0.00} pulling away ({rpm0:0} to {rpm1:0} rpm); foot off: pulling {pull2:0.00}, overrun {over:0.00}");
                await Stand(bus, inp); inp.mHandbrake = false;
            }
            Check("04 no two buses share an engine sound", sets.Values.Distinct().Count() == sets.Count, string.Join(", ", sets.Select(s => $"{s.Key} = {s.Value.name}")));
            Check("05 a vehicle without its own set gets the generic one", am.config.EngineFor("no_such_vehicle") != null && am.config.EngineFor("no_such_vehicle").vehicleIds.Length == 0, am.config.EngineFor("no_such_vehicle")?.name);
        }
        finally { inp.mAccel = inp.mBrake = inp.mHandbrake = false; SaveData.Current.busVolume = vol0; host.Select(v0); bus.ResetTo(p0, q0); }
        return $"Vehicle audio tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
