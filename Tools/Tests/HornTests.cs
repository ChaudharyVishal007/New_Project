// Brief 4 (PLAY MODE): horn profiles. Steering-wheel horn (H / HORN, Electric or Dual tone, per device) and a separate
// air horn (T / AIR), each with its own sound and its own single looping source.
//   unity command script run --file Tools/Tests/HornTests.cs --entry HornTests.Run --timeout 300
// The horn sounds are GENERATED PLACEHOLDERS (Tools/Audio/synth_bus_audio.py, synth_horns.py) until licensed recordings
// replace them; the checks are about behaviour, not how real the sounds are. State is restored (wheel horn setting, air model).
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using UnityEngine;

public static class HornTests
{
    static readonly List<string> lines = new List<string>(); static int pass, fail;
    static void Check(string name, bool ok, string detail) { if (ok) pass++; else fail++; lines.Add($"{(ok ? "PASS" : "FAIL")} {name}: {detail}"); }
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }
    static async Task Seconds(float s) { float t0 = Time.unscaledTime; while (Time.unscaledTime - t0 < s) await Frames(1); }

    public static async Task<string> Run()
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        lines.Clear(); pass = fail = 0;
        TitleMenu.Dismiss(); await Frames(3);
        var bus = Object.FindFirstObjectByType<BusController>(); var am = bus ? bus.GetComponent<BusAudioManager>() : null; var inp = BusInput.I;
        var sys = bus ? bus.GetComponent<BusSystems>() : null;
        if (!bus || !am || !inp || !am.config) return "NOT RUN: no bus audio";
        var cfg = am.config; var wheel0 = BusAudioManager.WheelHorn; var model0 = sys ? sys.Model : null;
        var radii = new List<float>(); void Heard(Vector3 p, float r) => radii.Add(r);
        BusAudioManager.OnHorn += Heard;
        int Playing(AudioClip c) => bus.GetComponentsInChildren<AudioSource>().Count(s => s.isPlaying && s.clip == c);
        try
        {
            // 01 three different sounds
            var clips = new[] { cfg.horn, cfg.hornElectric, cfg.hornAir };
            Check("01 three horn profiles with their own sound assets (dual tone, electric, air)", clips.All(c => c) && clips.Distinct().Count() == 3,
                  string.Join(", ", clips.Select(c => c ? c.name : "missing")));

            // 02 wheel horn: press plays, release stops
            BusAudioManager.WheelHorn = BusAudioManager.HornProfile.DualTone;
            inp.HornDown(); await Seconds(0.3f); bool on = am.HornActive && am.WheelHornSource.isPlaying && am.WheelHornSource.volume > 0.1f && am.WheelHornClip == cfg.horn;
            inp.HornUp(); await Seconds(0.6f); bool off = !am.HornActive && !am.WheelHornSource.isPlaying;
            Check("02 steering-wheel horn sounds while held and stops after release", on && off, $"on {on} ({am.WheelHornClip?.name}), stopped {off}");

            // 03 repeated presses never stack instances
            int maxInst = 0;
            for (int i = 0; i < 6; i++) { inp.HornDown(); await Frames(2); maxInst = Mathf.Max(maxInst, Playing(cfg.horn)); }
            inp.HornUp(); await Seconds(0.6f);
            Check("03 pressing the horn repeatedly plays one instance only", maxInst == 1 && Playing(cfg.horn) == 0, $"max instances {maxInst}, after release {Playing(cfg.horn)}");

            // 04 the profile setting changes the wheel horn's sound
            BusAudioManager.WheelHorn = BusAudioManager.HornProfile.Electric;
            inp.HornDown(); await Seconds(0.2f); var elec = am.WheelHornClip; inp.HornUp(); await Seconds(0.6f);
            BusAudioManager.WheelHorn = BusAudioManager.HornProfile.DualTone;
            inp.HornDown(); await Seconds(0.2f); var dual = am.WheelHornClip; inp.HornUp(); await Seconds(0.6f);
            Check("04 the wheel-horn setting switches between the electric and dual-tone sounds", elec == cfg.hornElectric && dual == cfg.horn, $"electric → {elec?.name}, dual → {dual?.name}");

            // 05 the air horn is separate: both together, each stops on its own release
            radii.Clear();
            inp.HornDown(); inp.AirHornDown(); await Seconds(0.3f);
            bool both = am.HornActive && am.AirHornActive && am.AirHornClip == cfg.hornAir && am.AirHornSource != am.WheelHornSource;
            inp.AirHornUp(); await Seconds(0.6f); bool airOff = !am.AirHornActive && am.HornActive;
            inp.HornUp(); await Seconds(0.6f);
            Check("05 the air horn has its own control and source: both can sound, each stops on its own", both && airOff && !am.HornActive, $"both {both}, air released first → air off {airOff}");

            // 06 3D sound; the air horn carries further; 07 others hear it (animals, via the OnHorn event)
            var w = am.WheelHornSource; var a = am.AirHornSource;
            Check("06 both horns are 3D sources; the air horn carries further", w.spatialBlend > 0.9f && a.spatialBlend > 0.9f && a.maxDistance > w.maxDistance,
                  $"blend {w.spatialBlend:0.0}/{a.spatialBlend:0.0}, max distance wheel {w.maxDistance:0} m, air {a.maxDistance:0} m");
            Check("07 each horn tells the world (animals react) with its own reach", radii.Count >= 2 && radii.Max() > radii.Min(), $"radii heard: {string.Join(", ", radii.Select(r => r.ToString("0")))} m");

            // 08 no air, no air horn
            if (sys)
            {
                sys.Model = new VehicleSystemsModel(new VehicleSystemsConfig { airStart = 2.0f });
                inp.AirHornDown(); await Seconds(0.2f); bool silent = !am.AirHornActive; inp.AirHornUp();
                sys.Model = model0; await Frames(2);
                Check("08 the air horn needs air: at 2 bar it does not sound", silent, $"active {!silent}");
            }

            // 09 the touch AIR button holds the air horn
            var layout = Object.FindFirstObjectByType<MobileControlsLayout>(); bool force0 = layout && layout.forceOnPC;
            if (layout) { layout.forceOnPC = true; layout.Refresh(); } await Frames(4);
            var btn = Object.FindObjectsByType<MobileButton>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(b => b.action == MobileButton.Action.AirHorn);
            bool pressed = false, released = false;
            if (btn) { btn.OnPointerDown(null); await Seconds(0.3f); pressed = am.AirHornActive; btn.OnPointerUp(null); await Seconds(0.6f); released = !am.AirHornActive; }
            if (layout) { layout.forceOnPC = force0; layout.Refresh(); }
            Check("09 the touch AIR button sounds the air horn while held", btn && pressed && released, $"button {(bool)btn}, held {pressed}, released {released}; key {KeyBindings.Name(GameKey.AirHorn)}");
        }
        finally
        {
            BusAudioManager.OnHorn -= Heard; inp.HornUp(); inp.AirHornUp();
            BusAudioManager.WheelHorn = wheel0; if (sys && model0 != null) sys.Model = model0;
        }
        return $"Horn tests: {pass} PASS, {fail} FAIL\n" + string.Join("\n", lines);
    }
}
