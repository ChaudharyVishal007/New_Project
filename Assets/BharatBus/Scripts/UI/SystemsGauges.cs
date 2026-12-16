using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// Air, fuel and coolant gauges (P3-04): a compact strip under the top-left speed card on screen, and a line on the
    /// cockpit's gear display (<see cref="cockpitText"/>). Display only: reads <see cref="BusSystems"/>.
    /// Values turn red past their warning thresholds. Refreshes 5 times a second.
    /// </summary>
    public class SystemsGauges : MonoBehaviour
    {
        public BusSystems systems;
        public TextMesh cockpitText;

        Font font; Image airFill, fuelFill, tempFill; Text airText, fuelText, tempText; float refreshT;
        static readonly Color Dark = new Color(0.06f, 0.09f, 0.08f, 0.82f), Ok = new Color(0.39f, 0.75f, 0.64f),
                              Warm = new Color(0.95f, 0.75f, 0.25f), Bad = new Color(0.9f, 0.3f, 0.25f), Cold = new Color(0.45f, 0.65f, 0.95f);

        /// <summary>The three on-screen readings, for tests: "AIR 8.0 bar | FUEL 70 % | TEMP 85 °C".</summary>
        public string Readout => airText ? $"{airText.text} | {fuelText.text} | {tempText.text}" : "";
        public Color AirColor => airText ? airText.color : Color.clear;

        void Start()
        {
            if (!systems) systems = FindFirstObjectByType<BusSystems>();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Build();
        }

        void Update()
        {
            refreshT -= Time.unscaledDeltaTime;
            if (refreshT > 0f || systems == null || systems.Model == null) return;
            refreshT = 0.2f;
            var m = systems.Model; var c = m.cfg;
            Set(airFill, airText, $"AIR {m.AirBar:0.0} bar", m.AirBar / 10f, m.LowAir ? Bad : Ok);
            Set(fuelFill, fuelText, $"FUEL {m.Fuel01 * 100f:0} %", m.Fuel01, m.LowFuel ? Bad : Ok);
            Set(tempFill, tempText, $"TEMP {m.CoolantC:0} °C", Mathf.InverseLerp(40f, 120f, m.CoolantC),
                m.Overheat ? Bad : m.CoolantC > c.overheatWarning - 8f ? Warm : m.CoolantC < c.thermostatOpen - 15f ? Cold : Ok);
            if (cockpitText)
            {
                string warn = m.LowAir ? "LOW AIR" : m.Overheat ? "OVERHEAT" : m.LowFuel ? "LOW FUEL" : "";   // second line: the box is narrow
                cockpitText.text = $"{m.AirBar:0.0} bar   {m.Fuel01 * 100f:0}%   {m.CoolantC:0}°C" + (warn.Length > 0 ? "\n" + warn : "");
                cockpitText.color = warn.Length > 0 ? new Color(1f, 0.45f, 0.35f) : new Color(0.55f, 0.85f, 1f);
            }
        }

        static void Set(Image fill, Text t, string s, float v, Color c) { t.text = s; t.color = c; fill.fillAmount = Mathf.Clamp01(v); fill.color = c; }

        void Build()
        {
            var cgo = new GameObject("GaugesCanvas", typeof(Canvas), typeof(CanvasScaler));
            cgo.transform.SetParent(transform, false);
            var canvas = cgo.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 11;   // just above the mobile dash (10)
            var sc = cgo.GetComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080); sc.matchWidthOrHeight = 1f;

            // strip under the speed card (card: 30..405 x 18..188 at 1920×1080)
            var strip = new GameObject("SystemsStrip", typeof(Image)).GetComponent<RectTransform>(); strip.SetParent(cgo.transform, false);
            strip.GetComponent<Image>().color = Dark; strip.GetComponent<Image>().raycastTarget = false;
            strip.anchorMin = strip.anchorMax = strip.pivot = new Vector2(0f, 1f); strip.anchoredPosition = new Vector2(30, -198); strip.sizeDelta = new Vector2(375, 108);
            Row(strip, 0, out airFill, out airText);
            Row(strip, 1, out fuelFill, out fuelText);
            Row(strip, 2, out tempFill, out tempText);
        }

        void Row(RectTransform parent, int i, out Image fill, out Text label)
        {
            float y = -10f - i * 32f;
            var t = new GameObject("Label", typeof(Text)).GetComponent<Text>(); t.transform.SetParent(parent, false);
            t.font = font; t.fontSize = 24; t.alignment = TextAnchor.MiddleLeft; t.raycastTarget = false; t.horizontalOverflow = HorizontalWrapMode.Overflow;
            var tr = t.rectTransform; tr.anchorMin = tr.anchorMax = tr.pivot = new Vector2(0f, 1f); tr.anchoredPosition = new Vector2(14, y); tr.sizeDelta = new Vector2(190, 28);
            var bg = new GameObject("Bar", typeof(Image)).GetComponent<Image>(); bg.transform.SetParent(parent, false);
            bg.color = new Color(1f, 1f, 1f, 0.14f); bg.raycastTarget = false;
            var br = bg.rectTransform; br.anchorMin = br.anchorMax = br.pivot = new Vector2(0f, 1f); br.anchoredPosition = new Vector2(205, y - 8f); br.sizeDelta = new Vector2(155, 12);
            fill = new GameObject("Fill", typeof(Image)).GetComponent<Image>(); fill.transform.SetParent(bg.transform, false);
            fill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
            fill.type = Image.Type.Filled; fill.fillMethod = Image.FillMethod.Horizontal; fill.raycastTarget = false;
            var fr = fill.rectTransform; fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one; fr.offsetMin = fr.offsetMax = Vector2.zero;
            label = t;
        }
    }
}
