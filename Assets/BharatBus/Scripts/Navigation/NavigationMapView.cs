using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// Offline vector navigation map (mini + full modes share one instance). Everything is project-owned data:
    /// OSM centre-lines from NavMapData, the route from NavigationRoute, relief rendered from the game terrain.
    ///
    /// Layout: viewport (rounded mask, own sub-canvas) → pivot (at the bus anchor, rotated for heading-up)
    ///         → world (scaled pixels-per-metre, offset by -bus position) → relief, road tiles, route.
    ///         Markers and labels live in a non-rotating overlay, repositioned each frame (≈ 40 transforms).
    /// Meshes are rebuilt only on zoom change or every 15 m of progress. Tiles outside the view are culled.
    /// </summary>
    public class NavigationMapView : MonoBehaviour, IDragHandler, IScrollHandler, IPointerClickHandler
    {
        public NavigationManager nav;
        public Font font;
        public bool headingUp = true;          // mini-map orientation (default heading-up while driving)
        public bool fullHeadingUp = false;     // full map orientation (default north-up overview)
        bool HeadingUpNow => full ? fullHeadingUp : headingUp;
        public bool full;

        [Header("Look (set by NavigationHUD themes)")]
        public Color background = new Color(0.82f, 0.84f, 0.80f);
        public Color reliefTint = Color.white;
        public Color majorRoad = new Color(1f, 0.83f, 0.45f), minorRoad = Color.white, serviceRoad = new Color(0.94f, 0.94f, 0.94f), water = new Color(0.45f, 0.66f, 0.86f);
        public Color routeAhead = new Color(0.10f, 0.45f, 0.95f), routeCasing = new Color(0.03f, 0.20f, 0.55f), routeDone = new Color(0.55f, 0.58f, 0.62f);
        public Color label = new Color(0.12f, 0.14f, 0.17f), labelHalo = new Color(1, 1, 1, 0.85f), busColor = new Color(1f, 1f, 1f), busOutline = new Color(0.05f, 0.25f, 0.7f);

        [Range(0.4f, 1f)] public float tilt = 0.62f;            // small heading-up map: seen from behind and above (1 = straight down)
        float TiltNow => full || !HeadingUpNow ? 1f : tilt;

        public float Ppm { get; private set; } = 0.6f;          // canvas pixels per metre
        public bool Following { get; private set; } = true;

        RectTransform viewport, tiltNode, pivot, world, overlay; Image horizon, frame;
        Image bg; RawImage relief;
        NavLineGraphic casing, ahead, done;
        Vector2[] routePts; float[] routeS;
        readonly List<(NavLineGraphic g, Rect bounds, int group)> tiles = new List<(NavLineGraphic, Rect, int)>();
        NavShape busMarker, destMarker;
        readonly List<(RectTransform rt, NavShape shape, Vector2 world, int kind)> markers = new List<(RectTransform, NavShape, Vector2, int)>();
        readonly List<(RectTransform rt, Text text, Vector2 world, int minZoomLevel)> labels = new List<(RectTransform, Text, Vector2, int)>();
        float smoothYaw, yawVel, builtForPpm = -1, builtForS = -999;
        Vector2 pan; Vector2 anchorPx;
        bool built;

        static readonly float[] FullZoom = { 0.04f, 0.07f, 0.12f, 0.2f, 0.35f, 0.6f, 1.0f, 1.6f };
        int fullZoomIndex = 1;

        // ------------------------------------------------------------------ build
        public void Build(RectTransform vp)
        {
            viewport = vp;
            var sub = vp.gameObject.AddComponent<Canvas>(); sub.overrideSorting = false;   // isolate re-batching from the HUD
            vp.gameObject.AddComponent<GraphicRaycaster>();
            bg = vp.gameObject.AddComponent<Image>(); bg.sprite = NavSprites.Rounded; bg.type = Image.Type.Sliced; bg.color = background;
            vp.gameObject.AddComponent<Mask>().showMaskGraphic = true;

            tiltNode = Rect("Tilt", vp); pivot = Rect("Pivot", tiltNode); world = Rect("World", pivot); overlay = Rect("Overlay", vp);
            overlay.anchorMin = Vector2.zero; overlay.anchorMax = Vector2.one; overlay.offsetMin = overlay.offsetMax = Vector2.zero;
            var data = nav ? nav.data : null;

            if (data && data.relief)
            {
                relief = new GameObject("Relief", typeof(RectTransform)).AddComponent<RawImage>();
                relief.rectTransform.SetParent(world, false);
                relief.texture = data.relief; relief.raycastTarget = false;
                relief.rectTransform.sizeDelta = data.reliefRect.size; relief.rectTransform.anchoredPosition = data.reliefRect.center;
            }
            if (data) BuildTiles(data);
            BuildRoute();
            BuildMarkers(data);
            busMarker = Shape("Bus", overlay, NavShape.Kind.Chevron, busColor, 30f);
            busMarker.outline = busOutline; busMarker.outlineWidth = 0.12f;
            // the far edge fades into the background, and a hairline frames the map
            horizon = new GameObject("Horizon", typeof(RectTransform)).AddComponent<Image>(); horizon.transform.SetParent(vp, false); horizon.sprite = NavSprites.FadeUp; horizon.raycastTarget = false;
            var hr = horizon.rectTransform; hr.anchorMin = new Vector2(0, 0.52f); hr.anchorMax = Vector2.one; hr.offsetMin = hr.offsetMax = Vector2.zero;
            frame = UI.UiKit.Shape(vp, "Frame", new Color(1, 1, 1, 0.16f), 20, 2); UI.UiKit.Fill(frame.rectTransform); frame.raycastTarget = false;
            built = true;
            ApplyColors();
        }

        static RectTransform Rect(string n, Transform parent)
        {
            var rt = new GameObject(n, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false); rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f); rt.sizeDelta = Vector2.zero;
            return rt;
        }

        NavShape Shape(string n, RectTransform parent, NavShape.Kind k, Color c, float size)
        {
            var go = new GameObject(n, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var sh = go.AddComponent<NavShape>(); sh.kind = k; sh.color = c; sh.raycastTarget = false;
            sh.rectTransform.sizeDelta = new Vector2(size, size);
            return sh;
        }

        NavLineGraphic Line(string n, Transform parent)
        {
            var go = new GameObject(n, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var g = go.AddComponent<NavLineGraphic>(); g.raycastTarget = false;
            return g;
        }

        void BuildTiles(NavMapData data)
        {
            const float T = 1500f;
            var open = new Dictionary<(int, int, int), (int tile, int pts)>();
            for (int i = 0; i < data.lines.Length; i++)
            {
                var ln = data.lines[i];
                if (ln.count < 2) continue;
                int group = ln.cls == NavRoadClass.Water ? 2 : ln.cls <= NavRoadClass.Secondary ? 0 : ln.cls == NavRoadClass.Service ? 3 : 1;
                Vector2 mid = data.points[ln.start + ln.count / 2];
                var key = (Mathf.FloorToInt(mid.x / T), Mathf.FloorToInt(mid.y / T), group);
                if (!open.TryGetValue(key, out var b) || b.pts + ln.count > 30000)
                {
                    var g = Line($"Roads_{key.Item1}_{key.Item2}_{group}", world); g.points = data.points;
                    tiles.Add((g, new Rect(mid, Vector2.zero), group));
                    b = (tiles.Count - 1, 0);
                }
                var t = tiles[b.tile]; var r = t.bounds;
                for (int k = ln.start; k < ln.start + ln.count; k++)
                {
                    var p = data.points[k];
                    r.xMin = Mathf.Min(r.xMin, p.x); r.yMin = Mathf.Min(r.yMin, p.y); r.xMax = Mathf.Max(r.xMax, p.x); r.yMax = Mathf.Max(r.yMax, p.y);
                }
                t.g.runs.Add(new NavLineGraphic.Run { start = ln.start, count = ln.count, color = Color.white });
                tiles[b.tile] = (t.g, r, group);
                open[key] = (b.tile, b.pts + ln.count);
            }
            // draw order: water, service, minor, major
            foreach (int grp in new[] { 2, 3, 1, 0 }) foreach (var t in tiles) if (t.group == grp) t.g.transform.SetAsLastSibling();
        }

        void BuildRoute()
        {
            var R = nav.Route;
            // Douglas–Peucker at 0.75 m on the 2 m samples: same shape, ~3× fewer vertices
            var keep = new bool[R.N]; keep[0] = keep[R.N - 1] = true;
            var stack = new Stack<(int, int)>(); stack.Push((0, R.N - 1));
            while (stack.Count > 0)
            {
                var (a, b) = stack.Pop(); float dmax = 0; int im = -1;
                for (int i = a + 1; i < b; i++)
                {
                    float d = DistToSeg(R.pos[i], R.pos[a], R.pos[b]);
                    if (d > dmax) { dmax = d; im = i; }
                }
                if (dmax > 0.75f && im > 0) { keep[im] = true; stack.Push((a, im)); stack.Push((im, b)); }
            }
            var pts = new List<Vector2>(); var ss = new List<float>();
            for (int i = 0; i < R.N; i++) if (keep[i]) { pts.Add(R.pos[i]); ss.Add(i * NavigationRoute.Step); }
            routePts = pts.ToArray(); routeS = ss.ToArray();
            casing = Line("RouteCasing", world); done = Line("RouteDone", world); ahead = Line("RouteAhead", world);
            casing.points = done.points = ahead.points = routePts;
            casing.runs.Add(new NavLineGraphic.Run { start = 0, count = routePts.Length, color = Color.white });
        }

        static float DistToSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
            return Vector2.Distance(p, a + ab * t);
        }

        void BuildMarkers(NavMapData data)
        {
            var R = nav.Route;
            // junctions with an instruction
            foreach (var m in R.maneuvers)
                if (m.junction >= 0) AddMarker(R.pos[R.Index(m.s)], NavShape.Kind.Dot, 10f, 0);
            // bus stops (existing BusStop data from the OSM import)
            foreach (var st in nav.Stops)
                if (st) AddMarker(new Vector2(st.transform.position.x, st.transform.position.z), st.stopType == StopType.BusStop ? NavShape.Kind.Square : NavShape.Kind.Dot, st.stopType == StopType.BusStop ? 9f : 14f, 1);
            destMarker = Shape("Destination", overlay, NavShape.Kind.Pin, new Color(0.85f, 0.15f, 0.15f), 34f);
            destMarker.outline = new Color(0.45f, 0.05f, 0.05f);
            markers.Add((destMarker.rectTransform, destMarker, R.pos[R.N - 1], 2));
            // place names (OSM place=*), road names along the route
            if (data)
                foreach (var p in data.places)
                {
                    int z = p.kind == "city" || p.kind == "town" ? 0 : p.kind == "village" || p.kind == "suburb" ? 2 : 3;
                    if (p.kind == "hamlet" || p.kind == "locality" || p.kind == "neighbourhood") z = 4;
                    AddLabel(p.name, p.pos, z, z == 0 ? 22 : 17, z == 0);
                }
            var seen = new HashSet<string>();
            for (int i = 0; i < R.roadChanges.Count; i++)
            {
                var (s0, name) = R.roadChanges[i];
                if (string.IsNullOrEmpty(name) || !seen.Add(name)) continue;
                float s1 = i + 1 < R.roadChanges.Count ? R.roadChanges[i + 1].s : R.Length;
                if (s1 - s0 < 300f) continue;
                AddLabel(name, R.pos[R.Index((s0 + s1) * 0.5f)], 3, 15, false, true);
            }
        }

        void AddMarker(Vector2 w, NavShape.Kind k, float size, int kind)
        {
            var sh = Shape("Marker", overlay, k, Color.white, size);
            sh.outline = new Color(0, 0, 0, 0.6f); sh.outlineWidth = 0.25f;
            markers.Add((sh.rectTransform, sh, w, kind));
        }

        void AddLabel(string s, Vector2 w, int minZoom, int size, bool bold, bool italic = false)
        {
            if (string.IsNullOrEmpty(s)) return;
            var go = new GameObject("Label", typeof(RectTransform)); go.transform.SetParent(overlay, false);
            var t = go.AddComponent<Text>(); t.font = font; t.fontSize = size; t.text = s; t.raycastTarget = false;
            t.fontStyle = bold ? FontStyle.Bold : italic ? FontStyle.Italic : FontStyle.Normal;
            t.alignment = TextAnchor.MiddleCenter; t.horizontalOverflow = HorizontalWrapMode.Overflow; t.verticalOverflow = VerticalWrapMode.Overflow;
            var o = go.AddComponent<Outline>(); o.effectDistance = new Vector2(1.5f, -1.5f);
            t.rectTransform.sizeDelta = new Vector2(10, size);
            labels.Add((t.rectTransform, t, w, minZoom));
        }

        // ------------------------------------------------------------------ colours (themes)
        public void ApplyColors()
        {
            if (!built) return;
            bg.color = background; horizon.color = background;
            if (relief) relief.color = reliefTint;
            foreach (var t in tiles) t.g.color = t.group == 0 ? majorRoad : t.group == 1 ? minorRoad : t.group == 2 ? water : serviceRoad;
            casing.color = routeCasing; ahead.color = routeAhead; done.color = routeDone;
            busMarker.color = busColor; busMarker.outline = busOutline; busMarker.SetVerticesDirty();
            foreach (var l in labels) { l.text.color = label; l.text.GetComponent<Outline>().effectColor = labelHalo; }
            foreach (var m in markers) if (m.kind == 0) m.shape.color = new Color(1, 1, 1, 0.95f); else if (m.kind == 1) m.shape.color = new Color(0.2f, 0.55f, 1f);
        }

        // ------------------------------------------------------------------ modes
        public void SetFull(bool on)
        {
            full = on; Following = true; pan = Vector2.zero;
            if (on) FitRoute();
        }

        public void Zoom(int dir)
        {
            if (!full) return;
            fullZoomIndex = Mathf.Clamp(fullZoomIndex + dir, 0, FullZoom.Length - 1);
        }

        public void Recenter() { Following = true; pan = Vector2.zero; }
        public void ToggleOrientation() { if (full) fullHeadingUp = !fullHeadingUp; else headingUp = !headingUp; }

        void FitRoute()
        {
            var R = nav.Route; Vector2 mn = R.pos[0], mx = R.pos[0];
            for (int i = 0; i < R.N; i += 10) { mn = Vector2.Min(mn, R.pos[i]); mx = Vector2.Max(mx, R.pos[i]); }
            var size = viewport.rect.size;
            float want = Mathf.Min(size.x / (mx.x - mn.x + 400f), size.y / (mx.y - mn.y + 400f));
            fullZoomIndex = 0; for (int i = 0; i < FullZoom.Length; i++) if (FullZoom[i] <= want * 2.2f) fullZoomIndex = i;
        }

        public void OnDrag(PointerEventData e)
        {
            if (!full) return;
            Following = false;
            float scale = viewport.lossyScale.x;
            Vector2 d = e.delta / Mathf.Max(1e-4f, scale) / Ppm;
            float yaw = HeadingUpNow ? smoothYaw : 0f;
            pan -= (Vector2)(Quaternion.Euler(0, 0, -yaw) * d);
        }

        public event System.Action OnTapped;
        public void OnPointerClick(PointerEventData e) { if (!e.dragging) OnTapped?.Invoke(); }

        public void OnScroll(PointerEventData e) { if (full) Zoom(e.scrollDelta.y > 0 ? 1 : -1); }

        // ------------------------------------------------------------------ per frame (cheap: transforms only)
        public static readonly ProfilerMarker MapMarker = new ProfilerMarker("Navigation.Map");
        public RectTransform BusMarker => busMarker ? busMarker.rectTransform : null;
        public RectTransform WorldNode => world;
        /// <summary>
        /// Map heading smoothing (0.25 s). Never NaN: Mathf.SmoothDampAngle divides by the frame time when its output lands
        /// on the target, so with the game paused (frame time 0) and the heading settled it returned a NaN velocity and the
        /// heading stayed NaN for good (P6-05 gate: 336 console errors). The frame time has a floor and NaN recovers.
        /// Usage: <c>h = SmoothHeading(h, busYaw, ref vel, Time.unscaledDeltaTime);</c>
        /// </summary>
        public static float SmoothHeading(float current, float target, ref float velocity, float dt)
        {
            float h = Mathf.SmoothDampAngle(current, target, ref velocity, 0.25f, Mathf.Infinity, Mathf.Max(dt, 1e-3f));
            if (float.IsNaN(h) || float.IsNaN(velocity) || float.IsInfinity(velocity)) { h = target; velocity = 0f; }
            return h;
        }

        void LateUpdate()
        {
            using var prof = MapMarker.Auto();
            if (!built || !nav || !nav.Ready) return;
            var bt = nav.bus.transform;
            Vector2 busXZ = new Vector2(bt.position.x, bt.position.z);
            float yaw = bt.eulerAngles.y;
            smoothYaw = SmoothHeading(smoothYaw, yaw, ref yawVel, Time.unscaledDeltaTime);

            // zoom: mini follows speed in 3 steps (hysteresis), full uses the chosen level
            float target;
            if (full) target = FullZoom[fullZoomIndex];
            else { float v = nav.SpeedKmh; target = v > 45f ? 0.42f : v > 20f ? 0.6f : 0.85f; }
            Ppm = Mathf.Lerp(Ppm, target, Time.unscaledDeltaTime * 4f);
            if (Mathf.Abs(Ppm - target) < 0.002f) Ppm = target;

            var size = viewport.rect.size;
            anchorPx = full || !HeadingUpNow ? Vector2.zero : new Vector2(0, -size.y * (TiltNow < 1f ? 0.24f : 0.18f));   // bus lower than centre in heading-up
            Vector2 centre = Following ? busXZ : busXZ + pan;
            float rot = HeadingUpNow ? smoothYaw : 0f;
            float tl = TiltNow; tiltNode.anchoredPosition = anchorPx; tiltNode.localScale = new Vector3(1f, tl, 1f); if (horizon.enabled != tl < 1f) horizon.enabled = frame.enabled = tl < 1f;
            pivot.localEulerAngles = new Vector3(0, 0, rot);
            world.localScale = new Vector3(Ppm, Ppm, 1f);
            world.localPosition = new Vector3(-centre.x * Ppm, -centre.y * Ppm, 0f);

            // geometry rebuild: line widths in pixels → only on (settled) zoom change; route split every 15 m
            if (Mathf.Abs(Ppm - builtForPpm) > builtForPpm * 0.15f || (Ppm == target && Ppm != builtForPpm)) RebuildWidths();
            if (Mathf.Abs(nav.S - builtForS) > 15f) RebuildProgress();

            // culling + level of detail
            Vector2 half = size * 0.5f / Ppm * (1.45f / tl);   // rotated view needs a margin
            var view = new Rect(centre - half, half * 2f);
            foreach (var t in tiles)
            {
                bool lod = t.group == 0 || t.group == 2 || (t.group == 1 && Ppm >= 0.1f) || (t.group == 3 && Ppm >= 0.3f);
                bool vis = lod && t.bounds.Overlaps(view);
                if (t.g.canvasRenderer.cull == vis) t.g.canvasRenderer.cull = !vis;
            }

            // overlay: markers and labels (non-rotating)
            float q = rot * Mathf.Deg2Rad; float cs = Mathf.Cos(q), sn = Mathf.Sin(q);
            Vector2 lim = size * 0.5f + new Vector2(30, 30);
            busMarker.rectTransform.anchoredPosition = anchorPx + Flat(Rot((busXZ - centre) * Ppm, cs, sn), tl);
            busMarker.rectTransform.localEulerAngles = new Vector3(0, 0, rot - yaw);
            foreach (var m in markers)
            {
                if (m.kind == 0 && Ppm < 0.1f) { m.rt.gameObject.SetActive(false); continue; }
                Vector2 p = anchorPx + Flat(Rot((m.world - centre) * Ppm, cs, sn), tl);
                bool vis = Mathf.Abs(p.x) < lim.x && Mathf.Abs(p.y) < lim.y;
                if (m.rt.gameObject.activeSelf != vis) m.rt.gameObject.SetActive(vis);
                if (vis) m.rt.anchoredPosition = p + (m.kind == 2 ? new Vector2(0, 15f) : Vector2.zero);
            }
            Vector2 lab = full ? lim : size * 0.5f - new Vector2(52f, 16f);      // small map: whole names only
            int zl = Ppm >= 0.5f ? 4 : Ppm >= 0.25f ? 3 : Ppm >= 0.1f ? 2 : 0;
            foreach (var l in labels)
            {
                bool want = zl >= l.minZoomLevel && (full || l.minZoomLevel <= 2);
                Vector2 p = anchorPx + Flat(Rot((l.world - centre) * Ppm, cs, sn), tl);
                bool vis = want && Mathf.Abs(p.x) < lab.x && Mathf.Abs(p.y) < lab.y;
                if (l.rt.gameObject.activeSelf != vis) l.rt.gameObject.SetActive(vis);
                if (vis) l.rt.anchoredPosition = p;
            }
            busMarker.transform.SetAsLastSibling();
        }

        static Vector2 Flat(Vector2 v, float t) => new Vector2(v.x, v.y * t);
        static Vector2 Rot(Vector2 v, float c, float s) => new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);

        void RebuildWidths()
        {
            builtForPpm = Ppm;
            float px(float w) => w / Mathf.Max(0.01f, Ppm);
            foreach (var t in tiles)
            {
                float w = t.group == 0 ? (Ppm < 0.1f ? 2.2f : 4.5f) : t.group == 1 ? 2.6f : t.group == 2 ? 2.4f : 1.6f;
                t.g.width = px(w); t.g.SetVerticesDirty();
            }
            float rw = full && Ppm < 0.15f ? 5f : 8f;
            casing.width = px(rw + 4f); ahead.width = px(rw); done.width = px(rw - 1f);
            casing.SetVerticesDirty(); ahead.SetVerticesDirty(); done.SetVerticesDirty();
        }

        void RebuildProgress()
        {
            builtForS = nav.S;
            int k = 0; while (k < routeS.Length - 1 && routeS[k + 1] <= nav.S) k++;
            done.runs.Clear(); ahead.runs.Clear();
            if (k > 0) done.runs.Add(new NavLineGraphic.Run { start = 0, count = k + 1, color = Color.white });
            ahead.runs.Add(new NavLineGraphic.Run { start = k, count = routePts.Length - k, color = Color.white });
            done.SetVerticesDirty(); ahead.SetVerticesDirty();
        }
    }
}
