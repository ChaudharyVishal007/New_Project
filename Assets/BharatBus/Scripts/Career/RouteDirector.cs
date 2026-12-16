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
        /// <summary>Forward-route distances (m) of the kept stretch, for tests and the report.</summary>
        public float KeptFromM { get; private set; }
        public float KeptToM { get; private set; }

        void Awake()
        {
            var plan = ShiftPlan.Current;
            if (plan.direction == RouteDirection.Reverse) ApplyReverse();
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
            if (dnw && plan.id != "fwd_day") { dnw.SetWeather(plan.weather, true); dnw.SetHour(plan.hour); }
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

        static float GroundY(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 6f, Vector3.down, out RaycastHit hit, 20f, 1, QueryTriggerInteraction.Ignore) ? hit.point.y : p.y;
    }
}
