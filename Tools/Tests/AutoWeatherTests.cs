// Automatic weather regression (PLAY MODE).
//   unity command script run --file Tools/Tests/AutoWeatherTests.cs --entry AutoWeatherTests.Run --timeout 120
// Seeded and with a fixed month, so it gives the same result every run. Leaves the weather held on clear.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;
using W = BharatBus.DayNightWeather.Weather;

public static class AutoWeatherTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode (the editor is in Edit Mode)";
        lines.Clear(); pass = fail = 0;

        // ---- calendar (pure)
        float Rain(int m) => WeatherCalendar.RainChance(m);
        Check("01 July and August are the wettest months, November the driest", new[] { 7, 8 }.All(m => Enumerable.Range(1, 12).Except(new[] { 7, 8 }).All(o => Rain(m) > Rain(o))) && Rain(11) <= Rain(12) && Rain(11) < 0.1f,
            $"rain Jul {Rain(7):0.00}, Aug {Rain(8):0.00}, Nov {Rain(11):0.00}");
        Check("02 winter mist is a morning thing", WeatherCalendar.MistChance(12, 7f) > 3f * WeatherCalendar.MistChance(12, 13f), $"Dec 7 h {WeatherCalendar.MistChance(12, 7f):0.00}, 13 h {WeatherCalendar.MistChance(12, 13f):0.00}");
        bool sums = Enumerable.Range(1, 12).All(m => new[] { 0f, 7f, 13f, 20f }.All(h => Rain(m) + WeatherCalendar.MistChance(m, h) < 0.95f));
        Check("03 every month and hour can still be clear", sums, "rain + mist < 95 %");
        Check("04 pick follows the chances", WeatherCalendar.Pick(7, 7f, 0f) == W.Rain && WeatherCalendar.Pick(7, 7f, Rain(7) + 0.01f) == W.Mist && WeatherCalendar.Pick(7, 7f, 0.999f) == W.Clear, "rain, mist, clear");

        var dnw = DayNightWeather.I; var auto = dnw ? dnw.GetComponent<AutoWeather>() : null;
        Check("05 the scene runs automatic weather", auto, auto ? "ok" : "missing"); if (!auto) return Summary();
        float drift0 = auto.driftSeconds;
        try
        {
            // ---- held weather does not change
            dnw.SetWeather(W.Clear, true); auto.EndSpell(); await Frames(5);
            Check("06 held weather stays", dnw.Held && dnw.Target == W.Clear && dnw.RainShare == 0f, $"held {dnw.Held}, target {dnw.Target}");

            // ---- slow change to rain: clouds first, then light rain, then full rain and a wet road
            var ps = dnw.rainParticles; float fog0 = RenderSettings.fogDensity, sun0 = dnw.sun.intensity, maxFogStep = 0f, lastFog = fog0;
            dnw.DriftTo(W.Rain, 6f); bool cloudsFirst = false, lightStart = false; float firstRain = -1f; float t0 = Time.time;
            while (dnw.RainShare < 1f && Time.time - t0 < 15f)
            {
                await Frames(1);
                maxFogStep = Mathf.Max(maxFogStep, Mathf.Abs(RenderSettings.fogDensity - lastFog) / Mathf.Max(1e-6f, Time.deltaTime)); lastFog = RenderSettings.fogDensity;
                if (dnw.RainShare > 0.2f && dnw.weather == W.Clear && dnw.sun.intensity < sun0 * 0.95f && !ps.isEmitting) cloudsFirst = true;
                if (firstRain < 0f && dnw.weather == W.Rain) { firstRain = dnw.RainIntensity; lightStart = firstRain < 0.4f && ps.isEmitting; }
            }
            Check("07 clouds build before the rain", cloudsFirst, $"sun {sun0:0.00} → {dnw.sun.intensity:0.00}");
            Check("08 rain starts light and builds up", lightStart && dnw.RainIntensity > 0.99f, $"first {firstRain:0.00}, now {dnw.RainIntensity:0.00}");
            float span = Mathf.Abs(RenderSettings.fogDensity - fog0);
            Check("09 the air changes without a jump", maxFogStep < span * 0.5f, $"fog {fog0:0.00000} → {RenderSettings.fogDensity:0.00000}, fastest {maxFogStep / Mathf.Max(1e-9f, span) * 100f:0} % per second of a 6 s change");
            float wet1 = dnw.Wetness; await Frames(20);
            Check("10 the road wets gradually", wet1 > 0f && wet1 < 1f && dnw.Wetness > wet1, $"{wet1:0.00} → {dnw.Wetness:0.00}");

            // ---- the end state is the same as setting rain directly
            float fogDrift = RenderSettings.fogDensity, sunDrift = dnw.sun.intensity; dnw.SetWeather(W.Rain, true);
            Check("11 a slow change ends in the same look", Mathf.Approximately(fogDrift, RenderSettings.fogDensity) && Mathf.Approximately(sunDrift, dnw.sun.intensity), $"fog {fogDrift:0.00000} / {RenderSettings.fogDensity:0.00000}");

            // ---- a player's lamp choice survives the small steps of a change
            var lamps = dnw.busLights; int calls = 0;
            if (lamps) { dnw.SetWeather(W.Clear, true); lamps.SetHeadlights(true); dnw.DriftTo(W.Mist, 6f); t0 = Time.time; while (dnw.MistShare < 0.35f && Time.time - t0 < 6f) { await Frames(1); if (!lamps.HeadlightsOn) calls++; } }
            Check("12 lamps the player switched on stay on while clouds build", lamps && calls == 0, lamps ? $"off in {calls} frames" : "no BusLights");

            // ---- automatic: over a July day it rains and clears, and one spell follows another
            dnw.SetWeather(W.Clear, true); dnw.ReleaseWeather(); AutoWeather.MonthOverride = 7; auto.Seed(4); auto.driftSeconds = 0.2f;
            var seen = new HashSet<W>();
            for (int i = 0; i < 12; i++) { auto.EndSpell(); await Frames(1); t0 = Time.time; while (dnw.weather != dnw.Target && Time.time - t0 < 2f) await Frames(1); seen.Add(dnw.weather); }
            Check("13 the weather changes by itself", seen.Contains(W.Rain) && seen.Contains(W.Clear) && auto.SpellLeft > 100f, $"seen {string.Join(", ", seen)}; {auto.SpellLeft:0} s left in this spell");
            Check("14 rain and mist duties keep their weather; the others change", ShiftPlan.Catalog.All(p => p.ChangingWeather == (p.weather == W.Clear)) && ShiftPlan.Catalog.Any(p => p.ChangingWeather) && ShiftPlan.Catalog.Any(p => !p.ChangingWeather),
                $"{ShiftPlan.Catalog.Count(p => p.ChangingWeather)} changing, {ShiftPlan.Catalog.Count(p => !p.ChangingWeather)} fixed");
        }
        finally { AutoWeather.MonthOverride = 0; auto.driftSeconds = drift0; dnw.SetWeather(W.Clear, true); }
        return Summary();
    }

    static string Summary() { Debug.Log("[AutoWeatherTests]\n" + string.Join("\n", lines)); return $"Automatic weather tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines); }
}
