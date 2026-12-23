using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus.UI
{
    /// <summary>
    /// The 3D dashboard buttons of the driving screen, cut from one sheet so they draw together
    /// (Tools/Blender/build_hud_buttons.py: our own models and symbols). A button is three layers: metal body, its light
    /// (tinted while on) and the raised symbol (dark while lit).
    /// </summary>
    public static class HudSprites
    {
        const int Cell = 168, Cols = 6;
        static readonly string[] Order = { "body", "light", "left", "right", "door", "lights", "high", "fog", "park", "camera", "more", "close", "hazard", "wiper", "engine", "airhorn", "horn", "pause", "eye", "people", "fuel", "temp", "airgauge", "warning" };
        static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
        static Texture2D sheet;

        /// <summary>A sprite by name: one of the cells, or "brake" / "accelerator" / "wheel".</summary>
        public static Sprite Get(string name)
        {
            if (cache.TryGetValue(name, out var s) && s) return s;
            if (name == "wheel") return cache[name] = Resources.Load<Sprite>("UI/hud_wheel");
            if (!sheet) sheet = Resources.Load<Texture2D>("UI/hud_buttons");
            if (!sheet) { Debug.LogError("HudSprites: Resources/UI/hud_buttons is missing"); return null; }
            Rect r;
            if (name == "brake") r = new Rect(28, 32, 246, 356);
            else if (name == "accelerator") r = new Rect(331, 6, 212, 408);
            else
            {
                int i = System.Array.IndexOf(Order, name); if (i < 0) { Debug.LogError($"HudSprites: no picture '{name}'"); return null; }
                r = new Rect(i % Cols * Cell, sheet.height - (i / Cols + 1) * Cell, Cell, Cell);
            }
            return cache[name] = Sprite.Create(sheet, r, new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        }

        /// <summary>The changeable layers of a button.</summary>
        public struct Layers { public Image light, symbol; }

        /// <summary>Turns <paramref name="body"/> into a 3D button with the given symbol.</summary>
        public static Layers Button(Image body, string symbol)
        {
            body.sprite = Get("body"); body.type = Image.Type.Simple; body.color = Color.white; body.raycastTarget = true;
            var l = new Layers { light = UiKit.Shape(body.transform, "Light", Color.white), symbol = UiKit.Shape(body.transform, "Symbol", Color.white) };
            l.light.sprite = Get("light"); l.symbol.sprite = Get(symbol); UiKit.Fill(l.light.rectTransform); UiKit.Fill(l.symbol.rectTransform);
            Paint(l, false, Color.white); return l;
        }

        /// <summary>Lights the button in a colour, or switches it off.</summary>
        public static void Paint(Layers l, bool on, Color colour)
        {
            l.light.enabled = on; l.light.color = Color.Lerp(colour, Color.white, 0.12f);
            l.symbol.color = on ? new Color(0.10f, 0.12f, 0.12f) : Color.white;
        }

        /// <summary>A small flat symbol for the information panels.</summary>
        public static Image Symbol(Transform parent, string name, string symbol, float size, Color c)
        { var i = UiKit.Shape(parent, name, c); i.sprite = Get(symbol); UiKit.Size(i, size, size); i.preserveAspect = true; return i; }
    }
}
