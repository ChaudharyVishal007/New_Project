using UnityEngine;

namespace BharatBus
{
    /// <summary>One built-in paint scheme: the factory livery's teal paint recoloured to another hue (P5-01).</summary>
    public readonly struct PaintScheme
    {
        /// <summary>Resource suffix (Resources/Liveries/HRTC_Body_{id}).</summary>
        public readonly string id;
        /// <summary>Name shown in the garage.</summary>
        public readonly string name;
        /// <summary>Target hue in degrees; saturation and value multipliers for the recoloured paint.</summary>
        public readonly float hue, sat, val;
        public PaintScheme(string id, string name, float hue, float sat, float val) { this.id = id; this.name = name; this.hue = hue; this.sat = sat; this.val = val; }
    }

    /// <summary>
    /// Built-in paint schemes for the HRTC bus. Project-owned colour variants of the bus's own body atlas: only the teal paint
    /// band is recoloured; white panels, lettering, lamps, chrome and glass keep their colours. The baked textures are made by
    /// the Editor tool <c>LiveryBaker</c> with <see cref="Recolour"/>, so the runtime never processes the 2048² atlas.
    /// </summary>
    public static class PaintSchemes
    {
        /// <summary>Name of index 0: the factory atlas as imported.</summary>
        public const string FactoryName = "Factory teal";
        /// <summary>Centre and half-widths (degrees) of the factory paint's hue band, measured on the atlas: 140–170° holds the teal paint.</summary>
        public const float BandCentre = 155f, BandFull = 17f, BandFade = 25f;

        /// <summary>The recoloured schemes, in garage order after the factory paint.</summary>
        public static readonly PaintScheme[] BuiltIn =
        {
            new PaintScheme("MonsoonBlue", "Monsoon blue", 212f, 1.00f, 1.00f),
            new PaintScheme("HillMaroon",  "Hill maroon",  352f, 0.95f, 0.80f),
            new PaintScheme("Saffron",     "Saffron",       30f, 1.40f, 1.10f),
        };

        /// <summary>Resources path of a scheme's baked atlas.</summary>
        public static string ResourcePath(PaintScheme s) => "Liveries/HRTC_Body_" + s.id;

        /// <summary>How much a pixel belongs to the factory paint: 1 inside the teal band, fading to 0 outside it or when grey.</summary>
        public static float PaintWeight(Color c)
        {
            Color.RGBToHSV(c, out float h, out float s, out _);
            float d = Mathf.Abs(Mathf.DeltaAngle(h * 360f, BandCentre));
            float wh = 1f - Mathf.InverseLerp(BandFull, BandFade, d);
            float ws = Mathf.InverseLerp(0.08f, 0.18f, s);
            return wh * ws;
        }

        /// <summary>Recolours one pixel to a scheme: the paint band takes the scheme's hue, other colours are unchanged. Alpha kept.</summary>
        public static Color32 Recolour(Color32 px, PaintScheme sc)
        {
            Color c = px; float w = PaintWeight(c);
            if (w <= 0f) return px;
            Color.RGBToHSV(c, out _, out float s, out float v);
            Color n = Color.HSVToRGB(sc.hue / 360f, Mathf.Clamp01(s * sc.sat), Mathf.Clamp01(v * sc.val));
            Color o = Color.Lerp(c, n, w); o.a = c.a;
            return o;
        }
    }
}
