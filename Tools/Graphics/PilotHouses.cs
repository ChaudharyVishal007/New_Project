// Pilot houses in Unity. Import (EDIT) sets up textures, material, LODs and colliders for Assets/BharatBus/Art/Buildings/Pilot/House_*.fbx.
// Shots (PLAY) stands them at buildable plots beside the main route, photographs them from the road, and removes them: nothing is saved.
// The plots are TEST POSITIONS chosen by free ground and slope, not real house locations.
//   unity command script run --file Tools/Graphics/PilotHouses.cs --entry PilotHouses.Import
//   unity command script run --file Tools/Graphics/PilotHouses.cs --entry PilotHouses.Shots --args '["production/qa/evidence/x"]' --timeout 170
using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Text; using System.Threading.Tasks;
using BharatBus; using UnityEditor; using UnityEngine;
public static class PilotHouses
{
    const string Dir = "Assets/BharatBus/Art/Buildings/Pilot"; static readonly string[] Names = { "a_mud_house", "b_gaddi_house", "c_concrete_house" };
    public static string Import()
    {
        var sb = new StringBuilder(); AssetDatabase.Refresh();
        foreach (var n in Names)
        {
            string b = $"{Dir}/House_{n}"; if (!File.Exists(b + ".fbx")) { sb.AppendLine("missing " + b); continue; }
            foreach (var s in new[] { "_col", "_nor" })
            {
                AssetDatabase.ImportAsset(b + s + ".png"); var ti = (TextureImporter)AssetImporter.GetAtPath(b + s + ".png"); ti.textureType = s == "_nor" ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.mipmapEnabled = true; ti.anisoLevel = 4; ti.wrapMode = TextureWrapMode.Clamp; ti.maxTextureSize = 2048;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = s == "_nor" ? 1024 : 2048, format = TextureImporterFormat.ASTC_6x6 }); ti.SaveAndReimport();
            }
            string mp = $"{Dir}/M_House_{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(mp); if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, mp); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(b + "_col.png")); m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(b + "_nor.png")); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_Smoothness", 0.12f); m.SetFloat("_Metallic", 0); m.enableInstancing = true; EditorUtility.SetDirty(m);
            var mi = (ModelImporter)AssetImporter.GetAtPath(b + ".fbx"); mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.importAnimation = false; mi.importTangents = ModelImporterTangents.CalculateMikk; mi.isReadable = false; mi.SaveAndReimport();
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(b + ".fbx")); var rs = go.GetComponentsInChildren<MeshRenderer>().OrderBy(r => r.name).ToArray();
            foreach (var r in rs) r.sharedMaterials = Enumerable.Repeat(m, r.sharedMaterials.Length).ToArray();
            var lg = go.GetComponent<LODGroup>(); if (!lg) lg = go.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(0.28f, new Renderer[] { rs[0] }), new LOD(0.10f, new Renderer[] { rs[1] }), new LOD(0.012f, new Renderer[] { rs[2] }) }); lg.RecalculateBounds();
            var mc = go.AddComponent<MeshCollider>(); mc.sharedMesh = rs[2].GetComponent<MeshFilter>().sharedMesh;
            PrefabUtility.SaveAsPrefabAsset(go, b + ".prefab"); var bd = rs[0].bounds;
            sb.AppendLine($"{n}: size {bd.size}, centre {bd.center}, tris {string.Join("/", rs.Select(r => r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3))}, submeshes {rs[0].GetComponent<MeshFilter>().sharedMesh.subMeshCount}"); Object.DestroyImmediate(go);
        }
        AssetDatabase.SaveAssets(); return sb.ToString();
    }
    struct Plot { public Vector3 pos, look, road, fwd; public float s, range; public int neighbours; }
    static bool Find(Bounds b, List<Vector3> used, float from, float to, out Plot best)
    {
        best = default; float score = -1e9f; var route = RoutePath.Main; int mask = ~LayerMask.GetMask("Vehicles", "Ignore Raycast");
        for (float s = from; s < to; s += 15f) for (int sg = -1; sg <= 1; sg += 2)
        {
            var info = route.RoadAt(s); float w = info != null && info.widthM > 1f ? info.widthM : 6.4f; route.Sample(s, 0, out var c, out var f); f.y = 0; f.Normalize(); var o = new Vector3(f.z, 0, -f.x) * sg;
            var p = c + o * (w * 0.5f + 3.5f + b.max.z); if (used.Any(u => (u - p).sqrMagnitude < 900)) continue;
            var rot = Quaternion.LookRotation(-o); float lo = 1e9f, hi = -1e9f; bool ok = true;
            for (int i = 0; i <= 4 && ok; i++) for (int j = 0; j <= 4; j++)
            {
                var q = p + rot * new Vector3(Mathf.Lerp(b.min.x, b.max.x, i / 4f), 0, Mathf.Lerp(b.min.z, b.max.z, j / 4f));
                if (!Physics.Raycast(q + Vector3.up * 60, Vector3.down, out var h, 140, mask, QueryTriggerInteraction.Ignore) || !(h.collider is TerrainCollider)) { ok = false; break; }
                lo = Mathf.Min(lo, h.point.y); hi = Mathf.Max(hi, h.point.y);
            }
            if (!ok || hi - lo > 1.15f || Mathf.Abs(hi - c.y) > 2.2f) continue;
            p.y = hi + 0.03f; var near = Physics.OverlapSphere(p, 45f, mask).Count(x => x.name.StartsWith("Bld") || x.name.Contains("Building")); float sc = Mathf.Min(near, 4) * 3 - (hi - lo) * 4 - Mathf.Abs(hi - c.y);
            if (sc > score) { score = sc; best = new Plot { pos = p, look = -o, road = c, fwd = f, s = s, range = hi - lo, neighbours = near }; }
        }
        return score > -1e8f;
    }
    public static async Task<string> Shots(string outDir)
    {
        if (!Application.isPlaying) return "NOT RUN: needs Play Mode"; Directory.CreateDirectory(outDir); Application.runInBackground = true; var sb = new StringBuilder(); var made = new List<GameObject>(); var used = new List<Vector3>();
        var bus = Object.FindFirstObjectByType<BusController>(); var W = DayNightWeather.I; var main = Camera.main; var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
        var cg = new GameObject("HouseCam"); made.Add(cg); var cam = cg.AddComponent<Camera>(); cam.CopyFrom(main); cam.enabled = false; cam.targetTexture = rt;
        var src = main.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); var dst = cg.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(); if (src) { dst.renderPostProcessing = src.renderPostProcessing; dst.antialiasing = src.antialiasing; }
        try
        {
            foreach (var n in Names)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/House_{n}.prefab"); if (!pf) { sb.AppendLine("missing " + n); continue; } var b = pf.GetComponentsInChildren<MeshFilter>()[0].sharedMesh.bounds;
                if (!Find(b, used, 600, 17500, out var P)) { sb.AppendLine(n + ": no plot"); continue; }
                used.Add(P.pos); var go = Object.Instantiate(pf, P.pos, Quaternion.LookRotation(P.look)); made.Add(go); route(P.s - 30f, bus); sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "{0}: test plot at route {1:0} m, ground varies {2:0.00} m under it, {3} building chunks within 45 m, bounds {4}", n, P.s, P.range, P.neighbours, b));
                W.SetWeather(DayNightWeather.Weather.Clear); W.SetHour(10f); for (int i = 0; i < 25; i++) await Frame();
                var c = P.pos + P.look * (-b.size.z * 0.25f) + Vector3.up * 2.8f; var toRoad = P.road - P.pos; toRoad.y = 0; float d = toRoad.magnitude;
                Shot(cam, P.road + P.fwd * 13f + Vector3.up * 2.5f, c, 50, $"{outDir}/{n}_driver.png", rt, tex); Shot(cam, P.pos + P.look * (d + 6) - P.fwd * 9f + Vector3.up * 3f, c, 42, $"{outDir}/{n}_day.png", rt, tex);
                Shot(cam, P.road - P.fwd * 60f + Vector3.up * 2.5f, c, 40, $"{outDir}/{n}_far.png", rt, tex); Shot(cam, P.pos - P.look * (b.size.z + 12) + P.fwd * 10f + Vector3.up * 6f, c, 45, $"{outDir}/{n}_rear.png", rt, tex);
                W.SetHour(20.5f); for (int i = 0; i < 8; i++) await Frame(); Shot(cam, P.road + P.fwd * 13f + Vector3.up * 2.5f, c, 50, $"{outDir}/{n}_night.png", rt, tex);
                W.SetHour(15f); W.SetWeather(DayNightWeather.Weather.Rain, true); for (int i = 0; i < 25; i++) await Frame(); Shot(cam, P.road + P.fwd * 13f + Vector3.up * 2.5f, c, 50, $"{outDir}/{n}_rain.png", rt, tex);
            }
        }
        finally { W.SetWeather(DayNightWeather.Weather.Clear); W.SetHour(9f); foreach (var g in made) Object.Destroy(g); cam.targetTexture = null; Object.Destroy(rt); Object.Destroy(tex); }
        return sb.ToString();
    }
    static void route(float s, BusController bus) { RoutePath.Main.Sample(s, -1.6f, out var p, out var f); f.y = 0; bus.ResetTo(p + Vector3.up * 0.4f, Quaternion.LookRotation(f.normalized)); }
    static void Shot(Camera c, Vector3 p, Vector3 at, float fov, string path, RenderTexture rt, Texture2D tex)
    {
        c.fieldOfView = fov; c.transform.position = p; c.transform.LookAt(at); c.Render(); RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply(); RenderTexture.active = null; File.WriteAllBytes(path, tex.EncodeToPNG());
    }
    static async Task Frame() { int f = Time.frameCount; while (Time.frameCount == f) await Task.Yield(); }
}
