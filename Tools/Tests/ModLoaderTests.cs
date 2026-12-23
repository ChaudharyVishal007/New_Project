// B5 Milestone 3: offline vehicle-mod tests. Run with the Pipeline CLI:
//   package / registry tests (Edit or Play Mode):  unity command script run --file Tools/Tests/ModLoaderTests.cs --entry ModLoaderTests.Run --args '["<example dir>"]'
//   driving tests (Play Mode):                      ... --entry ModLoaderTests.Drive --args '["<example dir>"]'
// <example dir> = Examples/VehicleMods/example_midi_coach (manifest.json, vehicle.json, model.glb, preview.png, LICENSE.txt)
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEngine;

public static class ModLoaderTests
{
    static readonly List<string> log = new List<string>();
    static int pass, fail;
    static void Check(string name, bool ok, string detail = "") { if (ok) pass++; else fail++; log.Add((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? " — " + detail : "")); }

    static string ex, tmp;
    static Dictionary<string, byte[]> Files() => Directory.GetFiles(ex).ToDictionary(Path.GetFileName, File.ReadAllBytes);

    static string Pack(string name, Dictionary<string, byte[]> files, System.IO.Compression.CompressionLevel lvl = System.IO.Compression.CompressionLevel.Optimal)
    {
        string p = Path.Combine(tmp, name + ".vehiclemod");
        if (File.Exists(p)) File.Delete(p);
        using var fs = new FileStream(p, FileMode.CreateNew); using var z = new ZipArchive(fs, ZipArchiveMode.Create);
        foreach (var kv in files) { var e = z.CreateEntry(kv.Key, lvl); using var s = e.Open(); s.Write(kv.Value, 0, kv.Value.Length); }
        return p;
    }

    static string J(Dictionary<string, byte[]> f, string k) => Encoding.UTF8.GetString(f[k]);
    static void SetJ(Dictionary<string, byte[]> f, string k, string v) => f[k] = Encoding.UTF8.GetBytes(v);

    /// <summary>Rewrite a GLB's JSON chunk (keeps the binary chunk), 4-byte aligned.</summary>
    static byte[] PatchGlbJson(byte[] glb, Func<string, string> edit)
    {
        int jl = BitConverter.ToInt32(glb, 12);
        string js = edit(Encoding.UTF8.GetString(glb, 20, jl));
        var jb = Encoding.UTF8.GetBytes(js); int pad = (4 - jb.Length % 4) % 4;
        var rest = glb.Skip(20 + jl).ToArray();
        var outp = new List<byte>(); outp.AddRange(Encoding.ASCII.GetBytes("glTF")); outp.AddRange(BitConverter.GetBytes(2)); outp.AddRange(new byte[4]);
        outp.AddRange(BitConverter.GetBytes(jb.Length + pad)); outp.AddRange(BitConverter.GetBytes(0x4E4F534A)); outp.AddRange(jb); for (int i = 0; i < pad; i++) outp.Add(0x20);
        outp.AddRange(rest);
        var a = outp.ToArray(); BitConverter.GetBytes(a.Length).CopyTo(a, 8); return a;
    }

    static ImportResult Imp(string p, bool replace = false) => ModRegistry.Import(p, replace);
    static bool Failed(ImportResult r, string contains) => !r.ok && r.errors.Any(e => e.IndexOf(contains, StringComparison.OrdinalIgnoreCase) >= 0);
    static bool NotInstalled(string id) => ModRegistry.Find(id) == null && !Directory.Exists(ModRegistry.ModFolder(id));

