using UnityEngine;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus
{
    /// <summary>
    /// The driving cluster, top left (P3-04; rebuilt on the UiKit design system in UI stage 7): speed, gear, the posted
    /// limit, RPM bar and fuel; the gradient, lamps (retarder, indicators / hazard, headlights, parking brake) and the air and
    /// coolant gauges show only while they are on or need attention (compact layout, 2026-12-23). It replaces the scene's old dash card (MobileDash keeps running, hidden). Also writes
    /// a line on the cockpit's gear display (<see cref="cockpitText"/>). Display only: reads BusController, BusInput,
    /// BusLights, BusSystems and NavigationManager, never changes game state. Text 10×/s, the RPM bar every frame.
    /// Inside the safe area. Strings are English and hard-coded like the rest of the UI (no localisation system yet).
    /// </summary>
    public class SystemsGauges : MonoBehaviour
    {
        public BusSystems systems;
        public TextMesh cockpitText;

        BusController bus; BusLights lights; bool blinkOn;
        RectTransform rpmFill; Text airText, fuelText, tempText, speedText, gearText, limitText, slopeText; Image airIcon, fuelIcon, tempIcon; string readAir = "", readFuel = "", readTemp = "";
        Lamp retarder, left, right, beam, parking; float refreshT;
        static UiTheme Th => UiTheme.Current;
        static readonly Color Alert = new Color(0.95f, 0.33f, 0.28f);   // gauge alarms: stronger than the theme's danger so a glance catches it

        /// <summary>The three gauge readings, for tests: "AIR 8.0 bar | FUEL 70 % | TEMP 85 °C".</summary>
        public string Readout => airText ? $"{readAir} | {readFuel} | {readTemp}" : "";
        public Color AirColor => airText ? airText.color : Color.clear;
        /// <summary>For tests: speed, gear and the lamps that are lit, e.g. "46 | D3 | RETARDER LIGHTS".</summary>
        public string ClusterText => speedText ? $"{speedText.text} | {gearText.text} | {string.Join(" ", Lit())}".TrimEnd() : "";

        System.Collections.Generic.IEnumerable<string> Lit()
        {
            if (retarder != null && retarder.on) yield return "RETARDER";
            if (left != null && left.on) yield return "LEFT";
            if (right != null && right.on) yield return "RIGHT";
            if (beam != null && beam.on) yield return "LIGHTS";
            if (parking != null && parking.on) yield return "PARK";
        }

        void Start()
        {
            if (!systems) systems = FindFirstObjectByType<BusSystems>();
            bus = FindFirstObjectByType<BusController>();
            lights = bus ? bus.GetComponent<BusLights>() : FindFirstObjectByType<BusLights>();
            if (lights) lights.OnBlink += Blink;
            // the old scene dash card is replaced by this cluster (its MobileDash keeps the toast banner)
            var dash = FindFirstObjectByType<MobileDash>();
            if (dash && dash.speedText) { var card = dash.speedText.transform.parent; if (card && card.name == "Dash") card.gameObject.SetActive(false); }
            Build();
        }

        void OnDestroy() { if (lights) lights.OnBlink -= Blink; }
        void Blink(bool on) => blinkOn = on;

        void Update()
        {
            if (bus && rpmFill) rpmFill.anchorMax = new Vector2(Mathf.Lerp(rpmFill.anchorMax.x, Mathf.Clamp01(bus.Rpm01), Mathf.Clamp01(Time.unscaledDeltaTime * 12f)), 1f);
            refreshT -= Time.unscaledDeltaTime;
            if (refreshT > 0f) return;
            refreshT = 0.1f;
            var t = Th;
            if (bus)
            {
                speedText.text = Mathf.RoundToInt(bus.SpeedKmh).ToString();
                gearText.text = bus.Neutral ? "N" : bus.Reverse ? "R" : bus.Gear == 0 ? "N" : "D" + bus.Gear;
                gearText.color = bus.Reverse ? t.warning : t.accent;
                float g = bus.SlopePercent;
                bool steep = Mathf.Abs(g) >= 4f; if (slopeText.gameObject.activeSelf != steep) slopeText.gameObject.SetActive(steep); if (steep) slopeText.text = $"{(g < 0 ? "↓" : "↑")} {Mathf.Abs(g):0} %";
                retarder.Set(bus.RetarderOn);
                var inp = BusInput.I; parking.Set(inp && inp.Handbrake);
            }
            var nav = NavigationManager.I;
            int lim = nav ? nav.SpeedLimitKmh : 0;
            limitText.text = lim > 0 ? $"limit {lim}" : "";
            limitText.color = lim > 0 && bus && bus.SpeedKmh > lim + 2f ? t.danger : t.text3;
            if (lights)
            {
                bool hz = lights.Hazard;
                left.Set((lights.Indicator < 0 || hz) && blinkOn); right.Set((lights.Indicator > 0 || hz) && blinkOn);
                beam.Set(lights.HeadlightsOn);
            }

            if (systems == null || systems.Model == null) return;
            var m = systems.Model; var c = m.cfg;
            // fuel always; air and coolant only when they need attention, so the panel stays small
            readAir = $"AIR {m.AirBar:0.0} bar"; readFuel = $"FUEL {m.Fuel01 * 100f:0} %"; readTemp = $"TEMP {m.CoolantC:0} °C";
            Set(airIcon, airText, $"{m.AirBar:0.0} bar", m.LowAir ? Alert : t.warning, m.LowAir || m.AirBar < AirNotice);
            Set(fuelIcon, fuelText, $"{m.Fuel01 * 100f:0} %", m.LowFuel ? Alert : t.text2, true);
            Set(tempIcon, tempText, $"{m.CoolantC:0} °C", m.Overheat ? Alert : t.warning, m.Overheat || m.CoolantC > c.overheatWarning - 8f);
            if (cockpitText)
            {
                string warn = m.LowAir ? "LOW AIR" : m.Overheat ? "OVERHEAT" : m.LowFuel ? "LOW FUEL" : "";   // second line: the box is narrow
                cockpitText.text = $"{m.AirBar:0.0} bar   {m.Fuel01 * 100f:0}%   {m.CoolantC:0}°C" + (warn.Length > 0 ? "\n" + warn : "");
                cockpitText.color = warn.Length > 0 ? new Color(1f, 0.45f, 0.35f) : new Color(0.55f, 0.85f, 1f);
            }
        }

        const float AirNotice = 6f;      // bar: below this the pressure shows (amber) before the low-air alarm (red)

        static void Set(Image icon, Text label, string s, Color c, bool show)
        {
            label.text = s; label.color = icon.color = c;
            if (label.gameObject.activeSelf != show) { label.gameObject.SetActive(show); icon.gameObject.SetActive(show); }
        }

        /// <summary>A lamp: on screen only while it is on.</summary>
        class Lamp
        {
            public Graphic fg; public bool on = true;
            public void Set(bool v) { if (v == on) return; on = v; fg.gameObject.SetActive(v); }
        }

        static Lamp IconLamp(Transform row, string name, string symbol, Color c)
        { var lamp = new Lamp { fg = HudSprites.Symbol(row, name, symbol, 44, c) }; lamp.Set(false); return lamp; }

        void Build()
        {
            var t = Th;
            var canvas = UiKit.Canvas(transform, "GaugesCanvas", 11, out var safe);   // just above the touch controls (10)
            canvas.GetComponent<GraphicRaycaster>().enabled = false;                   // display only: never eats a touch
            var card = UiKit.Panel(safe, PanelStyle.Glass, "Cluster"); var cr = card.rectTransform; card.color = new Color(t.charcoal.r, t.charcoal.g, t.charcoal.b, 0.62f);
            UiKit.Place(cr, new Vector2(0, 1), new Vector2(330, 0), new Vector2(36, -28)); HudZonePlace.Set(cr, Vector2.one, new Vector2(-412, -28), new Vector2(0, 1), new Vector2(36, -28), new Vector2(-28, -28));
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            UiKit.Column(cr, 6, new RectOffset(20, 20, 10, 8));

            // speed, gear and the posted limit
            var top = UiKit.Rect(card.transform, "Speed"); UiKit.Size(top, -1, 72);
            speedText = UiKit.Label(top, "0", TextStyle.Hero, null, TextAnchor.LowerRight); speedText.font = t.DisplayBoldFont; speedText.fontSize = 78; speedText.lineSpacing = 0.8f;
            UiKit.Place(speedText.rectTransform, new Vector2(0, 0), new Vector2(122, 86), new Vector2(0, -8));
            var unit = UiKit.Label(top, "km/h", TextStyle.Caption, t.text2, TextAnchor.LowerLeft); UiKit.Place(unit.rectTransform, new Vector2(0, 0), new Vector2(70, 26), new Vector2(130, 4));
            gearText = UiKit.Label(top, "D1", TextStyle.Display, t.accent, TextAnchor.UpperRight); gearText.font = t.DisplayBoldFont; gearText.fontSize = 44;
            UiKit.Place(gearText.rectTransform, new Vector2(1, 1), new Vector2(90, 48), new Vector2(0, 2));
            limitText = UiKit.Label(top, "", TextStyle.Caption, null, TextAnchor.LowerRight); UiKit.Place(limitText.rectTransform, new Vector2(1, 0), new Vector2(110, 22), new Vector2(0, 2));

            var track = UiKit.Shape(card.transform, "Rpm", t.lineStrong, 3); UiKit.Size(track, -1, 6);
            var rf = UiKit.Shape(track.transform, "Fill", t.accent, 3); rpmFill = rf.rectTransform; rpmFill.anchorMin = Vector2.zero; rpmFill.anchorMax = new Vector2(0, 1); rpmFill.offsetMin = rpmFill.offsetMax = Vector2.zero;

            // one line: fuel, then only what is on or needs attention
            var row = UiKit.Rect(card.transform, "Status"); UiKit.Row(row, 2); UiKit.Size(row, -1, 40);
            Gauge(row, "Fuel", "fuel", out fuelIcon, out fuelText, 58); Gauge(row, "Air", "airgauge", out airIcon, out airText, 70); Gauge(row, "Temp", "temp", out tempIcon, out tempText, 62);
            slopeText = UiKit.Label(row, "", TextStyle.Caption, t.text2); slopeText.fontStyle = FontStyle.Bold; UiKit.Size(slopeText, 62, 40); slopeText.gameObject.SetActive(false);
            left = IconLamp(row, "IndicatorLeft", "left", t.accent); right = IconLamp(row, "IndicatorRight", "right", t.accent);
            beam = IconLamp(row, "Headlights", "lights", t.accent); parking = IconLamp(row, "ParkingBrake", "park", t.danger);
            var rt = UiKit.Label(row, "RET", TextStyle.Caption, t.accent, TextAnchor.MiddleCenter); rt.name = "Retarder"; rt.fontStyle = FontStyle.Bold; UiKit.Size(rt, 44, 40); retarder = new Lamp { fg = rt }; retarder.Set(false);
        }

        static void Gauge(Transform row, string name, string symbol, out Image icon, out Text label, float width)
        {
            icon = HudSprites.Symbol(row, name + "Icon", symbol, 40, Th.text2);
            label = UiKit.Label(row, "", TextStyle.Caption); label.name = name; label.fontStyle = FontStyle.Bold; label.horizontalOverflow = HorizontalWrapMode.Overflow; UiKit.Size(label, width, 40);
        }
    }
}
