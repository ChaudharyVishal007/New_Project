#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using BharatBus.Mods;

namespace BharatBus.EditorTools
{
    /// <summary>Garage workshop assets: materials and one prefab per part from Art/Workshop/workshop_parts.fbx (Tools/Blender/build_workshop_parts.py),
    /// and, in Play Mode, the measured outer skin of the four built-in buses (<see cref="BakeSurfaces"/>).</summary>
    public static class WorkshopBuilder
    {
        const string Art = "Assets/BharatBus/Art/Workshop", Res = "Assets/BharatBus/Resources/Workshop";

        [MenuItem("BharatBus/Workshop/Build parts")]
        public static string Build()
        {
            Directory.CreateDirectory(Res + "/Materials"); AssetDatabase.Refresh();
            string fbx = Art + "/workshop_parts.fbx"; var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
            imp.isReadable = true; imp.materialImportMode = ModelImporterMaterialImportMode.None; imp.importAnimation = false; imp.animationType = ModelImporterAnimationType.None; imp.meshCompression = ModelImporterMeshCompression.Off; imp.bakeAxisConversion = false; imp.SaveAndReimport();
            var lit = Shader.Find("Universal Render Pipeline/Lit"); var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            Material M(string n, Shader s, Color c, float metal = 0, float smooth = 0.6f, bool emit = false)
            {
                string p = $"{Res}/Materials/{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) { m = new Material(s); AssetDatabase.CreateAsset(m, p); }
                m.shader = s; m.SetColor("_BaseColor", c); if (m.HasProperty("_Metallic")) { m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth); }
                if (emit) { m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive; m.SetColor("_EmissionColor", Color.black); } EditorUtility.SetDirty(m); return m;
            }
            void See(Material m, bool add) { m.SetFloat("_Surface", 1); m.SetFloat("_Blend", add ? 2 : 0); m.SetFloat("_ZWrite", 0); m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", add ? 1 : 10); m.SetFloat("_SrcBlendAlpha", 1); m.SetFloat("_DstBlendAlpha", add ? 1 : 10); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = add ? 3010 : 3100; if (m.HasProperty("_BlendModePreserveSpecular")) m.SetFloat("_BlendModePreserveSpecular", 0); m.DisableKeyword("_ALPHAPREMULTIPLY_ON"); m.SetFloat("_SpecularHighlights", 0); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF"); m.SetFloat("_EnvironmentReflections", 0); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); }
            M("W_Chrome", lit, new Color(.80f, .81f, .83f), 1, .92f); M("W_Alloy", lit, new Color(.60f, .62f, .64f), 1, .72f); M("W_Black", lit, new Color(.015f, .015f, .017f), 0, .80f); M("W_Matte", lit, new Color(.03f, .03f, .032f), 0, .25f);
            M("W_TyreWhite", lit, new Color(.80f, .80f, .76f), 0, .35f); M("W_TyreYellow", lit, new Color(.88f, .60f, .05f), 0, .35f);
            M("W_Amber", lit, new Color(1f, .36f, .03f), 0, .9f, true); M("W_White", lit, new Color(.92f, .94f, .96f), 0, .92f, true); M("W_Yellow", lit, new Color(1f, .74f, .10f), 0, .9f, true); M("W_Red", lit, new Color(.72f, .03f, .03f), 0, .5f);
            M("W_Marigold", lit, new Color(1f, .38f, .02f), 0, .15f); M("W_MarigoldYellow", lit, new Color(1f, .68f, .05f), 0, .15f); M("W_Leaf", lit, new Color(.06f, .28f, .05f), 0, .4f); M("W_Lemon", lit, new Color(.92f, .82f, .10f), 0, .6f); M("W_Brass", lit, new Color(.92f, .64f, .22f), 1, .78f); M("W_Thread", lit, new Color(.03f, .03f, .03f), 0, .1f);
            foreach (var (f, max) in new[] { ("stickers.png", 2048), ("glow.png", 256) })
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(Art + "/" + f); ti.alphaIsTransparency = true; ti.mipmapEnabled = true; ti.maxTextureSize = max; ti.anisoLevel = 4; ti.wrapMode = TextureWrapMode.Clamp;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = max, format = TextureImporterFormat.ASTC_6x6 }); ti.SaveAndReimport();
            }
            var st = M("Sticker", lit, Color.white, 0, .55f); st.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/stickers.png")); See(st, false);
            M("Led", unlit, Color.white); var gl = M("LedGlow", unlit, Color.white); gl.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Art + "/glow.png")); See(gl, true);
            var names = File.ReadAllLines(Art + "/part_materials.txt").Select(l => l.Split(' ')).ToDictionary(a => a[0], a => a.Skip(1).ToArray()); int made = 0; var sb = new System.Text.StringBuilder();
            foreach (var mf in AssetDatabase.LoadAssetAtPath<GameObject>(fbx).GetComponentsInChildren<MeshFilter>(true))
            {
                var mats = names[mf.name].Select(n => AssetDatabase.LoadAssetAtPath<Material>($"{Res}/Materials/{n}.mat")).ToArray(); if (mats.Length != mf.sharedMesh.subMeshCount || mats.Any(x => !x)) throw new System.Exception(mf.name + ": materials do not match the mesh");
                var g = new GameObject(mf.name, typeof(MeshFilter), typeof(MeshRenderer)); g.GetComponent<MeshFilter>().sharedMesh = mf.sharedMesh; g.GetComponent<MeshRenderer>().sharedMaterials = mats; PrefabUtility.SaveAsPrefabAsset(g, $"{Res}/{mf.name}.prefab"); Object.DestroyImmediate(g); made++;
                sb.Append($"{mf.name} rot{mf.transform.localEulerAngles} sc{mf.transform.localScale.x:0.##} min{mf.sharedMesh.bounds.min:0.00} max{mf.sharedMesh.bounds.max:0.00}\n");
            }
            foreach (var p in Directory.GetFiles(Res + "/Horns", "*.wav"))
            {
                var ai = (AudioImporter)AssetImporter.GetAtPath(p); ai.forceToMono = true; var st2 = ai.defaultSampleSettings; st2.loadType = AudioClipLoadType.CompressedInMemory; st2.compressionFormat = AudioCompressionFormat.ADPCM; st2.preloadAudioData = true; ai.defaultSampleSettings = st2; ai.SaveAndReimport();
            }
            foreach (var p in Directory.GetFiles(Res + "/Thumbs", "*.png"))
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath(p); ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.alphaIsTransparency = true; ti.mipmapEnabled = false; ti.maxTextureSize = 256;
                ti.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 256, format = TextureImporterFormat.ASTC_6x6 }); ti.SaveAndReimport();
            }
            AssetDatabase.SaveAssets(); return made + " parts\n" + sb;
        }

        /// <summary>Play Mode: measures one built-in bus (it must be the active one, with nothing fitted) and stores it in surfaces.json.</summary>
        public static string BakeSurface()
        {
            var host = VehicleHost.I; var bus = host.transform; string id = host.ActiveId; var hit = typeof(HandleUtility).GetMethod("IntersectRayMesh", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            var lods = bus.GetComponentsInChildren<LODGroup>(); var near = lods.SelectMany(g => g.GetLODs()[0].renderers).ToHashSet(); var far = lods.SelectMany(g => g.GetLODs().Skip(1).SelectMany(l => l.renderers)).Where(r => !near.Contains(r)).ToHashSet();
            var fs = bus.GetComponentsInChildren<MeshFilter>().Where(f => f.sharedMesh && !f.name.StartsWith("Workshop_") && f.TryGetComponent<Renderer>(out var r) && r.enabled && !far.Contains(r)).Select(f => (f.sharedMesh, f.transform.localToWorldMatrix, f.GetComponent<Renderer>().bounds)).ToArray();
            float Cast(Vector3 o, Vector3 d)
            {
                var ray = new Ray(bus.TransformPoint(o), bus.TransformDirection(d)); float best = float.NaN;
                foreach (var (m, l2w, b) in fs) { if (!b.IntersectRay(ray)) continue; var a = new object[] { ray, m, l2w, null }; if ((bool)hit.Invoke(null, a)) { float x = ((RaycastHit)a[3]).distance; if (!(x >= best)) best = x; } }
                return best;
            }
            const int NX = WorkshopSurface.NX, NY = WorkshopSurface.NY, NZ = WorkshopSurface.NZ; float X(int i) => WorkshopSurface.X0 + i * WorkshopSurface.Step; float Y(int j) => WorkshopSurface.Y0 + j * WorkshopSurface.Step; float Z(int k) => WorkshopSurface.Z0 + k * WorkshopSurface.StepZ;
            int[] Grid(int nu, int nv, System.Func<int, int, float> f, bool outerIsMax)
            {
                var g = new float[nu * nv]; for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) g[j * nu + i] = f(i, j);
                for (int pass = 0; pass < 40 && g.Any(float.IsNaN); pass++) { var n = (float[])g.Clone(); for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) if (float.IsNaN(g[j * nu + i])) { var q = Around(g, nu, nv, i, j).ToArray(); if (q.Length > 0) n[j * nu + i] = q.Average(); } g = n; }
                var o = new int[g.Length]; for (int j = 0; j < nv; j++) for (int i = 0; i < nu; i++) { var q = Around(g, nu, nv, i, j).OrderBy(v => v).ToArray(); o[j * nu + i] = Mathf.RoundToInt((q.Length == 0 ? 0 : q[q.Length / 2]) * 1000); } return o;      // the median drops wipers, rails and arms
            }
            var s = new WorkshopSurface { id = id,
                front = Grid(NX, NY, (i, j) => 9 - Cast(new Vector3(X(i), Y(j), 9), Vector3.back), true), rear = Grid(NX, NY, (i, j) => -9 + Cast(new Vector3(X(i), Y(j), -9), Vector3.forward), false),
                right = Grid(NZ, NY, (k, j) => 4 - Cast(new Vector3(4, Y(j), Z(k)), Vector3.left), true), left = Grid(NZ, NY, (k, j) => -4 + Cast(new Vector3(-4, Y(j), Z(k)), Vector3.right), false),
                roof = Grid(NX, NZ, (i, k) => 7 - Cast(new Vector3(X(i), 7, Z(k)), Vector3.down), true) };
            var eye = bus.InverseTransformPoint(host.cabinAnchor.position); float z = s.FrontZ(-0.1f, eye.y - 0.35f) - 0.30f; float down = Cast(new Vector3(-0.1f, eye.y - 0.05f, z), Vector3.down); s.dash = new Vector3(-0.1f, eye.y - 0.05f - (float.IsNaN(down) ? 0.6f : down), z);
            string p = Res + "/surfaces.json"; var file = File.Exists(p) ? JsonUtility.FromJson<WorkshopSurface.File>(File.ReadAllText(p)) : new WorkshopSurface.File(); file.buses.RemoveAll(b => b.id == id); file.buses.Add(s); file.buses = file.buses.OrderBy(b => b.id).ToList();
            File.WriteAllText(p, JsonUtility.ToJson(file)); return $"{id}: dash {s.dash:0.00} eye {eye:0.00} front(0,1) {s.FrontZ(0, 1):0.00} right(0,1) {s.SideX(true, 0, 1):0.00} roof(0,0) {s.RoofY(0, 0):0.00}";
        }
        static System.Collections.Generic.IEnumerable<float> Around(float[] g, int nu, int nv, int i, int j)
        { for (int b = -1; b <= 1; b++) for (int a = -1; a <= 1; a++) if (i + a >= 0 && i + a < nu && j + b >= 0 && j + b < nv && !float.IsNaN(g[(j + b) * nu + i + a])) yield return g[(j + b) * nu + i + a]; }
    }
}
#endif
