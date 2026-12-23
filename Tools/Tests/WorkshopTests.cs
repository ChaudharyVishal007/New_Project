// The garage workshop (PLAY MODE): the player's own parts on every built-in bus.
//   unity command script run --file Tools/Tests/WorkshopTests.cs --entry WorkshopTests.Run --timeout 120
// The player's saved parts are put back at the end.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using BharatBus.UI;
using UnityEngine;
using UnityEngine.UI;

public static class WorkshopTests
{
    static readonly List<string> log = new List<string>(); static int fails;
    static void Check(string n, bool ok, string d) { log.Add($"{(ok ? "PASS" : "FAIL")} {n} | {d}"); if (!ok) fails++; }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) await Awaitable.NextFrameAsync(); }
    static readonly string[] Ids = { ModSchema.BuiltInId, "hill_ordinary", "shimla_ordinary", "hill_midi" };

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        log.Clear(); fails = 0; TitleMenu.Dismiss(); await Frames(2);
        var host = VehicleHost.I; var fit = WorkshopFitter.I; var g = Object.FindFirstObjectByType<GarageMenu>(); var lights = host.GetComponent<BusLights>(); var rb = host.GetComponent<Rigidbody>();
        string id0 = host.ActiveId, saved = JsonUtility.ToJson(SaveData.Current); var mode0 = lights.Mode; var before = JsonUtility.FromJson<SaveData>(saved).parts;
        try
        {
            SaveData.Current.parts.Clear();
            Check("01 every part has a picture and, unless it is a sticker or LED, a model", WorkshopCatalogue.Items.All(i => Resources.Load<Sprite>("Workshop/Thumbs/" + i.thumb)) && WorkshopCatalogue.Items.Where(i => i.category != WorkshopCatalogue.Category.Stickers && i.category != WorkshopCatalogue.Category.Led).All(i => Resources.Load<GameObject>("Workshop/" + i.id)), $"{WorkshopCatalogue.Items.Length} parts");

            string bad = "", costs = ""; bool clean = true, mass = true;
            foreach (var id in Ids)
            {
                host.Select(id); await Frames(2); if (fit.Parts.Count != 0) clean = false; float m0 = rb.mass; Vector3 com0 = rb.centerOfMass;
                foreach (var it in WorkshopCatalogue.Items)
                {
                    fit.Toggle(it.id); if (!fit.IsFitted(it.id) || fit.Parts.Count == 0) { bad += $" {id}:{it.id} nothing"; continue; }
                    // everything stays on the bus: close to its own skin, above the road
                    var m = WorkshopCatalogue.Buses[id];
                    foreach (var p in fit.Parts) { var b = p.GetComponent<MeshFilter>().sharedMesh.bounds; if (it.category == WorkshopCatalogue.Category.Wheels || p.name == "Workshop_Glow") continue; if (Mathf.Max(b.max.x, -b.min.x) > m.half + 0.12f || Mathf.Max(b.max.z, -b.min.z) > m.length / 2 + 0.35f || b.min.y < 0.12f) bad += $" {id}:{it.id} {b.min:0.00}..{b.max:0.00}"; }
                    fit.Toggle(it.id); if (fit.Parts.Count != 0) bad += $" {id}:{it.id} stays";
                }
                foreach (var s in WorkshopCatalogue.Items.GroupBy(i => i.slot)) fit.Toggle(s.First().id);
                if (rb.mass != m0 || (rb.centerOfMass - com0).sqrMagnitude > 1e-8f) mass = false;
                costs += $" {id} {fit.Parts.Count} objects {fit.Parts.Sum(p => p.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3)} triangles;"; fit.RemoveAll();
            }
            Check("02 all parts go on and come off all four buses and sit on the body", bad == "", bad == "" ? costs : bad);
            Check("03 a bus without parts carries nothing extra", clean, "0 objects");
            Check("04 parts do not change mass or balance", mass, "mass and centre of mass equal before and after");

            host.Select("hill_ordinary"); await Frames(2); fit.Toggle("Wheel_AlloyTen"); fit.Toggle("Wheel_ChromeCap"); fit.Toggle("St_Trishul");
            Check("05 a second wheel design replaces the first", fit.Record.fitted.Count(f => f.StartsWith("Wheel_")) == 1 && fit.IsFitted("Wheel_ChromeCap") && fit.Parts.Count(p => p.name.StartsWith("Workshop_Wheel_")) == 4, string.Join(",", fit.Record.fitted));
            var ax = host.GetComponent<BusController>().axles[0].leftMesh; Check("06 the covers are carried by the wheels, so they turn and steer", fit.Parts.Any(p => p.transform.parent == ax), "parent is the wheel");
            host.Select(ModSchema.BuiltInId); await Frames(2); bool other = fit.Record.fitted.Count == 0 && fit.Parts.Count == 0; host.Select("hill_ordinary"); await Frames(2);
            Check("07 every bus keeps its own parts", other && fit.IsFitted("St_Trishul") && fit.Parts.Count > 0, $"Himsuta empty {other}, Hill Ordinary {fit.Record.fitted.Count} parts");
            var copy = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(SaveData.Current)); Check("08 parts survive saving", copy.PartsOf("hill_ordinary").fitted.Contains("Wheel_ChromeCap"), "round trip");
            var old = JsonUtility.FromJson<SaveData>("{\"money\":5}"); Check("09 an older save without parts loads as standard buses", old.PartsOf("hill_ordinary").fitted.Count == 0, "no parts");

            // lamps follow the bus's own switches
            fit.RemoveAll(); foreach (var i in new[] { "Lamp_FogYellow", "Lamp_Marker", "Lamp_RoofBar" }) fit.Toggle(i); fit.Preview = false;
            float E(string group) => fit.Parts.First(p => p.name.EndsWith("_" + group)).GetComponent<Renderer>().sharedMaterial.GetColor("_EmissionColor").maxColorComponent;
            lights.SetMode(BusLights.LightMode.Off); await Frames(2); float off = E("fog") + E("marker") + E("bar"); lights.SetMode(BusLights.LightMode.Low); await Frames(2); float mk = E("marker"), f0 = E("fog"); lights.ToggleFog(); lights.ToggleHighBeam(); await Frames(2); float f1 = E("fog"), b1 = E("bar");
            Check("10 lamps follow the switches: markers with the side lamps, fog lamps with fog, roof bar with high beam", off == 0 && mk > 0.5f && f0 == 0 && f1 > 0.5f && b1 > 0.5f, $"off {off}, markers {mk:0.0}, fog {f0:0.0} then {f1:0.0}, bar {b1:0.0}");
            var r = new SaveData.VehicleParts { ledColour = 4, ledMode = 1, ledBrightness = 1 }; Color s0 = WorkshopFitter.LedAt(r, 0, 0), s1 = WorkshopFitter.LedAt(r, 0, 0.4f); r.ledMode = 2; int turns = 0; float last = 0, dir = 0;
            for (int k = 0; k < 500; k++) { float v = WorkshopFitter.LedAt(r, 0, k * 0.01f).b, d = Mathf.Sign(v - last); if (k > 1 && d != dir && d > 0) turns++; dir = d; last = v; } r.ledMode = 0;
            Check("11 LED: steady stays, moving runs slowly (under 3 a second), off is dark", s0 == s1 && s0.b > s0.r && turns > 0 && turns / 5f < 3f && WorkshopFitter.LedAt(r, 0, 1).maxColorComponent == 0, $"{turns / 5f:0.0} passes a second");

            // paint, seats, horn (free, per bus)
            var col = WorkshopColours.I; var coach = host.GetComponent<LiveryLoader>(); var snd = host.GetComponent<BusAudioManager>(); string badC = "";
            int Using(string part) => host.GetComponentsInChildren<Renderer>(true).SelectMany(x => x.sharedMaterials).Count(m => m && m.name.EndsWith(part));
            foreach (var id in Ids)
            {
                host.Select(id); await Frames(2); bool built = host.IsBuiltIn; if (Using("(workshop)") != 0) badC += $" {id} not clean;";
                foreach (var pt in new[] { "MonsoonBlue", "RoyalPurple" }) { col.SetPaint(pt); if (col.PaintNow != pt || (built ? !coach.CurrentTexture || coach.CurrentTexture == coach.FactoryAtlas : Using("(workshop)") == 0)) badC += $" {id} paint {pt};"; }
                col.SetSeat("Maroon"); if (Using("(workshop)") == 0) badC += $" {id} seats;"; if (col.Owned.OfType<Texture2D>().Any(x => x.width > 32 && (x.isReadable || x.mipmapCount < 5 || x.format == TextureFormat.RGB24 || x.format == TextureFormat.RGBA32))) badC += $" {id} texture not compressed;";
                col.Reset(); if (Using("(workshop)") != 0 || col.Owned.Count != 0 || col.PaintNow != "" || (built && coach.CurrentTexture != coach.FactoryAtlas)) badC += $" {id} factory not restored;";
            }
            Check("15 paint and seat covers go on and come off all four buses", badC == "", badC == "" ? "compressed copies, factory materials back" : badC);
            host.Select("hill_ordinary"); await Frames(2); col.SetPaint("Saffron"); col.SetSeat("Tan"); fit.Record.horn = "Horn_WsDeep"; host.Select("shimla_ordinary"); await Frames(2); bool own = col.PaintNow == "" && fit.Record.seat == "" && fit.Record.horn == "" && Using("(workshop)") == 0;
            host.Select("hill_ordinary"); await Frames(2); Check("16 every bus keeps its own colours and horn", own && col.PaintNow == "Saffron" && fit.Record.seat == "Tan" && fit.Record.horn == "Horn_WsDeep" && Using("(workshop)") > 0, $"other bus clean {own}");
            var inp = BusInput.I; var press = typeof(BusAudioManager).GetMethod("HornDown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic); var lift = typeof(BusAudioManager).GetMethod("HornUp", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            press.Invoke(snd, null); await Frames(2); string deep = snd.WheelHornClip ? snd.WheelHornClip.name : ""; lift.Invoke(snd, null); float tH = Time.realtimeSinceStartup; while (snd.HornActive && Time.realtimeSinceStartup - tH < 3f) await Frames(1);
            fit.RemoveAll(); press.Invoke(snd, null); await Frames(2); string factory = snd.WheelHornClip.name; lift.Invoke(snd, null);
            Check("17 the wheel horn sounds the chosen horn; the factory horn comes back", deep == "Horn_WsDeep" && !factory.StartsWith("Horn_Ws") && fit.Record.seat == "" && col.PaintNow == "", $"{deep}, then {factory}");
            int scared = 0; System.Action<Vector3, float> count = (_, __) => scared++; BusAudioManager.OnHorn += count; bool all4 = WorkshopCatalogue.Horns.Where(h => h.id != "").All(h => Resources.Load<AudioClip>("Workshop/Horns/" + h.id));
            snd.HearHorn("Horn_WsMusical", 0.4f); await Frames(3); bool heard = snd.Hearing; tH = Time.realtimeSinceStartup; while (snd.Hearing && Time.realtimeSinceStartup - tH < 3f) await Frames(1); BusAudioManager.OnHorn -= count;
            Check("18 a horn can be heard in the garage, stops by itself and startles nobody", all4 && heard && !snd.Hearing && scared == 0, $"sounded {heard}, reactions {scared}");

            // the screen
            fit.RemoveAll(); g.Open(); await Frames(5); g.OpenWorkshop(); await Frames(30); var w = g.Workshop;
            var cards = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.name.StartsWith("Part_")).ToList();
            cards.First(b => b.name == "Part_Wheel_AlloyTen").onClick.Invoke(); await Frames(3);
            Check("12 the workshop opens from the garage and a tap fits the part", w && w.IsOpen && fit.IsFitted("Wheel_AlloyTen") && cards.Count == 7, $"{cards.Count} wheel and tyre designs listed");
            Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.name == "Tab_Stickers").onClick.Invoke(); await Frames(30);
            g.Workshop.Close(); await Frames(2); float yGround = 0, worst = 0; var wheels = host.GetComponent<BusController>();
            float Gap() { float most = 0; foreach (var a in wheels.axles) foreach (var wc in new[] { a.left, a.right }) { wc.GetWorldPose(out var wp, out _); if (Physics.Raycast(wp + Vector3.up * 0.3f, Vector3.down, out var gh, 5f, ~0, QueryTriggerInteraction.Ignore)) most = Mathf.Max(most, gh.distance - 0.3f - wc.radius); } return most; }
            host.Select(Ids[0]); await Frames(2); yGround = host.transform.position.y;
            foreach (var id in Ids.Concat(Ids).Append(Ids[0])) { host.Select(id); await Frames(2); worst = Mathf.Max(worst, Gap()); }      // the same bus first and last
            Check("20 buses changed in the paused garage stand on the ground", worst < 0.08f && Mathf.Abs(host.transform.position.y - yGround) < 0.1f, $"largest gap under a wheel {worst * 100:0} cm after {Ids.Length * 2 + 1} changes, height change {(host.transform.position.y - yGround) * 100:0} cm");
            g.OpenWorkshop(); await Frames(10); Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.name == "Tab_Stickers").onClick.Invoke(); await Frames(30);
            float small = 999; foreach (var b in Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.GetComponentInParent<Canvas>().rootCanvas.name == "WorkshopCanvas")) { var q = ((RectTransform)b.transform).rect; small = Mathf.Min(small, Mathf.Min(q.width, q.height)); }
            int pins = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Count(b => b.name.StartsWith("Pin_"));
            Check("13 tabs switch, pins show on the bus, everything is big enough to touch", w.Tab == WorkshopCatalogue.Category.Stickers && pins > 0 && small >= UiTheme.Current.touch - 0.5f, $"{pins} pins, smallest target {small:0}");
            bool tabsOk = true; foreach (var (tab, n) in new[] { ("Paint", 8), ("Seats", 8), ("Horn", 4) })
            {
                Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.name == "Tab_" + tab).onClick.Invoke(); await Frames(5); var ch = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.name.StartsWith("Choice_")).ToList();
                int want = n - (tab == "Paint" && host.IsBuiltIn ? 1 : 0); ch.First(b => !b.name.Contains("Factory")).onClick.Invoke(); await Frames(3); if (ch.Count != want) tabsOk = false;
            }
            Check("19 paint, seats and horn tabs list their choices and a tap uses one", tabsOk && col.PaintNow != "" && fit.Record.seat != "" && fit.Record.horn != "", $"paint {col.PaintNow}, seats {fit.Record.seat}, horn {fit.Record.horn}");
            w.Close(); await Frames(2); bool back = g.IsOpen && !w.IsOpen && !fit.Preview; g.Close(); await Frames(3);
            Check("14 closing returns to the garage, then to the game", back && !g.IsOpen && !Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Any(c => c.name == "WorkshopCanvas"), $"garage {back}");
        }
        finally
        {
            if (g.IsOpen) g.Close(); lights.SetMode(mode0); fit.Preview = false; host.Select(id0); SaveData.Current.parts = before; SaveData.Save(); fit.Rebuild(); WorkshopColours.I.Apply();
        }
        return $"{log.Count - fails} passed, {fails} failed\n" + string.Join("\n", log);
    }
}
