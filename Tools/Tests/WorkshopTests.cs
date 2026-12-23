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

            // the screen
            fit.RemoveAll(); g.Open(); await Frames(5); g.OpenWorkshop(); await Frames(30); var w = g.Workshop;
            var cards = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.name.StartsWith("Part_")).ToList();
            cards.First(b => b.name == "Part_Wheel_AlloyTen").onClick.Invoke(); await Frames(3);
            Check("12 the workshop opens from the garage and a tap fits the part", w && w.IsOpen && fit.IsFitted("Wheel_AlloyTen") && cards.Count == 3, $"{cards.Count} wheel designs listed");
            Object.FindObjectsByType<Button>(FindObjectsSortMode.None).First(b => b.name == "Tab_Stickers").onClick.Invoke(); await Frames(30);
            float small = 999; foreach (var b in Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Where(b => b.GetComponentInParent<Canvas>().rootCanvas.name == "WorkshopCanvas")) { var q = ((RectTransform)b.transform).rect; small = Mathf.Min(small, Mathf.Min(q.width, q.height)); }
            int pins = Object.FindObjectsByType<Button>(FindObjectsSortMode.None).Count(b => b.name.StartsWith("Pin_"));
            Check("13 tabs switch, pins show on the bus, everything is big enough to touch", w.Tab == WorkshopCatalogue.Category.Stickers && pins > 0 && small >= UiTheme.Current.touch - 0.5f, $"{pins} pins, smallest target {small:0}");
            w.Close(); await Frames(2); bool back = g.IsOpen && !w.IsOpen && !fit.Preview; g.Close(); await Frames(3);
            Check("14 closing returns to the garage, then to the game", back && !g.IsOpen && !Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None).Any(c => c.name == "WorkshopCanvas"), $"garage {back}");
        }
        finally
        {
            if (g.IsOpen) g.Close(); lights.SetMode(mode0); fit.Preview = false; host.Select(id0); SaveData.Current.parts = before; SaveData.Save(); fit.Rebuild();
        }
        return $"{log.Count - fails} passed, {fails} failed\n" + string.Join("\n", log);
    }
}
