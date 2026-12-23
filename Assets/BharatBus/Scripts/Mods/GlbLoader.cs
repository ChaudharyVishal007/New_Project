using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus.Mods
{
    /// <summary>
    /// Minimal glTF 2.0 binary (GLB) loader for vehicle mods. Data only: meshes (triangles), node hierarchy,
    /// PBR metallic-roughness materials, embedded PNG/JPEG textures. No extensions, no animation, no skinning,
    /// no external URIs, no networking APIs (keeps the APK free of the INTERNET permission).
    /// Always call <see cref="GlbInspector.Inspect"/> first; this class re-checks every index it follows.
    /// Coordinates: glTF is right-handed (+Y up, +Z forward, +X left); Unity is left-handed (+X right), so X is
    /// negated, rotations become (x, -y, -z, w), triangle winding is flipped and V is flipped (1 - v).
    /// </summary>
    public sealed class GlbLoader
    {
        public sealed class Templates { public Material opaque, transparent;
            /// <summary>Automotive glass (BharatBus/VehicleGlass) for see-through panes; null = <see cref="transparent"/>.</summary>
            public Material glass; }

        /// <summary>A see-through, untextured, non-glowing material named as a window, screen or windscreen is a pane of glass.</summary>
        static bool IsPane(string name, Dictionary<string, object> m, Dictionary<string, object> pbr) =>
            (name.IndexOf("glass", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("screen", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("window", StringComparison.OrdinalIgnoreCase) >= 0)
            && (pbr == null || !pbr.ContainsKey("baseColorTexture")) && !m.ContainsKey("normalTexture") && !m.ContainsKey("emissiveTexture");
        public sealed class Result
        {
            public GameObject root;
            public readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();   // meshes, materials, textures to destroy on unload
            public readonly Dictionary<string, Transform> nodes = new Dictionary<string, Transform>();
            public readonly List<string> warnings = new List<string>();
        }

        readonly byte[] glb; readonly long binStart, binLen;
        readonly Dictionary<string, object> j;
        readonly List<object> accessors, views, meshes, materials, textures, images, nodes;
        readonly Templates tpl;
        readonly Result res = new Result();
        readonly Dictionary<(int, bool), Texture2D> texCache = new Dictionary<(int, bool), Texture2D>();
        readonly Dictionary<int, Material> matCache = new Dictionary<int, Material>();
        Material defaultMat;

        GlbLoader(byte[] data, Templates t)
        {
            glb = data; tpl = t;
            uint jsonLen = BitConverter.ToUInt32(glb, 12);
            j = (Dictionary<string, object>)MiniJson.Parse(Encoding.UTF8.GetString(glb, 20, (int)jsonLen));
            long p = 20 + jsonLen; binStart = -1;
            if (p + 8 <= glb.Length && BitConverter.ToUInt32(glb, (int)p + 4) == 0x004E4942) { binLen = BitConverter.ToUInt32(glb, (int)p); binStart = p + 8; }
            accessors = L(j, "accessors"); views = L(j, "bufferViews"); meshes = L(j, "meshes"); materials = L(j, "materials");
            textures = L(j, "textures"); images = L(j, "images"); nodes = L(j, "nodes");
            foreach (var x in L(j, "extensionsRequired")) throw new ModImportException($"model.glb requires the glTF extension '{x}', which is not supported.");
        }

        /// <summary>Build the model under a new inactive GameObject. Throws ModImportException; on failure everything created is destroyed.</summary>
        public static Result Load(byte[] glb, Templates t, string name)
        {
            var l = new GlbLoader(glb, t);
            try { return l.Build(name); }
            catch
            {
                if (l.res.root) UnityEngine.Object.Destroy(l.res.root);
                foreach (var o in l.res.owned) if (o) UnityEngine.Object.Destroy(o);
                throw;
            }
        }

        Result Build(string name)
        {
            res.root = new GameObject(name); res.root.SetActive(false);
            var scenes = L(j, "scenes");
            List<object> roots;
            if (scenes.Count > 0)
            {
                int s = I(j, "scene", 0); if (s < 0 || s >= scenes.Count) s = 0;
                roots = L(scenes[s] as Dictionary<string, object>, "nodes");
            }
            else { roots = new List<object>(); var child = new HashSet<int>(); foreach (var n in nodes) foreach (var c in L(n as Dictionary<string, object>, "children")) child.Add((int)(double)c); for (int i = 0; i < nodes.Count; i++) if (!child.Contains(i)) roots.Add((double)i); }
            var visited = new HashSet<int>();
            foreach (var r in roots) MakeNode(Idx(r, nodes.Count, "scene node"), res.root.transform, visited, 0);
            return res;
        }

        void MakeNode(int i, Transform parent, HashSet<int> visited, int depth)
        {
            if (depth > 64) throw new ModImportException("model.glb node hierarchy is too deep.");
            if (!visited.Add(i)) throw new ModImportException("model.glb node hierarchy contains a cycle or shared node.");
            var n = (Dictionary<string, object>)nodes[i];
            string nm = n.TryGetValue("name", out var nv) && nv is string s ? s : "node" + i;
            var go = new GameObject(nm); var t = go.transform; t.SetParent(parent, false);
            if (n.TryGetValue("matrix", out var mv) && mv is List<object> ml && ml.Count == 16)
            {
                var m = new Matrix4x4(); for (int k = 0; k < 16; k++) m[k % 4, k / 4] = (float)(double)ml[k];   // glTF matrices are column-major
                Vector3 pos = m.GetColumn(3); Vector3 sc = new Vector3(m.GetColumn(0).magnitude, m.GetColumn(1).magnitude, m.GetColumn(2).magnitude);
                var rot = Quaternion.LookRotation(m.GetColumn(2), m.GetColumn(1));
                t.localPosition = new Vector3(-pos.x, pos.y, pos.z); t.localRotation = new Quaternion(rot.x, -rot.y, -rot.z, rot.w); t.localScale = sc;
            }
            else
            {
                var tr = Vec(n, "translation", 3, 0); var ro = Vec(n, "rotation", 4, 0); var sc = Vec(n, "scale", 3, 1);
                t.localPosition = new Vector3(-tr[0], tr[1], tr[2]);
                if (n.ContainsKey("rotation")) t.localRotation = new Quaternion(ro[0], -ro[1], -ro[2], ro[3]).normalized;
                t.localScale = new Vector3(sc[0], sc[1], sc[2]);
            }
            if (!res.nodes.ContainsKey(nm)) res.nodes[nm] = t;
            if (n.TryGetValue("mesh", out var meshIdx)) AddMesh(go, Idx(meshIdx, meshes.Count, "mesh"));
            foreach (var c in L(n, "children")) MakeNode(Idx(c, nodes.Count, "child node"), t, visited, depth + 1);
        }

        void AddMesh(GameObject go, int mi)
        {
            var md = (Dictionary<string, object>)meshes[mi];
            var prims = L(md, "primitives");
            var subMeshes = new List<(Mesh, Material)>();
            foreach (var po in prims)
            {
                var p = po as Dictionary<string, object>; if (p == null) continue;
                int mode = I(p, "mode", 4);
                if (mode != 4) { res.warnings.Add($"mesh {mi}: only triangle primitives are drawn (mode {mode} skipped)."); continue; }
                var at = p.TryGetValue("attributes", out var a) ? a as Dictionary<string, object> : null;
                if (at == null || !at.ContainsKey("POSITION")) continue;
                var pos = ReadFloats(Idx(at["POSITION"], accessors.Count, "accessor"), 3);
                int vc = pos.Length / 3;
                var verts = new Vector3[vc]; for (int v = 0; v < vc; v++) verts[v] = new Vector3(-pos[v * 3], pos[v * 3 + 1], pos[v * 3 + 2]);
                var mesh = new Mesh { name = go.name };
                res.owned.Add(mesh);
                if (vc > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.vertices = verts;
                if (at.TryGetValue("NORMAL", out var nAcc)) { var nf = ReadFloats(Idx(nAcc, accessors.Count, "accessor"), 3); Need(nf.Length == vc * 3, "NORMAL"); var nn = new Vector3[vc]; for (int v = 0; v < vc; v++) nn[v] = new Vector3(-nf[v * 3], nf[v * 3 + 1], nf[v * 3 + 2]); mesh.normals = nn; }
                if (at.TryGetValue("TEXCOORD_0", out var uAcc)) { var uf = ReadFloats(Idx(uAcc, accessors.Count, "accessor"), 2); Need(uf.Length == vc * 2, "TEXCOORD_0"); var uv = new Vector2[vc]; for (int v = 0; v < vc; v++) uv[v] = new Vector2(uf[v * 2], 1f - uf[v * 2 + 1]); mesh.uv = uv; }
                if (at.TryGetValue("TANGENT", out var tAcc)) { var tf = ReadFloats(Idx(tAcc, accessors.Count, "accessor"), 4); Need(tf.Length == vc * 4, "TANGENT"); var tg = new Vector4[vc]; for (int v = 0; v < vc; v++) tg[v] = new Vector4(-tf[v * 4], tf[v * 4 + 1], tf[v * 4 + 2], -tf[v * 4 + 3]); mesh.tangents = tg; }
                if (at.TryGetValue("COLOR_0", out var cAcc)) { int comps = Comps(Idx(cAcc, accessors.Count, "accessor")); var cf = ReadFloats(Idx(cAcc, accessors.Count, "accessor"), comps); Need(cf.Length == vc * comps, "COLOR_0"); var cols = new Color[vc]; for (int v = 0; v < vc; v++) cols[v] = new Color(cf[v * comps], cf[v * comps + 1], cf[v * comps + 2], comps == 4 ? cf[v * comps + 3] : 1f); mesh.colors = cols; }
                int[] idx;
                if (p.TryGetValue("indices", out var iAcc)) idx = ReadIndices(Idx(iAcc, accessors.Count, "accessor"));
                else { idx = new int[vc]; for (int v = 0; v < vc; v++) idx[v] = v; }
                Need(idx.Length % 3 == 0, "indices");
                for (int k = 0; k < idx.Length; k += 3)
                {
                    Need(idx[k] < vc && idx[k + 1] < vc && idx[k + 2] < vc && idx[k] >= 0 && idx[k + 1] >= 0 && idx[k + 2] >= 0, "indices");
                    int tmp = idx[k + 1]; idx[k + 1] = idx[k + 2]; idx[k + 2] = tmp;   // flip winding for the X mirror
                }
                mesh.SetTriangles(idx, 0);
                if (!at.ContainsKey("NORMAL")) mesh.RecalculateNormals();
                if (!at.ContainsKey("TANGENT") && at.ContainsKey("TEXCOORD_0")) mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                Material mat = p.TryGetValue("material", out var matIdx) ? GetMaterial(Idx(matIdx, materials.Count, "material")) : Default();
                subMeshes.Add((mesh, mat));
            }
            if (subMeshes.Count == 0) return;
            if (subMeshes.Count == 1) Attach(go, subMeshes[0].Item1, subMeshes[0].Item2);
            else for (int k = 0; k < subMeshes.Count; k++) { var c = new GameObject(go.name + "_p" + k); c.transform.SetParent(go.transform, false); Attach(c, subMeshes[k].Item1, subMeshes[k].Item2); }
        }

        static void Attach(GameObject go, Mesh m, Material mat)
        {
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = mat;
        }

        // ---------- accessors
        int Comps(int ai) => ((string)((Dictionary<string, object>)accessors[ai])["type"]) switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, _ => throw new ModImportException("model.glb uses an unsupported accessor type.") };

        (Dictionary<string, object> a, long start, int stride, int count, int comp, int compSize, bool norm) Access(int ai, int expectComps)
        {
            var a = accessors[ai] as Dictionary<string, object> ?? throw new ModImportException("model.glb accessor is invalid.");
            if (a.ContainsKey("sparse")) throw new ModImportException("Sparse accessors are not supported; export without them.");
            int comps = Comps(ai); if (expectComps > 0 && comps != expectComps) throw new ModImportException($"model.glb accessor {ai} has {comps} components, expected {expectComps}.");
            int ct = I(a, "componentType", 0);
            int cs = ct switch { 5120 => 1, 5121 => 1, 5122 => 2, 5123 => 2, 5125 => 4, 5126 => 4, _ => throw new ModImportException("model.glb uses an unsupported component type.") };
            int count = I(a, "count", -1); if (count < 0 || count > 10_000_000) throw new ModImportException("model.glb accessor count is invalid.");
            int vi = Idx(a.TryGetValue("bufferView", out var bv) ? bv : null, views.Count, "bufferView");
            var v = (Dictionary<string, object>)views[vi];
            if (I(v, "buffer", 0) != 0 || binStart < 0) throw new ModImportException("model.glb data must be in its own binary chunk.");
            long vOff = (long)D(v, "byteOffset", 0), vLen = (long)D(v, "byteLength", -1);
            int stride = I(v, "byteStride", 0); int elem = cs * comps; if (stride == 0) stride = elem;
            if (stride < elem || stride > 252) throw new ModImportException("model.glb has an invalid byteStride.");
            long aOff = (long)D(a, "byteOffset", 0);
            if (vLen < 0 || vOff < 0 || aOff < 0 || vOff + vLen > binLen) throw new ModImportException("model.glb bufferView is outside the binary data.");
            if (count > 0 && aOff + (long)stride * (count - 1) + elem > vLen) throw new ModImportException("model.glb accessor reads past its bufferView.");
            return (a, binStart + vOff + aOff, stride, count, ct, cs, a.TryGetValue("normalized", out var nz) && nz is bool b && b);
        }

        float[] ReadFloats(int ai, int comps)
        {
            var (_, start, stride, count, ct, cs, norm) = Access(ai, comps);
            var r = new float[count * comps];
            for (int e = 0; e < count; e++)
                for (int c = 0; c < comps; c++)
                {
                    long o = start + (long)e * stride + c * cs;
                    float f = ct switch
                    {
                        5126 => BitConverter.ToSingle(glb, (int)o),
                        5121 => norm ? glb[o] / 255f : glb[o],
                        5123 => norm ? BitConverter.ToUInt16(glb, (int)o) / 65535f : BitConverter.ToUInt16(glb, (int)o),
                        5120 => norm ? Mathf.Max((sbyte)glb[o] / 127f, -1f) : (sbyte)glb[o],
                        5122 => norm ? Mathf.Max(BitConverter.ToInt16(glb, (int)o) / 32767f, -1f) : BitConverter.ToInt16(glb, (int)o),
                        _ => throw new ModImportException("model.glb vertex data uses an unsupported type."),
                    };
                    if (float.IsNaN(f) || float.IsInfinity(f) || Mathf.Abs(f) > 1e5f) throw new ModImportException("model.glb contains invalid (NaN or huge) vertex values.");
                    r[e * comps + c] = f;
                }
            return r;
        }

        int[] ReadIndices(int ai)
        {
            var (_, start, stride, count, ct, _, _) = Access(ai, 1);
            var r = new int[count];
            for (int e = 0; e < count; e++)
            {
                long o = start + (long)e * stride;
                long v = ct switch { 5121 => glb[o], 5123 => BitConverter.ToUInt16(glb, (int)o), 5125 => BitConverter.ToUInt32(glb, (int)o), _ => throw new ModImportException("model.glb indices use an unsupported type.") };
                if (v > int.MaxValue) throw new ModImportException("model.glb index out of range.");
                r[e] = (int)v;
            }
            return r;
        }

        // ---------- materials and textures
        Material Default()
        {
            if (defaultMat) return defaultMat;
            defaultMat = new Material(tpl.opaque) { name = "glTF default" };
            defaultMat.SetColor("_BaseColor", Color.gray); defaultMat.SetTexture("_BaseMap", null);
            res.owned.Add(defaultMat); return defaultMat;
        }

        Material GetMaterial(int i)
        {
            if (matCache.TryGetValue(i, out var cached)) return cached;
            var m = (Dictionary<string, object>)materials[i];
            string alphaMode = m.TryGetValue("alphaMode", out var am) && am is string s ? s : "OPAQUE";
            bool blend = alphaMode == "BLEND";
            var pbr = m.TryGetValue("pbrMetallicRoughness", out var pv) ? pv as Dictionary<string, object> : null;
            string matName = m.TryGetValue("name", out var nm) && nm is string ns ? ns : "material" + i;
            if (blend && tpl.glass && IsPane(matName, m, pbr))
            {
                var c = pbr != null ? Vec(pbr, "baseColorFactor", 4, 1) : new[] { 0.02f, 0.025f, 0.03f, 0.6f }; bool wind = matName.IndexOf("screen", StringComparison.OrdinalIgnoreCase) >= 0;
                var g = new Material(tpl.glass) { name = matName }; res.owned.Add(g); matCache[i] = g;
                g.SetColor("_BaseColor", new Color(c[0], c[1], c[2], c[3])); g.SetFloat("_Smoothness", 1f - Mathf.Clamp01(pbr != null ? (float)D(pbr, "roughnessFactor", 1) : 0.05f));
                bool thick = m.TryGetValue("doubleSided", out var tw) && tw is bool tb && tb;      // two-sided panes are usually boxes: light passes two faces
                g.SetFloat("_InsideOpacity", wind ? 0.05f : thick ? 0.05f : Mathf.Min(0.35f, c[3] * 0.45f)); g.SetFloat("_CabinShade", wind ? 0.55f : 0.35f);      // a windscreen stays clear for the driver
                return g;
            }
            var mat = new Material(blend ? tpl.transparent : tpl.opaque) { name = matName };
            res.owned.Add(mat);
            var bc = pbr != null ? Vec(pbr, "baseColorFactor", 4, 1) : new[] { 1f, 1f, 1f, 1f };
            mat.SetColor("_BaseColor", new Color(bc[0], bc[1], bc[2], bc[3]));
            mat.SetTexture("_BaseMap", pbr != null ? Tex(pbr, "baseColorTexture", false) : null);
            float metal = pbr != null ? (float)D(pbr, "metallicFactor", 1) : 1f, rough = pbr != null ? (float)D(pbr, "roughnessFactor", 1) : 1f;
            mat.SetFloat("_Metallic", Mathf.Clamp01(metal)); mat.SetFloat("_Smoothness", 1f - Mathf.Clamp01(rough));
            mat.SetTexture("_MetallicGlossMap", null); mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            if (pbr != null && pbr.ContainsKey("metallicRoughnessTexture")) res.warnings.Add($"Material '{mat.name}': metallicRoughness texture is not used (factors only).");
            var nrm = Tex(m, "normalTexture", true);
            if (nrm) { mat.SetTexture("_BumpMap", nrm); mat.EnableKeyword("_NORMALMAP"); } else { mat.SetTexture("_BumpMap", null); mat.DisableKeyword("_NORMALMAP"); }
            var em = Vec(m, "emissiveFactor", 3, 0); var emt = Tex(m, "emissiveTexture", false);
            if (emt || em[0] + em[1] + em[2] > 0) { mat.EnableKeyword("_EMISSION"); mat.SetColor("_EmissionColor", new Color(em[0], em[1], em[2])); mat.SetTexture("_EmissionMap", emt); }
            else { mat.SetColor("_EmissionColor", Color.black); mat.SetTexture("_EmissionMap", null); }
            if (alphaMode == "MASK") { mat.SetFloat("_AlphaClip", 1); mat.SetFloat("_Cutoff", (float)D(m, "alphaCutoff", 0.5)); mat.EnableKeyword("_ALPHATEST_ON"); }
            else { mat.SetFloat("_AlphaClip", 0); mat.DisableKeyword("_ALPHATEST_ON"); }
            bool twoSided = m.TryGetValue("doubleSided", out var ds) && ds is bool db && db;
            mat.SetFloat("_Cull", twoSided ? 0f : 2f);
            matCache[i] = mat; return mat;
        }

        Texture2D Tex(Dictionary<string, object> owner, string key, bool linear)
        {
            if (!owner.TryGetValue(key, out var tv) || !(tv is Dictionary<string, object> ti)) return null;
            if (I(ti, "texCoord", 0) != 0) res.warnings.Add($"{key}: only TEXCOORD_0 is supported.");
            int texIdx = Idx(ti.TryGetValue("index", out var ix) ? ix : null, textures.Count, "texture");
            var td = (Dictionary<string, object>)textures[texIdx];
            int img = Idx(td.TryGetValue("source", out var so) ? so : null, images.Count, "image");
            if (texCache.TryGetValue((img, linear), out var c)) return c;
            var im = (Dictionary<string, object>)images[img];
            int vi = Idx(im.TryGetValue("bufferView", out var bv) ? bv : null, views.Count, "bufferView");
            var v = (Dictionary<string, object>)views[vi];
            long off = (long)D(v, "byteOffset", 0), len = (long)D(v, "byteLength", -1);
            if (binStart < 0 || len <= 0 || off < 0 || off + len > binLen) throw new ModImportException("A texture's data is outside model.glb.");
            var bytes = new byte[len]; Buffer.BlockCopy(glb, (int)(binStart + off), bytes, 0, (int)len);
            var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true, linear) { name = "img" + img, anisoLevel = 4, wrapMode = TextureWrapMode.Repeat };
            if (!tex.LoadImage(bytes, false)) { UnityEngine.Object.Destroy(tex); throw new ModImportException($"Texture {img} in model.glb could not be decoded."); }
            if (tex.width > GlbInspector.MaxTextureSide || tex.height > GlbInspector.MaxTextureSide) { UnityEngine.Object.Destroy(tex); throw new ModImportException("A texture is larger than allowed."); }
            tex.Apply(true, true);   // upload, free the CPU copy
            res.owned.Add(tex); texCache[(img, linear)] = tex; return tex;
        }

        // ---------- helpers
        static void Need(bool ok, string what) { if (!ok) throw new ModImportException($"model.glb {what} data is inconsistent."); }
        static int Idx(object o, int count, string what)
        {
            if (!(o is double d) || d < 0 || d >= count || d != Math.Floor(d)) throw new ModImportException($"model.glb has an invalid {what} reference.");
            return (int)d;
        }
        static List<object> L(Dictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) && v is List<object> l ? l : new List<object>();
        static int I(Dictionary<string, object> d, string k, int def) => d.TryGetValue(k, out var v) && v is double x ? (int)x : def;
        static double D(Dictionary<string, object> d, string k, double def) => d.TryGetValue(k, out var v) && v is double x ? x : def;
        static float[] Vec(Dictionary<string, object> d, string k, int n, float def)
        {
            var r = new float[n]; for (int i = 0; i < n; i++) r[i] = def;
            if (d.TryGetValue(k, out var v) && v is List<object> l && l.Count == n) for (int i = 0; i < n; i++) if (l[i] is double x && !double.IsNaN(x) && Math.Abs(x) < 1e5) r[i] = (float)x;
            return r;
        }
    }
}
