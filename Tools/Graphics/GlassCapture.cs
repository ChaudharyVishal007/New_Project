// Vehicle glass captures (PLAY MODE): every playable bus and a row of traffic vehicles from fixed poses, by day, dusk and night (cabin lights on), in rain, and from the driver's seat.
//   unity command script run --file Tools/Graphics/GlassCapture.cs --entry GlassCapture.Run --args '["<out dir>", 12400, "day,dusk,night,rain"]' --timeout 600
// Restores the vehicle, hour, weather and camera mode it found. Editor pictures only.
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using BharatBus;
using BharatBus.Mods;
using UnityEditor;
using UnityEngine;

public static class GlassCapture
{
    static async Task Frames(int n) { for (int i = 0; i < n; i++) { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); } }

    public static async Task<string> Run(string outDir, float routeS, string scenes)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        Application.runInBackground = true; Directory.CreateDirectory(outDir);
        var host = VehicleHost.I; var bus = host.GetComponent<BusController>(); var rb = bus.GetComponent<Rigidbody>();
        var dnw = DayNightWeather.I; var bc = Object.FindFirstObjectByType<BusCamera>();
        float hour0 = dnw.hour; var w0 = dnw.weather; var m0 = bc.mode; string v0 = host.ActiveId; int n = 0;
        var go = new GameObject("GlassCam"); var cam = go.AddComponent<Camera>(); cam.CopyFrom(Camera.main); cam.enabled = false; cam.fieldOfView = 45f;
        RoutePath.Main.Sample(routeS, -1.5f, out var p, out var f); f.y = 0; f.Normalize(); var side = Vector3.Cross(Vector3.up, f);
        foreach (var sc in scenes.Split(','))
        {
            dnw.SetWeather(sc == "rain" ? DayNightWeather.Weather.Rain : DayNightWeather.Weather.Clear, true); dnw.SetHour(sc == "night" ? 21f : sc == "dusk" ? 18.2f : 10.5f); await Frames(20);
            foreach (var id in new[] { ModSchema.BuiltInId }.Concat(ModRegistry.BuiltInProfiles))
            {
                host.Select(id); bus.ResetTo(p + Vector3.up * 0.3f, Quaternion.LookRotation(f)); await Frames(20); float t0 = Time.time; while (Time.time - t0 < 2.5f) await Task.Yield();      // settled on its springs
                void Shot(string nm, Vector3 from, Vector3 at) { go.transform.position = bus.transform.TransformPoint(from); go.transform.LookAt(bus.transform.TransformPoint(at)); Cap(cam, Path.Combine(outDir, $"{sc}_{id}_{nm}.png")); n++; }
                Shot("front", new Vector3(-5.5f, 2.2f, 10.5f), new Vector3(0, 1.7f, 2.5f)); Shot("side", new Vector3(-9.5f, 2.0f, 1.5f), new Vector3(0, 1.9f, 0f));
                if (sc != "day" && sc != "rain") continue;
                for (int i = 0; i < 4 && bc.mode != BusCamera.Mode.Cabin; i++) bc.Next();
                await Frames(10); Cap(Camera.main, Path.Combine(outDir, $"{sc}_{id}_cabin.png")); n++;
                for (int i = 0; i < 4 && bc.mode != BusCamera.Mode.Chase; i++) bc.Next();
                await Frames(5);
            }
            // traffic: one of each prefab in rows on the road ahead, seen close
            bus.ResetTo(p - f * 60f + Vector3.up * 0.3f, Quaternion.LookRotation(f));
            var guids = AssetDatabase.FindAssets("Traffic_ t:Prefab", new[] { "Assets/BharatBus" }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(x => x).ToArray();
            for (int g = 0; g < guids.Length; g += 4)
            {
                var row = guids.Skip(g).Take(4).Select((path, k) =>
                {
                    var o = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path), p + f * (k * 6.5f) + side * (k % 2 == 0 ? -1.6f : 1.8f) + Vector3.up * 0.05f, Quaternion.LookRotation(k % 2 == 0 ? f : -f));
                    foreach (var mb in o.GetComponentsInChildren<MonoBehaviour>()) mb.enabled = false; var lg = o.GetComponent<LODGroup>(); if (lg) lg.ForceLOD(0); return o;
                }).ToList();
                await Frames(3);
                go.transform.position = p - f * 7f - side * 6f + Vector3.up * 2.2f; go.transform.LookAt(p + f * 8f + Vector3.up * 1.0f); Cap(cam, Path.Combine(outDir, $"{sc}_traffic_{g / 4}.png")); n++;
                foreach (var o in row) Object.Destroy(o); await Frames(2);
            }
        }
        Object.Destroy(go); host.Select(v0); dnw.SetHour(hour0); dnw.SetWeather(w0, true); for (int i = 0; i < 4 && bc.mode != m0; i++) bc.Next();
        return $"{n} glass captures PASS";
    }

    static void Cap(Camera c, string path)
    {
        var rt = new RenderTexture(1280, 720, 24); var prev = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = prev;
        RenderTexture.active = rt; var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); tex.Apply();
        RenderTexture.active = null; File.WriteAllBytes(path, tex.EncodeToPNG()); Object.Destroy(tex); rt.Release(); Object.Destroy(rt);
    }
}
