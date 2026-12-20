using UnityEngine;

namespace BharatBus.UI
{
    /// <summary>
    /// The one source of interface style (Docs/UI_UX_AUDIT.md §4, approved 2026-12-20): colours, fonts, type sizes,
    /// spacing, radii, touch size and motion. Sizes are canvas units at the 1920 × 1080 reference (<see cref="UiKit"/>
    /// canvases match height), so 20 = 20 px on a 1080-pixel-high screen; <see cref="BharatBus.UiScale"/> multiplies them.
    /// Loaded from Resources/UI/UiTheme; when that asset is missing the defaults below are used, so code never breaks.
    /// </summary>
    [CreateAssetMenu(menuName = "Bharat Bus/UI Theme", fileName = "UiTheme")]
    public class UiTheme : ScriptableObject
    {
        [Header("Colours (sRGB)")]
        public Color charcoal = Hex(0x0E1112);   // bg-0: page ground, modal scrim base
        public Color graphite = Hex(0x171B1D);   // bg-1: panels
        public Color slate = Hex(0x20272A);      // bg-2: raised controls, cards
        public Color line = Hex(0x2E3639);       // dividers
        public Color lineStrong = Hex(0x3E484C); // control borders, slider tracks
        public Color text = Hex(0xF2EEE6);       // warm white, 15.0:1 on graphite
        public Color text2 = Hex(0xB4B9B8);      // silver, 8.7:1
        public Color text3 = Hex(0x8D9493);      // mist, 5.6:1 (captions only)
        public Color accent = Hex(0x4FC7A8);     // Himsuta mint; primary fill with charcoal text (9.1:1)
        public Color gold = Hex(0xD6A84A);       // progression only (level, best score)
        public Color danger = Hex(0xE06A5A);     // destructive actions, alerts
        public Color warning = Hex(0xE8A33D);    // cautions

        [Header("Fonts (SIL OFL, Assets/BharatBus/Fonts)")]
        public Font display;       // Barlow Condensed SemiBold: names, numbers, headings
        public Font displayBold;   // Barlow Condensed Bold: hero titles, primary actions
        public Font body;          // Inter: reading text

        [Header("Type sizes (canvas units at 1080 p)")]
        public int sizeHero = 84, sizeDisplay = 64, sizeH1 = 40, sizeH2 = 30, sizeH3 = 24, sizeBody = 20, sizeLabel = 17, sizeCaption = 16;

        [Header("Layout")]
        public float[] space = { 4, 8, 12, 16, 24, 32, 48, 64 };
        public int radiusControl = 6, radiusCard = 10, radiusSheet = 16;
        public float touch = 88f;          // minimum touch target (≈ 9 mm on a phone)
        public float controlHeight = 80f;  // secondary buttons, rows

        [Header("Motion (seconds, unscaled time)")]
        public float pressTime = 0.12f, selectTime = 0.2f, screenTime = 0.28f;

        public static Color Hex(int rgb, float a = 1f) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a);

        static UiTheme current;
        /// <summary>The theme in use: Resources/UI/UiTheme, else a default instance (fonts fall back to the built-in font).</summary>
        public static UiTheme Current
        {
            get
            {
                if (current) return current;
                current = Resources.Load<UiTheme>("UI/UiTheme");
                if (!current) { current = CreateInstance<UiTheme>(); current.name = "UiTheme (defaults)"; current.hideFlags = HideFlags.DontSave; }
                return current;
            }
        }

        /// <summary>Use a specific theme (tests); null returns to the loaded one.</summary>
        public static void Override(UiTheme t) { current = t; }

        static Font builtin;
        static Font Builtin => builtin ? builtin : (builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
        public Font DisplayFont => display ? display : Builtin;
        public Font DisplayBoldFont => displayBold ? displayBold : DisplayFont;
        public Font BodyFont => body ? body : Builtin;

        /// <summary>Reduced motion (accessibility): animations become instant state changes. Per device.</summary>
        public static bool ReducedMotion
        {
            get => PlayerPrefs.GetInt("bharatbus_reduced_motion", 0) == 1;
            set { PlayerPrefs.SetInt("bharatbus_reduced_motion", value ? 1 : 0); PlayerPrefs.Save(); }
        }
    }
}
