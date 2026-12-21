// Brief 4 (PLAY MODE): light switch, high beam, fog lamps and wiper speeds (BusLights, BusWipers, cluster, touch).
//   unity command script run --file Tools/Tests/LightsWipersTests.cs --entry LightsWipersTests.Run --timeout 300
// Each switch must change the real lights (Light.enabled / range / aim, lamp emission) or the real wiper motion, and the
// cluster lamp and touch button must follow. State is restored (light mode, wiper mode, weather).
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;
using UnityEngine.UI;

public static class LightsWipersTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t0 = Time.time; while (Time.time - t0 < s) await Frames(1); }
    static float Glow(Renderer[] rs) { var m = new MaterialPropertyBlock(); float g = 0; foreach (var r in rs) if (r) { r.GetPropertyBlock(m); g = Mathf.Max(g, m.GetColor("_EmissionColor").maxColorComponent); } return g; }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        TitleMenu.Dismiss(); await Frames(3);
        var bus = Object.FindFirstObjectByType<BusController>(); var bl = bus ? bus.GetComponent<BusLights>() : null;
        var d = bus ? bus.GetComponent<ClusterDisplay>() : null; var w = Object.FindFirstObjectByType<BusWipers>(); var dnw = DayNightWeather.I;
        if (!bus || !bl || !d || !w) return "NOT RUN: parts missing";
        var mode0 = bl.Mode; var wmode0 = BusWipers.CurrentMode; var weather0 = dnw ? dnw.weather : DayNightWeather.Weather.Clear;
        var head = bl.headlights.Where(l => l).ToArray(); float range0 = head[0].range, angle0 = head[0].spotAngle; var rot0 = head[0].transform.localRotation;
        try
        {
            // 01 the switch cycles Off → Parking → Low → Off and drives the real lamps
            bl.SetMode(BusLights.LightMode.Off); await Frames(2);
            bl.ToggleHeadlights(); await Frames(2); var m1 = bl.Mode; bool parkBeams = head.Any(l => l.enabled); float tailPark = Glow(bl.brakeLamps);
            bl.ToggleHeadlights(); await Frames(2); var m2 = bl.Mode; bool lowBeams = head.All(l => l.enabled);
            bl.ToggleHeadlights(); await Frames(2); var m3 = bl.Mode; bool offBeams = head.Any(l => l.enabled);
            Check("01 L cycles Off → Parking (tail lamps, no beams) → Low (beams) → Off", m1 == BusLights.LightMode.Parking && !parkBeams && tailPark > 0.5f && m2 == BusLights.LightMode.Low && lowBeams && m3 == BusLights.LightMode.Off && !offBeams,
                  $"{m1} beams {parkBeams} tail {tailPark:0.0}; {m2} beams {lowBeams}; {m3} beams {offBeams}");

            // 02 high beam needs the headlights; with them it reaches further and aims higher; HIGH lamp
            bl.SetMode(BusLights.LightMode.Parking); bl.ToggleHighBeam(); bool refused = !bl.HighBeam;
            bl.SetMode(BusLights.LightMode.Low); await Frames(2); float rLow = head[0].range;
            bl.ToggleHighBeam(); await Frames(3); float rHigh = head[0].range; float aimUp = Vector3.SignedAngle(bl.transform.forward, head[0].transform.forward, bl.transform.right);
            float aimLow = Vector3.SignedAngle(bl.transform.forward, (bl.transform.rotation * Quaternion.Inverse(bl.transform.rotation) * head[0].transform.parent.rotation * rot0) * Vector3.forward, bl.transform.right);
            Check("02 high beam: refused without headlights; on, the beams reach ~1.7× further and aim higher; HIGH lamp lit", refused && rHigh > rLow * 1.5f && aimUp < aimLow - 1f && d.LitLamps.Contains("HIGH"),
                  $"refused {refused}, range {rLow:0} → {rHigh:0} m, pitch {aimLow:0.0}° → {aimUp:0.0}° (negative = up), lamps {string.Join(",", d.LitLamps)}");

            // 03 the beams reach the road: rays along each beam hit the ground inside the light's range
            bool reach = head.All(l => Physics.Raycast(l.transform.position, Quaternion.AngleAxis(l.spotAngle * 0.35f, l.transform.right) * l.transform.forward, out var h, l.range, ~0, QueryTriggerInteraction.Ignore) && !h.transform.IsChildOf(bus.transform));
            Check("03 the headlight beams reach the road ahead within their range", reach, $"{head.Length} beams, range {head[0].range:0} m");
            bl.ToggleHighBeam(); await Frames(2);

            // 04 fog lamps: shorter, wider, lower beams; brighter rear lamps; FOG lamp; off with the lights
            float tailLow = Glow(bl.brakeLamps);
            bl.ToggleFog(); await Frames(3);
            bool fogShape = head[0].range < range0 * 0.8f && head[0].spotAngle > angle0 * 1.2f;
            float tailFog = Glow(bl.brakeLamps); bool fogLamp = d.LitLamps.Contains("FOG");
            bl.SetHeadlights(false); await Frames(2);
            Check("04 fog lamps: shorter, wider beams, brighter rear lamps, FOG lamp; switching the lights off clears fog and high beam",
                  fogShape && tailFog > tailLow * 1.5f && fogLamp && !bl.FogLights && !bl.HighBeam && !d.LitLamps.Contains("FOG"),
                  $"range {range0:0} → fog shape {fogShape}, tail {tailLow:0.0} → {tailFog:0.0}, lamp {fogLamp}, after off fog {bl.FogLights}");

            // 05 keys / touch: the input events reach the switches; the touch buttons exist and light
            var layout = Object.FindFirstObjectByType<MobileControlsLayout>(); bool force0 = layout && layout.forceOnPC;
            if (layout) { layout.forceOnPC = true; layout.Refresh(); } await Frames(4);
            var tl = layout ? layout.GetComponent<HudTouchLayout>() : null;
            bl.SetMode(BusLights.LightMode.Low); BusInput.I.HighBeam(); BusInput.I.FogLights(); await Seconds(0.3f);
            bool viaInput = bl.HighBeam && bl.FogLights;
            var names = Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(b => b.name).ToList();
            bool buttons = new[] { "HighBeam", "Fog", "Wipers" }.All(names.Contains);
            bool lit = tl != null && tl.LitNames.Contains("HighBeam") && tl.LitNames.Contains("Fog") && tl.LitNames.Contains("Lights");
            Check("05 K / U (input events) switch high beam and fog; HIGH, FOG and WIPER touch buttons exist and light", viaInput && buttons && lit,
                  $"input {viaInput}, buttons {buttons}, lit {(tl != null ? string.Join(",", tl.LitNames) : "-")}");
            bl.SetMode(mode0);
            if (layout) { layout.forceOnPC = force0; layout.Refresh(); }

            // 06 wipers: stalk order; High wipes faster than Low; Intermittent pauses between wipes; Off parks
            BusWipers.CurrentMode = BusWipers.Mode.Off; var order = new List<BusWipers.Mode>();
            for (int i = 0; i < 5; i++) { BusInput.I.Wipers(); await Frames(1); order.Add(BusWipers.CurrentMode); }
            bool ordered = order.SequenceEqual(new[] { BusWipers.Mode.Intermittent, BusWipers.Mode.Low, BusWipers.Mode.High, BusWipers.Mode.Auto, BusWipers.Mode.Off });
            async Task<int> Wipes(BusWipers.Mode m, float secs)
            {
                BusWipers.CurrentMode = m; int n = 0; float last = w.Phase, t0 = Time.time;
                while (Time.time - t0 < secs) { await Frames(1); if (w.Phase < last - 0.5f || (last > 0.9f && w.Phase == 0f)) n++; last = w.Phase; }
                return n;
            }
            int low = await Wipes(BusWipers.Mode.Low, 5f), high = await Wipes(BusWipers.Mode.High, 5f), inter = await Wipes(BusWipers.Mode.Intermittent, 10f);
            BusWipers.CurrentMode = BusWipers.Mode.Off; await Seconds(1.5f); bool parked = w.Phase == 0f && !w.Sweeping;
            Check("06 wipers: stalk order Off → Int → Low → High → Auto; High faster than Low; Intermittent pauses; Off parks",
                  ordered && high > low && low >= 3 && inter >= 1 && inter < low && parked, $"order {string.Join(">", order)}; wipes in 5 s: low {low}, high {high}; intermittent {inter} in 10 s; parked {parked}");

            // 07 Auto: sweeps only in rain
            if (dnw)
            {
                BusWipers.CurrentMode = BusWipers.Mode.Auto; dnw.SetWeather(DayNightWeather.Weather.Clear, true); await Seconds(2f); bool dry = !w.Sweeping;
                dnw.SetWeather(DayNightWeather.Weather.Rain, true); await Seconds(1f); bool wet = w.Sweeping;
                Check("07 Auto wipes only while it rains", dry && wet, $"clear sweeping {!dry}, rain sweeping {wet}");
            }
        }
        finally
        {
            bl.SetMode(mode0); BusWipers.CurrentMode = wmode0; if (dnw) dnw.SetWeather(weather0, true);
        }
        return $"Lights and wipers tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
