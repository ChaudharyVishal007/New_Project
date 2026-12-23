// Records what the game plays for each bus (PLAY MODE, Editor): start, idle, pulling away, coasting, braking; outside, then the driver's seat.
//   bash Tools/Tests/run_all.sh --only 'bus recordings|Tools/Audio/RecordBuses.cs|RecordBuses.Run|["/absolute/output/folder"]'
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using Unity.Collections;
using UnityEngine;

public static class RecordBuses
{
    static readonly List<float> buf = new List<float>(); static int ch;
    static async Task Frame()
    {
        int n = AudioRenderer.GetSampleCountForCaptureFrame();
        using (var a = new NativeArray<float>(n * ch, Allocator.Temp)) { if (AudioRenderer.Render(a)) buf.AddRange(a); }
        int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield();
    }
    static async Task Sim(float s) { float t = Time.time + s; while (Time.time < t) await Frame(); }

    public static async Task<string> Run(string folder)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        Directory.CreateDirectory(folder); TitleMenu.Dismiss();
        var host = VehicleHost.I; var bus = host.GetComponent<BusController>(); var inp = BusInput.I; var cam = UnityEngine.Object.FindFirstObjectByType<BusCamera>();
        string v0 = host.ActiveId; var mode0 = cam.mode; float vol0 = SaveData.Current.busVolume; SaveData.Current.busVolume = 1f; var p0 = bus.transform.position; var q0 = bus.transform.rotation;
        var pad = new GameObject("RecordPad"); pad.AddComponent<BoxCollider>().size = new Vector3(60, 1, 4000); pad.transform.position = new Vector3(0, 1500, 0);
        var report = new List<string>(); ch = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
        if (AudioSettings.speakerMode != AudioSpeakerMode.Mono && AudioSettings.speakerMode != AudioSpeakerMode.Stereo) return "NOT RUN: mono or stereo output expected";
        var view = cam.GetComponentInChildren<Camera>() ?? Camera.main; int mask0 = view.cullingMask; view.cullingMask = 0; view.useOcclusionCulling = false;   // only the sound is wanted: draw nothing
        Time.captureFramerate = 50; AudioRenderer.Start();
        try
        {
            foreach (var id in new[] { ModSchema.BuiltInId }.Concat(ModRegistry.BuiltInProfiles))
            {
                buf.Clear(); host.Select(id);
                foreach (var m in new[] { BusCamera.Mode.Chase, BusCamera.Mode.Cabin })
                {
                    inp.mAccel = inp.mBrake = false; inp.mHandbrake = true; bus.ResetTo(new Vector3(0, 1501, -1500), Quaternion.identity); cam.mode = m;
                    if (bus.Engine != BusController.EngineState.Off) bus.StopEngine();
                    await Sim(3f); int from = buf.Count; bus.StartEngine(); await Sim(6f);
                    inp.mHandbrake = false; inp.mAccel = true; await Sim(15f); float top = bus.SpeedKmh; int gear = bus.Gear;
                    inp.mAccel = false; await Sim(4f); inp.mBrake = true; float t = Time.time; while (bus.SpeedKmh > 0.5f && Time.time - t < 8f) await Frame();
                    inp.mBrake = false; inp.mHandbrake = true; await Sim(2f);
                    float peak = 0; double sq = 0; for (int i = from; i < buf.Count; i++) { peak = Mathf.Max(peak, Mathf.Abs(buf[i])); sq += buf[i] * buf[i]; }
                    report.Add($"{id} {m}: {top:0} km/h in gear {gear}, peak {peak:0.00}, rms {Math.Sqrt(sq / Math.Max(1, buf.Count - from)):0.000}");
                }
                Write(Path.Combine(folder, id + ".wav"));
            }
        }
        finally { AudioRenderer.Stop(); view.cullingMask = mask0; view.useOcclusionCulling = true; Time.captureFramerate = 0; inp.mAccel = inp.mBrake = inp.mHandbrake = false; SaveData.Current.busVolume = vol0; cam.mode = mode0; host.Select(v0); bus.ResetTo(p0, q0); UnityEngine.Object.Destroy(pad); }
        File.WriteAllLines(Path.Combine(folder, "levels.txt"), report); return $"{report.Count} recordings, 0 FAIL";
    }

    static void Write(string path)
    {
        int rate = AudioSettings.outputSampleRate; using var w = new BinaryWriter(File.Create(path)); int bytes = buf.Count * 2;
        w.Write("RIFF".ToCharArray()); w.Write(36 + bytes); w.Write("WAVEfmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)ch); w.Write(rate); w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
        w.Write("data".ToCharArray()); w.Write(bytes); foreach (var v in buf) w.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32767f));
    }
}
