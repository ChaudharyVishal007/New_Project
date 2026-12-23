using System.Collections.Generic;
using UnityEngine;

namespace BharatBus.Mods
{
    /// <summary>What the garage workshop offers and where it goes on each bus. All parts are our own models and artwork, all free.</summary>
    public static class WorkshopCatalogue
    {
        public enum Category { Wheels, Lamps, Led, Stickers, Decoration, Paint, Seats, Horn }
        public static readonly string[] CategoryNames = { "Wheels", "Lamps", "LED lights", "Stickers", "Decoration", "Paint", "Seats", "Horn" };

        /// <summary>One part. Parts that share a slot replace each other.</summary>
        public class Item { public string id, name, note, slot, thumb; public Category category; }
        static Item I(Category c, string id, string slot, string name, string note, string thumb = null) => new Item { category = c, id = id, slot = slot, name = name, note = note, thumb = thumb ?? id };

        public static readonly Item[] Items =
        {
            I(Category.Wheels, "Wheel_AlloyTen", "wheel", "Ten-spoke alloy", "Brushed metal look"),
            I(Category.Wheels, "Wheel_AlloyBlack", "wheel", "Black split-spoke alloy", "Gloss black, six pairs"),
            I(Category.Wheels, "Wheel_ChromeCap", "wheel", "Chrome wheel cap", "Nut covers and a red ring"),
            I(Category.Wheels, "Tyre_Letters", "tyre", "White tyre letters", "HIMACHAL on the side wall"),
            I(Category.Wheels, "Tyre_RingWhite", "tyre", "White tyre ring", "Painted side wall"),
            I(Category.Wheels, "Tyre_RingRed", "tyre", "Red tyre ring", "Painted side wall"),
            I(Category.Wheels, "Tyre_RingYellow", "tyre", "Yellow and white rings", "Painted side wall"),
            I(Category.Lamps, "Lamp_FogYellow", "fog", "Yellow fog lamps", "Light up with the fog switch"),
            I(Category.Lamps, "Lamp_FogWhite", "fog", "White driving lamps", "Light up with the fog switch"),
            I(Category.Lamps, "Lamp_RoofBar", "bar", "Roof light bar", "Lights up with high beam"),
            I(Category.Lamps, "Lamp_Marker", "marker", "Roof marker lamps", "Amber, on with the side lamps"),
            I(Category.Lamps, "Lamp_Beacon", "beacon", "Rotating beacons", "Amber pair, on with the side lamps"),
            I(Category.Lamps, "Guard_Chrome", "guard", "Chrome front guard", "Polished tube"),
            I(Category.Led, "Led_Side", "ledside", "Side strips", "Along the skirt, both sides"),
            I(Category.Led, "Led_Front", "ledfront", "Windscreen frame", "Around the front glass"),
            I(Category.Led, "Led_Rear", "ledrear", "Rear window frame", "Around the back glass"),
            I(Category.Led, "Led_Under", "ledunder", "Underbody glow", "Light on the road under the bus"),
            I(Category.Stickers, "St_Mahadev", "screen", "Mahadev windscreen band", "With two tridents"),
            I(Category.Stickers, "St_MataScreen", "screen", "Jai Mata Di on the windscreen", "Gold letters", "St_Mata"),
            I(Category.Stickers, "St_Trishul", "side", "Trident and damru", "Both sides, near the back"),
            I(Category.Stickers, "St_Hills", "hills", "Dhauladhar hill line", "Both sides, between the wheels"),
            I(Category.Stickers, "St_Om", "rear", "Om in the sun", "On the back"),
            I(Category.Stickers, "St_Devbhoomi", "rearword", "Devbhoomi Himachal", "On the back"),
            I(Category.Stickers, "St_Mata", "rearword", "Jai Mata Di", "On the back"),
            I(Category.Decoration, "Decor_Garland", "garland", "Marigold garland", "Across the front"),
            I(Category.Decoration, "Decor_NazarBattu", "nazar", "Lemon and chillies", "Hung in the middle of the front"),
            I(Category.Decoration, "Decor_Paranda", "paranda", "Tassels", "On both front corners"),
            I(Category.Decoration, "Decor_DashTrishul", "dash", "Dashboard trident", "Brass, seen from the driver's seat"),
        };
        public static Item Find(string id) { foreach (var i in Items) if (i.id == id) return i; return null; }

