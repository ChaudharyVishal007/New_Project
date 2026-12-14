using System;
using System.Collections.Generic;
using System.Text;

namespace BharatBus.Mods
{
    /// <summary>
    /// Pre-scans a GLB (glTF 2.0 binary) BEFORE it is handed to the loader: structure, external references,
    /// vertex / triangle / mesh / material / node / image counts and image dimensions (read from PNG/JPEG headers
    /// without decoding). Any violation throws <see cref="ModImportException"/>.
    /// </summary>
    public sealed class GlbInfo
    {
        public long vertices, triangles; public int meshes, materials, nodes, images; public long texturePixels;
        public int maxTextureSize; public readonly List<string> nodeNames = new List<string>();
    }

    public static class GlbInspector
    {
        public const long MaxVertices = 400_000, MaxTriangles = 300_000, MaxTexturePixels = 64L * 1024 * 1024;
        public const int MaxMeshes = 256, MaxMaterials = 32, MaxNodes = 2000, MaxImages = 32, MaxTextureSide = 4096;

        public static GlbInfo Inspect(byte[] glb)
        {
            if (glb == null || glb.Length < 20) throw new ModImportException("model.glb is empty or truncated.");
            if (U32(glb, 0) != 0x46546C67) throw new ModImportException("model.glb is not a glTF binary (missing 'glTF' header).");
            if (U32(glb, 4) != 2) throw new ModImportException("Only glTF 2.0 is supported.");
            if (U32(glb, 8) != (uint)glb.Length) throw new ModImportException("model.glb length field does not match the file (damaged file).");
            uint jsonLen = U32(glb, 12);
            if (U32(glb, 16) != 0x4E4F534A || jsonLen == 0 || 20 + (long)jsonLen > glb.Length) throw new ModImportException("model.glb has no valid JSON chunk.");
            long binStart = -1, binLen = 0; long p = 20 + jsonLen;
            if (p + 8 <= glb.Length && U32(glb, (int)p + 4) == 0x004E4942) { binLen = U32(glb, (int)p); binStart = p + 8; if (binStart + binLen > glb.Length) throw new ModImportException("model.glb binary chunk is truncated."); }

            Dictionary<string, object> j;
            try { j = MiniJson.Parse(Encoding.UTF8.GetString(glb, 20, (int)jsonLen)) as Dictionary<string, object>; }
            catch (FormatException e) { throw new ModImportException("model.glb JSON is invalid: " + e.Message); }
            if (j == null) throw new ModImportException("model.glb JSON is not an object.");

            var info = new GlbInfo();
            var buffers = L(j, "buffers"); var views = L(j, "bufferViews"); var accessors = L(j, "accessors");
            // no external files or data URIs: everything must live in the GLB binary chunk
            foreach (var b in buffers) if (b is Dictionary<string, object> bd && bd.ContainsKey("uri")) throw new ModImportException("model.glb references an external buffer; embed everything in the .glb.");
            var imgs = L(j, "images");
            info.images = imgs.Count;
            if (info.images > MaxImages) throw new ModImportException($"model has {info.images} textures; the limit is {MaxImages}.");
            foreach (var o in imgs)
            {
                var im = o as Dictionary<string, object>;
                if (im == null || im.ContainsKey("uri")) throw new ModImportException("model.glb references an external image; embed textures in the .glb.");
                int bv = I(im, "bufferView", -1);
                var (off, len) = View(views, bv, binStart, binLen);
                var (w, h) = ImageSize(glb, off, len);
                if (w > MaxTextureSide || h > MaxTextureSide) throw new ModImportException($"A texture is {w}×{h}; the limit is {MaxTextureSide}×{MaxTextureSide}.");
                info.texturePixels += (long)w * h; info.maxTextureSize = Math.Max(info.maxTextureSize, Math.Max(w, h));
            }
            if (info.texturePixels > MaxTexturePixels) throw new ModImportException($"Textures total {info.texturePixels / 1_000_000} megapixels; the limit is {MaxTexturePixels / 1_000_000}.");

            var meshes = L(j, "meshes"); info.meshes = meshes.Count; info.materials = L(j, "materials").Count; var nodes = L(j, "nodes"); info.nodes = nodes.Count;
            if (info.meshes > MaxMeshes) throw new ModImportException($"model has {info.meshes} meshes; the limit is {MaxMeshes}.");
            if (info.materials > MaxMaterials) throw new ModImportException($"model has {info.materials} materials; the limit is {MaxMaterials}.");
            if (info.nodes > MaxNodes) throw new ModImportException($"model has {info.nodes} nodes; the limit is {MaxNodes}.");
            foreach (var n in nodes) if (n is Dictionary<string, object> nd && nd.TryGetValue("name", out var nm) && nm is string s) info.nodeNames.Add(s);
            foreach (var m in meshes)
            {
                foreach (var pr in L(m as Dictionary<string, object>, "primitives"))
                {
                    var pd = pr as Dictionary<string, object>; if (pd == null) continue;
                    var attrs = pd.TryGetValue("attributes", out var a) ? a as Dictionary<string, object> : null;
                    long vc = 0;
                    if (attrs != null && attrs.TryGetValue("POSITION", out var pos)) vc = AccessorCount(accessors, (int)(double)pos);
                    info.vertices += vc;
                    long ic = pd.TryGetValue("indices", out var ind) ? AccessorCount(accessors, (int)(double)ind) : vc;
                    int mode = I(pd, "mode", 4);
                    info.triangles += mode == 4 ? ic / 3 : Math.Max(0, ic - 2);
                }
            }
            if (info.vertices > MaxVertices) throw new ModImportException($"model has {info.vertices:N0} vertices; the limit is {MaxVertices:N0}.");
            if (info.triangles > MaxTriangles) throw new ModImportException($"model has {info.triangles:N0} triangles; the limit is {MaxTriangles:N0}.");
            if (info.vertices == 0) throw new ModImportException("model.glb contains no geometry.");
            return info;
        }

