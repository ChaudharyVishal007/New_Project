using System;
using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;

namespace BharatBus
{
    public enum NavCue { Prepare, Approach, Now, StopAhead, ArrivedStop, Arrived, OffRoute, WrongWay, BackOnRoute }

    /// <summary>
    /// Offline real-time navigation for the player bus. Source of truth is the scene's RoutePath (the same route the
    /// importer built from OSM); this class never moves, resamples or replaces it.
    ///
    /// Every 1/updateHz s: project the real bus position on the route (RoutePath.Project with a segment hint),
    /// derive progress, lateral offset, heading agreement, next maneuver, next stop, ETA and trip state.
    /// The HUD reads the public state; the map reads the bus transform every frame for a smooth marker.
    /// No per-frame allocation, no LINQ, no terrain queries (elevation comes from the pre-sampled route).
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class NavigationManager : MonoBehaviour
    {
        public static NavigationManager I { get; private set; }

        [Header("Sources (found automatically when empty)")]
        public NavMapData data;
        public RoutePath route;
        public BusController bus;

        [Header("Behaviour")]
        public float updateHz = 10f;
        [Tooltip("Farther than this from the route centre-line = off route (m).")]
        public float offRouteDistance = 25f;
        [Tooltip("Trip completes within this distance of the route end (plus progress validation).")]
        public float destinationRadius = 60f;
        [Tooltip("Share of the route's 5 % checkpoints that must have been passed in order before arrival counts.")]
        [Range(0.5f, 1f)] public float requiredCheckpoints = 0.9f;
        [Tooltip("Cue distances (m) before a maneuver: prepare, approach. 'Now' scales with speed.")]
        public float prepareDistance = 500f, approachDistance = 200f;

        // ---------- state (read by HUD / tests)
        public NavigationRoute Route { get; private set; }
        public bool Ready => Route != null;
        public float S { get; private set; }                    // m along the route
        public float Lateral { get; private set; }              // m, + = right of centre-line
        public float DistanceFromRoute { get; private set; }
        public float Remaining => Route != null ? Mathf.Max(0, Route.Length - S) : 0;
        public float Progress01 => Route != null && Route.Length > 0 ? Mathf.Clamp01(S / Route.Length) : 0;
        public float SpeedKmh { get; private set; }
        public bool OffRoute { get; private set; }
        public bool WrongWay { get; private set; }
        public bool Reversing { get; private set; }
        public bool Stopped { get; private set; }
        public int NextManeuverIndex { get; private set; } = -1;
        public Maneuver NextManeuver => Route != null && NextManeuverIndex >= 0 ? Route.maneuvers[NextManeuverIndex] : default;
        public float DistanceToManeuver { get; private set; }
        public BusStop NextStop { get; private set; }
        public float DistanceToStop { get; private set; }
        public bool AtStop { get; private set; }
        public float EtaSeconds { get; private set; }
        public float PaceRatio => pace;
        public float Elevation { get; private set; }
        public float Grade { get; private set; }
        public string CurrentRoad { get; private set; } = "";
        public string CurrentRef { get; private set; } = "";
        /// <summary>Posted limit from OSM maxspeed (0 when the way has no maxspeed tag — never estimated).</summary>
        public int SpeedLimitKmh { get; private set; }
        public string DestinationName => Route != null ? Route.Destination : "";

        public struct TripStats
        {
            public bool started, complete;
            public float startTime, endTime, odometerM;
            public int stopsTotal, stopsCompleted, checkpoints;
            public float Duration => started ? (complete ? endTime : Time.time) - startTime : 0f;
            public float AvgKmh => Duration > 1f ? odometerM / Duration * 3.6f : 0f;
        }
        public TripStats Trip;
        public IReadOnlyList<BusStop> Stops => stops;

        public event Action<NavCue, Maneuver> OnCue;
        public event Action OnTripComplete;

        // ---------- internals
        readonly List<BusStop> stops = new List<BusStop>();
        readonly HashSet<BusStop> stoppedAt = new HashSet<BusStop>();
        int hint = -1, cueManeuver = -1, cueLevel, stopCued = -1;
        float tickT, pace = 1f, paceActual, paceExpected, lastS, wrongT, offT, lastTickTime;
        bool offAnnounced;
        int checkpointNext;
        const int Checkpoints = 20;

        void Awake()
        {
            if (I != null && I != this) { Destroy(this); return; }
            I = this;
        }

        void OnDestroy() { if (I == this) I = null; }

        void Start()
        {
            if (!route) route = RoutePath.Main ? RoutePath.Main : FindFirstObjectByType<RoutePath>();
            if (!bus) bus = FindFirstObjectByType<BusController>();
            if (!route || route.Count < 2 || !bus) { Debug.LogWarning("Navigation: no route or bus — navigation disabled"); enabled = false; return; }
            route.Build();
            Route = new NavigationRoute(route, data, FindDestinationName());
            RefreshStops();
            Tick(true);
            lastS = S;
        }

        string FindDestinationName()
        {
            var arrival = FindFirstObjectByType<RouteArrival>();
            if (arrival && !string.IsNullOrEmpty(arrival.stationName)) return arrival.stationName;
            foreach (var st in FindObjectsByType<BusStationInfo>(FindObjectsSortMode.None))
                if (st.isRouteEnd && !string.IsNullOrEmpty(st.osmName)) return st.osmName;
            return "";
        }

        /// <summary>Stops in route order (BusStop data from the OSM import). Call again if stops change.</summary>
        public void RefreshStops()
        {
            stops.Clear();
            foreach (var st in BusStop.All) { st.ComputeRouteS(); stops.Add(st); }
            stops.Sort((a, b) => a.RouteS.CompareTo(b.RouteS));
            Trip.stopsTotal = stops.Count;
        }

        /// <summary>Forget trip progress (e.g. after the bus is placed back at the start).</summary>
        public void ResetTrip()
        {
            Trip = default; Trip.stopsTotal = stops.Count;
            stoppedAt.Clear(); checkpointNext = 0; pace = 1f; paceActual = paceExpected = 0f;
            cueManeuver = -1; stopCued = -1; hint = -1;
            Tick(true); lastS = S;
        }

        void Update()
        {
            float v = bus.SpeedKmh;
            if (Trip.started && !Trip.complete) Trip.odometerM += v / 3.6f * Time.deltaTime;
            if (!Trip.started && v > 1f) { Trip.started = true; Trip.startTime = Time.time; }
            tickT -= Time.deltaTime;
            if (tickT > 0f) return;
            tickT = 1f / Mathf.Max(1f, updateHz);
            Tick(false);
        }

        public static readonly ProfilerMarker TickMarker = new ProfilerMarker("Navigation.Tick");
        void Tick(bool first)
        {
            using var prof = TickMarker.Auto();
            var t = bus.transform;
            float s = route.Project(t.position, ref hint, out float lat, out float dist);
            SpeedKmh = bus.SpeedKmh;
            Stopped = SpeedKmh < 1f;
            DistanceFromRoute = dist; Lateral = lat;

            // ----- off route: keep the last good progress so distances do not jump to a far-away part of the route
            bool off = dist > offRouteDistance;
            offT = off ? offT + 1f / updateHz : 0f;
            if (off && offT > 1.5f && !OffRoute) { OffRoute = true; Cue(NavCue.OffRoute, default); }
            if (!off && OffRoute) { OffRoute = false; Cue(NavCue.BackOnRoute, default); }
            if (!off || first) S = s;

            // ----- direction of travel vs route
            route.Sample(S, 0, out _, out var rf); rf.y = 0;
            var fwd = t.forward; fwd.y = 0;
            float agree = Vector3.Dot(fwd.normalized, rf.normalized);
            Reversing = bus.Reverse && SpeedKmh > 1f;
            bool wrong = !Reversing && SpeedKmh > 8f && agree < -0.3f;
            wrongT = wrong ? wrongT + 1f / updateHz : 0f;
            if (wrongT > 2f && !WrongWay) { WrongWay = true; Cue(NavCue.WrongWay, default); }
            if (!wrong) WrongWay = false;

            // ----- road + mountain info (pre-sampled, no terrain queries)
            Elevation = Route.ElevationAt(S);
            Grade = Route.GradeAt(S) * (agree < 0 ? -1f : 1f);
            CurrentRoad = Route.RoadName(S); CurrentRef = Route.RoadRef(S);
            var ri = route.RoadAt(S);
            SpeedLimitKmh = ri != null && ri.speedFromOsm && ri.maxSpeedKmh > 0f ? Mathf.RoundToInt(ri.maxSpeedKmh) : 0;

            // ----- checkpoints (route-progress validation for arrival)
            // a checkpoint counts only when the bus is just past it (≤ 400 m): they must be passed in order, so a reset
            // or teleport near the end cannot tick them all off at once
            while (checkpointNext < Checkpoints && S >= Route.Length * checkpointNext / Checkpoints && S < Route.Length * checkpointNext / Checkpoints + 400f) checkpointNext++;
            Trip.checkpoints = checkpointNext;

            // ----- next maneuver (first one ahead; a maneuver stays current until 10 m past it)
            int idx = -1;
            var ms = Route.maneuvers;
            for (int i = 0; i < ms.Count; i++) if (ms[i].s > S - 10f) { idx = i; break; }
            if (idx != NextManeuverIndex) { NextManeuverIndex = idx; cueLevel = 0; }
            DistanceToManeuver = idx >= 0 ? Mathf.Max(0f, ms[idx].s - S) : 0f;
            if (!first && idx >= 0 && !OffRoute && !WrongWay) ManeuverCues(ms[idx]);

            // ----- next stop
            BusStop next = null; float best = float.MaxValue;
            AtStop = false;
            for (int i = 0; i < stops.Count; i++)
            {
                var st = stops[i];
                if (!st) continue;
                bool inside = st.Contains(t.position);
                if (inside && Stopped && stoppedAt.Add(st)) { Trip.stopsCompleted = stoppedAt.Count; Cue(NavCue.ArrivedStop, default); }
                if (inside) { AtStop = true; next = st; best = 0f; break; }
                float d = st.RouteS - S;
                if (d > -15f && d < best) { best = d; next = st; }
            }
            NextStop = next; DistanceToStop = next ? Mathf.Max(0f, best) : 0f;
            if (next && !AtStop && DistanceToStop < 300f && stopCued != next.GetInstanceID() && !first)
            { stopCued = next.GetInstanceID(); Cue(NavCue.StopAhead, default); }

            // ----- ETA: expected time to go (speed limits + curves) × the driver's own measured pace
            float ds = S - lastS;
            if (!first && ds > 0f && ds < 200f && SpeedKmh >= 8f)   // stops and crawling (pulling away, queues) are momentary
            {
                float e = Route.ExpectedTimeAt(S) - Route.ExpectedTimeAt(lastS);
                float a = Time.time - lastTickTime;
                const float Decay = 0.995f;          // ≈ 200 s memory of driving time
                paceActual = paceActual * Decay + a; paceExpected = paceExpected * Decay + e;
                // 120 s prior at pace 1: brief acceleration/braking cannot swing the ETA; sustained slow/fast driving still moves it
                const float Prior = 120f;
                pace = Mathf.Clamp((paceActual + Prior) / (paceExpected + Prior), 0.6f, 3f);
            }
            lastS = S; lastTickTime = Time.time;
            EtaSeconds = Mathf.Max(0f, Route.ExpectedTimeAt(Route.Length) - Route.ExpectedTimeAt(S)) * pace;

            // ----- a finished trip resets once the bus is back on the route far from the destination (new trip)
            if (Trip.complete && Remaining > 1000f && !off) { ResetTrip(); return; }

            // ----- arrival: near the end AND most checkpoints passed in order (never on a shortcut or by reversing in)
            if (!Trip.complete && Trip.started && Remaining <= destinationRadius && dist < offRouteDistance
                && checkpointNext >= Mathf.CeilToInt(Checkpoints * requiredCheckpoints))
            {
                Trip.complete = true; Trip.endTime = Time.time;
                Cue(NavCue.Arrived, Route.maneuvers[Route.maneuvers.Count - 1]);
                OnTripComplete?.Invoke();
            }
        }

        void ManeuverCues(Maneuver m)
        {
            if (m.type == ManeuverType.Arrive) return;
            if (m.IsBend && Mathf.Abs(m.angle) < 135f) return;       // only hairpins get voice cues; sharp bends are shown
            float v = SpeedKmh / 3.6f;
            float now = Mathf.Max(40f, v * 4f);
            int level = DistanceToManeuver <= now ? 3 : DistanceToManeuver <= approachDistance ? 2 : DistanceToManeuver <= prepareDistance && v > 8f ? 1 : 0;
            if (level > cueLevel)
            {
                cueLevel = level;
                Cue(level == 3 ? NavCue.Now : level == 2 ? NavCue.Approach : NavCue.Prepare, m);
            }
        }

        void Cue(NavCue c, Maneuver m) => OnCue?.Invoke(c, m);

        // ---------- helpers for UI / tests
        public static string FormatDistance(float m)
        {
            if (m >= 10000f) return (m / 1000f).ToString("0") + " km";
            if (m >= 1000f) return (m / 1000f).ToString("0.0") + " km";
            if (m >= 300f) return (Mathf.Round(m / 50f) * 50f).ToString("0") + " m";
            return (Mathf.Round(m / 10f) * 10f).ToString("0") + " m";
        }
    }
}