        /// <summary>Steering-wheel horns a bus can have (Resources/Workshop/Horns). All are cut from one real recording of a truck air horn
        /// (Freesound 174819, CC0; Tools/Audio/build_workshop_horns.py): the deep one lowered in pitch, the other two made from it. Empty id = the bus's own.</summary>
        public static readonly (string id, string name, string note)[] Horns =
        {
            ("", "Factory horn", "The horn the bus came with"), ("Horn_WsDeep", "Deep air horn", "Low and long, a real truck horn"),
            ("Horn_WsTwoTone", "Two-tone horn", "Two notes together"), ("Horn_WsMusical", "Musical pressure horn", "Six notes, again and again"),
        };

        public static readonly (string name, Color c)[] LedColours =
        {
            ("White", new Color(1f, 0.97f, 0.9f)), ("Amber", new Color(1f, 0.45f, 0.03f)), ("Red", new Color(1f, 0.03f, 0.03f)), ("Green", new Color(0.05f, 1f, 0.2f)),
            ("Blue", new Color(0.05f, 0.25f, 1f)), ("Purple", new Color(0.55f, 0.08f, 1f)), ("Pink", new Color(1f, 0.1f, 0.5f)), ("Rainbow", Color.white),
        };
        public static readonly string[] LedModes = { "Off", "Steady", "Moving" };

        /// <summary>Sticker cells in the 2048 × 1024 sheet: x, y from the top, width, height (Tools/Blender/workshop_stickers.py CELLS).</summary>
        public static readonly Dictionary<string, Rect> Cells = new Dictionary<string, Rect>
        {
            ["St_Mahadev"] = new Rect(0, 0, 2048, 256), ["St_Trishul"] = new Rect(0, 256, 512, 512), ["St_Om"] = new Rect(512, 256, 512, 512),
            ["St_Mata"] = new Rect(1024, 256, 1024, 256), ["St_MataScreen"] = new Rect(1024, 256, 1024, 256), ["St_Devbhoomi"] = new Rect(1024, 512, 1024, 256), ["St_Hills"] = new Rect(0, 768, 2048, 256),
        };

        /// <summary>Mounting places of one bus in metres (vehicle frame), read off its own straight-on views. Depth comes from <see cref="WorkshopSurface"/>.</summary>
        public class Mounts
        {
            public float bandY, bandW;                       // windscreen band: centre height, width
            public Vector3 fog;                              // x (half spacing), y; z unused
            public float guardY, tasselX = 1.05f, hangY = 0.52f, garlandY;
            public Vector3 bar; public bool barFixedY;       // y used only with barFixedY (on a destination board), else roof height
            public float[] markerX; public float markerZ; public Vector2 beacon;      // beacon: half spacing, z
            public Vector3 sideZYH, hillsZYL;                // trident: z, y, height; hill line: z, y, length
            public Vector3 omXYS, wordXYW;
            public float ledSideY; public Vector2 ledSideZ; public Vector3 ledFront, ledRear;      // frames: half width, bottom, top
            public float wheelOut;                           // how much further out the wheels sit than on the other buses
            public float half, length;                       // body half width, length
        }
        static readonly float[] FiveAcross = { -0.8f, -0.4f, 0f, 0.4f, 0.8f };
        public static readonly Dictionary<string, Mounts> Buses = new Dictionary<string, Mounts>
        {
            [ModSchema.BuiltInId] = new Mounts { half = 1.30f, length = 12.2f, bandY = 2.90f, bandW = 2.1f, fog = new Vector3(0.62f, 0.52f), guardY = 0.22f, garlandY = 1.36f, bar = new Vector3(0, 0, 4.4f), markerX = FiveAcross, markerZ = 5.0f, beacon = new Vector2(0.55f, 3.7f),
                sideZYH = new Vector3(-4.3f, 1.25f, 0.95f), hillsZYL = new Vector3(0.35f, 0.72f, 4.2f), omXYS = new Vector3(0, 0.98f, 0.42f), wordXYW = new Vector3(0, 3.02f, 1.5f), ledSideY = 0.36f, ledSideZ = new Vector2(-5.6f, 5.2f), ledFront = new Vector3(1.08f, 1.47f, 3.06f), ledRear = new Vector3(1.0f, 2.72f, 3.36f) },
            ["hill_ordinary"] = new Mounts { half = 1.25f, length = 7.8f, bandY = 2.52f, bandW = 2.1f, fog = new Vector3(0.55f, 0.62f), guardY = 0.36f, garlandY = 1.45f, bar = new Vector3(0, 3.12f, 3.34f), barFixedY = true, markerX = new[] { -1.02f, -0.86f, 0.86f, 1.02f }, markerZ = 3.35f, beacon = new Vector2(0.88f, 2.8f),
                sideZYH = new Vector3(-2.95f, 1.30f, 0.75f), hillsZYL = new Vector3(0.5f, 0.82f, 2.8f), omXYS = new Vector3(0.68f, 1.24f, 0.40f), wordXYW = new Vector3(0.15f, 1.70f, 1.1f), ledSideY = 0.53f, ledSideZ = new Vector2(-3.7f, 3.5f), ledFront = new Vector3(1.10f, 1.50f, 2.68f), ledRear = new Vector3(1.0f, 1.85f, 2.53f) },
            ["shimla_ordinary"] = new Mounts { half = 1.25f, length = 8.0f, bandY = 2.56f, bandW = 2.1f, fog = new Vector3(0.62f, 0.74f), guardY = 0.42f, garlandY = 1.66f, bar = new Vector3(0, 0, 3.25f), markerX = FiveAcross, markerZ = 3.55f, beacon = new Vector2(0.80f, 2.7f),
                sideZYH = new Vector3(-2.95f, 1.35f, 0.75f), hillsZYL = new Vector3(0.45f, 0.80f, 2.4f), omXYS = new Vector3(0, 1.18f, 0.42f), wordXYW = new Vector3(0.15f, 1.58f, 1.05f), ledSideY = 0.53f, ledSideZ = new Vector2(-3.8f, 3.6f), ledFront = new Vector3(1.10f, 1.75f, 2.70f), ledRear = new Vector3(1.03f, 1.75f, 2.68f) },
            ["hill_midi"] = new Mounts { wheelOut = 0.066f, half = 1.23f, length = 9.0f, bandY = 2.53f, bandW = 2.1f, fog = new Vector3(0.5f, 0.65f), guardY = 0.37f, garlandY = 1.42f, bar = new Vector3(0, 0, 3.9f), markerX = FiveAcross, markerZ = 4.2f, beacon = new Vector2(0.75f, 3.3f),
                sideZYH = new Vector3(-3.55f, 1.25f, 0.75f), hillsZYL = new Vector3(0.3f, 0.98f, 3.0f), omXYS = new Vector3(0, 1.22f, 0.42f), wordXYW = new Vector3(0, 1.66f, 1.2f), ledSideY = 0.69f, ledSideZ = new Vector2(-4.3f, 4.2f), ledFront = new Vector3(1.10f, 1.50f, 2.66f), ledRear = new Vector3(1.0f, 1.85f, 2.74f) },
        };
    }

