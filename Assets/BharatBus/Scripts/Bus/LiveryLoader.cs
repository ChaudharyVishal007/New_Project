using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Bus Simulator Indonesia-style liveries (skins). Players drop PNG/JPG files into
    ///   Android: /Android/data/&lt;your.package&gt;/files/Liveries/
    ///   PC:      %userprofile%/AppData/LocalLow/&lt;company&gt;/&lt;game&gt;/Liveries/
    /// and pick them in the garage. Built-in liveries come from the inspector list.
    /// The bus body material must use the same UV layout as your livery template PNG.
    /// </summary>
    public class LiveryLoader : MonoBehaviour
    {
        public Renderer bodyRenderer;
        public int materialIndex = 0;
        public List<Texture2D> builtIn = new List<Texture2D>();
        public string textureProperty = "_BaseMap"; // URP Lit. Use "_MainTex" for Built-in.

        readonly List<Texture2D> all = new List<Texture2D>();
        public int Count => all.Count;
        public static string Folder => Path.Combine(Application.persistentDataPath, "Liveries");

        void Start()
        {
            Reload();
            Apply(SaveData.Current.selectedLivery);
        }

        public void Reload()
        {
            all.Clear();
            all.AddRange(builtIn);
            if (!Directory.Exists(Folder)) Directory.CreateDirectory(Folder);
            foreach (var f in Directory.GetFiles(Folder))
            {
                string ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext != ".png" && ext != ".jpg" && ext != ".jpeg") continue;
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (tex.LoadImage(File.ReadAllBytes(f)))
                {
                    tex.name = Path.GetFileNameWithoutExtension(f);
                    tex.anisoLevel = 4;
                    all.Add(tex);
                }
            }
        }

        public void Apply(int index)
        {
            if (all.Count == 0 || !bodyRenderer) return;
            index = ((index % all.Count) + all.Count) % all.Count;
            var mats = bodyRenderer.materials;
            if (materialIndex < mats.Length) mats[materialIndex].SetTexture(textureProperty, all[index]);
            bodyRenderer.materials = mats;
            SaveData.Current.selectedLivery = index;
        }

        public void Next() => Apply(SaveData.Current.selectedLivery + 1);
        public void Previous() => Apply(SaveData.Current.selectedLivery - 1);
        public string CurrentName => all.Count > 0 ? all[SaveData.Current.selectedLivery % all.Count].name : "";
    }
}
