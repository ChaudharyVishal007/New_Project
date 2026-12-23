// Built-in vehicle profiles (PLAY MODE), P5-02: the Hill Midi and Hill Ordinary shipped as .vehiclemod packages.
//   unity command script run --file Tools/Tests/BuiltInBusTests.cs --entry BuiltInBusTests.Run --timeout 900
// 01–02 installed from the build through the validated import, not reinstalled when current, reinstalled when changed;
// 03–08 per bus: physics and seats from vehicle.json, LODs, lamps and doors wired, 1 km of the real Kangra route, door;
// 09 back to the HRTC bus restores its values; 10–11 built-ins cannot be removed or replaced by a mod; 12 the garage list.
// The Editor's real save is snapshotted and restored. Editor only.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;
using UnityEngine.UI;

public static class BuiltInBusTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Wait(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }   // works while paused
    const string Key = "bharatbus_save_v1", BackupKey = "bharatbus_save_v1_backup";

    struct Spec { public string id; public float mass, wr; public int seats, doors; }
    static readonly Spec[] Specs = { new Spec { id = "hill_midi", mass = 8600, wr = 0.48f, seats = 32, doors = 1 },
                                     new Spec { id = "hill_ordinary", mass = 9200, wr = 0.51f, seats = 27, doors = 2 },
                                     new Spec { id = "shimla_ordinary", mass = 9400, wr = 0.51f, seats = 29, doors = 2 } };

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        SaveData.Save();
        string realMain = PlayerPrefs.GetString(Key, ""), realBackup = PlayerPrefs.GetString(BackupKey, "");
        var host = VehicleHost.I; var bus = host.GetComponent<BusController>(); var rb = bus.GetComponent<Rigidbody>();
        var pax = host.GetComponent<PassengerManager>();
        int cap0 = pax.capacity; float mass0 = rb.mass;
        try
        {
            // ---- install
            var all = ModRegistry.BuiltInProfiles.Select(ModRegistry.Find).ToArray();
            Check("01 all three built-in buses installed from the build, flagged built-in, with their seats",
                  all.All(m => m != null && m.builtIn && !string.IsNullOrEmpty(m.builtInStamp)) && all[0].seats == 32 && all[1].seats == 27 && all[2].seats == 29,
                  string.Join("; ", all.Select(m => m == null ? "missing" : $"{m.vehicleId} builtIn {m.builtIn} seats {m.seats} {m.length:0.0} m")));
            var sw = System.Diagnostics.Stopwatch.StartNew(); string again = ModRegistry.EnsureBuiltIns(); long ms = sw.ElapsedMilliseconds;
            all[0].builtInStamp = "stale"; string re = ModRegistry.EnsureBuiltIns();
            Check("02 up to date: not reinstalled; a changed package is reinstalled", again == "hill_midi ok, hill_ordinary ok, shimla_ordinary ok" && re.StartsWith("hill_midi installed") && ModRegistry.Find("hill_midi").builtInStamp != "stale",
                  $"again '{again}' in {ms} ms; after a stamp change '{re}'");

            // ---- drive each
            int n = 3;
            foreach (var sp in Specs)
            {
                bool ok = host.Select(sp.id); await Wait(3f);
                var lod = host.GetComponentsInChildren<LODGroup>(true).FirstOrDefault(g => g.gameObject.activeInHierarchy && g.name.Contains("Imported") || g.transform.root == host.transform.root && g.lodCount == 3 && g.gameObject.activeInHierarchy && g.name != "HRTC_Volvo");
                var lights = host.GetComponent<BusLights>(); var door = host.GetComponent<BusDoor>();
                Check($"{n:00} {sp.id}: selected; mass, wheels and seats from vehicle.json; built-in body hidden", ok && host.ActiveId == sp.id && Mathf.Approximately(rb.mass, sp.mass)
                      && Mathf.Approximately(bus.axles[0].left.radius, sp.wr) && pax.capacity == sp.seats && host.Seats == sp.seats && !host.builtInBody.activeSelf,
                      $"{host.ActiveId} {host.LastError} mass {rb.mass}, wheel r {bus.axles[0].left.radius:0.00}, seats {pax.capacity}");
                n++;
                Check($"{n:00} {sp.id}: three LODs, lamp groups and {sp.doors} door leaf(s) wired", lod && lod.lodCount == 3 && lights.headlampGlass.Length >= 1 && lights.brakeLamps.Length >= 1
                      && lights.leftIndicators.Length >= 1 && lights.rightIndicators.Length >= 1 && lights.reverseLamps.Length >= 1 && door.leaves.Length == sp.doors,
                      $"LODs {lod?.lodCount}, head {lights.headlampGlass.Length}, brake {lights.brakeLamps.Length}, ind {lights.leftIndicators.Length}/{lights.rightIndicators.Length}, rev {lights.reverseLamps.Length}, doors {door.leaves.Length}");
                n++;
                var drv = await FollowRoute(bus, 12400f, 13400f, 40f);
                Check($"{n:00} {sp.id}: 1 km of the Kangra route at 40 km/h, stops, upright", drv.reached && !drv.offRoute && drv.airborne == 0 && drv.stopped < 0.5f
                      && Vector3.Angle(bus.transform.up, Vector3.up) < 8f, drv.summary);
                n++;
                var leaf = door.leaves[0].t; var closed = leaf.localPosition; door.Toggle(); await Wait(2f);
                bool opened = door.FullyOpen && Vector3.Distance(leaf.localPosition, closed) > 0.5f; door.Toggle(); await Wait(2f);
                Check($"{n:00} {sp.id}: front door opens and closes", opened && !door.FullyOpen, $"moved open {opened}, speed {bus.SpeedKmh:0.0} km/h (door limit {door.maxOpenSpeedKmh})");
                n++;
            }

            // ---- back to the HRTC bus
            host.Select(ModSchema.BuiltInId); await Wait(1f);
            Check("15 back to the HRTC bus: its mass and 42 seats restored", host.ActiveId == ModSchema.BuiltInId && Mathf.Approximately(rb.mass, mass0) && pax.capacity == cap0 && host.builtInBody.activeSelf,
                  $"mass {rb.mass} (was {mass0}), seats {pax.capacity} (was {cap0})");

            // ---- protection
            bool removed = ModRegistry.Remove("hill_midi", out string msg);
            var ta = Resources.Load<TextAsset>("BuiltInVehicles/hill_midi"); string tmp = Path.Combine(Application.temporaryCachePath, "impostor.vehiclemod");
            File.WriteAllBytes(tmp, ta.bytes); Resources.UnloadAsset(ta);
            var imp = ModRegistry.Import(tmp, replace: true); File.Delete(tmp);
            Check("16 a built-in bus cannot be removed, nor replaced by an imported package with its id", !removed && ModRegistry.Find("hill_midi") != null && !imp.ok && imp.errors[0].Contains("built-in"),
                  $"remove: {msg} | import: {imp}");

            // ---- garage
            var garage = Object.FindFirstObjectByType<GarageMenu>(); garage.Open(); await Frames(3);   // the garage pauses the game: game time stops
            var labels = garage.GetComponentsInChildren<Button>(true).Select(b => b.GetComponentInChildren<Text>()?.text ?? "").ToList();
            // UI stage 3: each vehicle is a card whose texts are its name and a BUILT-IN kicker
            bool Card(string name) => garage.GetComponentsInChildren<Button>(true).Any(b => { var ts = b.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList(); return ts.Contains(name) && ts.Any(t => t.EndsWith("BUILT-IN")); });
            bool listed = Card("Hill Midi") && Card("Hill Ordinary") && Card("Shimla Ordinary");
            garage.GetComponentsInChildren<Button>(true).First(b => (b.GetComponentInChildren<Text>()?.text ?? "").Contains("Hill Ordinary")).onClick.Invoke(); await Frames(3);
            var remove = garage.GetComponentsInChildren<Button>(true).First(b => b.name == "Remove");
            var infoText = garage.Details.StartsWith("<b>Hill Ordinary") ? garage.Details : "";
            Check("17 garage lists all as built-in; details show seats; Remove disabled", listed && !remove.interactable && infoText.Contains("27 seats") && infoText.Contains("Built-in"),
                  $"listed {listed}, remove {remove.interactable}, '{infoText.Replace("\n", " / ")}'");
            garage.Close();
        }
        finally
        {
            if (host.ActiveId != ModSchema.BuiltInId) host.Select(ModSchema.BuiltInId);
            PlayerPrefs.SetString(Key, realMain);
            if (string.IsNullOrEmpty(realBackup)) PlayerPrefs.DeleteKey(BackupKey); else PlayerPrefs.SetString(BackupKey, realBackup);
            PlayerPrefs.Save(); SaveData.Load();
        }
        return $"Built-in bus tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }

    // ---- route follower (same as ModLoaderTests.Drive / the route autopilot)
    struct DriveResult { public bool reached, offRoute; public int airborne; public float stopped; public string summary; }
    static float Lane(RoutePath r, float s)
    {
        var info = r.RoadAt(s); float w = info != null && info.widthM > 1f ? info.widthM : 6.4f;
        return w < 5.5f ? 0f : -Mathf.Min(1.7f, w * 0.5f - 1.5f);
    }
    static async Task<DriveResult> FollowRoute(BusController bus, float s0, float s1, float kmh)
    {
        var route = RoutePath.Main; var inp = BusInput.I; var res = new DriveResult();
        int steer0 = SaveData.Current.steeringMode; SaveData.Current.steeringMode = 2; inp.sliderActive = true;
        route.Sample(s0, Lane(route, s0), out var p, out var f); f.y = 0;
        bus.ResetTo(p + Vector3.up * 0.4f, Quaternion.LookRotation(f.normalized));
        if (bus.Engine != BusController.EngineState.Running) bus.StartEngine();
        await Wait(2f);
        int hint = -1; float s = s0, maxK = 0, maxRoll = 0, t0 = Time.time;
        while (s < s1)
        {
            if (Time.time - t0 > 240f) break;
            s = route.Project(bus.transform.position, ref hint, out float lat, out float dist);
            route.Sample(s + 8f + bus.SpeedKmh * 0.18f, Lane(route, s), out var tgt, out _);
            var local = bus.transform.InverseTransformPoint(tgt);
            inp.mSteerSlider = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * 2.2f, -1f, 1f);
            inp.mAccel = bus.SpeedKmh < kmh - 1f; inp.mBrake = bus.SpeedKmh > kmh + 3f; inp.mHandbrake = false;
            int fr = Time.frameCount; while (Time.frameCount == fr) await Task.Yield();
            maxK = Mathf.Max(maxK, bus.SpeedKmh); maxRoll = Mathf.Max(maxRoll, Vector3.Angle(bus.transform.up, Vector3.up));
            if (!bus.axles.Any(a => a.left.isGrounded || a.right.isGrounded)) res.airborne++;
            if (dist > 12f) { res.offRoute = true; break; }
        }
        res.reached = s >= s1;
        inp.mAccel = false; inp.mBrake = true;
        // brake until stopped (≤ 10 s); the lowest speed is recorded. Holding the brake at a standstill selects
        // automatic reverse after 0.45 s (BusController), so the brake is released as soon as the bus has stopped.
        float tb = Time.time; res.stopped = bus.SpeedKmh;
        while (Time.time - tb < 10f && bus.SpeedKmh > 0.3f) { await Task.Yield(); res.stopped = Mathf.Min(res.stopped, bus.SpeedKmh); }
        inp.mBrake = false; inp.mSteerSlider = 0f; SaveData.Current.steeringMode = steer0;
        res.summary = $"s {s0:0}->{s:0} m in {Time.time - t0:0} s, top {maxK:0} km/h, max roll {maxRoll:0.0}°, airborne frames {res.airborne}, lowest {res.stopped:0.0} km/h while braking" + (res.offRoute ? ", OFF ROUTE" : "");
        return res;
    }
}