    /// <summary>The measured outer skin of a built-in bus (baked by WorkshopBuilder into Resources/Workshop/surfaces.json): stickers and
    /// strips follow it, so nothing floats or sinks in.</summary>
    [System.Serializable]
    public class WorkshopSurface
    {
        public const float Step = 0.1f, StepZ = 0.2f, X0 = -1.3f, Y0 = 0.2f, Z0 = -6.2f; public const int NX = 27, NY = 36, NZ = 63;
        public string id; public Vector3 dash;
        public int[] front, rear, left, right, roof;      // millimetres
        [System.Serializable] public class File { public List<WorkshopSurface> buses = new List<WorkshopSurface>(); }
        static File file;
        public static WorkshopSurface Of(string id)
        {
            if (file == null) { var t = Resources.Load<TextAsset>("Workshop/surfaces"); file = t ? JsonUtility.FromJson<File>(t.text) : new File(); }
            foreach (var b in file.buses) if (b.id == id) return b; return null;
        }
        public static void Forget() => file = null;
        static float At(int[] g, int nu, float u, float v)
        {
            int nv = g.Length / nu; u = Mathf.Clamp(u, 0, nu - 1.001f); v = Mathf.Clamp(v, 0, nv - 1.001f); int i = (int)u, j = (int)v; float a = u - i, b = v - j;
            return ((g[j * nu + i] * (1 - a) + g[j * nu + i + 1] * a) * (1 - b) + (g[(j + 1) * nu + i] * (1 - a) + g[(j + 1) * nu + i + 1] * a) * b) * 0.001f;
        }
        public float FrontZ(float x, float y) => At(front, NX, (x - X0) / Step, (y - Y0) / Step);
        public float RearZ(float x, float y) => At(rear, NX, (x - X0) / Step, (y - Y0) / Step);
        public float SideX(bool rightSide, float z, float y) => At(rightSide ? right : left, NZ, (z - Z0) / StepZ, (y - Y0) / Step);
        public float RoofY(float x, float z) => At(roof, NX, (x - X0) / Step, (z - Z0) / StepZ);
    }
}
