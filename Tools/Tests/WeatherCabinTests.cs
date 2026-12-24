// Wipers, windscreen rain and wet roads (PLAY MODE), P1-05.
//   unity command script run --file Tools/Tests/WeatherCabinTests.cs --entry WeatherCabinTests.Run --args '["<capture dir or empty>"]' --timeout 300
// Restores weather, wiper mode and camera mode at the end. Editor checks only.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class WeatherCabinTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t = Time.time + s; while (Time.time < t) await Task.Yield(); }

    // windscreen centre line in mesh space (see BusWipers): y = -5.936 + 0.409 (h - 1.30), z = -h
    static float GlassGap(Vector3 meshPoint)
    {
        float h = -meshPoint.z, yGlass = BusWipers.GlassY0 + BusWipers.Rake * (h - BusWipers.GlassH0);
        return (yGlass - meshPoint.y) * Mathf.Cos(Mathf.Atan(BusWipers.Rake));      // + = in front of the glass
    }

    public static async Task<string> Run(string captureDir)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        Application.runInBackground = true;
        var bus = Object.FindFirstObjectByType<BusController>(); var w = bus ? bus.GetComponent<BusWipers>() : null;
        var dnw = DayNightWeather.I; var cam = Object.FindFirstObjectByType<BusCamera>();
        Check("01 BusWipers on the bus", w && w.bodyMesh, w ? "ok" : "missing");
        if (!w || !dnw) return Summary();
        var saved = (weather: dnw.weather, mode: BusWipers.CurrentMode, cmode: cam ? cam.mode : BusCamera.Mode.Chase);
        await Frames(3);

        // baked wipers removed at import, nothing else
        var mesh = w.bodyMesh.GetComponent<MeshFilter>().sharedMesh;
        int bodyTris = mesh.GetSubMesh(0).indexCount / 3;   // works on non-readable meshes (P1-03)
        Check("02 no baked wipers in the body mesh (the 9600 body is exported without them)", bodyTris == 36667, $"body submesh {bodyTris} tris (exported 36667)");

        Check("03 two wipers built", w.Wipers != null && w.Wipers.Length == 2 && w.Wipers.All(x => x), $"{w.Wipers?.Length}");
        BusWipers.CurrentMode = BusWipers.Mode.Auto; dnw.SetWeather(DayNightWeather.Weather.Clear, true);
        await Seconds(w.period + 0.2f);
        Check("04 Auto + clear: parked", !w.Sweeping && w.AngleDegrees < 0.01f, $"angle {w.AngleDegrees:0.0}°");

        // rain that comes and goes while the game is paused must not leave the wipers "sweeping" for ever
        float ts = Time.timeScale; Time.timeScale = 0f;
        dnw.SetWeather(DayNightWeather.Weather.Rain, true); await Frames(4);
        dnw.SetWeather(DayNightWeather.Weather.Clear, true); await Frames(4);
        Time.timeScale = ts > 0f ? ts : 1f; await Seconds(w.period + 0.3f);
        Check("04b rain only while paused: wipers parked afterwards", !w.Sweeping && w.AngleDegrees < 0.01f, $"sweeping {w.Sweeping}, angle {w.AngleDegrees:0.0}°");

        dnw.SetWeather(DayNightWeather.Weather.Rain, true);
        float maxA = 0f, maxGap = -1f, minGap = 1f;
        Vector3 tipLocal = new Vector3(0.92f, 0f, 0f);
        float t0 = Time.time;
        while (Time.time < t0 + w.period * 1.6f)
        {
            await Frames(1);
            maxA = Mathf.Max(maxA, w.AngleDegrees);
            foreach (var wp in w.Wipers)
            {
                var m = w.bodyMesh.InverseTransformPoint(wp.GetChild(0).TransformPoint(tipLocal));
                float g = GlassGap(m); maxGap = Mathf.Max(maxGap, g); minGap = Mathf.Min(minGap, g);
            }
        }
        Check("05 Auto + rain: wipers sweep", w.Sweeping && maxA > w.sweepDegrees - 3f, $"max angle {maxA:0.0}° of {w.sweepDegrees}°");
        Check("06 blade tips stay on the glass (centre-line plane)", minGap > -0.005f && maxGap < 0.06f, $"gap {minGap * 100:0.0}…{maxGap * 100:0.0} cm in front");

        BusWipers.CurrentMode = BusWipers.Mode.Off;
        float tOff = Time.time; while (w.Sweeping && Time.time < tOff + w.period + 0.5f) await Frames(1);
        Check("07 Off mid-rain: finishes the stroke and parks", !w.Sweeping && w.AngleDegrees < 0.01f, $"parked after {Time.time - tOff:0.00} s (period {w.period} s)");

        dnw.SetWeather(DayNightWeather.Weather.Clear, true); BusWipers.CurrentMode = BusWipers.Mode.On;
        await Seconds(0.4f);
        Check("08 On in clear weather: sweeps", w.Sweeping && w.AngleDegrees > 1f, $"angle {w.AngleDegrees:0.0}°");
        BusWipers.CurrentMode = BusWipers.Mode.Auto; await Seconds(w.period + 0.2f);

        // wet roads: the effective gloss URP shades must rise a lot, and come back exactly
        int road = System.Array.FindIndex(dnw.wetSurfaces, m => m && m.name == "M_Road");
        var roadMat = dnw.wetSurfaces[road]; var dryMap = roadMat.GetTexture("_MetallicGlossMap"); float drySm = roadMat.GetFloat("_Smoothness");
        float dryEff = dnw.EffectiveSmoothness(road);
        dnw.SetWeather(DayNightWeather.Weather.Rain, true); await Frames(2);
        float wetEff = dnw.EffectiveSmoothness(road);
        Check("09 wet asphalt gloss rises (was lowered before P1-05)", wetEff > 0.6f && wetEff > dryEff * 2.5f, $"effective smoothness dry {dryEff:0.00} -> wet {wetEff:0.00}, map {roadMat.GetTexture("_MetallicGlossMap").name}");
        dnw.SetWeather(DayNightWeather.Weather.Clear, true); await Frames(2);
        Check("10 dry again: original map and smoothness", roadMat.GetTexture("_MetallicGlossMap") == dryMap && Mathf.Abs(roadMat.GetFloat("_Smoothness") - drySm) < 1e-4f,
              $"{roadMat.GetTexture("_MetallicGlossMap").name}, {roadMat.GetFloat("_Smoothness"):0.000}");

        // windscreen rain film: only in the cabin view, only in rain
        dnw.SetWeather(DayNightWeather.Weather.Rain, true);
        if (cam) ToMode(cam, BusCamera.Mode.Chase); await Frames(3);
        bool chase = w.RainFilm && w.RainFilm.enabled;
        if (cam) ToMode(cam, BusCamera.Mode.Cabin); await Frames(3);
        bool cabin = w.RainFilm && w.RainFilm.enabled;
        dnw.SetWeather(DayNightWeather.Weather.Clear, true); await Frames(3);
        bool cabinDry = w.RainFilm && w.RainFilm.enabled;
        Check("11 rain film: cabin + rain only", !chase && cabin && !cabinDry, $"chase {chase}, cabin rain {cabin}, cabin dry {cabinDry}");

        var panel = Object.FindFirstObjectByType<GameSettingsPanel>();
        int row = panel ? panel.Rows.ToList().FindIndex(r => r.label == "Wipers") : -1;
        BusWipers.CurrentMode = BusWipers.Mode.Off;   // brief 4: stalk order Off → Intermittent → Low → High → Auto
        if (row >= 0) { panel.Step(row, +1); }
        Check("12 settings row cycles the wiper mode", row >= 0 && BusWipers.CurrentMode == BusWipers.Mode.Intermittent, $"row {row}, mode {BusWipers.CurrentMode}");
        BusWipers.CurrentMode = BusWipers.Mode.Auto;

        // P1-09: night cockpit, headlights, probes
        var ci = bus.GetComponent<CockpitInstruments>(); var eyeT = bus.transform.Find("CabinCamAnchor");
        if (ci && ci.gearText && eyeT)
        {
            var gt = ci.gearText.transform;
            float away = Vector3.Dot(gt.forward, (gt.position - eyeT.position).normalized), upright = Vector3.Dot(gt.up, bus.transform.up);
            Check("13 gear display readable from the driver's seat", away > 0.8f && upright > 0.3f, $"forward·away {away:0.00}, up·bus up {upright:0.00}");
        }
        else Check("13 gear display readable from the driver's seat", false, "gear text or eye missing");
        float hour0 = dnw.hour; var bl = bus.GetComponent<BusLights>();
        dnw.SetHour(12.5f); await Frames(3);
        var probes = dnw.reflectionProbes; float dayI = probes != null && probes.Length > 0 && probes[0] ? probes[0].intensity : -1f;
        dnw.SetHour(21.5f); await Frames(3);
        float nightI = probes != null && probes.Length > 0 && probes[0] ? probes[0].intensity : -1f;
        bool lightsOn = bl && bl.HeadlightsOn && bl.headlights.All(l => l && l.enabled && l.intensity >= 100f);
        Check("14 headlights on at night and bright enough to light the road", lightsOn, bl ? $"on {bl.HeadlightsOn}, intensity {string.Join("/", bl.headlights.Select(l => l ? l.intensity.ToString("0") : "-"))}" : "no BusLights");
        Check("15 reflection probes dim at night (baked by day)", probes != null && probes.Length >= 9 && nightI >= 0f && nightI < dayI * 0.6f, $"{probes?.Length} probes; intensity day {dayI:0.00} -> night {nightI:0.00}");
        dnw.SetHour(hour0); await Frames(2);

        if (!string.IsNullOrEmpty(captureDir) && cam)
        {
            Directory.CreateDirectory(captureDir);
            dnw.SetWeather(DayNightWeather.Weather.Rain, true); ToMode(cam, BusCamera.Mode.Cabin);
            await Seconds(2.5f);
            foreach (float ph in new[] { 0.12f, 0.25f, 0.42f, 0.7f })
            {
                float tt = Time.time + 3f; while (Mathf.Abs(Mathf.DeltaAngle(w.Phase * 360f, ph * 360f)) > 4f && Time.time < tt) await Frames(1);
                GraphicsShot(Camera.main, Path.Combine(captureDir, $"cabin_rain_phase{ph:0.00}.png"));
            }
            // outside, in front of the windscreen: wipers on the body, parked and mid-sweep
            ToMode(cam, BusCamera.Mode.Chase); await Frames(2);
            var go = new GameObject("TestFrontCam"); var fc = go.AddComponent<Camera>(); fc.CopyFrom(Camera.main); fc.enabled = false;
            var bt = bus.transform; go.transform.position = bt.TransformPoint(new Vector3(-1.2f, 2.4f, 10.5f));
            go.transform.LookAt(bt.TransformPoint(new Vector3(0f, 1.9f, 5.8f)));
            foreach (float ph in new[] { 0.0f, 0.25f })
            {
                if (ph == 0f) { BusWipers.CurrentMode = BusWipers.Mode.Off; await Seconds(w.period + 0.3f); }
                else { BusWipers.CurrentMode = BusWipers.Mode.On; float tt = Time.time + 3f; while (Mathf.Abs(Mathf.DeltaAngle(w.Phase * 360f, ph * 360f)) > 4f && Time.time < tt) await Frames(1); }
                GraphicsShot(fc, Path.Combine(captureDir, $"front_wipers_phase{ph:0.00}.png"));
            }
            Object.Destroy(go);
        }

        // restore
        BusWipers.CurrentMode = saved.mode; dnw.SetWeather(saved.weather, true); if (cam) ToMode(cam, saved.cmode);
        await Frames(3);
        return Summary();
    }

    static void ToMode(BusCamera c, BusCamera.Mode m) { for (int i = 0; i < 4 && c.mode != m; i++) c.Next(); }

    static void GraphicsShot(Camera c, string path)
    {
        var rt = new RenderTexture(1600, 900, 24); var prev = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = prev;
        RenderTexture.active = rt; var t = new Texture2D(1600, 900, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); t.Apply();
        RenderTexture.active = null; File.WriteAllBytes(path, t.EncodeToPNG()); Object.Destroy(t); rt.Release(); Object.Destroy(rt);
    }

    static string Summary() => $"Weather cabin tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
