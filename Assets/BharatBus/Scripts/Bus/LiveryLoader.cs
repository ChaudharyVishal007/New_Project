using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Bus paint (P5-01). Index 0 is the factory body atlas; 1..N the built-in <see cref="PaintSchemes"/> (baked, loaded from
    /// Resources one at a time); after them the player's own paints: PNG/JPG files in <see cref="Folder"/> painted on the
    /// template written by <see cref="ExportTemplate"/> (same UV layout as the body atlas). Fully offline, local files only.
    /// The chosen index is <see cref="SaveData.selectedLivery"/>. All body renderers (LODs, door leaf) share one runtime
    /// material instance; the factory choice restores the original material, so the default costs nothing.
    /// </summary>
    public class LiveryLoader : MonoBehaviour
    {
        /// <summary>Name of the bus body material whose albedo is replaced.</summary>
        public string bodyMaterialName = "HRTC_Body";
        public string textureProperty = "_BaseMap";   // URP Lit
        /// <summary>Limits for player files (untrusted input): file size, and the accepted square sizes.</summary>
        public const int MaxFileBytes = 24 * 1024 * 1024;
        static readonly int[] AllowedSizes = { 1024, 2048 };

        /// <summary>Android: /Android/data/&lt;package&gt;/files/Liveries/ (app-private, no storage permission needed).</summary>
        public static string Folder => Path.Combine(Application.persistentDataPath, "Liveries");
        public const string TemplateName = "_template_HRTC_Body.png";

        readonly List<string> userFiles = new List<string>();
        readonly List<(Renderer r, int slot)> slots = new List<(Renderer, int)>();
        Material factory, instance; Texture2D loaded; bool loadedIsResource;

        /// <summary>Number of paints: factory + built-in schemes + player files.</summary>
        public int Count => 1 + PaintSchemes.BuiltIn.Length + userFiles.Count;
        /// <summary>The index in use (0 when the saved index no longer exists).</summary>
        public int Current { get; private set; }
        /// <summary>Why the last player paint was refused, or null.</summary>
        public string LastError { get; private set; }
        /// <summary>Body renderer slots found on this bus (tests).</summary>
        public int SlotCount => slots.Count;
        /// <summary>The albedo the body shows now (tests).</summary>
        public Texture CurrentTexture => slots.Count > 0 ? slots[0].r.sharedMaterials[slots[0].slot].GetTexture(textureProperty) : null;
        public bool IsPlayerPaint(int i) => i > PaintSchemes.BuiltIn.Length && i < Count;

        void Awake() => FindSlots();

        void Start()
        {
            Reload();
            Apply(SaveData.Current.selectedLivery);
            if (Mods.WorkshopColours.I) Mods.WorkshopColours.I.Apply();      // a workshop colour that is not one of the baked paints
        }

        string customName;
        /// <summary>The factory body atlas.</summary>
        public Texture FactoryAtlas { get { if (slots.Count == 0) FindSlots(); return factory ? factory.GetTexture(textureProperty) : null; } }
        /// <summary>Puts a texture made by the garage workshop on the body (it is destroyed when replaced). The saved paint index stays.</summary>
        public void ApplyCustom(Texture2D tex, string paintName) { if (!tex) return; if (slots.Count == 0) FindSlots(); SetTexture(tex, false); customName = paintName; }
        /// <summary>Back to the saved paint if a workshop colour is on (another bus is being driven: frees its texture).</summary>
        public void DropCustom() { if (customName != null) Apply(SaveData.Current.selectedLivery); }

        void FindSlots()
        {
            slots.Clear();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var m = r.sharedMaterials;
                for (int i = 0; i < m.Length; i++)
                    if (m[i] && (m[i].name == bodyMaterialName || (instance && m[i] == instance))) { slots.Add((r, i)); if (!factory && m[i].name == bodyMaterialName) factory = m[i]; }
            }
        }

        /// <summary>Lists the player's paint files (names only; nothing is loaded until chosen).</summary>
        public void Reload()
        {
            userFiles.Clear();
            try
            {
                if (!Directory.Exists(Folder)) Directory.CreateDirectory(Folder);
                foreach (var f in Directory.GetFiles(Folder))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant(), n = Path.GetFileName(f);
                    if ((ext == ".png" || ext == ".jpg" || ext == ".jpeg") && n != TemplateName) userFiles.Add(f);
                }
                userFiles.Sort(StringComparer.Ordinal);
            }
            catch (Exception e) { LastError = "paint folder unreadable: " + e.Message; }
        }

        /// <summary>Name of paint <paramref name="i"/>.</summary>
        public string NameOf(int i)
        {
            if (i <= 0 || i >= Count) return PaintSchemes.FactoryName;
            if (i <= PaintSchemes.BuiltIn.Length) return PaintSchemes.BuiltIn[i - 1].name;
            return Path.GetFileNameWithoutExtension(userFiles[i - 1 - PaintSchemes.BuiltIn.Length]);
        }
        public string CurrentName => customName ?? NameOf(Current);

        /// <summary>Paints the bus with paint <paramref name="index"/> and saves the choice. A player file that cannot be used leaves
        /// the factory paint, sets <see cref="LastError"/> and returns false.</summary>
        public bool Apply(int index)
        {
            if (slots.Count == 0) FindSlots();
            if (index < 0 || index >= Count) index = 0;
            LastError = null; customName = null;
            Texture2D tex = null; bool fromRes = false;
            if (index >= 1 && index <= PaintSchemes.BuiltIn.Length)
            {
                tex = Resources.Load<Texture2D>(PaintSchemes.ResourcePath(PaintSchemes.BuiltIn[index - 1])); fromRes = true;
                if (!tex) { LastError = "built-in paint missing from the build"; index = 0; }
            }
            else if (index > PaintSchemes.BuiltIn.Length)
            {
                tex = LoadPlayerFile(userFiles[index - 1 - PaintSchemes.BuiltIn.Length], out string err);
                if (!tex) { LastError = err; index = 0; }
            }
            SetTexture(index == 0 ? null : tex, fromRes);
            Current = index; SaveData.Current.selectedLivery = index;
            return LastError == null;
        }

        public void Next() => Apply((Current + 1) % Count);
        public void Previous() => Apply((Current - 1 + Count) % Count);

        void SetTexture(Texture2D tex, bool fromRes)
        {
            var old = loaded; bool oldRes = loadedIsResource;
            if (tex == null)
            {
                foreach (var (r, s) in slots) Swap(r, s, factory);
                if (instance) { Destroy(instance); instance = null; }
            }
            else
            {
                if (!instance && factory) { instance = new Material(factory) { name = bodyMaterialName + " (paint)" }; }
                if (instance) { instance.SetTexture(textureProperty, tex); foreach (var (r, s) in slots) Swap(r, s, instance); }
            }
            loaded = tex; loadedIsResource = fromRes;
            if (old && old != tex) { if (oldRes) Resources.UnloadAsset(old); else Destroy(old); }
        }

        static void Swap(Renderer r, int slot, Material m)
        {
            if (!r || !m) return;
            var mats = r.sharedMaterials; if (slot >= mats.Length || mats[slot] == m) return;
            mats[slot] = m; r.sharedMaterials = mats;
        }

        /// <summary>Loads and checks a player paint: size limit, a real PNG/JPG, square 1024 or 2048. GPU-compressed, no CPU copy kept.</summary>
        public static Texture2D LoadPlayerFile(string path, out string error)
        {
            error = null;
            try
            {
                var fi = new FileInfo(path);
                if (!fi.Exists) { error = "file not found"; return null; }
                if (fi.Length > MaxFileBytes) { error = $"file too large ({fi.Length / 1048576} MB, limit {MaxFileBytes / 1048576} MB)"; return null; }
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = Path.GetFileNameWithoutExtension(path) };
                if (!tex.LoadImage(File.ReadAllBytes(path))) { Destroy(tex); error = "not a readable PNG or JPG"; return null; }
                if (tex.width != tex.height || Array.IndexOf(AllowedSizes, tex.width) < 0)
                { error = $"image is {tex.width}×{tex.height}; use 2048×2048 (or 1024×1024) on the template"; Destroy(tex); return null; }
                tex.wrapMode = TextureWrapMode.Repeat; tex.anisoLevel = 4;
                tex.Compress(true);              // DXT/BCn in the Editor; the format on Android is UNMEASURED
                tex.Apply(false, true);          // mips came from LoadImage; drop the CPU copy
                return tex;
            }
            catch (Exception e) { error = "could not load: " + e.Message; return null; }
        }

        /// <summary>Writes the factory body atlas as a painting template into <see cref="Folder"/> (GPU readback; the atlas
        /// itself is not CPU-readable). Returns the file path, or null.</summary>
        public string ExportTemplate()
        {
            if (slots.Count == 0) FindSlots();
            var src = factory ? factory.GetTexture(textureProperty) : null;
            if (!src) { LastError = "no body atlas"; return null; }
            RenderTexture rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var prev = RenderTexture.active; Texture2D t = null;
            try
            {
                Graphics.Blit(src, rt); RenderTexture.active = rt;
                t = new Texture2D(src.width, src.height, TextureFormat.RGB24, false);
                t.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); t.Apply(false);
                Directory.CreateDirectory(Folder);
                string path = Path.Combine(Folder, TemplateName);
                File.WriteAllBytes(path, t.EncodeToPNG());
                return path;
            }
            catch (Exception e) { LastError = "template not written: " + e.Message; return null; }
            finally { RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); if (t) Destroy(t); }
        }

        void OnDestroy()
        {
            if (instance) Destroy(instance);
            if (loaded) { if (loadedIsResource) Resources.UnloadAsset(loaded); else Destroy(loaded); }
        }
    }
}
