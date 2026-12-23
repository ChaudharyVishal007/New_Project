using System.Collections.Generic;
using UnityEngine;

namespace BharatBus.Mods
{
    /// <summary>
    /// Paint and seat covers of the garage workshop, saved per bus and free. The factory colour band of the bus's own texture is moved to
    /// the chosen hue once, when chosen; lettering, lamps, chrome and glass keep their colours. The factory choice puts the original
    /// materials back and costs nothing. The HRTC coach's paint goes through <see cref="LiveryLoader"/>, which owns its body material.
    /// </summary>
    public class WorkshopColours : MonoBehaviour
    {
        /// <summary>One colour: hue in degrees, saturation and value factors, and the swatch on its card. Empty id = factory.</summary>
        public class Scheme { public string id, name; public float hue, sat, val; public Color swatch; }
        static Scheme S(string id, string name, float hue, float sat, float val, float r, float g, float b) => new Scheme { id = id, name = name, hue = hue, sat = sat, val = val, swatch = new Color(r, g, b) };

        public static readonly Scheme[] Paints =
        {
            S("", "Factory paint", 0, 1, 1, .05f, .42f, .27f), S("MonsoonBlue", "Monsoon blue", 212, 1.05f, 1.15f, .05f, .28f, .58f), S("HillMaroon", "Hill maroon", 350, 1.05f, 1f, .45f, .04f, .11f), S("Saffron", "Saffron", 26, 1.25f, 1.7f, .93f, .45f, .05f),
            S("RoyalPurple", "Royal purple", 275, .9f, 1.05f, .31f, .10f, .48f), S("Teal", "Teal", 178, 1.1f, 1.1f, .03f, .50f, .49f), S("RosePink", "Rose pink", 332, 1f, 1.55f, .82f, .12f, .45f), S("NightBlack", "Night black", 210, .15f, .35f, .09f, .10f, .12f),
        };
        public static readonly Scheme[] Seats =
        {
            S("", "Factory seats", 0, 1, 1, .10f, .27f, .55f), S("Maroon", "Maroon", 350, 1f, .8f, .42f, .05f, .12f), S("BottleGreen", "Bottle green", 150, 1f, .7f, .04f, .32f, .19f), S("Mustard", "Mustard", 40, 1.05f, 1.1f, .72f, .49f, .06f),
            S("Tan", "Tan", 25, .65f, .95f, .58f, .38f, .25f), S("Grey", "Grey", 210, .12f, .8f, .42f, .44f, .47f), S("Purple", "Purple", 280, .8f, .8f, .30f, .12f, .43f), S("Red", "Red", 358, 1.1f, 1.1f, .70f, .06f, .08f),
        };
        static Scheme Find(Scheme[] l, string id) { foreach (var s in l) if (s.id == id) return s; return l[0]; }

        /// <summary>Where the paint and the seat cloth are on a bus: material name and colour band measured on its texture.</summary>
        class Look { public string body, seat; public Vector3 seatBand = new Vector3(210, 18, 30); public Vector4 seatGate = new Vector4(.15f, .30f); public Vector4 region; }
        static readonly Vector3 GreenBand = new Vector3(145, 25, 38), TealBand = new Vector3(PaintSchemes.BandCentre, PaintSchemes.BandFull, PaintSchemes.BandFade);
        static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>
        {
            // the coach: charcoal seats with orange head panels, in the upper part of the cabin texture
            [ModSchema.BuiltInId] = new Look { seat = "HRTC_Cabin", seatBand = new Vector3(24, 14, 22), seatGate = new Vector4(.68f, .78f, 1), region = new Vector4(0, .628f, 1, 1) },
            ["hill_ordinary"] = new Look { body = "G_Body", seat = "G_Cabin" }, ["shimla_ordinary"] = new Look { body = "G_Body", seat = "G_Cabin" }, ["hill_midi"] = new Look { body = "Body", seat = "Seat" },
        };

        public static WorkshopColours I { get; private set; }
        VehicleHost host; readonly List<(Renderer r, int slot, Material was)> swapped = new List<(Renderer, int, Material)>(); readonly List<Object> owned = new List<Object>();
        LiveryLoader Coach => GetComponent<LiveryLoader>();
        SaveData.VehicleParts Rec => SaveData.Current.PartsOf(host.ActiveId);
        /// <summary>The recoloured textures in use (tests).</summary>
        public IReadOnlyList<Object> Owned => owned;

        void Awake() { I = this; host = GetComponent<VehicleHost>(); }
        void OnEnable() { if (host) host.OnVehicleChanged += Changed; }
        void OnDisable() { if (host) host.OnVehicleChanged -= Changed; }
        void Start() => Apply();
        void OnDestroy() { Restore(); if (I == this) I = null; }
        void Changed(string _) => Apply();

        /// <summary>Paints for the bus being driven. The coach's factory paint is already teal.</summary>
        public IEnumerable<Scheme> PaintsHere() { foreach (var s in Paints) if (!(host.IsBuiltIn && s.id == "Teal")) yield return s; }

