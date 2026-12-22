// Editor cost of a traffic vehicle and of the shared paint look, measured in Play Mode from one fixed camera (EDITOR numbers,
// not a phone). Eight cars stand ahead of the bus; the cases alternate over three rounds and the median is reported.
//   none | old car, old look | old car, new look | new car, new look
//   unity command script run --file Tools/Graphics/VehiclePerfAB.cs --entry VehiclePerfAB.Run --args '["Hatchback2","HatchSmallA"]'
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Unity.Profiling;
using UnityEditor;
using UnityEngine;

public static class VehiclePerfAB
{
    const string Dir = "Assets/BharatBus/Art/Traffic/Living"; const int Cars = 8, Settle = 20, Frames = 60, Rounds = 3;
    public static async Task<string> Run(string oldCar, string newCar)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode";
        var bus = GameObject.FindGameObjectWithTag("Player"); var made = new List<Object>(); var mainCam = Camera.main;
        var oldLook = new Dictionary<Material, Material>();
        Material Old(Material m)
        {
            if (!m || !(m.name.StartsWith("M_TrafficPaint_") || m.name == "M_TrafficDetail")) return m;
            if (oldLook.TryGetValue(m, out var o)) return o;
            o = new Material(m); made.Add(o); o.SetFloat("_Metallic", 0f); o.SetFloat("_Smoothness", m.name == "M_TrafficDetail" ? 0.35f : 0.62f);
            o.SetTexture("_MetallicGlossMap", null); o.DisableKeyword("_METALLICSPECGLOSSMAP"); return oldLook[m] = o;
        }
        GameObject Group(string car, bool old)
        {
            var g = new GameObject("AB_" + car); made.Add(g); var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/Traffic_{car}.prefab");
            var f = Vector3.ProjectOnPlane(bus.transform.forward, Vector3.up).normalized; var r = Vector3.Cross(Vector3.up, f);
            for (int i = 0; i < Cars; i++)
            {
                var p = bus.transform.position + f * (14f + 6f * (i / 2)) + r * (i % 2 == 0 ? -1.6f : 1.6f);
                if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out var h, 30f, ~LayerMask.GetMask("Vehicles"), QueryTriggerInteraction.Ignore)) p = h.point;
                var c = Object.Instantiate(pf, p, Quaternion.LookRotation(-f), g.transform);
                foreach (var b in c.GetComponentsInChildren<MonoBehaviour>()) b.enabled = false;
                foreach (var q in c.GetComponentsInChildren<Renderer>()) q.sharedMaterials = q.sharedMaterials.Select(m => old ? Old(m) : m).ToArray();
            }
            g.SetActive(false); return g;
        }
        string log = "";
        try
        {
            var cases = new (string n, GameObject g)[] { ("no cars", null), ("old car, old look", Group(oldCar, true)), ("old car, new look", Group(oldCar, false)), ("new car, new look", Group(newCar, false)) };
            var cg = new GameObject("ABCam"); made.Add(cg); var cam = cg.AddComponent<Camera>(); cam.CopyFrom(mainCam); mainCam.enabled = false;
            var fw = Vector3.ProjectOnPlane(bus.transform.forward, Vector3.up).normalized; cg.transform.position = bus.transform.position + fw * 7f + Vector3.up * 2.5f; cg.transform.rotation = Quaternion.LookRotation(fw + Vector3.down * 0.12f);
            var res = cases.ToDictionary(c => c.n, c => new List<double[]>());
            using var bt = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Batches Count"); using var tr = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            using var sp = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count"); using var mt = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread");
            for (int k = 0; k < Rounds; k++) foreach (var c in cases)
            {
                foreach (var o in cases) if (o.g) o.g.SetActive(o.g == c.g);
                await Skip(Settle); for (int i = 0; i < Frames; i++) { await Skip(1); res[c.n].Add(new[] { bt.LastValue, tr.LastValue, sp.LastValue, mt.LastValue / 1e6 }); }
            }
            foreach (var c in cases) { double M(int i) { var v = res[c.n].Select(x => x[i]).OrderBy(x => x).ToArray(); return v[v.Length / 2]; } log += $"{c.n,-20} batches {M(0):0}  tris {M(1):0}  setpass {M(2):0}  main thread {M(3):0.00} ms\n"; }
        }
        finally { if (mainCam) mainCam.enabled = true; foreach (var o in made) if (o) Object.Destroy(o); }
        return $"EDITOR, {Cars} cars, quality {QualitySettings.names[QualitySettings.GetQualityLevel()]}, median of {Rounds}x{Frames} frames\n" + log;
    }
    static async Task Skip(int n) { int t = Time.frameCount + n; while (Time.frameCount < t) await Task.Yield(); }
}
