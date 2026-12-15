using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace BharatBus
{
    /// <summary>
    /// Scalable forest: replaces Unity terrain trees (which cull every one of ~1.4M instances on the CPU
    /// each frame). Trees are stored compactly in 250 m chunks (forest.bytes, 7 bytes per tree) and drawn
    /// with GPU instancing per camera:
    ///   - only chunks inside the view frustum and draw distance are touched
    ///   - near chunks: LOD0 (cards) with shadows; mid: LOD1 without shadows; far: LOD1 at reduced density
    ///   - instances inside a chunk are pre-shuffled, so drawing the first N gives an even thinning
    ///   - chunk matrices are built on demand (heights from the terrain) and dropped when far away
    /// Vegetation layout is an APPROXIMATION (procedural, guided by real elevation/slope); see DataSource.
    /// </summary>
    [ExecuteAlways]
    public class ForestRenderer : MonoBehaviour
    {
        [Serializable]
        public class Proto
        {
            public string name;
            public Mesh lod0, lod1;
            public Material[] mats0, mats1;     // one per submesh
        }

        public TextAsset data;
        public Proto[] prototypes;
        public Terrain[] terrains;              // height source, first match wins (main terrain first)

        [Header("Distances (m)")]
        public float lod0Distance = 140f;
        public float lod1Distance = 700f;
        public float maxDistance = 2200f;
        public float shadowDistance = 90f;
        [Range(0.05f, 1f)] public float farDensity = 0.3f;
        [Tooltip("Skip drawing when the profile's QualityScale is below this (P1-07 ground cover: off on Low).")]
        public float minQualityScale = 0f;
        [Tooltip("Added to each chunk's max height for culling bounds (tallest instance).")]
        public float instanceHeight = 40f;

        /// <summary>Set by MobileQuality: scales all distances (and far density) for phones.</summary>
        public static float QualityScale = 1f;

        // ---- decoded data ----
        float chunkSize, originX, originZ;
        int cols, rows;
        int[] chunkStart; ushort[] chunkCount;
        byte[] raw; int recordOffset;
        float[] chunkMinY, chunkMaxY;
        int totalTrees;

        class Built { public Matrix4x4[][] m; public int[] n; public int lastFrame; }
        readonly Dictionary<int, Built> cache = new Dictionary<int, Built>();
        readonly Plane[] planes = new Plane[6];
        Matrix4x4[] batch = new Matrix4x4[1023];
        bool ready;

        public int TotalTrees { get { if (!ready && data) ready = Decode(); return totalTrees; } }
        public int LastVisibleInstances { get; private set; }
        public int LastDrawCalls { get; private set; }
        public int LastVisibleChunks { get; private set; }

        void OnEnable()
        {
            ready = Decode();
            RenderPipelineManager.beginCameraRendering += Draw;
        }

        /// <summary>Drops decoded chunks and re-reads <see cref="data"/> on the next draw (after editor tools rewrite it).</summary>
        public void ResetCache() { cache.Clear(); ready = false; }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Draw;
            cache.Clear();
        }

        bool Decode()
        {
            if (!data || prototypes == null || prototypes.Length == 0) return false;
            raw = data.bytes;
            int o = 0;
            if (BitConverter.ToInt32(raw, 0) != 0x46525354) { Debug.LogWarning("ForestRenderer: bad data header"); return false; }   // "TSRF"
            o = 8;
            chunkSize = BitConverter.ToSingle(raw, o); o += 4;
            originX = BitConverter.ToSingle(raw, o); o += 4;
            originZ = BitConverter.ToSingle(raw, o); o += 4;
            cols = BitConverter.ToInt32(raw, o); o += 4;
            rows = BitConverter.ToInt32(raw, o); o += 4;
            int n = cols * rows;
            chunkStart = new int[n]; chunkCount = new ushort[n]; chunkMinY = new float[n]; chunkMaxY = new float[n];
            int acc = 0;
            for (int i = 0; i < n; i++)
            {
                chunkCount[i] = BitConverter.ToUInt16(raw, o); o += 2;
                chunkMinY[i] = BitConverter.ToInt16(raw, o); o += 2;
                chunkMaxY[i] = BitConverter.ToInt16(raw, o) + instanceHeight; o += 2;   // + tallest instance
                chunkStart[i] = acc; acc += chunkCount[i];
            }
            recordOffset = o;
            totalTrees = acc;
            return true;
        }

        float Height(float x, float z)
        {
            if (terrains != null)
                foreach (var t in terrains)
                {
                    if (!t) continue;
                    var p = t.transform.position; var s = t.terrainData.size;
                    if (x >= p.x && z >= p.z && x <= p.x + s.x && z <= p.z + s.z) return t.SampleHeight(new Vector3(x, 0, z)) + p.y;
                }
            return 0f;
        }

        Built Build(int c)
        {
            int np = prototypes.Length;
            var b = new Built { m = new Matrix4x4[np][], n = new int[np] };
            int count = chunkCount[c];
            var per = new int[np];
            int baseRec = recordOffset + chunkStart[c] * 7;
            for (int i = 0; i < count; i++) { int pi = raw[baseRec + i * 7 + 6] & 0x0F; if (pi < np) per[pi]++; }
            for (int p = 0; p < np; p++) b.m[p] = new Matrix4x4[per[p]];
            float cx = originX + (c % cols) * chunkSize, cz = originZ + (c / cols) * chunkSize;
            for (int i = 0; i < count; i++)
            {
                int r = baseRec + i * 7;
                float x = cx + BitConverter.ToUInt16(raw, r) / 65535f * chunkSize;
                float z = cz + BitConverter.ToUInt16(raw, r + 2) / 65535f * chunkSize;
                float rot = raw[r + 4] / 255f * 360f;
                float scale = 0.6f + raw[r + 5] / 255f * 0.8f;
                int pi = raw[r + 6] & 0x0F;
                if (pi >= np) continue;
                var pos = new Vector3(x, Height(x, z) - 0.15f, z);
                b.m[pi][b.n[pi]++] = Matrix4x4.TRS(pos, Quaternion.Euler(0, rot, 0), new Vector3(scale, scale, scale));
            }
            return b;
        }

        void Draw(ScriptableRenderContext ctx, Camera cam)
        {
            if (!ready && data) ready = Decode();   // data assigned after OnEnable (editor build step)
            if (!ready || cam.cameraType == CameraType.Preview || cam.cameraType == CameraType.Reflection) return;
            if (QualityScale < minQualityScale)
            {
                if (cam.cameraType == CameraType.Game) { LastVisibleInstances = 0; LastDrawCalls = 0; LastVisibleChunks = 0; }
                return;
            }
            float q = Mathf.Clamp(QualityScale, 0.2f, 2f);
            float d0 = lod0Distance * q, d1 = lod1Distance * q, dMax = Mathf.Min(maxDistance * q, cam.farClipPlane), dSh = shadowDistance * q;
            float far = Mathf.Clamp01(farDensity * Mathf.Lerp(0.7f, 1f, Mathf.Clamp01(q)));
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            Vector3 cp = cam.transform.position;
            int c0 = Mathf.Max(0, Mathf.FloorToInt((cp.x - dMax - originX) / chunkSize)), c1 = Mathf.Min(cols - 1, Mathf.FloorToInt((cp.x + dMax - originX) / chunkSize));
            int r0 = Mathf.Max(0, Mathf.FloorToInt((cp.z - dMax - originZ) / chunkSize)), r1 = Mathf.Min(rows - 1, Mathf.FloorToInt((cp.z + dMax - originZ) / chunkSize));
            int frame = Time.frameCount, inst = 0, calls = 0, chunks = 0;

            for (int r = r0; r <= r1; r++)
                for (int c = c0; c <= c1; c++)
                {
                    int ci = r * cols + c;
                    if (chunkCount[ci] == 0) continue;
                    var min = new Vector3(originX + c * chunkSize, chunkMinY[ci], originZ + r * chunkSize);
                    var bounds = new Bounds(); bounds.SetMinMax(min, new Vector3(min.x + chunkSize, chunkMaxY[ci], min.z + chunkSize));
                    float d = Mathf.Sqrt(bounds.SqrDistance(cp));
                    if (d > dMax || !GeometryUtility.TestPlanesAABB(planes, bounds)) continue;
                    if (!cache.TryGetValue(ci, out var b) || b.n.Length != prototypes.Length) cache[ci] = b = Build(ci);   // prototypes changed (editor tools)
                    b.lastFrame = frame;
                    chunks++;
                    bool near = d < d0;
                    float density = d < d1 ? 1f : Mathf.Lerp(1f, far, (d - d1) / Mathf.Max(1f, dMax - d1));
                    var shadows = d < dSh ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    for (int p = 0; p < prototypes.Length; p++)
                    {
                        int n = Mathf.CeilToInt(b.n[p] * density);
                        if (n == 0) continue;
                        var proto = prototypes[p];
                        var mesh = near ? proto.lod0 : proto.lod1;
                        var mats = near ? proto.mats0 : proto.mats1;
                        if (!mesh || mats == null) continue;
                        for (int s = 0; s < mesh.subMeshCount && s < mats.Length; s++)
                        {
                            if (!mats[s]) continue;
                            var rp = new RenderParams(mats[s]) { camera = cam, worldBounds = bounds, shadowCastingMode = shadows, receiveShadows = true, layer = gameObject.layer };
                            for (int start = 0; start < n; start += 1023)
                            {
                                int k = Mathf.Min(1023, n - start);
                                Array.Copy(b.m[p], start, batch, 0, k);
                                Graphics.RenderMeshInstanced(rp, mesh, s, batch, k);
                                calls++;
                            }
                        }
                        inst += n;
                    }
                }
            if (cam.cameraType == CameraType.Game) { LastVisibleInstances = inst; LastDrawCalls = calls; LastVisibleChunks = chunks; }

            // drop chunks nobody has drawn for a while (keeps memory bounded while driving)
            if (cache.Count > 400 && (frame & 63) == 0)
            {
                var drop = new List<int>();
                foreach (var kv in cache) if (frame - kv.Value.lastFrame > 300) drop.Add(kv.Key);
                foreach (var k in drop) cache.Remove(k);
            }
        }
    }
}
