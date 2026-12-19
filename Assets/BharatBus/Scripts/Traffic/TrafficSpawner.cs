using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Keeps a pool of traffic inside a window around the player (default ±1.5 km), so a long route stays busy without
    /// simulating hundreds of vehicles. Vehicles that drift out of the window are moved, out of sight, to the far edge
    /// ahead of the player.
    /// P2-02: follows <see cref="RouteTracker"/> (PassengerManager is P3); on a point-to-point route traffic stays
    /// <see cref="endMargin"/> inside both ends (the bus stations) and turns round there; spawn spacing uses vehicle
    /// lengths so nothing starts overlapped (the old spacing clamped every vehicle behind the start onto s = 0); density
    /// Off / Light / Normal for the settings panel and the tests.
    /// Usage: <c>TrafficSpawner.SetDensity(TrafficSpawner.Density.Light)</c>.
    /// </summary>
    public class TrafficSpawner : MonoBehaviour
    {
        [System.Serializable]
        public class Entry
        {
            public TrafficVehicle prefab;
            [Tooltip("How many of this vehicle in each direction (Normal density).")]
            public int perDirection = 2;
        }

        public enum Density { Off, Light, Normal }
        public static readonly string[] DensityNames = { "Off", "Light", "Normal" };
        /// <summary>Session-wide density (Normal at start; the test runner sets Off).</summary>
        public static Density Current { get; private set; } = Density.Normal;
        static bool chosen;                     // the player (or a test) picked a density: the profile default no longer applies
        static TrafficSpawner instance;

        /// <summary>Default density for a graphics profile: Light on Low (measured: Normal traffic adds +5.2 % worst-point
        /// batches and ~0.3 ms main thread on Low, at the edge of the budget rule), Normal otherwise.</summary>
        public static Density DefaultFor(MobileQuality.Profile p) => p == MobileQuality.Profile.Low ? Density.Light : Density.Normal;

        public List<Entry> vehicles = new List<Entry>();
        public float window = 1500f;
        public float minSpawnDistance = 400f;   // never pop a vehicle in closer than this
        public float minLaneGap = 35f;
        [Tooltip("Point-to-point routes: traffic stays this far inside both ends (the bus stations) and turns round there.")]
        public float endMargin = 250f;

        readonly List<TrafficVehicle> pool = new List<TrafficVehicle>();
        readonly List<bool> inLight = new List<bool>();     // part of the Light subset
        float checkT;

        float SMin(RoutePath r) => r.loop ? 0f : Mathf.Min(endMargin, r.Length * 0.25f);
        float SMax(RoutePath r) => r.loop ? r.Length : Mathf.Max(r.Length - endMargin, r.Length * 0.75f);

        void Awake() { instance = this; if (!chosen) Current = DefaultFor(MobileQuality.Current); }
        void OnEnable() { MobileQuality.OnProfileChanged += ProfileChanged; }
        void OnDisable() { MobileQuality.OnProfileChanged -= ProfileChanged; }
        void OnDestroy() { if (instance == this) instance = null; }
        void ProfileChanged(MobileQuality.Profile p) { if (!chosen) { Current = DefaultFor(p); Apply(); } }

        void Start()
        {
            var route = RoutePath.Main;
            if (!route) { Debug.LogWarning("TrafficSpawner: no RoutePath in scene."); return; }
            float playerS = RouteTracker.Player ? RouteTracker.Player.RouteS : 0f;
            float lo = SMin(route), hi = SMax(route);

            foreach (int dir in new[] { 1, -1 })
            {
                float lane = route.laneOffsets[dir > 0 ? 0 : Mathf.Min(1, route.laneOffsets.Length - 1)];
                var list = new List<(TrafficVehicle p, bool light)>();
                foreach (var e in vehicles)
                    for (int i = 0; i < e.perDirection; i++) if (e.prefab) list.Add((e.prefab, false));
                Shuffle(list);
                // Light = every other vehicle after the shuffle (about half, mixed types); the old rule (half of each
                // type, rounded up) put every vehicle in Light when each type has one per direction
                for (int i = 0; i < list.Count; i++) list[i] = (list[i].p, i % 2 == 0);
                // spread along the window, clipped to the drivable span, spaced by length + a gap
                float a = Mathf.Max(lo, playerS - window), b = Mathf.Min(hi, playerS + window);
                float span = Mathf.Max(0f, b - a), need = 0f;
                foreach (var (p, _) in list) need += p.length + minLaneGap * 0.5f;
                float slack = Mathf.Max(0f, span - need) / Mathf.Max(1, list.Count);
                float s = a + Random.Range(0f, slack);
                foreach (var (p, light) in list)
                {
                    if (s > b) break;                                                 // window too short for all of them
                    float sp = s + p.length * 0.5f;
                    if (dir > 0 && Mathf.Abs(sp - playerS) < 60f) { s += 120f; sp = s + p.length * 0.5f; if (s > b) break; }   // never on top of the bus
                    var v = Instantiate(p, transform);
                    v.sMin = lo; v.sMax = hi;
                    v.Place(sp, dir, lane);
                    pool.Add(v); inLight.Add(light);
                    s += p.length + minLaneGap * 0.5f + Random.Range(0f, slack);
                }
            }
            Apply();
        }

        /// <summary>Change the traffic density for this session (settings panel, tests).</summary>
        public static void SetDensity(Density d) { Current = d; chosen = true; if (instance) instance.Apply(); }

        void Apply()
        {
            for (int i = 0; i < pool.Count; i++)
                if (pool[i]) pool[i].gameObject.SetActive(Current == Density.Normal || (Current == Density.Light && inLight[i]));
        }

        void Update()
        {
            var route = RoutePath.Main;
            var pm = RouteTracker.Player;
            if (!route || !pm || Current == Density.Off) return;
            checkT -= Time.deltaTime;
            if (checkT > 0) return;
            checkT = 0.5f;
            float lo = SMin(route), hi = SMax(route);
            int fwd = 0, back = 0;
            foreach (var v in pool) if (v && v.gameObject.activeSelf) { if (v.dir > 0) fwd++; else back++; }

            foreach (var v in pool)
            {
                if (!v || !v.gameObject.activeSelf) continue;
                float d = route.Delta(v.s, pm.RouteS);
                if (Mathf.Abs(d) < window) continue;
                if (Vector3.Distance(v.transform.position, pm.transform.position) < minSpawnDistance) continue;
                // move to the far edge ahead of the player (or behind, near the end of the route), in a free spot
                for (int tries = 0; tries < 6; tries++)
                {
                    float s = pm.RouteS + Random.Range(window * 0.7f, window * 0.98f);
                    if (!route.loop && s > hi) s = pm.RouteS - Random.Range(window * 0.7f, window * 0.98f);
                    if (!route.loop && (s < lo || s > hi)) continue;
                    s = route.Wrap(s);
                    // living traffic: back into its home lane (not the lane of an overtake it was making), and into the
                    // direction that has fewer vehicles, so turning round at a route end cannot empty one direction
                    int nd = v.dir;
                    if (nd > 0 && fwd > back + 1) nd = -1; else if (nd < 0 && back > fwd + 1) nd = 1;
                    float laneFor = nd > 0 ? route.laneOffsets[0] : route.laneOffsets[Mathf.Min(1, route.laneOffsets.Length - 1)];
                    if (Free(route, s, v, laneFor)) { if (nd != v.dir) { if (nd > 0) { fwd++; back--; } else { back++; fwd--; } } v.Place(s, nd, laneFor); break; }
                }
            }
        }

        /// <summary>No vehicle within <see cref="minLaneGap"/> of <paramref name="s"/> in the lane the vehicle will drive
        /// (<paramref name="lane"/>; the vehicle's own lane when NaN), counting where others actually are (an overtaker
        /// in that lane counts too).</summary>
        bool Free(RoutePath route, float s, TrafficVehicle self, float lane = float.NaN)
        {
            float l = float.IsNaN(lane) ? self.lane : lane;
            foreach (var o in pool)
                if (o && o != self && o.gameObject.activeSelf && Mathf.Abs(o.LaneNow - l) < 1.6f && Mathf.Abs(route.Delta(o.s, s)) < minLaneGap) return false;
            return true;
        }

        static void Shuffle<T>(List<T> l)
        {
            for (int i = l.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (l[i], l[j]) = (l[j], l[i]); }
        }
    }
}
