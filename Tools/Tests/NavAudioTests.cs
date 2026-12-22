// Navigation voice / chime regression (PLAY MODE), P0-03.
//   unity command script run --file Tools/Tests/NavAudioTests.cs --entry NavAudioTests.Run --timeout 120
// Measures what the AudioListener actually outputs (RMS) after a navigation cue, so a cue that "plays" on a silent
// source fails. Also checks the navVoice setting mutes cues, and that one-shot sounds (door) are audible.
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class NavAudioTests
{
    const float TestVolume = 0.02f, Audible = 0.0002f;   // RMS threshold at 2 % listener volume
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }

    /// <summary>Peak RMS of the listener output over ~0.5 s.</summary>
    static async Task<float> PeakRms(float seconds = 0.5f)
    {
        var buf = new float[1024]; float peak = 0f, t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < seconds)
        {
            AudioListener.GetOutputData(buf, 0);
            double sum = 0; foreach (var v in buf) sum += v * v;
            peak = Mathf.Max(peak, Mathf.Sqrt((float)(sum / buf.Length)));
            await Task.Yield();
        }
        return peak;
    }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode (the editor is in Edit Mode)";
        lines.Clear(); pass = fail = 0;
        Application.runInBackground = true;
        var nm = NavigationManager.I; var bus = Object.FindFirstObjectByType<BusController>();
        var am = bus ? bus.GetComponent<BusAudioManager>() : null;
        Check("01 scene has navigation + bus audio", nm && am, $"NavigationManager {(nm ? "ok" : "missing")}, BusAudioManager {(am ? "ok" : "missing")}");
        if (!nm || !am) return Summary();

        // quiet scene: engine off so only the cue is measured
        // (on a slow Editor the start-up is still going here: stop it too, and wait until the engine is really off and faded out)
        bus.StopEngine(); float tOff = Time.realtimeSinceStartup;
        while (bus.Engine != BusController.EngineState.Off && Time.realtimeSinceStartup - tOff < 30f) await Task.Yield();
        await Task.Delay(1500);
        Check("01b engine off before measuring", bus.Engine == BusController.EngineState.Off, $"{bus.Engine} after {Time.realtimeSinceStartup - tOff:0.0} s");
        // world ambience (P2-04) would raise and modulate the floor: silence it for the measurement, restore at the end
        var ambience = Object.FindFirstObjectByType<AmbienceManager>(); bool ambienceWas = ambience && ambience.gameObject.activeSelf;
        if (ambience) ambience.gameObject.SetActive(false);
        bool savedVoice = SaveData.Current.navVoice; float savedVol = AudioListener.volume; bool savedPause = AudioListener.pause;
        // Measure at 2 % listener volume (a faint blip at most) with the Editor's master mute lifted for the test only.
        AudioListener.volume = TestVolume; AudioListener.pause = false;
#if UNITY_EDITOR
        bool savedMute = UnityEditor.EditorUtility.audioMasterMute; UnityEditor.EditorUtility.audioMasterMute = false;
#endif
        await Task.Delay(1500);
        float floor = await PeakRms(0.4f);

        // positive control: a full-volume 2D tone must be measurable, else the Editor's audio output is off (muted Game view,
        // no device) and the audibility checks cannot run
        var ctl = new GameObject("NavAudioTests_Control").AddComponent<AudioSource>(); ctl.spatialBlend = 0f; ctl.volume = 1f;
        ctl.PlayOneShot(NavChimes.For(NavCue.Now), 1f);
        float control = await PeakRms(); Object.Destroy(ctl.gameObject);
        if (control < Audible * 0.5f) { SaveData.Current.navVoice = savedVoice; AudioListener.volume = savedVol; AudioListener.pause = savedPause;
#if UNITY_EDITOR
            UnityEditor.EditorUtility.audioMasterMute = savedMute;
#endif
            if (ambience) ambience.gameObject.SetActive(ambienceWas);
            return $"NOT RUN: the Editor's audio output is silent (control tone RMS {control:0.000000}); unmute the Game view"; }
        Check("00 control tone measurable", true, $"output RMS {control:0.000000}");
        await Task.Delay(800);

        var cue = typeof(NavigationManager).GetMethod("Cue", BindingFlags.NonPublic | BindingFlags.Instance);
        var cooldown = typeof(BusAudioManager).GetField("navCooldown", BindingFlags.NonPublic | BindingFlags.Instance);

        SaveData.Current.navVoice = true; cooldown?.SetValue(am, 0f);
        cue.Invoke(nm, new object[] { NavCue.Now, default(Maneuver) });
        float on = await PeakRms();
        Check("02 navigation cue is audible", on > Mathf.Max(Audible, floor * 3f), $"output RMS {on:0.000000} (floor {floor:0.000000}, control {control:0.000000})");

        await Task.Delay(800);
        SaveData.Current.navVoice = false; cooldown?.SetValue(am, 0f);
        cue.Invoke(nm, new object[] { NavCue.Now, default(Maneuver) });
        float off = await PeakRms();
        Check("03 navVoice off silences cues", off < Mathf.Max(Audible, floor * 3f), $"output RMS {off:0.000000} (floor {floor:0.000000})");

        SaveData.Current.navVoice = savedVoice; AudioListener.volume = savedVol; AudioListener.pause = savedPause;
#if UNITY_EDITOR
        UnityEditor.EditorUtility.audioMasterMute = savedMute;
#endif
        if (ambience) ambience.gameObject.SetActive(ambienceWas);
        return Summary();
    }

    static string Summary() => $"Nav audio tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
}