        /// <summary>The paint on the bus now; on the coach also a paint chosen on the garage's own paint row; null for the player's own picture.</summary>
        public string PaintNow
        {
            get
            {
                if (!host.IsBuiltIn || !Coach || Rec.paint != "") return Rec.paint;
                int i = Coach.Current; return i == 0 ? "" : i <= PaintSchemes.BuiltIn.Length ? PaintSchemes.BuiltIn[i - 1].id : null;
            }
        }
        public void SetPaint(string id)
        {
            var r = Rec; r.paint = id;
            if (host.IsBuiltIn && Coach)
            {
                int i = id == "" ? 0 : System.Array.FindIndex(PaintSchemes.BuiltIn, p => p.id == id) + 1;
                if (i > 0 || id == "") { r.paint = ""; Coach.Apply(i); }      // factory or one of the baked paints
            }
            SaveData.Save(); Apply();
        }
        public void SetSeat(string id) { Rec.seat = id; SaveData.Save(); Apply(); }

        /// <summary>Factory paint and seats (the workshop's "take all off").</summary>
        public void Reset() { Rec.seat = ""; SetPaint(""); }

        void Restore()
        {
            foreach (var (r, slot, was) in swapped) if (r) { var m = r.sharedMaterials; if (slot < m.Length) { m[slot] = was; r.sharedMaterials = m; } }
            swapped.Clear(); foreach (var o in owned) if (o) Destroy(o); owned.Clear();
        }

        /// <summary>Puts the saved paint and seats of the current bus on it.</summary>
        public void Apply()
        {
            Restore(); if (!host || !Looks.TryGetValue(host.ActiveId, out var look)) return;
            var paint = Find(Paints, Rec.paint); var seat = Find(Seats, Rec.seat);
            if (host.IsBuiltIn)
            {
                if (Coach && paint.id != "") { if (Coach.FactoryAtlas) Coach.ApplyCustom(Recolour(Coach.FactoryAtlas, TealBand, new Vector4(.08f, .18f), paint, default), paint.name); }
            }
            else { if (Coach) Coach.DropCustom(); if (paint.id != "") Swap(look.body, GreenBand, new Vector4(.15f, .30f), paint, default); }
            if (seat.id != "") Swap(look.seat, look.seatBand, look.seatGate, seat, look.region);
            if (seat.id != "" && host.IsBuiltIn) Swap("HRTC_Saloon_Far", look.seatBand, new Vector4(.55f, .65f), seat, default);      // the light interior seen through the windows from outside
        }

        void Swap(string material, Vector3 band, Vector4 gate, Scheme s, Vector4 region)
        {
            var copies = new Dictionary<Material, Material>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.StartsWith("Workshop_")) continue; var m = r.sharedMaterials; bool hit = false;
                for (int i = 0; i < m.Length; i++)
                {
                    if (!m[i] || m[i].name != material) continue; var was = m[i];
                    if (!copies.TryGetValue(was, out var now))
                    {
                        now = new Material(was) { name = material + " (workshop)" }; owned.Add(now); copies[was] = now; var t = was.HasProperty("_BaseMap") ? was.GetTexture("_BaseMap") : null;
                        if (t) { var n = Recolour(t, band, gate, s, region); if (n) { owned.Add(n); now.SetTexture("_BaseMap", n); } }
                        else { Color.RGBToHSV(was.GetColor("_BaseColor"), out _, out float sa, out float va); now.SetColor("_BaseColor", Color.HSVToRGB(s.hue / 360f, Mathf.Clamp01(sa * s.sat * 1.3f), Mathf.Clamp01(va * s.val * 1.6f))); }      // plain cloth colour
                    }
                    swapped.Add((r, i, was)); m[i] = now; hit = true;
                }
                if (hit) r.sharedMaterials = m;
            }
        }

        static Shader shader;
        /// <summary>A copy of an opaque texture with its colour band moved; GPU-compressed with mipmaps, no CPU copy kept (2048²: 2.7 MB).</summary>
        static Texture2D Recolour(Texture src, Vector3 band, Vector4 gate, Scheme s, Vector4 region)
        {
            if (!shader) shader = Resources.Load<Shader>("Workshop/Recolour"); if (!src || !shader || !shader.isSupported) return null;
            var m = new Material(shader); m.SetVector("_Band", band); m.SetVector("_Gate", gate); m.SetVector("_To", new Vector4(s.hue, s.sat, s.val)); m.SetVector("_Region", region);
            var rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); var prev = RenderTexture.active;
            Graphics.Blit(src, rt, m); RenderTexture.active = rt;
            var t = new Texture2D(src.width, src.height, TextureFormat.RGB24, true) { name = src.name + "_" + s.id, wrapMode = src.wrapMode, anisoLevel = Mathf.Max(1, src.anisoLevel), filterMode = src.filterMode };
            t.ReadPixels(new Rect(0, 0, src.width, src.height), 0, 0); RenderTexture.active = prev; RenderTexture.ReleaseTemporary(rt); Destroy(m);
            t.Apply(true); if (src.width >= 64 && src.height >= 64) t.Compress(false); t.Apply(false, true); return t;
        }
    }
}
