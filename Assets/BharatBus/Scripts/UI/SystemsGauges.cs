using UnityEngine;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus
{
    /// <summary>
    /// The driving cluster, top left (P3-04; rebuilt on the UiKit design system in UI stage 7): speed, gear, the posted
    /// limit, RPM bar and gradient; lamps for the retarder, indicators / hazard, headlights and parking brake; and the
    /// air, fuel and coolant gauges. It replaces the scene's old dash card (MobileDash keeps running, hidden). Also writes
    /// a line on the cockpit's gear display (<see cref="cockpitText"/>). Display only: reads BusController, BusInput,
    /// BusLights, BusSystems and NavigationManager, never changes game state. Text 10×/s, the RPM bar every frame.
    /// Inside the safe area. Strings are English and hard-coded like the rest of the UI (no localisation system yet).
    /// </summary>
    public class SystemsGauges : MonoBehaviour
    {
        public BusSystems systems;
        public TextMesh cockpitText;

        BusController bus; BusLights lights; bool blinkOn;
        RectTransform airFill, fuelFill, tempFill, rpmFill; Text airText, fuelText, tempText, speedText, gearText, limitText, rpmText, slopeText;
        Lamp retarder, left, right, beam, parking; float refreshT;
        static UiTheme Th => UiTheme.Current;
        static readonly Color Alert = new Color(0.95f, 0.33f, 0.28f);   // gauge alarms: stronger than the theme's danger so a glance catches it

        /// <summary>The three gauge readings, for tests: "AIR 8.0 bar | FUEL 70 % | TEMP 85 °C".</summary>
        public string Readout => airText ? $"{airText.text} | {fuelText.text} | {tempText.text}" : "";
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
            if (!GetComponent<GearSelectorHud>()) gameObject.AddComponent<GearSelectorHud>();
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
                rpmText.text = $"{Mathf.RoundToInt(bus.Rpm):N0} rpm";
                float g = bus.SlopePercent;
                slopeText.text = Mathf.Abs(g) < 1f ? "level" : $"{(g < 0 ? "−" : "+")}{Mathf.Abs(g):0} % {(g < 0 ? "downhill" : "uphill")}";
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
            Set(airFill, airText, $"AIR {m.AirBar:0.0} bar", m.AirBar / 10f, m.LowAir ? Alert : t.accent);
            Set(fuelFill, fuelText, $"FUEL {m.Fuel01 * 100f:0} %", m.Fuel01, m.LowFuel ? Alert : t.accent);
            Set(tempFill, tempText, $"TEMP {m.CoolantC:0} °C", Mathf.InverseLerp(40f, 120f, m.CoolantC),
                m.Overheat ? Alert : m.CoolantC > c.overheatWarning - 8f ? t.warning : m.CoolantC < c.thermostatOpen - 15f ? new Color(0.45f, 0.65f, 0.95f) : t.accent);
            if (cockpitText)
            {
                string warn = m.LowAir ? "LOW AIR" : m.Overheat ? "OVERHEAT" : m.LowFuel ? "LOW FUEL" : "";   // second line: the box is narrow
                cockpitText.text = $"{m.AirBar:0.0} bar   {m.Fuel01 * 100f:0}%   {m.CoolantC:0}°C" + (warn.Length > 0 ? "\n" + warn : "");
                cockpitText.color = warn.Length > 0 ? new Color(1f, 0.45f, 0.35f) : new Color(0.55f, 0.85f, 1f);
            }
        }

        static void Set(RectTransform fill, Text label, string s, float v, Color c)
        {
            label.text = s; label.color = c == Th.accent ? Th.text2 : c;
            fill.anchorMax = new Vector2(Mathf.Clamp01(v), 1f); fill.GetComponent<Image>().color = c;
        }

        /// <summary>A lamp: dim when off, mint (or its own colour) when on.</summary>
        class Lamp
        {
            public Image bg; public Graphic fg; public Color onColor; public bool on = true;
            public void Set(bool v)
            {
                if (v == on) return; on = v; var t = Th;
                bg.color = v ? new Color(onColor.r, onColor.g, onColor.b, 0.18f) : t.slate;
                fg.color = v ? onColor : new Color(t.text3.r, t.text3.g, t.text3.b, 0.55f);
            }
        }

        Lamp TextLamp(Transform row, string name, string label, float width, Color on)
        {
            var bg = UiKit.Shape(row, name, Th.slate, Th.radiusControl); UiKit.Size(bg, width, 48, width < 0 ? 1 : -1);
            var l = UiKit.Label(bg.transform, label, TextStyle.Caption, null, TextAnchor.MiddleCenter); l.fontStyle = FontStyle.Bold; UiKit.Fill(l.rectTransform, 4, 0, 4, 0);
            var lamp = new Lamp { bg = bg, fg = l, onColor = on }; lamp.Set(false); return lamp;
        }

        Lamp ArrowLamp(Transform row, string name, bool pointLeft, Color on)
        {
            var bg = UiKit.Shape(row, name, Th.slate, Th.radiusControl); UiKit.Size(bg, 48, 48);
            var a = new GameObject("Arrow", typeof(RectTransform), typeof(UiLine)).GetComponent<UiLine>(); a.transform.SetParent(bg.transform, false);
            UiKit.Fill(a.rectTransform, 14, 12, 14, 12); a.thickness = 5f; a.raycastTarget = false;
            a.SetPoints(pointLeft ? new[] { new Vector2(0.85f, 1f), new Vector2(0.15f, 0.5f), new Vector2(0.85f, 0f) } : new[] { new Vector2(0.15f, 1f), new Vector2(0.85f, 0.5f), new Vector2(0.15f, 0f) });
            var lamp = new Lamp { bg = bg, fg = a, onColor = on }; lamp.Set(false); return lamp;
        }

        void Build()
        {
            var t = Th;
            var canvas = UiKit.Canvas(transform, "GaugesCanvas", 11, out var safe);   // just above the touch controls (10)
            canvas.GetComponent<GraphicRaycaster>().enabled = false;                   // display only: never eats a touch
            var card = UiKit.Panel(safe, PanelStyle.Glass, "Cluster"); var cr = card.rectTransform;
            UiKit.Place(cr, new Vector2(0, 1), new Vector2(400, 0), new Vector2(36, -28));
            var edge = UiKit.Shape(card.transform, "Border", t.lineStrong, t.radiusSheet, 1); UiKit.Fill(edge.rectTransform); edge.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            UiKit.Column(cr, 12, new RectOffset(26, 26, 20, 22));

            // speed and gear
            var top = UiKit.Rect(card.transform, "Speed"); UiKit.Size(top, -1, 92);
            speedText = UiKit.Label(top, "0", TextStyle.Hero, null, TextAnchor.LowerLeft); speedText.font = t.DisplayBoldFont; speedText.fontSize = 96; speedText.lineSpacing = 0.8f;
            UiKit.Place(speedText.rectTransform, new Vector2(0, 0), new Vector2(170, 104), new Vector2(0, -8));
            speedText.alignment = TextAnchor.LowerRight;
            var unit = UiKit.Label(top, "km/h", TextStyle.Body, t.text2, TextAnchor.LowerLeft); UiKit.Place(unit.rectTransform, new Vector2(0, 0), new Vector2(80, 30), new Vector2(178, 6));
            gearText = UiKit.Label(top, "D1", TextStyle.Display, t.accent, TextAnchor.UpperRight); gearText.font = t.DisplayBoldFont; gearText.fontSize = 56;
            UiKit.Place(gearText.rectTransform, new Vector2(1, 1), new Vector2(110, 60), new Vector2(0, 0));
            limitText = UiKit.Label(top, "", TextStyle.Caption, null, TextAnchor.LowerRight); UiKit.Place(limitText.rectTransform, new Vector2(1, 0), new Vector2(120, 24), new Vector2(0, 2));

            // rpm and gradient
            var track = UiKit.Shape(card.transform, "Rpm", t.lineStrong, 4); UiKit.Size(track, -1, 8);
            var rf = UiKit.Shape(track.transform, "Fill", t.text, 4); rpmFill = rf.rectTransform; rpmFill.anchorMin = Vector2.zero; rpmFill.anchorMax = new Vector2(0, 1); rpmFill.offsetMin = rpmFill.offsetMax = Vector2.zero;
            var rr = UiKit.Rect(card.transform, "RpmLine"); UiKit.Size(rr, -1, 22);
            rpmText = UiKit.Label(rr, "", TextStyle.Caption); UiKit.Fill(rpmText.rectTransform);
            slopeText = UiKit.Label(rr, "", TextStyle.Caption, null, TextAnchor.MiddleRight); UiKit.Fill(slopeText.rectTransform);

            // lamps
            var lamps = UiKit.Rect(card.transform, "Lamps"); UiKit.Row(lamps, 8); UiKit.Size(lamps, -1, 48);
            retarder = TextLamp(lamps, "Retarder", "RETARDER", -1, t.accent);
            left = ArrowLamp(lamps, "IndicatorLeft", true, t.accent); right = ArrowLamp(lamps, "IndicatorRight", false, t.accent);
            beam = TextLamp(lamps, "Headlights", "LIGHTS", 76, t.accent);
            parking = TextLamp(lamps, "ParkingBrake", "P", 48, t.danger);

            // air, fuel, coolant
            var gauges = UiKit.Rect(card.transform, "Systems"); UiKit.Row(gauges, 12, null, TextAnchor.UpperLeft, true); UiKit.Size(gauges, -1, 36);
            Gauge(gauges, "Air", out airFill, out airText); Gauge(gauges, "Fuel", out fuelFill, out fuelText); Gauge(gauges, "Temp", out tempFill, out tempText);
        }

        void Gauge(Transform row, string name, out RectTransform fill, out Text label)
        {
            var t = Th; var col = UiKit.Rect(row, name); UiKit.Column(col, 6); UiKit.Size(col, -1, 36, 1);
            label = UiKit.Label(col, "", TextStyle.Caption); label.horizontalOverflow = HorizontalWrapMode.Overflow; UiKit.Size(label, -1, 22);
            var track = UiKit.Shape(col, "Bar", t.lineStrong, 3); UiKit.Size(track, -1, 6);
            var f = UiKit.Shape(track.transform, "Fill", t.accent, 3); fill = f.rectTransform; fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
        }
    }
}
