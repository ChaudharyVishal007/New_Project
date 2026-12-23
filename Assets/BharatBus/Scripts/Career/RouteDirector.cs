using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Applies <see cref="ShiftPlan.Current"/> to the loaded scene before anything reads the route (P4-02).
    /// Forward: changes nothing except weather/time when the plan asks for them.
    /// Reverse (Kangra → Dharamshala) on the SAME real road, play-time only (the scene asset is not modified):
    ///  - the RoutePath is cut to its longest stretch that avoids OSM oneway=yes ways (REAL_DATA tags listed in
    ///    <see cref="oneWayWayIds"/>), then its points are reversed. Everything that derives from the route
    ///    (navigation, traffic lanes, stop order, HUD) then follows the new direction;
    ///  - bus stops on the kept stretch are mirrored to the left of the new direction at the same OSM node location
    ///    (DERIVED placement); stops outside it (ISBT stand and its approach, Kangra stand) are switched off;
    ///  - the bus starts at the new route start, the arrival zone moves to the new end.
    /// </summary>
    [DefaultExecutionOrder(-500)]   // before RoutePath (0), VehicleHost (-50), stops, navigation (100)
    public class RouteDirector : MonoBehaviour
    {
        public RoutePath route;
        public BusController bus;
        public RouteArrival arrival;
        [Tooltip("OSM way ids on the route tagged oneway=yes (MapData/kangra.osm). The reverse trip avoids them.")]
        public long[] oneWayWayIds = { 44099899, 1225340552 };
        [Tooltip("Peak-hour shifts: waiting passengers per stop are multiplied by this (APPROXIMATION).")]
        public float peakCrowdFactor = 1.5f;
        [Tooltip("Reverse trip: where the bus starts after the route start, and where the arrival zone sits before the end (m).")]
        public float startOffsetM = 20f, arrivalBeforeEndM = 25f;
        public string reverseDestination = "Dharamshala ISBT (approach)";   // the trip ends where one-way Bus Stand Road begins
        public string reverseRouteName = "Kangra → Dharamshala ISBT";

        /// <summary>Multiplier applied to waiting passengers at every stop for this drive.</summary>
        public float CrowdScale { get; private set; } = 1f;
        /// <summary>True once the reverse layout has been applied in this scene.</summary>
        public bool Reversed { get; private set; }
        /// <summary>The route variant loaded for this drive (P5-05), or null for the scene's own route.</summary>
        public RouteVariant Variant { get; private set; }
        [Tooltip("Route variants: lateral offset of the stops (m, negative = left) and where the bus starts on a route that begins at a roadside stop (m).")]
        public float variantStopLateral = -3.4f, variantStartAtStopM = 4f;

        /// <summary>Forward-route distances (m) of the kept stretch, for tests and the report.</summary>
        public float KeptFromM { get; private set; }
        public float KeptToM { get; private set; }

        void Awake()
        {
            var plan = ShiftPlan.Current;
            if (!string.IsNullOrEmpty(plan.routeId)) ApplyVariant(plan.routeId);
            else if (plan.direction == RouteDirection.Reverse) ApplyReverse();
            // before the stops spawn their first passengers (BusStop.Start): peak hour, and in a career drive the
            // driver's reputation (GDD §3.4: ×0.8 at 0, ×1.2 at 100)
            float crowd = (plan.peakCrowds ? peakCrowdFactor : 1f) * (ShiftPlan.CareerMode ? CareerModel.CrowdScale(SaveData.Current.reputation) : 1f);
            if (Mathf.Abs(crowd - 1f) > 0.01f)
                foreach (var st in FindObjectsByType<BusStop>(FindObjectsSortMode.None)) st.maxWaiting = Mathf.Max(1, Mathf.RoundToInt(st.maxWaiting * crowd));
            CrowdScale = crowd;
        }

        void Start()
        {
            var plan = ShiftPlan.Current;
            var dnw = DayNightWeather.I ? DayNightWeather.I : FindFirstObjectByType<DayNightWeather>();
            if (!dnw) return;
            if (!plan.ChangingWeather) dnw.SetWeather(plan.weather, true);   // a rain or mist duty keeps its weather (its XP depends on it)
            if (plan.id != "fwd_day") dnw.SetHour(plan.hour);
        }

        void ApplyReverse()
        {
            if (!route) route = FindFirstObjectByType<RoutePath>();
            if (!bus) bus = FindFirstObjectByType<BusController>();
            if (!arrival) arrival = FindFirstObjectByType<RouteArrival>();
            if (!route || route.points.Count < 2 || route.pointRoad.Count != route.points.Count) { Debug.LogWarning("RouteDirector: route not usable for reverse"); return; }

            // stops: remember forward position along the route and lateral before the route changes
            route.Build();
            var stops = new List<BusStop>(FindObjectsByType<BusStop>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            var stopS = new float[stops.Count]; var stopLat = new float[stops.Count];
            for (int i = 0; i < stops.Count; i++) { int h = -1; stopS[i] = route.Project(stops[i].transform.position, ref h, out stopLat[i], out _); }

            // longest run of points whose segments are not on a oneway way
            var oneWay = new HashSet<long>(oneWayWayIds);
            int n = route.points.Count, bestA = 0, bestB = n - 1, runA = -1; float bestLen = -1f;
            float[] cum = new float[n];
            for (int i = 1; i < n; i++) cum[i] = cum[i - 1] + Vector3.Distance(route.points[i], route.points[i - 1]);
            for (int i = 0; i < n - 1; i++)
            {
                bool ok = !oneWay.Contains(route.roads[route.pointRoad[i]].wayId);   // segment i → i+1 lies on way pointRoad[i]
                if (ok && runA < 0) runA = i;
                if ((!ok || i == n - 2) && runA >= 0)
                {
                    int runB = ok ? i + 1 : i;
                    if (cum[runB] - cum[runA] > bestLen) { bestLen = cum[runB] - cum[runA]; bestA = runA; bestB = runB; }
                    runA = -1;
                }
            }
            KeptFromM = cum[bestA]; KeptToM = cum[bestB];

            var pts = route.points.GetRange(bestA, bestB - bestA + 1);
            var roads = route.pointRoad.GetRange(bestA, bestB - bestA + 1);
            pts.Reverse(); roads.Reverse();
            // after reversing, segment i → i+1 is the old segment (i+1) → i, whose way is the old pointRoad of the lower index
            for (int i = 0; i < roads.Count - 1; i++) roads[i] = roads[i + 1];
            route.points = pts; route.pointRoad = roads; route.speedZones.Clear();   // no zones on this route; mapping them is not needed
            route.routeName = reverseRouteName;
            route.Build();
            Reversed = true;

            // stops: off outside the kept stretch, mirrored to the new left side inside it
            for (int i = 0; i < stops.Count; i++)
            {
                var st = stops[i];
                if (stopS[i] < KeptFromM + 15f || stopS[i] > KeptToM - 15f) { st.enabled = false; st.GetComponent<Collider>().enabled = false; continue; }
                float sNew = KeptToM - stopS[i];
                route.Sample(sNew, -Mathf.Abs(stopLat[i]), out Vector3 p, out Vector3 fwd);
                p.y = st.transform.position.y;
                if (Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f, 1, QueryTriggerInteraction.Ignore)) p.y = hit.point.y + (st.transform.position.y - GroundY(st.transform.position));
                st.transform.SetPositionAndRotation(p, Quaternion.AngleAxis(180f, Vector3.up) * st.transform.rotation);
            }

            // bus at the new start, in the left lane
            if (bus)
            {
                route.Sample(startOffsetM, route.laneOffsets[0], out Vector3 bp, out Vector3 bf);
                if (Physics.Raycast(bp + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 30f, 1, QueryTriggerInteraction.Ignore)) bp.y = hit.point.y;
                var rot = Quaternion.LookRotation(Vector3.ProjectOnPlane(bf, Vector3.up), Vector3.up);
                var rb = bus.GetComponent<Rigidbody>();
                bus.transform.SetPositionAndRotation(bp + Vector3.up * 0.5f, rot);
                if (rb) { rb.position = bp + Vector3.up * 0.5f; rb.rotation = rot; }
            }

            // arrival zone at the new end
            if (arrival)
            {
                route.Sample(route.Length - arrivalBeforeEndM, 0f, out Vector3 ap, out Vector3 af);
                if (Physics.Raycast(ap + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 30f, 1, QueryTriggerInteraction.Ignore)) ap.y = hit.point.y;
                arrival.transform.SetPositionAndRotation(ap, Quaternion.LookRotation(Vector3.ProjectOnPlane(af, Vector3.up), Vector3.up));
                arrival.stationName = reverseDestination; arrival.routeName = reverseRouteName; arrival.routeLengthM = route.Length;
            }
        }

        /// <summary>
        /// P5-05: drive a <see cref="RouteVariant"/> (Resources/Routes/&lt;id&gt;) instead of the scene's route, at play time
        /// only. The route takes the variant's points and OSM road data; the scene's stops are switched off except the ISBT
        /// station where the variant starts or ends there; the variant's real OSM stops are created on the left of travel
        /// (copies of a scene stop); the bus starts at the route start; the arrival zone moves to the route end; navigation
        /// uses the variant's own junctions. An unknown id leaves the scene's route as it is.
        /// </summary>
        void ApplyVariant(string id)
        {
            var v = Resources.Load<RouteVariant>("Routes/" + id);
            if (!v || v.points.Count < 2) { Debug.LogWarning($"RouteDirector: route variant '{id}' not found; driving the scene route"); return; }
            if (!route) route = FindFirstObjectByType<RoutePath>();
            if (!bus) bus = FindFirstObjectByType<BusController>();
            if (!arrival) arrival = FindFirstObjectByType<RouteArrival>();
            if (!route) return;

            route.points = new List<Vector3>(v.points); route.pointRoad = new List<int>(v.pointRoad);
            route.roads = new List<RoutePath.RoadInfo>(v.roads); route.speedZones.Clear();
            route.routeName = v.routeName;
            route.Build();
            Variant = v;
            float L = route.Length;

            // stops: the ISBT station stop stays where the route starts or ends there; every other scene stop is off
            var scene = new List<BusStop>(FindObjectsByType<BusStop>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
            BusStop template = scene.Find(s => s.stopType == StopType.BusStop && !s.isTerminus);
            route.Sample(0f, 0f, out Vector3 r0, out _); route.Sample(L, 0f, out Vector3 r1, out _);
            BusStop isbt = null; float best = 150f;
            foreach (var s in scene)
            {
                if (s.stopType == StopType.BusStop) continue;
                float d = Mathf.Min(v.startsAtIsbt ? Vector3.Distance(s.transform.position, r0) : 1e9f, v.endsAtIsbt ? Vector3.Distance(s.transform.position, r1) : 1e9f);
                if (d < best) { best = d; isbt = s; }
            }
            var created = new List<BusStop>();
            int seq = 1;
            if (isbt && v.startsAtIsbt) { isbt.sequence = seq++; isbt.distanceFromStartM = 0f; isbt.isTerminus = false; }
            if (template)
                for (int i = 0; i < v.stops.Count; i++)
                {
                    var d = v.stops[i];
                    bool last = i == v.stops.Count - 1 && !v.endsAtIsbt;
                    float s = Mathf.Clamp(d.s, 0f, L);
                    if (last) s = Mathf.Min(s, L - arrivalBeforeEndM - 15f);   // the bus serves the terminal stop before the arrival zone
                    // left of the road's direction over ±8 m. Where the route makes a short out-and-back through a junction
                    // (OSM link roads, e.g. Sheela Chowk) that point can lie beside the other leg: then the stop moves along
                    // the route (≤ 30 m, the OSM stop match distance) to the nearest place where it is on the left
                    Vector3 p = Vector3.zero, f = Vector3.forward; float placedS = s;
                    foreach (float o in new[] { 0f, 5f, -5f, 10f, -10f, 15f, -15f, 20f, -20f, 25f, -25f, 30f, -30f })
                    {
                        float so = Mathf.Clamp(s + o, 0f, L);
                        route.Sample(so, 0f, out Vector3 c, out _);
                        route.Sample(Mathf.Max(0f, so - 8f), 0f, out Vector3 a, out _); route.Sample(Mathf.Min(L, so + 8f), 0f, out Vector3 b, out _);
                        f = b - a; f.y = 0f; if (f.sqrMagnitude < 1e-4f) route.Sample(so, 0f, out _, out f);
                        f.y = 0f; f.Normalize();
                        p = c + Vector3.Cross(Vector3.up, f) * variantStopLateral; placedS = so;
                        int hint = -1; float ps = route.Project(p, ref hint, out float lat, out _);
                        if (lat < -1f && Mathf.Abs(ps - so) < 10f) break;
                    }
                    s = placedS;
                    p.y = GroundY(p);
                    var go = Instantiate(template.gameObject, template.transform.parent);
                    go.name = $"BusStop_V{seq:00}_{d.name}";
                    go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Vector3.ProjectOnPlane(f, Vector3.up), Vector3.up));
                    var st = go.GetComponent<BusStop>();
                    st.stopName = d.name; st.hindiName = d.hindiName; st.osmId = d.osmId; st.hasOsmName = d.named;
                    st.latitude = d.latitude; st.longitude = d.longitude; st.distanceFromStartM = s; st.sequence = seq++;
                    st.wayId = d.wayId; st.leftSideOfTravel = true; st.isTerminus = last; st.stopType = StopType.BusStop;
                    created.Add(st);
                }
            if (isbt && v.endsAtIsbt) { isbt.sequence = seq++; isbt.distanceFromStartM = L; isbt.isTerminus = true; }
            foreach (var s in scene)
            {
                if (s == isbt) continue;
                s.enabled = false; var col = s.GetComponent<Collider>(); if (col) col.enabled = false;
            }

            // bus at the start, in the left lane
            if (bus)
            {
                route.Sample(v.startsAtIsbt ? startOffsetM : variantStartAtStopM, route.laneOffsets[0], out Vector3 bp, out Vector3 bf);
                bp.y = GroundY(bp);
                var rot = Quaternion.LookRotation(Vector3.ProjectOnPlane(bf, Vector3.up), Vector3.up);
                var rb = bus.GetComponent<Rigidbody>();
                bus.transform.SetPositionAndRotation(bp + Vector3.up * 0.5f, rot);
                if (rb) { rb.position = bp + Vector3.up * 0.5f; rb.rotation = rot; }
            }

            // arrival zone at the end
            if (arrival)
            {
                route.Sample(Mathf.Max(0f, L - (v.endsAtIsbt ? arrivalBeforeEndM : 5f)), 0f, out Vector3 ap, out Vector3 af);
                ap.y = GroundY(ap);
                arrival.transform.SetPositionAndRotation(ap, Quaternion.LookRotation(Vector3.ProjectOnPlane(af, Vector3.up), Vector3.up));
                if (!v.endsAtIsbt) { var box = arrival.GetComponent<BoxCollider>(); if (box) { box.size = new Vector3(9f, 6f, 8f); box.center = new Vector3(0f, 3f, 0f); } }
                arrival.stationName = v.destination; arrival.routeName = v.routeName; arrival.routeLengthM = L;
            }

            // navigation: this route's own junctions (a copy of the map data; the asset is not changed)
            var nav = FindFirstObjectByType<NavigationManager>();
            if (nav && nav.data)
            {
                var d = Instantiate(nav.data);
                d.junctions = v.junctions; d.branches = v.branches;
                var ids = new List<long>(); foreach (var r in v.roads) ids.Add(r.wayId); d.routeWayIds = ids.ToArray();
                nav.data = d;
            }
        }

        static float GroundY(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f, 1, QueryTriggerInteraction.Ignore) ? hit.point.y : p.y;
    }
}