    public static string Run(string exampleDir)
    {
        log.Clear(); pass = fail = 0;
        ex = Path.GetFullPath(exampleDir);
        tmp = Path.Combine(Path.GetTempPath(), "bbs_modtests_" + DateTime.UtcNow.Ticks);
        Directory.CreateDirectory(tmp);
        ModRegistry.SetRootForTests(Path.Combine(tmp, "Mods"));
        try
        {
            // 1 valid package
            var r = Imp(Pack("valid", Files()));
            Check("01 valid package imports", r.ok, r.ToString());
            var m = ModRegistry.Find("example_midi_coach");
            Check("01b registered with metadata", m != null && m.displayName == "Example Midi Coach" && m.axles == 2 && Mathf.Abs(m.length - 11.12f) < 0.01f && m.hasPreview, m == null ? "missing" : $"{m.displayName} {m.length} {m.axles}");
            Check("01c files extracted inside Mods/<id>", File.Exists(Path.Combine(ModRegistry.ModFolder("example_midi_coach"), "model.glb")) && File.Exists(ModRegistry.PreviewPath(m) ?? "-"));

            // 2 invalid manifest
            var f = Files(); SetJ(f, "manifest.json", "{ \"formatVersion\": 1, \"vehicleId\": \"bad_manifest\", ");
            r = Imp(Pack("badmanifest", f)); Check("02 invalid manifest JSON rejected", Failed(r, "manifest.json is not valid JSON") && NotInstalled("bad_manifest"), r.ToString());
            f = Files(); SetJ(f, "manifest.json", J(f, "manifest.json").Replace("\"example_midi_coach\"", "\"Bad ID!\""));
            r = Imp(Pack("badid", f)); Check("02b invalid vehicleId rejected", Failed(r, "vehicleId must be"), r.ToString());
            f = Files(); SetJ(f, "manifest.json", J(f, "manifest.json").Replace("\"formatVersion\": 1", "\"formatVersion\": 7"));
            r = Imp(Pack("future", f)); Check("02c newer format version rejected", Failed(r, "format version 7"), r.ToString());
            f = Files(); SetJ(f, "manifest.json", J(f, "manifest.json").Replace("\"example_midi_coach\"", "\"hrtc_himsuta\""));
            r = Imp(Pack("reserved", f)); Check("02d built-in id reserved", Failed(r, "reserved"), r.ToString());

            // 3 missing model
            f = Files(); f.Remove("model.glb");
            r = Imp(Pack("nomodel", f)); Check("03 missing model rejected", Failed(r, "model file 'model.glb' is missing"), r.ToString());
            f = Files(); f["model.glb"] = Encoding.ASCII.GetBytes("not a glb at all, just text padding....");
            r = Imp(Pack("notglb", f)); Check("03b non-GLB model rejected", Failed(r, "not a glTF binary"), r.ToString());

            // 4 missing texture (image without embedded data / external file)
            f = Files(); f["model.glb"] = PatchGlbJson(f["model.glb"], s => System.Text.RegularExpressions.Regex.Replace(s, "\"bufferView\":(\\d+),\"mimeType\"", "\"uri\":\"livery.png\",\"mimeType\""));
            r = Imp(Pack("exttex", f)); Check("04 missing/external texture rejected", Failed(r, "external image"), r.ToString());
            f = Files(); SetJ(f, "manifest.json", J(f, "manifest.json")); f.Remove("preview.png");
            r = Imp(Pack("nopreview", f)); Check("04b missing preview image rejected", Failed(r, "preview image 'preview.png' is missing"), r.ToString());

            // 5 duplicate id
            r = Imp(Pack("dup", Files())); Check("05 duplicate id rejected", Failed(r, "already installed"), r.ToString());
            r = Imp(Pack("dup2", Files()), replace: true); Check("05b explicit replace allowed", r.ok && ModRegistry.Installed.Count(x => x.vehicleId == "example_midi_coach") == 1, r.ToString());

            // 6 oversized texture: patch the PNG IHDR inside the GLB to claim 8192 x 8192
            f = Files(); var glb = (byte[])f["model.glb"].Clone();
            int pngAt = IndexOf(glb, new byte[] { 0x89, 0x50, 0x4E, 0x47 });
            WriteBE(glb, pngAt + 16, 8192); WriteBE(glb, pngAt + 20, 8192); f["model.glb"] = glb; SetJ(f, "manifest.json", J(f, "manifest.json").Replace("example_midi_coach", "big_texture"));
            r = Imp(Pack("bigtex", f)); Check("06 oversized texture rejected", Failed(r, "8192×8192") && NotInstalled("big_texture"), r.ToString());

            // 7 corrupt archive
            string junk = Path.Combine(tmp, "junk.vehiclemod"); var rnd = new System.Random(5); var jb = new byte[50000]; rnd.NextBytes(jb); File.WriteAllBytes(junk, jb);
            r = Imp(junk); Check("07 random bytes rejected", Failed(r, "not a valid .vehiclemod"), r.ToString());
            var good = File.ReadAllBytes(Pack("trunc_src", Files())); string trunc = Path.Combine(tmp, "trunc.vehiclemod"); File.WriteAllBytes(trunc, good.Take(good.Length / 2).ToArray());
            r = Imp(trunc); Check("07b truncated archive rejected", !r.ok, r.ToString());
            f = Files(); var g2 = (byte[])f["model.glb"].Clone(); Array.Resize(ref g2, g2.Length - 1000); f["model.glb"] = g2; SetJ(f, "manifest.json", J(f, "manifest.json").Replace("example_midi_coach", "trunc_glb"));
            r = Imp(Pack("truncglb", f)); Check("07c truncated GLB rejected", Failed(r, "length field"), r.ToString());

            // 8 malformed config
            f = Files(); SetJ(f, "vehicle.json", J(f, "vehicle.json").Replace("\"mass\": 11500", "\"mass\": \"heavy\""));
            r = Imp(Pack("massstr", f)); Check("08 non-numeric mass rejected", Failed(r, "'mass' is required and must be a number"), r.ToString());
            f = Files(); SetJ(f, "vehicle.json", J(f, "vehicle.json").Replace("\"mass\": 11500", "\"mass\": 900000"));
            r = Imp(Pack("massbig", f)); Check("08b out-of-range mass rejected", Failed(r, "outside 3000"), r.ToString());
            f = Files(); SetJ(f, "vehicle.json", "[1,2,3]");
            r = Imp(Pack("cfgarray", f)); Check("08c config not an object rejected", Failed(r, "must be a JSON object"), r.ToString());
            f = Files(); SetJ(f, "vehicle.json", new string('[', 200) + new string(']', 200));
            r = Imp(Pack("deep", f)); Check("08d deeply nested JSON rejected", Failed(r, "nested too deeply"), r.ToString());
            f = Files(); SetJ(f, "vehicle.json", J(f, "vehicle.json").Replace("\"mass\": 11500", "\"mass\": 11500, \"turbo\": 9"));
            r = Validate(Pack("unknownfield", f)); Check("08e unknown field = warning, not error", r.ok && r.warnings.Any(w => w.Contains("turbo")), r.ToString());

            // 9 wrong wheel positions / axle layout
            f = Files(); SetJ(f, "vehicle.json", J(f, "vehicle.json").Replace("\"z\": 3.0", "\"z\": 5.4"));
            r = Validate(Pack("axleout", f)); Check("09 axle outside the body rejected", Failed(r, "sticks out of the"), r.ToString());
            f = Files(); SetJ(f, "vehicle.json", J(f, "vehicle.json").Replace("\"track\": 2.05", "\"track\": 2.4"));
            r = Validate(Pack("wide", f)); Check("09b wheels outside the body sides rejected", Failed(r, "stick out of the body sides") || Failed(r, "wider than the body"), r.ToString());
            f = Files(); SetJ(f, "vehicle.json", J(f, "vehicle.json").Replace("\"z\": -2.6", "\"z\": 1.5"));
            r = Validate(Pack("short", f)); Check("09c axles too close rejected", Failed(r, "too close or out of order"), r.ToString());
            f = Files(); SetJ(f, "vehicle.json", System.Text.RegularExpressions.Regex.Replace(J(f, "vehicle.json"), "\"steering\":\\s*true", "\"steering\": false"));
            r = Validate(Pack("nosteer", f)); Check("09d no steering axle rejected", Failed(r, "Exactly one axle"), r.ToString());
            f = Files(); SetJ(f, "vehicle.json", J(f, "vehicle.json").Replace("\"centreOfMass\": [\n    0,\n    0.95", "\"centreOfMass\": [\n    0,\n    3.5"));
            r = Validate(Pack("highcom", f)); Check("09e centre of mass out of range rejected", Failed(r, "centreOfMass"), r.ToString());
            f = Files(); SetJ(f, "vehicle.json", J(f, "vehicle.json").Replace("\"wheelRadius\": 0.52", "\"wheelRadius\": 1.2"));
            r = Validate(Pack("bigwheel", f)); Check("09f wheel radius out of range rejected", Failed(r, "wheelRadius"), r.ToString());
            f = Files(); SetJ(f, "vehicle.json", J(f, "vehicle.json").Replace("\"node\": \"DoorLeaf\"", "\"node\": \"NoSuchNode\""));
            r = Validate(Pack("nodoor", f)); Check("09g door node missing from model rejected", Failed(r, "NoSuchNode"), r.ToString());

            // 10-12 security
            f = Files(); f["../escape.txt"] = Encoding.ASCII.GetBytes("x");
            r = Imp(Pack("traversal", f)); Check("10 path traversal rejected", Failed(r, "Unsafe path") && !File.Exists(Path.Combine(tmp, "escape.txt")) && !File.Exists(Path.Combine(ModRegistry.Root, "escape.txt")), r.ToString());
            f = Files(); f["evil.dll"] = new byte[] { 0x4D, 0x5A };
            r = Imp(Pack("dll", f)); Check("11 executable/unknown file type rejected", Failed(r, "File type not allowed"), r.ToString());
            f = Files(); f["sub/model.glb"] = f["model.glb"];
            r = Imp(Pack("subdir", f)); Check("11b sub-folders rejected", Failed(r, "Sub-folders"), r.ToString());
            f = Files(); f["notes.txt"] = new byte[60 * 1024 * 1024];
            r = Imp(Pack("bomb", f)); Check("12 zip bomb (compression ratio) rejected", Failed(r, "compression ratio"), r.ToString());
            f = Files(); for (int i = 0; i < 20; i++) f[$"n{i}.txt"] = new byte[] { 1 };
            r = Imp(Pack("many", f)); Check("12b too many entries rejected", Failed(r, "the limit is 16"), r.ToString());

            // 13 registry persistence, removal
            ModRegistry.SetRootForTests(Path.Combine(tmp, "Mods"));   // drops the in-memory cache: reload from disk
            Check("13 registry survives reload", ModRegistry.Find("example_midi_coach") != null && ModRegistry.Installed.Count == 1, $"count {ModRegistry.Installed.Count}");
            Check("13b built-in bus cannot be removed", !ModRegistry.Remove(ModSchema.BuiltInId, out _));
            bool rem = ModRegistry.Remove("example_midi_coach", out var msg);
            Check("13c remove deletes only the mod folder", rem && NotInstalled("example_midi_coach") && Directory.Exists(ModRegistry.Root), msg);
            ModRegistry.SetRootForTests(Path.Combine(tmp, "Mods"));
            Check("13d removal persisted", ModRegistry.Installed.Count == 0);
            File.WriteAllText(Path.Combine(ModRegistry.Root, "registry.json"), "{ broken json");
            ModRegistry.SetRootForTests(Path.Combine(tmp, "Mods"));
            Check("13e corrupt registry.json does not crash (empty list)", ModRegistry.Installed.Count == 0);

            // 14 offline drop-folder import
            Directory.CreateDirectory(ModRegistry.IncomingFolder);
            File.Copy(Pack("dropped", Files()), Path.Combine(ModRegistry.IncomingFolder, "dropped.vehiclemod"), true);
            File.WriteAllBytes(Path.Combine(ModRegistry.IncomingFolder, "broken.vehiclemod"), jb);
            var scan = ModRegistry.ScanIncoming();
            Check("14 Rescan imports good files and isolates bad ones", scan.Count == 2 && scan.Count(x => x.ok) == 1 && File.Exists(Path.Combine(ModRegistry.IncomingFolder, "failed", "broken.vehiclemod")), string.Join("; ", scan));

            // 16 BUSSID boundary (B5M5 phase 6): refused with the agreed message, never parsed
            string bus1 = Path.Combine(tmp, "some_bus.bussidmod"); File.WriteAllBytes(bus1, new byte[] { 0x50, 0x4B, 3, 4, 0, 0 });
            r = Imp(bus1); Check("16 .bussidmod refused by extension", Failed(r, "BUSSID mods are not directly supported. Import a compatible Bharat Bus Simulator vehicle mod instead.") && ModRegistry.Installed.Count == 1, r.ToString());
            var nrbf = new byte[] { 0x00, 0x01, 0x00, 0x00, 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0x01, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x0C, 0x02 };
            string bus2 = Path.Combine(tmp, "picked_123.vehiclemod"); File.WriteAllBytes(bus2, nrbf);
            r = Imp(bus2); Check("16b BUSSID content refused after renaming (file-picker case)", Failed(r, "BUSSID mods are not directly supported"), r.ToString());
            string realBussid = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "JB3_Antik_14.5.bussidmod");
            if (File.Exists(realBussid)) { r = Validate(realBussid); Check("16c the real JB3 .bussidmod is refused (header read only)", Failed(r, "BUSSID mods are not directly supported"), r.ToString()); }
            else log.Add("SKIP 16c real .bussidmod not present");
            File.Copy(bus2, Path.Combine(ModRegistry.IncomingFolder, "copied.bussidmod"), true);
            scan = ModRegistry.ScanIncoming();
            Check("16d .bussidmod in the drop folder is reported, not imported", scan.Count == 1 && !scan[0].ok && scan[0].errors[0].StartsWith("BUSSID mods") && File.Exists(Path.Combine(ModRegistry.IncomingFolder, "failed", "copied.bussidmod")), string.Join("; ", scan));

            // 17 oversized package (size checked before the archive is opened)
            string huge = Path.Combine(tmp, "huge.vehiclemod"); using (var hf = new FileStream(huge, FileMode.Create)) hf.SetLength(ModPackage.MaxPackageBytes + 1);
            r = Imp(huge); Check("17 oversized package rejected", Failed(r, "100.0 MB; the limit is 100 MB"), r.ToString());

            // 18 rescan twice: no duplicates
            scan = ModRegistry.ScanIncoming();
            Check("18 second rescan finds nothing new, no duplicate entries", scan.Count == 0 && ModRegistry.Installed.Count(x => x.vehicleId == "example_midi_coach") == 1, $"scan {scan.Count}, installed {ModRegistry.Installed.Count}");

            // 19 interrupted import: half-written staging folder left behind by a killed app
            string root = ModRegistry.Root;
            Directory.CreateDirectory(Path.Combine(root, "half_done.importing")); File.WriteAllText(Path.Combine(root, "half_done.importing", "model.glb"), "partial");
            ModRegistry.SetRootForTests(root); int countAfterRestart = ModRegistry.Installed.Count;   // first access = start-up load
            Check("19 interrupted import cleaned at start-up, registry intact", countAfterRestart == 1 && !Directory.Exists(Path.Combine(root, "half_done.importing")) && ModRegistry.Installed.Count == 1 && ModRegistry.Find("example_midi_coach") != null);
            // 19b interrupted REPLACE: old copy moved aside, new copy never arrived
            Directory.Move(ModRegistry.ModFolder("example_midi_coach"), ModRegistry.ModFolder("example_midi_coach") + ".old");
            ModRegistry.SetRootForTests(root);
            Check("19b interrupted replace restores the previous copy", ModRegistry.Find("example_midi_coach") != null && File.Exists(Path.Combine(ModRegistry.ModFolder("example_midi_coach"), "model.glb")) && !Directory.Exists(ModRegistry.ModFolder("example_midi_coach") + ".old"));

            // 20 restart after a failed import: nothing half-installed, the registry unchanged
            f = Files(); SetJ(f, "manifest.json", J(f, "manifest.json").Replace("example_midi_coach", "fails_late")); f["model.glb"] = Encoding.ASCII.GetBytes("broken model data that is not glb");
            r = Imp(Pack("failslate", f));
            ModRegistry.SetRootForTests(root);
            Check("20 restart after a failed import: no trace, registry unchanged", !r.ok && NotInstalled("fails_late") && ModRegistry.Installed.Count == 1 && Directory.GetDirectories(root).All(d => !Path.GetFileName(d).Contains("fails_late")), r.ToString());

            // 15 GLB loader on the example model
            var res = GlbLoader.Load(File.ReadAllBytes(Path.Combine(ex, "model.glb")), Templates(), "test");
            int tris = res.root.GetComponentsInChildren<MeshFilter>(true).Sum(mf => mf.sharedMesh.triangles.Length / 3);
            var need = new[] { "BodyShell", "DoorLeaf", "Lamp_Head", "Lamp_Brake", "Lamp_IndicatorL", "Lamp_IndicatorR", "Lamp_Reverse" };
            Check("15 GLB loads (meshes, nodes, materials, texture)", tris > 100 && need.All(res.nodes.ContainsKey) && res.owned.OfType<Texture2D>().Any(), $"tris {tris}, nodes {res.nodes.Count}");
            var door = res.nodes["DoorLeaf"].GetComponent<MeshRenderer>().bounds.center;
            Check("15b handedness: door on vehicle left (-X), front at +Z", door.x < -1.0f && door.z > 4.0f, door.ToString("F2"));
            UnityEngine.Object.DestroyImmediate(res.root); foreach (var o in res.owned) UnityEngine.Object.DestroyImmediate(o);
        }
        catch (Exception e) { Check("no unexpected exception", false, e.ToString()); }
        finally { ModRegistry.SetRootForTests(null); try { Directory.Delete(tmp, true); } catch { } }
        return $"{pass} passed, {fail} failed\n" + string.Join("\n", log);
    }

    static ImportResult Validate(string p) => ModRegistry.Validate(p, out _, out _, out _);

    static GlbLoader.Templates Templates()
    {
        var host = UnityEngine.Object.FindFirstObjectByType<VehicleHost>();
        if (host && host.opaqueTemplate) return new GlbLoader.Templates { opaque = host.opaqueTemplate, transparent = host.transparentTemplate };
        var lit = Shader.Find("Universal Render Pipeline/Lit");
        return new GlbLoader.Templates { opaque = new Material(lit), transparent = new Material(lit) };
    }

    static int IndexOf(byte[] a, byte[] p) { for (int i = 0; i <= a.Length - p.Length; i++) { int k = 0; while (k < p.Length && a[i + k] == p[k]) k++; if (k == p.Length) return i; } return -1; }
    static void WriteBE(byte[] a, int o, int v) { a[o] = (byte)(v >> 24); a[o + 1] = (byte)(v >> 16); a[o + 2] = (byte)(v >> 8); a[o + 3] = (byte)v; }

    // ================= Play Mode: drive the imported vehicle, then prove the built-in bus is restored exactly
    public static async Task<string> Drive(string exampleDir)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode (the editor is in Edit Mode)";
        log.Clear(); pass = fail = 0;
        ex = Path.GetFullPath(exampleDir);
        tmp = Path.Combine(Path.GetTempPath(), "bbs_modtests_drive_" + DateTime.UtcNow.Ticks); Directory.CreateDirectory(tmp);
        ModRegistry.SetRootForTests(Path.Combine(tmp, "Mods"));
        var host = UnityEngine.Object.FindFirstObjectByType<VehicleHost>();
        var bus = host.GetComponent<BusController>(); var rb = bus.GetComponent<Rigidbody>();
        string savedSel = SaveData.Current.selectedVehicleId; int savedSteer = SaveData.Current.steeringMode;
        try
        {
            // Known starting state. Earlier suites in the same Play session may have moved the bus off the road or rebuilt
            // its springs at another world position (float rounding gives ~0.005 % different stiffness), so the test
            // restores the built-in bus and parks it on the real route before taking its reference fingerprint.
            host.Select(ModSchema.BuiltInId, keepPosition: false);
            RoutePath.Main.Sample(12400f, -1.5f, out var parkPos, out var parkFwd); parkFwd.y = 0f;
            bus.ResetTo(parkPos + Vector3.up * 0.4f, Quaternion.LookRotation(parkFwd.normalized));
            await Wait(3f);
            var before = Fingerprint(host, bus, rb);
            var r = ModRegistry.Import(Pack("drive", Files()));
            Check("D0 import", r.ok, r.ToString());
                        bool ok = host.Select("example_midi_coach");
            Check("D1 select imported vehicle", ok && host.ActiveId == "example_midi_coach" && !host.builtInBody.activeSelf, host.LastError ?? "");
            Check("D1b saved selection", SaveData.Current.selectedVehicleId == "example_midi_coach");
            Check("D2 physics from vehicle.json", Mathf.Approximately(rb.mass, 11500) && Mathf.Approximately(bus.axles[0].left.radius, 0.52f) && Mathf.Abs(bus.axles[0].left.transform.localPosition.z - 3.0f) < 0.01f && Mathf.Abs(bus.axles[1].right.transform.localPosition.x - 1.025f) < 0.01f && Mathf.Approximately(host.bodyCollider.size.z, 10.9f),
                  $"mass {rb.mass}, FL z {bus.axles[0].left.transform.localPosition.z:F2}, RR x {bus.axles[1].right.transform.localPosition.x:F3}, col {host.bodyCollider.size}");
            await Wait(3f);
            bool grounded = bus.axles.All(a => a.left.isGrounded && a.right.isGrounded);
            Check("D3 settles on all wheels, upright", grounded && Vector3.Angle(bus.transform.up, Vector3.up) < 6f && IsFinite(bus.transform.position), $"tilt {Vector3.Angle(bus.transform.up, Vector3.up):F1}°");

            // drive the imported vehicle along 1 km of the real Kangra route (same follower as the route autopilot)
            var drv = await FollowRoute(bus, 12400f, 13400f, 40f);
            Check("D4 follows the Kangra route for 1 km", drv.reached && !drv.offRoute && drv.airborne == 0, drv.summary);
            Check("D5 brakes to a stop", bus.SpeedKmh < 2f, $"{bus.SpeedKmh:F1} km/h");
            Check("D6 no NaN / still upright", IsFinite(bus.transform.position) && Vector3.Angle(bus.transform.up, Vector3.up) < 8f);
            var door = host.GetComponent<BusDoor>(); var leaf = door.leaves[0].t; var closed = leaf.localPosition;
            door.Toggle(); await Wait(2f);
            Check("D7 door leaf opens", door.FullyOpen && Vector3.Distance(leaf.localPosition, closed) > 0.5f, $"moved {Vector3.Distance(leaf.localPosition, closed):F2}");
            door.Toggle(); await Wait(2f);
            var lights = host.GetComponent<BusLights>();
            Check("D8 lamp groups wired", lights.headlampGlass.Length == 2 && lights.brakeLamps.Length == 2 && lights.leftIndicators.Length == 2 && lights.rightIndicators.Length == 2);
            Check("D9 cabin camera anchor at driverEye", Vector3.Distance(host.cabinAnchor.localPosition, new Vector3(0.70f, 1.95f, 4.55f)) < 0.01f);

            // a vehicle whose model doesn't match its declared size must fail and leave the built-in bus
            var f = Files(); SetJ(f, "manifest.json", J(f, "manifest.json").Replace("example_midi_coach", "wrong_size")); SetJ(f, "vehicle.json", J(f, "vehicle.json").Replace("\"length\": 11.12", "\"length\": 14.5"));
            var rw = ModRegistry.Import(Pack("wrongsize", f));
            bool okw = host.Select("wrong_size");
            Check("D10 size mismatch refused at spawn, built-in restored", rw.ok && !okw && host.IsBuiltIn && host.builtInBody.activeSelf && (host.LastError ?? "").Contains("measures"), host.LastError ?? "");

            // D15 invalid saved selection at start-up falls back to the built-in bus and repairs the save
            SaveData.Current.selectedVehicleId = "no_such_vehicle";
            bool restored = host.RestoreSavedSelection();
            Check("D15 invalid saved selectedVehicleId -> built-in bus, save repaired", !restored && host.IsBuiltIn && host.builtInBody.activeSelf && SaveData.Current.selectedVehicleId == ModSchema.BuiltInId);
            SaveData.Current.selectedVehicleId = "example_midi_coach";
            Check("D15b valid saved selection restored at start-up", host.RestoreSavedSelection() && host.ActiveId == "example_midi_coach");

            // D16 remove the vehicle that is being driven, through the garage's own Remove action
            var garage = UnityEngine.Object.FindFirstObjectByType<GarageMenu>();
            var gt = typeof(GarageMenu); var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            garage.Open(); gt.GetField("selectedId", bf).SetValue(garage, "example_midi_coach");
            gt.GetMethod("Remove", bf).Invoke(garage, null);
            garage.Close(); await Wait(1f);
            Check("D16 removing the vehicle being driven returns to the built-in bus", host.IsBuiltIn && host.builtInBody.activeSelf && ModRegistry.Find("example_midi_coach") == null && SaveData.Current.selectedVehicleId == ModSchema.BuiltInId);
            Check("D16b built-in bus intact after removal", Fingerprint(host, bus, rb) == before);
            ModRegistry.Import(Pack("drive_again", Files()));

            host.Select("example_midi_coach"); await Wait(1f);
            host.Select(ModSchema.BuiltInId); await Wait(2f);
            var after = Fingerprint(host, bus, rb);
            Check("D11 built-in bus restored exactly", before == after, before == after ? "" : "\nBEFORE " + before + "\nAFTER  " + after);
            Check("D12 no imported objects left", host.transform.Find("ImportedVehicle") == null && bus.axles.Length == 2);
            Check("D13 B3 suspension block intact", Mathf.Approximately(bus.rideFreqFront, 1.35f) && Mathf.Approximately(bus.rideFreqRear, 1.45f) && Mathf.Approximately(bus.dampingRatio, 0.35f) && Mathf.Approximately(bus.antiRollFront, 9000) && Mathf.Approximately(bus.antiRollRear, 14000));
        }
        catch (Exception e) { Check("no unexpected exception", false, e.ToString()); }
        finally
        {
            if (BusInput.I) { BusInput.I.mAccel = false; BusInput.I.mBrake = false; BusInput.I.sliderActive = false; }
            if (host && !host.IsBuiltIn) host.Select(ModSchema.BuiltInId);
            SaveData.Current.selectedVehicleId = string.IsNullOrEmpty(savedSel) ? ModSchema.BuiltInId : savedSel; SaveData.Current.steeringMode = savedSteer; SaveData.Save();
            ModRegistry.SetRootForTests(null); try { Directory.Delete(tmp, true); } catch { }
        }
        return $"{pass} passed, {fail} failed\n" + string.Join("\n", log);
    }


    struct DriveResult { public bool reached, offRoute; public int airborne; public string summary; }

    static float Lane(RoutePath r, float s)
    {
        var info = r.RoadAt(s);
        float w = info != null && info.widthM > 1f ? info.widthM : 6.4f;
        return w < 5.5f ? 0f : -Mathf.Min(1.7f, w * 0.5f - 1.5f);
    }

    static async Task<DriveResult> FollowRoute(BusController bus, float s0, float s1, float kmh)
    {
        var route = RoutePath.Main; var inp = BusInput.I; var rb = bus.GetComponent<Rigidbody>();
        var res = new DriveResult();
        SaveData.Current.steeringMode = 2; inp.sliderActive = true;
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
        for (int i = 0; i < 600 && bus.SpeedKmh > 0.5f; i++) { int fr = Time.frameCount; while (Time.frameCount == fr) await Task.Yield(); }
        inp.mBrake = false; inp.mHandbrake = true; await Wait(0.5f); inp.mHandbrake = false;   // the foot brake held for 0.45 s at a standstill selects reverse (gear assist)
        inp.mSteerSlider = 0f;
        res.summary = $"s {s0:0}->{s:0} m in {Time.time - t0:0} s, top {maxK:0} km/h, max roll {maxRoll:0.0}°, airborne frames {res.airborne}" + (res.offRoute ? ", OFF ROUTE" : "");
        return res;
    }

    static string Fingerprint(VehicleHost h, BusController b, Rigidbody rb)
    {
        var sb = new StringBuilder();
        sb.Append($"mass {rb.mass:F1}/{b.mass:F1} com {rb.centerOfMass:F3} I {rb.inertiaTensor:F0} col {h.bodyCollider.center:F3}{h.bodyCollider.size:F3} eye {h.cabinAnchor.localPosition:F3} body {h.builtInBody.activeSelf} ");
        foreach (var a in b.axles) foreach (var w in new[] { a.left, a.right })
            sb.Append($"| {w.name} {w.transform.localPosition:F3} r{w.radius:F3} d{w.suspensionDistance:F3} k{w.suspensionSpring.spring:F0} c{w.suspensionSpring.damper:F0} ");
        sb.Append($"| lights {h.GetComponent<BusLights>().brakeLamps.Length} door {h.GetComponent<BusDoor>().leaves.Length} cockpit {(h.cockpit ? h.cockpit.enabled : false)}");
        return sb.ToString();
    }

    static bool IsFinite(Vector3 v) => !(float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z) || float.IsInfinity(v.x));
    static async Task Wait(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }
}