        static long AccessorCount(List<object> acc, int i)
        {
            if (i < 0 || i >= acc.Count || !(acc[i] is Dictionary<string, object> a)) throw new ModImportException("model.glb has an invalid accessor reference.");
            long c = (long)(a.TryGetValue("count", out var v) && v is double d ? d : -1);
            if (c < 0 || c > 10_000_000) throw new ModImportException("model.glb has an invalid accessor count.");
            return c;
        }

        static (long, long) View(List<object> views, int i, long binStart, long binLen)
        {
            if (binStart < 0 || i < 0 || i >= views.Count || !(views[i] is Dictionary<string, object> v)) throw new ModImportException("A texture in model.glb has no embedded data.");
            long off = (long)(v.TryGetValue("byteOffset", out var o) && o is double d ? d : 0), len = (long)(v.TryGetValue("byteLength", out var l) && l is double e ? e : -1);
            if (len <= 0 || off < 0 || off + len > binLen) throw new ModImportException("model.glb has a texture outside its binary data.");
            return (binStart + off, len);
        }

        /// <summary>PNG (IHDR) or JPEG (SOFn) dimensions from the header bytes; nothing is decoded.</summary>
        public static (int, int) ImageSize(byte[] b, long off, long len)
        {
            if (len >= 24 && b[off] == 0x89 && b[off + 1] == 0x50 && b[off + 2] == 0x4E && b[off + 3] == 0x47)
                return ((int)BE32(b, off + 16), (int)BE32(b, off + 20));
            if (len >= 4 && b[off] == 0xFF && b[off + 1] == 0xD8)
            {
                long p = off + 2, end = off + len;
                while (p + 9 < end)
                {
                    if (b[p] != 0xFF) { p++; continue; }
                    byte m = b[p + 1];
                    if (m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC) return ((b[p + 7] << 8) | b[p + 8], (b[p + 5] << 8) | b[p + 6]);
                    int segLen = (b[p + 2] << 8) | b[p + 3]; if (segLen < 2) break; p += 2 + segLen;
                }
                throw new ModImportException("A JPEG texture in model.glb is damaged.");
            }
            throw new ModImportException("Textures must be PNG or JPEG.");
        }

        static List<object> L(Dictionary<string, object> d, string k) => d != null && d.TryGetValue(k, out var v) && v is List<object> l ? l : new List<object>();
        static int I(Dictionary<string, object> d, string k, int def) => d.TryGetValue(k, out var v) && v is double x ? (int)x : def;
        static uint U32(byte[] b, int o) => BitConverter.ToUInt32(b, o);
        static uint BE32(byte[] b, long o) => (uint)(b[o] << 24 | b[o + 1] << 16 | b[o + 2] << 8 | b[o + 3]);
    }
}
