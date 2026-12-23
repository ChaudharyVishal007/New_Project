using Unity.Profiling;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// Bus navigation display (Android landscape, 1920×1080 reference, legible at 720p):
    ///   top centre      – next-maneuver card (icon, distance, instruction, road)
    ///   bottom centre   – destination, remaining distance, ETA, progress, current road, next stop
    ///   top left        – under the speed panel: heading-up mini-map with elevation/gradient and road-name pills (tap → full map)
    ///   full map        – whole route, stops, junctions, names, zoom / recenter / north-up, elevation profile
    ///   trip complete   – distance, duration, average speed, stops completed
    /// Positions avoid the existing touch controls (steering wheel bottom-left, pedals bottom-right,
    /// button grid top-right, dashboard top-left); all of them are configurable below.
    /// Text is updated at 10 Hz and only when the displayed value changes. Themes follow DayNightWeather.
    /// </summary>
    [RequireComponent(typeof(Canvas))]
    [DefaultExecutionOrder(110)]   // after NavigationManager (100) has built the route
    public class NavigationHUD : MonoBehaviour
    {
        public NavigationManager nav;
        public Font font;

        [Header("Layout (reference 1920×1080)")]
        public Vector2 cardPos = new Vector2(0, -18), cardSize = new Vector2(640, 132);
        public Vector2 infoPos = new Vector2(-170, 44), infoSize = new Vector2(470, 134);
        public Vector2 miniPos = new Vector2(265, 44); public float miniSize = 330;
        public Vector2 fullPos = new Vector2(10, 44), fullSize = new Vector2(850, 856);

        public enum Theme { Day, Sunset, Night }
        [Tooltip("-1 = automatic (DayNightWeather hour; day when the scene has none), 0 Day, 1 Sunset, 2 Night.")]
        public int themeOverride = -1;
        public void SetTheme(int t) { themeOverride = t; ApplyTheme(true); }
        public Theme CurrentTheme { get; private set; } = (Theme)(-1);
        public bool FullOpen { get; private set; }
        public NavigationMapView Map => map;

        // palette
        // UI stage 7: the UiKit theme (charcoal glass, Himsuta mint); the map keeps its own cartographic palette
        static readonly Color Panel = new Color(0.055f, 0.067f, 0.071f, 0.80f), PanelNight = new Color(0.035f, 0.04f, 0.045f, 0.88f);
        static readonly Color Accent = new Color(0.31f, 0.78f, 0.66f), AccentNight = new Color(0.20f, 0.52f, 0.44f), Secondary = new Color(0.72f, 0.76f, 0.82f), Warn = new Color(1f, 0.72f, 0.25f), Bad = new Color(1f, 0.42f, 0.38f), Good = new Color(0.45f, 0.9f, 0.55f);

        RectTransform root, card, info, mini, full, complete, controls, profile;
        Image cardBg, iconBg, infoBg, progressFill, elevPill, roadPill, profBg, completeBg;
        NavShape icon, profMarker, limitRing;
        RectTransform limitSign; Text limitText; int lastLimit = -1; bool lastOver;
        Text distText, instrText, subText, destText, remainText, etaText, roadText, stopText, elevText, roadPillText, profText, profMin, profMax, completeText, completeTitle;
        NavigationMapView map;
        DayNightWeather dnw;
        float uiT;
        // change detection (no string garbage when nothing changes)
        int lastDist = -1, lastRemain = -1, lastEta = -1, lastStopDist = -1, lastElev = int.MinValue, lastGrade = int.MinValue, lastMan = -2, lastState = -1;
        string lastRoad, lastStop;

        void Start()
        {
            if (!nav) nav = NavigationManager.I ? NavigationManager.I : FindFirstObjectByType<NavigationManager>();
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (!nav || !nav.Ready) { gameObject.SetActive(false); return; }
            dnw = FindFirstObjectByType<DayNightWeather>();
            root = (RectTransform)transform;
            // UI stage 7: theme fonts; the route card and minimap form one column on the right, under the passenger card
            font = BharatBus.UI.UiTheme.Current.BodyFont; cardPos = new Vector2(0, -28); cardSize = new Vector2(540, 104); miniSize = 236f; infoSize = new Vector2(miniSize, 50);   // the next stop is on the passenger card
            LayoutColumn();
            BuildCard(); BuildInfo(); BuildMap(); BuildProfile(); BuildControls(); BuildComplete();
            if (!GetComponent<DashMap>()) gameObject.AddComponent<DashMap>();   // brief 4: the map on the dashboard in the cabin view
            nav.OnTripComplete += ShowComplete;
            SetFull(false);
            ApplyTheme(true);
            Refresh(true);
        }

        void OnDestroy() { if (nav) nav.OnTripComplete -= ShowComplete; }

        // ------------------------------------------------------------------ UI helpers
        RectTransform R(string n, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var rt = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false); rt.anchorMin = rt.anchorMax = anchor; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
            return rt;
        }

        Image Panel_(RectTransform rt, Color c)
        {
            var im = rt.gameObject.AddComponent<Image>(); im.sprite = NavSprites.Rounded; im.type = Image.Type.Sliced; im.color = c; im.raycastTarget = false;
            return im;
        }

        Text T(Transform parent, string n, int size, Color c, TextAnchor a, Vector2 pos, Vector2 sz, FontStyle st = FontStyle.Normal)
        {
            var rt = R(n, parent, new Vector2(0, 1), new Vector2(0, 1), pos, sz);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font; t.fontSize = size; t.color = c; t.alignment = a; t.fontStyle = st; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = false;
            return t;
        }

        Button Btn(Transform parent, string n, Vector2 pos, string label, System.Action onClick, NavShape.Kind? shape = null)
        {
            var rt = R(n, parent, new Vector2(1, 1), new Vector2(1, 1), pos, new Vector2(64, 64));
            var im = Panel_(rt, new Color(0.07f, 0.08f, 0.10f, 0.9f)); im.raycastTarget = true;
            var b = rt.gameObject.AddComponent<Button>(); b.targetGraphic = im;
            b.onClick.AddListener(() => onClick());
            if (shape.HasValue)
            {
                var srt = R("Icon", rt, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(30, 30));
                var sh = srt.gameObject.AddComponent<NavShape>(); sh.kind = shape.Value; sh.color = Color.white; sh.raycastTarget = false;
                if (shape.Value == NavShape.Kind.Ring) sh.outlineWidth = 0.3f;
            }
            else { var t = T(rt, "Label", 32, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(64, 64), FontStyle.Bold); t.rectTransform.anchorMin = t.rectTransform.anchorMax = t.rectTransform.pivot = new Vector2(0.5f, 0.5f); t.text = label; }
            return b;
        }

        // ------------------------------------------------------------------ build
        void BuildCard()
        {
            card = R("ManeuverCard", root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), cardPos, cardSize);
            UiScale.FitBesideRow(card, 770f, 372f);   // P6-05: clear of the top-right button row at large text sizes
            cardBg = Panel_(card, Panel);
            var ib = R("IconBg", card, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(cardSize.y - 20, cardSize.y - 20));
            iconBg = Panel_(ib, Accent);
            var irt = R("Icon", ib, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(cardSize.y - 40, cardSize.y - 40));
            icon = irt.gameObject.AddComponent<NavShape>(); icon.kind = NavShape.Kind.Maneuver; icon.color = Color.white; icon.raycastTarget = false; icon.thickness = 0.2f;
            float x = cardSize.y + 4, w = cardSize.x - x - 16;
            distText = T(card, "Distance", 40, Color.white, TextAnchor.UpperLeft, new Vector2(x, -6), new Vector2(150, 48), FontStyle.Normal); distText.font = BharatBus.UI.UiTheme.Current.DisplayBoldFont;
            instrText = T(card, "Instruction", 25, Color.white, TextAnchor.UpperLeft, new Vector2(x, -60), new Vector2(w, 34), FontStyle.Bold);
            instrText.horizontalOverflow = HorizontalWrapMode.Wrap; instrText.verticalOverflow = VerticalWrapMode.Truncate; instrText.resizeTextForBestFit = true;      // truncate: best fit shrinks only then, so long names stay on one line
            instrText.resizeTextMinSize = 17; instrText.resizeTextMaxSize = 25;
            subText = T(card, "Sub", 19, Secondary, TextAnchor.MiddleRight, new Vector2(x + 110, -12), new Vector2(w - 110, 36));      // beside the distance: one line less
        }

        void BuildInfo()
        {
            info = R("RouteInfo", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), infoPos, infoSize);
            infoBg = Panel_(info, Panel);
            destText = T(info, "Destination", 24, Color.white, TextAnchor.UpperLeft, new Vector2(16, -10), new Vector2(infoSize.x - 32, 32), FontStyle.Bold);
            destText.gameObject.SetActive(false);   // compact layout: the destination is on the full map and the pause menu
            remainText = T(info, "Remaining", 24, Color.white, TextAnchor.UpperLeft, new Vector2(18, -7), new Vector2(120, 32), FontStyle.Bold);
            etaText = T(info, "ETA", 24, Accent, TextAnchor.UpperRight, new Vector2(infoSize.x - 138, -7), new Vector2(120, 32), FontStyle.Bold);
            var bar = R("Progress", info, new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -41), new Vector2(infoSize.x - 36, 4));
            Panel_(bar, new Color(1, 1, 1, 0.15f)).sprite = null;
            var fill = R("Fill", bar, new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, Vector2.zero);
            fill.anchorMin = Vector2.zero; fill.anchorMax = new Vector2(0, 1); fill.offsetMin = fill.offsetMax = Vector2.zero;
            progressFill = fill.gameObject.AddComponent<Image>(); progressFill.color = Accent; progressFill.raycastTarget = false;
            stopText = T(info, "NextStop", 20, Secondary, TextAnchor.UpperLeft, new Vector2(16, -98), new Vector2(infoSize.x - 32, 30));
            stopText.gameObject.SetActive(false);   // UI stage 7: the passenger card shows the next stop (text kept for the arrival state)
        }

        void BuildMap()
        {
            var vp = R("NavMap", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), miniPos, miniDims);
            mini = vp;
            map = vp.gameObject.AddComponent<NavigationMapView>();
            map.nav = nav; map.font = font; map.headingUp = !SaveData.Current.navNorthUp;
            map.Build(vp);
            map.OnTapped += () => { if (!FullOpen) SetFull(true); };
            // pills (siblings above the masked map)
            var ep = R("ElevationPill", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(140, 32));
            elevPill = Panel_(ep, Panel); elevText = T(ep, "Text", 18, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(140, 32), FontStyle.Bold);
            var rp = R("RoadPill", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(miniSize - 30, 34));
            roadPill = Panel_(rp, Panel); roadPillText = T(rp, "Text", 18, Color.white, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(miniSize - 40, 34));
            // speed-limit sign (OSM maxspeed only): white disc, red ring, black number
            limitSign = R("SpeedLimit", root, new Vector2(0.5f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(66, 66));
            var disc = limitSign.gameObject.AddComponent<NavShape>(); disc.kind = NavShape.Kind.Dot; disc.color = Color.white; disc.outline = new Color(0, 0, 0, 0.35f); disc.outlineWidth = 0.04f; disc.raycastTarget = false;
            var ring = R("Ring", limitSign, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(62, 62));
            limitRing = ring.gameObject.AddComponent<NavShape>(); limitRing.kind = NavShape.Kind.Ring; limitRing.outlineWidth = 0.2f; limitRing.color = new Color(0.86f, 0.1f, 0.1f); limitRing.raycastTarget = false;
            limitText = T(limitSign, "Value", 26, Color.black, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(66, 66), FontStyle.Bold);
            limitText.rectTransform.anchorMin = limitText.rectTransform.anchorMax = limitText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        }

        void BuildProfile()
        {
            profile = R("ElevationProfile", root, new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(fullSize.x - 110, 120));
            profBg = Panel_(profile, Panel);
            var R_ = nav.Route;
            var graph = R("Graph", profile, new Vector2(0, 0), new Vector2(0, 0), new Vector2(60, 12), new Vector2(fullSize.x - 110 - 76, 70));
            var g = graph.gameObject.AddComponent<NavLineGraphic>(); g.raycastTarget = false; g.width = 2.5f;
            int n = Mathf.Min(600, R_.N); var pts = new Vector2[n]; var cols = new Color32[n];
            float w = graph.sizeDelta.x, h = graph.sizeDelta.y, span = Mathf.Max(1f, R_.ElevMax - R_.ElevMin);
            for (int i = 0; i < n; i++)
            {
                int k = Mathf.RoundToInt((float)i / (n - 1) * (R_.N - 1));
                pts[i] = new Vector2((float)i / (n - 1) * w, (R_.elev[k] - R_.ElevMin) / span * h);
                float gr = Mathf.Abs(R_.grade[k]);
                cols[i] = gr >= 8f ? new Color32(255, 120, 90, 255) : gr >= 5f ? new Color32(255, 200, 90, 255) : new Color32(120, 190, 255, 255);
            }
            g.points = pts; g.pointColors = cols; g.runs.Add(new NavLineGraphic.Run { start = 0, count = n, color = Color.white });
            var mrt = R("Marker", graph, new Vector2(0, 0), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16, 16));
            profMarker = mrt.gameObject.AddComponent<NavShape>(); profMarker.kind = NavShape.Kind.Dot; profMarker.color = Color.white; profMarker.outline = Accent; profMarker.outlineWidth = 0.3f; profMarker.raycastTarget = false;
            profMax = T(profile, "Max", 15, Secondary, TextAnchor.UpperLeft, new Vector2(8, -30), new Vector2(60, 20)); profMax.text = R_.ElevMax.ToString("N0") + " m";
            profMin = T(profile, "Min", 15, Secondary, TextAnchor.UpperLeft, new Vector2(8, -96), new Vector2(60, 20)); profMin.text = R_.ElevMin.ToString("N0") + " m";
            profText = T(profile, "Title", 17, Color.white, TextAnchor.UpperLeft, new Vector2(60, -6), new Vector2(fullSize.x - 190, 24));
        }

        void BuildControls()
        {
            controls = R("MapControls", root, new Vector2(0.5f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(64, 360));
            Btn(controls, "Close", new Vector2(0, 0), "×", () => SetFull(false));
            Btn(controls, "ZoomIn", new Vector2(0, -76), "+", () => map.Zoom(1));
            Btn(controls, "ZoomOut", new Vector2(0, -152), "-", () => map.Zoom(-1));
            Btn(controls, "Recenter", new Vector2(0, -228), null, () => map.Recenter(), NavShape.Kind.Ring);
            Btn(controls, "Orientation", new Vector2(0, -304), null, ToggleOrientation, NavShape.Kind.Chevron);
        }

        void BuildComplete()
        {
            complete = R("TripComplete", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 40), new Vector2(680, 380));
            completeBg = Panel_(complete, new Color(0.06f, 0.07f, 0.09f, 0.95f));
            completeTitle = T(complete, "Title", 40, Good, TextAnchor.UpperCenter, new Vector2(0, -26), new Vector2(680, 50), FontStyle.Bold);
            completeTitle.text = "ARRIVED";
            completeText = T(complete, "Body", 24, Color.white, TextAnchor.UpperCenter, new Vector2(0, -88), new Vector2(680, 210));
            var b = Btn(complete, "OK", new Vector2(-260, -296), "OK", () => complete.gameObject.SetActive(false));
            ((RectTransform)b.transform).sizeDelta = new Vector2(160, 64);
            ((RectTransform)b.transform).GetComponentInChildren<Text>().rectTransform.sizeDelta = new Vector2(160, 64);
            complete.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ modes
        /// <summary>Brief 4: the dashboard map shows the map in the cabin view, so the HUD minimap and its pills step aside
        /// (one map updates at a time). The full-screen map still opens.</summary>
        public bool MiniSuppressed { get; private set; }
        public void SuppressMini(bool on) { if (MiniSuppressed == on) return; MiniSuppressed = on; BharatBus.UI.HudZones.MapOnDash = on; if (mini) SetFull(FullOpen); }

        public void SetFull(bool on)
        {
            FullOpen = on;
            map.SetFull(on);
            var vp = mini;
            vp.anchoredPosition = on ? fullPos : miniPos;
            vp.sizeDelta = on ? fullSize : miniDims;
            controls.gameObject.SetActive(on);
            profile.gameObject.SetActive(on);
            bool showMini = (SaveData.Current.showMinimap && !MiniSuppressed) || on;
            vp.gameObject.SetActive(showMini);
            elevPill.gameObject.SetActive(showMini); roadPill.gameObject.SetActive(showMini && !on);
            // pills and controls follow the map rect
            Vector2 tl = vp.anchoredPosition + new Vector2(-vp.sizeDelta.x * 0.5f, vp.sizeDelta.y);
            bool wideMini = laidWide && !on; float w2 = vp.sizeDelta.x * 0.5f, h1 = vp.sizeDelta.y;
            var elev = (RectTransform)elevPill.transform; var road = (RectTransform)roadPill.transform;
            elev.anchoredPosition = on ? tl + new Vector2(84, -10) : vp.anchoredPosition + (wideMini ? new Vector2(0, -8) : new Vector2(0, h1 + 6));      // wide: in the pill under the map, between distance and time
            var face = vp.GetComponent<Image>(); face.sprite = on ? NavSprites.Rounded : wideMini ? BharatBus.UI.UiKit.Rounded(20) : BharatBus.UI.UiKit.Rounded(100); face.type = on || wideMini ? Image.Type.Sliced : Image.Type.Simple;      // compact: drawn whole, the rounded sprite is a circle
            limitSign.anchoredPosition = vp.anchoredPosition + (on ? new Vector2(w2, h1 + 8f) : wideMini ? new Vector2(w2 - 8f, 8f) : new Vector2(w2 + 72f, h1 - 66f));      // wide: bottom right inside; compact: right of the round map
            limitSign.gameObject.SetActive(!on && nav.SpeedLimitKmh > 0);
            road.anchoredPosition = vp.anchoredPosition + new Vector2(0, wideMini ? h1 - 40f : 10f);      // wide: the road's name is the map's title
            road.sizeDelta = new Vector2(wideMini ? vp.sizeDelta.x - 16f : Mathf.Min(vp.sizeDelta.x - (on ? 30 : 56), 520), 32);
            roadPillText.rectTransform.sizeDelta = road.sizeDelta;
            ApplyTheme(true);
            controls.anchoredPosition = vp.anchoredPosition + new Vector2(vp.sizeDelta.x * 0.5f - 12, vp.sizeDelta.y - 12);
            profile.anchoredPosition = vp.anchoredPosition + new Vector2(-40, vp.sizeDelta.y - 56);
            card.SetAsLastSibling(); info.SetAsLastSibling(); if (wideMini) elevPill.transform.SetAsLastSibling(); complete.SetAsLastSibling();
        }

        void ToggleOrientation()
        {
            map.ToggleOrientation();
            if (!FullOpen) { SaveData.Current.navNorthUp = !map.headingUp; SaveData.Save(); }
        }

        void ShowComplete()
        {
            var t = nav.Trip;
            int m = Mathf.FloorToInt(t.Duration / 60f), s = Mathf.FloorToInt(t.Duration % 60f);
            completeText.text = $"{nav.DestinationName}\nTrip complete\n\n" +
                                $"Distance  {t.odometerM / 1000f:0.0} km      Duration  {m}:{s:00}\n" +
                                $"Average speed  {t.AvgKmh:0} km/h      Stops  {t.stopsCompleted} / {t.stopsTotal}";
            complete.gameObject.SetActive(true);
            complete.SetAsLastSibling();
        }

        // ------------------------------------------------------------------ theme
        void ApplyTheme(bool force)
        {
            float h = dnw ? dnw.hour : 12f;
            var th = themeOverride >= 0 ? (Theme)Mathf.Clamp(themeOverride, 0, 2) : h < 5.5f || h >= 19.2f ? Theme.Night : (h < 7f || h >= 17.4f) ? Theme.Sunset : Theme.Day;
            if (th == CurrentTheme && !force) return;
            CurrentTheme = th;
            var p = th == Theme.Night ? PanelNight : Panel;
            foreach (var im in new[] { cardBg, infoBg, elevPill, roadPill, profBg }) im.color = p;
            iconBg.color = th == Theme.Night ? AccentNight : Accent;
            if (th == Theme.Day)
            {
                map.background = new Color(0.80f, 0.83f, 0.78f); map.reliefTint = Color.white;
                map.majorRoad = new Color(1f, 0.82f, 0.42f); map.minorRoad = Color.white; map.serviceRoad = new Color(0.93f, 0.93f, 0.93f); map.water = new Color(0.45f, 0.66f, 0.86f);
                map.routeAhead = new Color(0.10f, 0.45f, 0.95f); map.routeCasing = new Color(0.03f, 0.20f, 0.55f); map.routeDone = new Color(0.55f, 0.58f, 0.62f);
                map.label = new Color(0.12f, 0.14f, 0.17f); map.labelHalo = new Color(1, 1, 1, 0.85f); map.busOutline = new Color(0.05f, 0.25f, 0.7f);
            }
            else if (th == Theme.Sunset)
            {
                map.background = new Color(0.58f, 0.55f, 0.52f); map.reliefTint = new Color(0.72f, 0.66f, 0.60f);
                map.majorRoad = new Color(0.98f, 0.76f, 0.40f); map.minorRoad = new Color(0.86f, 0.84f, 0.82f); map.serviceRoad = new Color(0.75f, 0.73f, 0.72f); map.water = new Color(0.35f, 0.52f, 0.70f);
                map.routeAhead = new Color(0.20f, 0.55f, 1f); map.routeCasing = new Color(0.03f, 0.16f, 0.42f); map.routeDone = new Color(0.48f, 0.48f, 0.50f);
                map.label = new Color(0.10f, 0.10f, 0.12f); map.labelHalo = new Color(1, 0.95f, 0.9f, 0.75f); map.busOutline = new Color(0.05f, 0.25f, 0.7f);
            }
            else
            {
                map.background = new Color(0.07f, 0.08f, 0.10f); map.reliefTint = new Color(0.24f, 0.26f, 0.30f);
                map.majorRoad = new Color(0.80f, 0.60f, 0.30f); map.minorRoad = new Color(0.45f, 0.47f, 0.52f); map.serviceRoad = new Color(0.33f, 0.35f, 0.38f); map.water = new Color(0.16f, 0.27f, 0.40f);
                map.routeAhead = new Color(0.35f, 0.72f, 1f); map.routeCasing = new Color(0.02f, 0.08f, 0.18f); map.routeDone = new Color(0.32f, 0.34f, 0.38f);
                map.label = new Color(0.86f, 0.88f, 0.92f); map.labelHalo = new Color(0, 0, 0, 0.8f); map.busOutline = new Color(0.25f, 0.55f, 1f);
            }
            if (!FullOpen) MiniPalette(map);
            if (laidWide && !FullOpen) elevPill.color = Color.clear;
            map.ApplyColors();
        }

        // ------------------------------------------------------------------ update
        Vector2 miniDims = new Vector2(236, 236); bool laidWide;
        static readonly Vector2 WideMap = new Vector2(372, 194);

        /// <summary>The small map's own look (also on the dashboard screen): dark, so it reads as one piece with the panels, the route in the accent green.</summary>
        public static void MiniPalette(NavigationMapView m)
        {
            m.background = new Color(0.070f, 0.095f, 0.115f); m.reliefTint = new Color(0.17f, 0.22f, 0.25f);
            m.majorRoad = new Color(0.86f, 0.68f, 0.36f); m.minorRoad = new Color(0.60f, 0.65f, 0.69f); m.serviceRoad = new Color(0.38f, 0.43f, 0.47f); m.water = new Color(0.17f, 0.36f, 0.52f);
            m.routeAhead = new Color(0.22f, 0.90f, 0.67f); m.routeCasing = new Color(0.01f, 0.20f, 0.15f); m.routeDone = new Color(0.30f, 0.37f, 0.39f);
            m.label = new Color(0.92f, 0.95f, 0.96f); m.labelHalo = new Color(0, 0, 0, 0.8f); m.busOutline = new Color(0.02f, 0.10f, 0.12f);
        }

        Vector2Int laidOut; Rect laidSafe;

        float laidHeight, laidTouch; MobileControlsLayout pedals;
        const float UnderCluster = 190f, IndicatorsTop = 502f, IndicatorsRight = 394f;      // units: end of the speed panel; the turn-signal buttons above the wheel

        float TouchNow() { if (!pedals) pedals = FindFirstObjectByType<MobileControlsLayout>(); return pedals && pedals.touchRoot && pedals.touchRoot.activeInHierarchy ? UiScale.Touch : 0f; }

        /// <summary>Places the minimap and the distance/time pill under the speed panel, top left: everything to read is on
        /// one side, the controls on the other. With large text it moves right, clear of the turn-signal buttons. Positions
        /// stay relative to the bottom-centre anchor the full map uses.</summary>
        void LayoutColumn()
        {
            var r = root.rect; if (r.width < 1f || Screen.width <= 0) return;   // not laid out yet: Update tries again
            var sa = BharatBus.UI.SafeAreaFitter.Simulated ?? Screen.safeArea;
            laidOut = new Vector2Int(Screen.width, Screen.height); laidSafe = sa; laidHeight = r.height; laidTouch = TouchNow();
            float ux = r.width / Screen.width, uy = r.height / Screen.height, unit = r.height / 1080f;      // unit: one 100 %-size unit in this canvas
            laidWide = BharatBus.UI.HudZones.Wide; miniDims = laidWide ? WideMap : new Vector2(miniSize, miniSize);
            if (laidWide)      // top right corner, beside the speed panel; distance and time directly under the map
            {
                infoSize = new Vector2(WideMap.x, 50f); infoPos = new Vector2(sa.xMax * ux - 28f - WideMap.x * 0.5f - r.width * 0.5f, sa.yMax * uy - 28f - WideMap.y - 4f - infoSize.y);
                miniPos = new Vector2(infoPos.x, infoPos.y + infoSize.y + 4f); return;
            }
            infoSize = new Vector2(miniSize, 50f);
            float x = sa.xMin * ux + 36f, y = sa.yMax * uy - UnderCluster - miniSize - 8f - infoSize.y;
            if (laidTouch > 0f && y < sa.yMin * uy + (IndicatorsTop * laidTouch + 24f) * unit) x = Mathf.Max(x, sa.xMin * ux + (IndicatorsRight * laidTouch + 24f) * unit);
            infoPos = new Vector2(x + miniSize * 0.5f - r.width * 0.5f, y); miniPos = new Vector2(infoPos.x, y + infoSize.y + 8f);
        }

        void Update()
        {
            if (mini && (laidOut.x != Screen.width || laidOut.y != Screen.height || laidSafe != (BharatBus.UI.SafeAreaFitter.Simulated ?? Screen.safeArea) || laidHeight != root.rect.height || laidTouch != TouchNow() || laidWide != BharatBus.UI.HudZones.Wide))
            {
                LayoutColumn(); info.anchoredPosition = infoPos; info.sizeDelta = infoSize; etaText.rectTransform.anchoredPosition = new Vector2(infoSize.x - 138, -7); ((RectTransform)progressFill.transform.parent).sizeDelta = new Vector2(infoSize.x - 36, 4); if (!FullOpen) SetFull(false);
            }
            if (!nav || !nav.Ready) return;
            uiT -= Time.unscaledDeltaTime;
            if (uiT > 0f) return;
            uiT = 0.1f;
            Refresh(false);
            ApplyTheme(false);
        }

        public static readonly ProfilerMarker RefreshMarker = new ProfilerMarker("Navigation.HUD");
        void Refresh(bool force)
        {
            using var prof = RefreshMarker.Auto();
            if (!nav.Trip.complete && complete.gameObject.activeSelf) complete.gameObject.SetActive(false);   // new trip
            // ----- card
            int state = nav.Trip.complete ? 1 : nav.WrongWay ? 2 : nav.OffRoute ? 3 : nav.AtStop ? 4 : 0;
            var m = nav.NextManeuver;
            int dist = Mathf.RoundToInt(nav.DistanceToManeuver / 10f);
            if (force || state != lastState || nav.NextManeuverIndex != lastMan || (state == 0 && dist != lastDist) || state == 3)
            {
                lastState = state; lastMan = nav.NextManeuverIndex; lastDist = dist;
                switch (state)
                {
                    case 1: icon.Set(NavShape.Kind.Maneuver, ManeuverType.Arrive); iconBg.color = Good; distText.text = ""; instrText.text = "Arrived"; subText.text = nav.DestinationName; break;
                    case 2: icon.Set(NavShape.Kind.Maneuver, ManeuverType.UTurnLeft); iconBg.color = Bad; distText.text = ""; instrText.text = "Wrong direction"; subText.text = "Turn around when it is safe"; break;
                    case 3: icon.Set(NavShape.Kind.Maneuver, ManeuverType.Straight); iconBg.color = Warn; distText.text = ""; instrText.text = "Return to the route"; subText.text = NavigationManager.FormatDistance(nav.DistanceFromRoute) + " from the route"; break;
                    case 4: icon.Set(NavShape.Kind.Maneuver, ManeuverType.Arrive); iconBg.color = Good; distText.text = ""; instrText.text = "At stop: " + StopName(nav.NextStop); subText.text = nav.NextStop && nav.NextStop.stopType == StopType.BusStop ? "Open the doors for passengers" : "Bus station"; break;
                    default:
                        iconBg.color = CurrentTheme == Theme.Night ? AccentNight : Accent;
                        if (nav.DistanceToManeuver > 2000f && m.type != ManeuverType.Arrive)
                        {
                            icon.Set(NavShape.Kind.Maneuver, ManeuverType.Straight);
                            distText.text = NavigationManager.FormatDistance(nav.DistanceToManeuver);
                            instrText.text = string.IsNullOrEmpty(nav.CurrentRoad) ? "Follow the route" : "Continue on " + nav.CurrentRoad;
                            subText.text = "then " + m.shortText.ToLowerInvariant();
                        }
                        else
                        {
                            icon.Set(NavShape.Kind.Maneuver, m.type);
                            distText.text = NavigationManager.FormatDistance(nav.DistanceToManeuver);
                            instrText.text = m.text;
                            subText.text = m.IsBend ? "Mountain road – slow down" : m.type == ManeuverType.Arrive ? "Destination" : RefLine(m);
                        }
                        break;
                }
            }

            // ----- info panel
            int remain = Mathf.RoundToInt(nav.Remaining / 100f);
            if (force || remain != lastRemain)
            {
                lastRemain = remain;
                remainText.text = NavigationManager.FormatDistance(nav.Remaining);
                destText.text = nav.DestinationName;
                progressFill.rectTransform.anchorMax = new Vector2(nav.Progress01, 1f);
            }
            int eta = Mathf.CeilToInt(nav.EtaSeconds / 60f);
            if (force || eta != lastEta)
            {
                lastEta = eta;
                etaText.text = nav.Trip.complete ? "" : eta >= 60 ? $"{eta / 60} h {eta % 60} min" : $"{eta} min";
            }
            string stopName = nav.NextStop ? StopName(nav.NextStop) : "";
            int sd = Mathf.RoundToInt(nav.DistanceToStop / 50f);
            if (force || stopName != lastStop || sd != lastStopDist || state == 4)
            {
                lastStop = stopName; lastStopDist = sd;
                stopText.text = !nav.NextStop ? "" : nav.AtStop ? "ARRIVED  " + stopName : "Next stop  " + stopName + "   " + NavigationManager.FormatDistance(nav.DistanceToStop);
                stopText.color = nav.AtStop ? Good : Secondary;
            }

            // ----- speed limit (OSM maxspeed only)
            bool over = nav.SpeedLimitKmh > 0 && nav.SpeedKmh > nav.SpeedLimitKmh + 5f;
            if (force || nav.SpeedLimitKmh != lastLimit || over != lastOver)
            {
                lastLimit = nav.SpeedLimitKmh; lastOver = over;
                limitSign.gameObject.SetActive(!FullOpen && nav.SpeedLimitKmh > 0);
                limitText.text = nav.SpeedLimitKmh.ToString();
                limitText.color = over ? new Color(0.85f, 0.05f, 0.05f) : Color.black;
            }

            // ----- mini-map pills
            int el = Mathf.RoundToInt(nav.Elevation), gr = Mathf.RoundToInt(nav.Grade);
            if (force || el != lastElev || gr != lastGrade)
            {
                lastElev = el; lastGrade = gr;
                elevText.text = Mathf.Abs(gr) >= 2 ? $"{el:N0} m   {(gr > 0 ? "+" : "-")}{Mathf.Abs(gr)}%" : $"{el:N0} m";
                elevText.color = Mathf.Abs(gr) >= 8 ? Warn : Color.white;
            }
            if (force || nav.CurrentRoad != lastRoad)
            {
                lastRoad = nav.CurrentRoad;
                roadPillText.text = string.IsNullOrEmpty(nav.CurrentRef) ? nav.CurrentRoad : nav.CurrentRoad + "  ·  " + nav.CurrentRef;
                roadPill.gameObject.SetActive(SaveData.Current.showMinimap && !FullOpen && !string.IsNullOrEmpty(nav.CurrentRoad));
            }

            // ----- full map: elevation profile
            if (FullOpen)
            {
                var gr_ = (RectTransform)profMarker.transform.parent;
                float x = nav.Progress01 * gr_.sizeDelta.x;
                float y = (nav.Elevation - nav.Route.ElevMin) / Mathf.Max(1f, nav.Route.ElevMax - nav.Route.ElevMin) * gr_.sizeDelta.y;
                profMarker.rectTransform.anchoredPosition = new Vector2(x, y);
                profText.text = $"Elevation {el:N0} m   ·   gradient {(gr > 0 ? "+" : "")}{gr}%   ·   climb {nav.Route.TotalClimb:N0} m, descent {nav.Route.TotalDescent:N0} m";
            }
        }

        static string StopName(BusStop st) => st ? (st.hasOsmName || st.stopType != StopType.BusStop ? st.stopName : "Bus stop") : "";

        string RefLine(Maneuver m)
        {
            int i = nav.Route.Index(Mathf.Min(nav.Route.Length, m.s + 40f));
            string r = nav.Route.RoadRef(i * NavigationRoute.Step);
            return string.IsNullOrEmpty(r) ? "" : r;
        }
    }
}
