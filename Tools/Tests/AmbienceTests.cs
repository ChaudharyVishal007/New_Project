// World ambience (PLAY MODE), P2-04.
//   unity command script run --file Tools/Tests/AmbienceTests.cs --entry AmbienceTests.Run --timeout 300
// Checks the mixing rules through source volumes, and once (at 2 % listener volume, Editor mute lifted and restored)
// that the ambience actually reaches the AudioListener. Restores hour, weather, camera mode and traffic density.
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class AmbienceTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static AudioSource Src(AmbienceManager am, string n) => am.transform.Find("Amb_" + n)?.GetComponent<AudioSource>();

    static async Task<float> PeakRms(float seconds)
    {
        var buf = new float[1024]; float peak = 0f, t = Time.time + seconds;
        while (Time.time < t) { AudioListener.GetOutputData(buf, 0); float s = 0; foreach (var v in buf) s += v * v; peak = Mathf.Max(peak, Mathf.Sqrt(s / buf.Length)); await Frames(1); }
        return peak;
    }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0; Application.runInBackground = true;
        var am = Object.FindFirstObjectByType<AmbienceManager>(); var dnw = DayNightWeather.I; var cam = Object.FindFirstObjectByType<BusCamera>();
        Check("01 ambience manager with all clips", am && am.insects && am.wind && am.trafficFar && am.rain && am.bazaar && am.engine && am.hornCar && am.hornTruck && am.hornBike, am ? "ok" : "missing");
        if (!am || !dnw) return Summary();
        float hour0 = dnw.hour; var w0 = dnw.weather; var m0 = cam ? cam.mode : BusCamera.Mode.Chase; var d0 = TrafficSpawner.Current;
        await Frames(5);
        var insects = Src(am, "Insects"); var rain = Src(am, "Rain"); var bazaar = Src(am, "Bazaar"); var traffic = Src(am, "TrafficFar"); var wind = Src(am, "Wind");

        dnw.SetWeather(DayNightWeather.Weather.Clear, true); dnw.SetHour(10f); await Frames(10);
        float iDay = insects.volume;
        dnw.SetHour(22f); await Frames(10);
        float iNight = insects.volume;
        Check("02 insects at night only", iNight > 0.1f && iDay < 0.02f, $"insects {iDay:0.00}/{iNight:0.00} (day/night)");
        var chirps = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(s => s.clip && s.clip.name.ToLowerInvariant().Contains("bird")).ToArray();
        Check("02b no bird sounds anywhere (user decision 2026-12-23)", chirps.Length == 0, chirps.Length == 0 ? "none" : string.Join(", ", chirps.Select(s => s.name)));

        dnw.SetHour(10f); dnw.SetWeather(DayNightWeather.Weather.Rain, true); await Frames(10);
        bool rainOn = rain.isPlaying && rain.volume > 0.2f;
        dnw.SetWeather(DayNightWeather.Weather.Clear, true); await Frames(10);
        Check("03 rain bed plays in rain, stops after", rainOn && !rain.isPlaying, $"rain playing {rainOn}, after clear {rain.isPlaying}");

        Check("04 bazaar murmur at the starting bus stand", bazaar.isPlaying && bazaar.volume > 0.2f, $"volume {bazaar.volume:0.00} at {bazaar.transform.position}");

        TrafficSpawner.SetDensity(TrafficSpawner.Density.Off); await Frames(5); float tOff = traffic.volume;
        TrafficSpawner.SetDensity(TrafficSpawner.Density.Normal); await Frames(5); float tOn = traffic.volume;
        Check("05 distant traffic follows the traffic density", tOff < 0.01f && tOn > 0.1f, $"off {tOff:0.00}, normal {tOn:0.00}");

        float tw = Time.time + 0.6f; while (Time.time < tw) await Frames(1);   // horns attach on the manager's 0.25 s scan
        var vehicles = Object.FindObjectsByType<TrafficVehicle>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(v => v.isActiveAndEnabled).ToArray();
        Check("06 every traffic vehicle has a horn of its type", vehicles.Length > 0 && vehicles.All(v => v.hornSource && v.hornSource.clip), $"{vehicles.Count(v => v.hornSource)} of {vehicles.Length}");

        if (cam)
        {
            for (int i = 0; i < 4 && cam.mode != BusCamera.Mode.Chase; i++) cam.Next(); await Frames(30); float outside = wind.volume;
            for (int i = 0; i < 4 && cam.mode != BusCamera.Mode.Cabin; i++) cam.Next(); await Frames(60);
            float inside = wind.volume, cutoff = wind.GetComponent<AudioLowPassFilter>().cutoffFrequency;
            Check("07 the cabin muffles outside ambience", inside < outside * 0.7f && cutoff < 4000f, $"wind {outside:0.00} -> {inside:0.00}, low-pass {cutoff:0} Hz");
            for (int i = 0; i < 4 && cam.mode != m0; i++) cam.Next();
        }

        // reaches the listener: Editor mute lifted at 2 % volume, restored
        bool savedMute = UnityEditor.EditorUtility.audioMasterMute; float savedVol = AudioListener.volume;
        UnityEditor.EditorUtility.audioMasterMute = false; AudioListener.volume = 0.02f;
        float rms = await PeakRms(0.8f);
        UnityEditor.EditorUtility.audioMasterMute = savedMute; AudioListener.volume = savedVol;
        Check("08 ambience reaches the AudioListener", rms > 0.0002f, $"peak RMS {rms:0.00000} at 2 % listener volume");

        dnw.SetHour(hour0); dnw.SetWeather(w0, true); TrafficSpawner.SetDensity(d0);
        return Summary();
    }

    static string Summary() => $"Ambience tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
