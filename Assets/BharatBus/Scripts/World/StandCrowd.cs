using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// People at bus stops and stations (P2-03): figures waiting inside each stop's waiting area (facing the road) and a
    /// few pacing along it at stations. Only stops within <see cref="activeRadius"/> of the player's bus are populated
    /// (others stay inactive, pooled), checked twice a second; the Low profile shows half the people. Figures have no
    /// colliders and never stand on the carriageway (they stay inside the waiting-area box). Placement is decoration
    /// (APPROXIMATION); stop positions are the real OSM stops.
    /// Usage: one StandCrowd in the scene with the four person prefabs.
    /// </summary>
    public class StandCrowd : MonoBehaviour
    {
        public PersonFigure[] prefabs;
        public int perStop = 4, perStation = 10, walkersPerStation = 3;
        public float activeRadius = 220f;
        public LayerMask groundMask = 1;

        class Group { public BusStop stop; public List<PersonFigure> people = new List<PersonFigure>(); public List<Walker> walkers = new List<Walker>(); public bool built, active; }
        class Walker { public PersonFigure fig; public Vector3 a, b; public float t, speed, pause; public bool toB; }
        readonly List<Group> groups = new List<Group>();
        float checkT;

        void Start()
        {
            foreach (var s in BusStop.All) if (s && s.waitingArea) groups.Add(new Group { stop = s });
        }

        void Update()
        {
            float dt = Time.deltaTime;
            checkT -= dt;
            if (checkT <= 0f)
            {
                checkT = 0.5f;
                var p = RouteTracker.Player ? RouteTracker.Player.transform.position : (Camera.main ? Camera.main.transform.position : Vector3.zero);
                foreach (var g in groups)
                {
                    bool want = (g.stop.transform.position - p).sqrMagnitude < activeRadius * activeRadius;
                    if (want && !g.built) Build(g);
                    if (want != g.active) { g.active = want; foreach (var f in g.people) if (f) f.gameObject.SetActive(want); }
                }
            }
            foreach (var g in groups)
            {
                if (!g.active) continue;
                foreach (var f in g.people) if (f && f.gameObject.activeSelf && !IsWalker(g, f)) f.Tick(0f, dt);
                foreach (var w in g.walkers) Walk(w, dt);
            }
        }

        static bool IsWalker(Group g, PersonFigure f) { foreach (var w in g.walkers) if (w.fig == f) return true; return false; }

        int Count(int n) => MobileQuality.Current == MobileQuality.Profile.Low ? Mathf.Max(1, n / 2) : n;

        void Build(Group g)
        {
            g.built = true;
            var area = g.stop.waitingArea;
            bool station = g.stop.stopType == StopType.BusStation || g.stop.stopType == StopType.BusTerminal;
            int n = Count(station ? perStation : perStop), nw = station ? Count(walkersPerStation) : 0;
            var rnd = new System.Random(g.stop.GetInstanceID());
            // the station's real yard outline, when this stop is a station
            Vector3[] yard = null; Vector3 yMin = Vector3.zero, yMax = Vector3.zero;
            if (station)
            {
                BusStationInfo best = null; float bd = float.MaxValue;
                foreach (var info in FindObjectsByType<BusStationInfo>(FindObjectsSortMode.None))
                {
                    if (info.footprint == null || info.footprint.Length < 3) continue;
                    var c = Vector3.zero; foreach (var q in info.footprint) c += q; c /= info.footprint.Length;
                    float d = (c - area.position).sqrMagnitude; if (d < bd) { bd = d; best = info; }
                }
                if (best != null && bd < 300f * 300f)
                {
                    yard = best.footprint; yMin = yard[0]; yMax = yard[0];
                    foreach (var q in yard) { yMin = Vector3.Min(yMin, q); yMax = Vector3.Max(yMax, q); }
                }
            }
            // face the road: the route point nearest to the stop
            Vector3 face = -area.right;
            if (RoutePath.Main)
            {
                int hint = -1; float s = RoutePath.Main.Project(area.position, ref hint, out _, out _);
                RoutePath.Main.Sample(s, 0f, out var rp, out _);
                var d = rp - area.position; d.y = 0; if (d.sqrMagnitude > 0.01f) face = d.normalized;
            }
            for (int i = 0; i < n + nw; i++)
            {
                // a spot inside the waiting area that keeps clear of the driving line (station yards put some waiting
                // areas next to the route): half the road width + 1 m from the route centre, else skip this person
                Vector3 local = Vector3.zero, pos = Vector3.zero; bool ok = false;
                for (int tries = 0; tries < (yard != null ? 80 : 8) && !ok; tries++)
                {
                    if (yard != null)
                    {
                        // stations: anywhere on the open yard (REAL OSM outline), away from the driving line
                        pos = new Vector3(Mathf.Lerp(yMin.x, yMax.x, (float)rnd.NextDouble()), area.position.y, Mathf.Lerp(yMin.z, yMax.z, (float)rnd.NextDouble()));   // at yard height: the ray starts 60 m above it
                        if (!Inside(yard, pos)) continue;
                        var off = pos - area.position; off.y = 0; if (off.sqrMagnitude > 30f * 30f) continue;   // gather near the stand, not across the whole yard
                        ok = OpenGround(pos, out pos) && ClearOfRoute(pos, 2f);
                        local = area.InverseTransformPoint(pos);
                    }
                    else
                    {
                        local = new Vector3((float)rnd.NextDouble() - 0.5f, 0f, (float)rnd.NextDouble() - 0.5f) * 0.9f;
                        pos = Ground(area.TransformPoint(local));
                        ok = ClearOfRoute(pos, 1f);
                    }
                }
                if (!ok) continue;
                var pf = prefabs[rnd.Next(prefabs.Length)];
                var f = Instantiate(pf, transform);
                float jitter = ((float)rnd.NextDouble() - 0.5f) * 60f;
                f.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Quaternion.Euler(0, jitter, 0) * face));
                g.people.Add(f);
                if (i >= n)
                {
                    // pace +-3 m around this person's own spot, along the waiting area; only if both ends keep clear of the route
                    var a = Ground(pos - area.forward * 3f); var b = Ground(pos + area.forward * 3f);
                    if (ClearOfRoute(a, yard != null ? 2f : 1f) && ClearOfRoute(b, yard != null ? 2f : 1f))
                        g.walkers.Add(new Walker { fig = f, a = a, b = b, t = 0.5f, speed = 1.0f + (float)rnd.NextDouble() * 0.3f, toB = rnd.Next(2) == 0 });
                }
            }
        }

        void Walk(Walker w, float dt)
        {
            if (!w.fig || !w.fig.gameObject.activeSelf) return;
            if (w.pause > 0f) { w.pause -= dt; w.fig.Tick(0f, dt); return; }
            float len = Mathf.Max(0.5f, Vector3.Distance(w.a, w.b));
            w.t += w.speed * dt / len * (w.toB ? 1f : -1f);
            if (w.t >= 1f || w.t <= 0f) { w.t = Mathf.Clamp01(w.t); w.toB = !w.toB; w.pause = 1.5f + Random.value * 3f; }
            var from = w.toB ? w.a : w.b; var to = w.toB ? w.b : w.a;
            w.fig.transform.position = Vector3.Lerp(w.a, w.b, w.t);
            var dir = to - from; dir.y = 0; if (dir.sqrMagnitude > 0.01f) w.fig.transform.rotation = Quaternion.RotateTowards(w.fig.transform.rotation, Quaternion.LookRotation(dir), 200f * dt);
            w.fig.Tick(w.speed, dt);
        }

        /// <summary>True when <paramref name="p"/> is more than half the road width + <paramref name="margin"/> from the
        /// route centre line (people never stand on or next to the driving line). Shared with BusStop (P3-01).</summary>
        public static bool ClearOfRoute(Vector3 p, float margin)
        {
            var r = RoutePath.Main; if (!r) return true;
            int hint = -1; float s = r.Project(p, ref hint, out _, out float dist);
            var info = r.RoadAt(s); float half = (info != null && info.widthM > 1f ? info.widthM : 6.4f) * 0.5f;
            return dist > half + margin;
        }

        static bool Inside(Vector3[] ring, Vector3 p)
        {
            bool inside = false;
            for (int i = 0, j = ring.Length - 1; i < ring.Length; j = i++)
                if ((ring[i].z > p.z) != (ring[j].z > p.z) && p.x < (ring[j].x - ring[i].x) * (p.z - ring[i].z) / (ring[j].z - ring[i].z) + ring[i].x) inside = !inside;
            return inside;
        }

        /// <summary>The first surface from above is the paved yard or terrain (not a building, wall, prop or vehicle).</summary>
        static bool OpenGround(Vector3 p, out Vector3 ground)
        {
            ground = p;
            if (!Physics.Raycast(p + Vector3.up * 60f, Vector3.down, out var hit, 200f, ~0, QueryTriggerInteraction.Ignore)) return false;
            ground = hit.point;
            return hit.collider is TerrainCollider || hit.collider.name.StartsWith("Road_Station");
        }

        Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out var hit, 20f, groundMask, QueryTriggerInteraction.Ignore)) return hit.point;
            return p;
        }
    }
}
