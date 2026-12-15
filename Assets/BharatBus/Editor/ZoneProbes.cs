// P1-09: zone reflection probes along the driven route (EDIT MODE). Outside the two station probes, bus paint, glass and
// wet roads reflected only the sky. One baked probe every 2 km of route (64 px HDR, ~0.25 MB each), placed 8 m above
// the road, box 700 x 200 x 700 m with 60 m blending, stored as Custom cubemaps (the project bakes no lighting data).
// All probes (route + stations) are registered with DayNightWeather, which scales their intensity with the time of day.
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.EditorTools
{
    public static class ZoneProbes
    {
        const string Gen = "Assets/BharatBus/Generated/World/";
        public const float Spacing = 2000f;
        public const int Resolution = 64;

        public static string Build()
        {
            var log = new StringBuilder();
            var route = Object.FindFirstObjectByType<RoutePath>();
            typeof(RoutePath).GetMethod("Build", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)?.Invoke(route, null);
            var root = GameObject.Find("ReflectionProbes") ?? new GameObject("ReflectionProbes");
            foreach (var old in root.GetComponentsInChildren<ReflectionProbe>(true).Where(p => p.name.StartsWith("RP_Zone_")).ToList()) Object.DestroyImmediate(old.gameObject);
            int n = 0;
            for (float s = 1000f; s < route.Length; s += Spacing)
            {
                route.Sample(s, 0f, out var p, out _);
                string name = $"RP_Zone_{s / 1000f:00.0}km";
                var go = new GameObject(name); go.transform.SetParent(root.transform, true);
                go.transform.position = p + Vector3.up * 8f;
                var rp = go.AddComponent<ReflectionProbe>();
                rp.mode = ReflectionProbeMode.Baked; rp.resolution = Resolution; rp.hdr = true;
                rp.size = new Vector3(700f, 200f, 700f); rp.blendDistance = 60f; rp.boxProjection = false;
                rp.importance = 0; rp.farClipPlane = 2000f; rp.shadowDistance = 0f;
                string path = Gen + name + ".exr";
                if (Lightmapping.BakeReflectionProbe(rp, path)) n++;
                rp.mode = ReflectionProbeMode.Custom;
                rp.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(path);
            }
            // Probes are for the bus paint/glass and the (wet) roads. On every other renderer a probe zone boundary splits
            // static batches: measured +14..+25 % batches at the worst route point (budget rule: +5 %). Those renderers
            // keep the sky reflection they had before P1-09.
            int off = 0, kept = 0;
            var bus = Object.FindFirstObjectByType<BusController>();
            var roads = GameObject.Find("Kangra_OSM")?.transform.Find("Roads");
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                bool keep = (bus && r.transform.IsChildOf(bus.transform)) || (roads && r.transform.IsChildOf(roads));
                var want = keep ? ReflectionProbeUsage.BlendProbes : ReflectionProbeUsage.Off;
                if (r.reflectionProbeUsage != want) { r.reflectionProbeUsage = want; EditorUtility.SetDirty(r); }
                if (keep) kept++; else off++;
            }
            log.AppendLine($"probe use: {kept} renderers (bus, roads) blend probes; {off} others use the sky reflection");
            var all = root.GetComponentsInChildren<ReflectionProbe>(true);
            var dnw = Object.FindFirstObjectByType<DayNightWeather>();
            if (dnw) { dnw.reflectionProbes = all; EditorUtility.SetDirty(dnw); }
            log.AppendLine($"zone probes: {n} baked along {route.Length / 1000f:0.0} km ({Resolution} px HDR, every {Spacing / 1000f:0} km); {all.Length} probes registered with DayNightWeather");
            return log.ToString();
        }
    }
}
