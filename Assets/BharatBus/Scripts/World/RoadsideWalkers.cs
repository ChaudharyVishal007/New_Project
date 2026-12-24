using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// People walking along the roadside near the bus stops, singly or in pairs, on the verge and never on the carriageway.
    /// A small pool is reused round the player's bus; they turn their heads as the bus comes by. Placement is decoration
    /// (APPROXIMATION) along the real route. No colliders. Usage: one in the scene next to StandCrowd.
    /// </summary>
    public class RoadsideWalkers : MonoBehaviour
    {
        public PersonFigure[] prefabs;
        [Tooltip("People in the pool (the Low profile uses half).")] public int count = 10;
        [Tooltip("Only within this distance of a stop: villages and bazaars, not empty hillside.")] public float nearStop = 450f;
        public float showAhead = 190f, hideBehind = 70f;
        [Tooltip("Metres from the road edge.")] public float verge = 1.5f;

        class Walker { public PersonFigure fig; public float s, side, speed, y; public int dir; public bool active; public float checkAt; }
        readonly List<Walker> pool = new List<Walker>(); float checkT; int hint = -1;
        public int Active { get { int n = 0; foreach (var w in pool) if (w.active) n++; return n; } }

        void Start()
        {
            if (prefabs == null || prefabs.Length == 0) return;
            int n = MobileQuality.Current == MobileQuality.Profile.Low ? count / 2 : count;
            for (int i = 0; i < n; i++) { var f = Instantiate(prefabs[(i * 5 + 3) % prefabs.Length], transform); f.gameObject.SetActive(false); pool.Add(new Walker { fig = f }); }
        }

        void Update()
        {
            var r = RoutePath.Main; var bus = RouteTracker.Player ? RouteTracker.Player.transform : null; if (!r || !bus) return;
            float dt = Time.deltaTime, sBus = r.Project(bus.position, ref hint, out _, out float off); checkT -= dt;
            if (checkT <= 0f) { checkT = 0.4f; if (off < 40f) Place(r, sBus); }
            foreach (var w in pool)
            {
                if (!w.active) continue;
                w.s += w.dir * w.speed * dt;
                if (Mathf.Abs(w.s - sBus) > showAhead + 30f || w.s < 5f || w.s > r.Length - 5f || !Spot(r, w.s, w.side, w.y, Time.time >= w.checkAt, out var p, out var f)) { Hide(w); continue; }
                if (Time.time >= w.checkAt) w.checkAt = Time.time + 0.5f + 0.02f * w.fig.transform.GetSiblingIndex();
                w.y = p.y; var t = w.fig.transform; t.position = new Vector3(p.x, Mathf.Lerp(t.position.y, p.y, 1f - Mathf.Exp(-10f * dt)), p.z);
                t.rotation = Quaternion.RotateTowards(t.rotation, Quaternion.LookRotation(f * w.dir), 120f * dt);
                float d = (bus.position - p).magnitude; if (d < 32f) w.fig.LookAt(bus.position + Vector3.up * 2f); else w.fig.LookAhead();
                w.fig.Tick(w.speed, dt);
            }
        }

        static void Hide(Walker w) { w.active = false; w.fig.gameObject.SetActive(false); }

        void Place(RoutePath r, float sBus)
        {
            Walker first = null;
            foreach (var w in pool)
            {
                if (w.active || Random.value > 0.35f) continue;
                float s = first != null ? first.s + first.dir * 0.1f : sBus + (Random.value < 0.8f ? Random.Range(110f, showAhead) : -Random.Range(hideBehind, hideBehind + 40f));   // appear far off, not in front of the driver
                if (s < 10f || s > r.Length - 10f || !NearStop(s)) continue;
                w.side = first != null ? first.side + Mathf.Sign(first.side) * 0.75f : (Random.value < 0.5f ? -1f : 1f) * (Half(r, s) + verge); w.dir = first != null ? first.dir : Random.value < 0.5f ? 1 : -1; w.s = s;
                if (!Spot(r, s, w.side, float.NaN, true, out var p, out var f)) continue;
                w.speed = first != null ? first.speed : Random.Range(0.95f, 1.35f); w.y = p.y; w.active = true; w.fig.transform.SetPositionAndRotation(p, Quaternion.LookRotation(f * w.dir)); w.fig.gameObject.SetActive(true);
                if (first != null || Random.value > 0.3f) return;                          // sometimes two walk together
                first = w;
            }
        }

        static float Half(RoutePath r, float s) { var info = r.RoadAt(s); return (info != null && info.widthM > 1f ? info.widthM : 6.4f) * 0.5f; }
        bool NearStop(float s) { foreach (var b in BusStop.All) if (Mathf.Abs(b.RouteS - s) < nearStop) return true; return false; }

        /// <summary>A walkable place beside the road: open ground (no wall, building, vehicle), level with the road, clear of the traffic lanes.</summary>
        static bool Spot(RoutePath r, float s, float side, float lastY, bool full, out Vector3 p, out Vector3 fwd)
        {
            r.Sample(s, side, out p, out fwd); fwd.y = 0f; if (fwd.sqrMagnitude < 1e-4f) return false; fwd.Normalize(); float roadY = p.y;
            if (!Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out var hit, 6f, ~0, QueryTriggerInteraction.Ignore)) return false;
            p = hit.point; if (Mathf.Abs(p.y - roadY) > 0.7f || hit.normal.y < 0.85f || hit.rigidbody) return false;
            if (!float.IsNaN(lastY) && Mathf.Abs(p.y - lastY) > 0.35f) return false;
            return !full || StandCrowd.ClearOfRoute(p, 1f);      // searches the whole route: twice a second is enough at walking pace
        }
    }
}
