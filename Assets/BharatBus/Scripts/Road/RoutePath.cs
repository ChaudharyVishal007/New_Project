using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// A centre-line polyline along the bus route (created by the OSM importer, or by hand from
    /// child transforms). Traffic drives along it, bus stops are ordered by it, and the HUD uses it
    /// for "next stop in 1.2 km". Himachal roads are mostly two-lane and undivided:
    /// lane -1.75 = our direction (keep LEFT), lane +1.75 = oncoming.
    /// </summary>
    public class RoutePath : MonoBehaviour
    {
        public static RoutePath Main { get; private set; }

        public List<Vector3> points = new List<Vector3>();   // local space
        public bool loop = false;
        public float[] laneOffsets = { -1.75f, 1.75f };
        [Tooltip("Use child transforms as points instead (manual routes).")]
        public bool useChildren = false;

        /// <summary>OSM attributes of a road the route uses. *FromOsm flags say whether a value is REAL_DATA or estimated.</summary>
        [System.Serializable]
        public class RoadInfo
        {
            public long wayId;
            public string name, refTag, highway, surface;
            public int lanes;
            public float widthM, maxSpeedKmh;
            public bool bridge, tunnel;
            public bool widthFromOsm, lanesFromOsm, surfaceFromOsm, speedFromOsm;
        }
        [Header("Route metadata (from OSM)")]
        public string routeName = "";
        public List<RoadInfo> roads = new List<RoadInfo>();
        [Tooltip("Per point: index into roads (the OSM way the point lies on).")]
        public List<int> pointRoad = new List<int>();

        [System.Serializable]
        public class SpeedZone { public float fromS, toS, limitKmh = 25f; public string label; }
        public List<SpeedZone> speedZones = new List<SpeedZone>();

        float[] cum;
        Vector3[] world;
        public float Length { get; private set; }
        public int Count => world?.Length ?? 0;

        void Awake()
        {
            if (Main == null) Main = this;
            Build();
            FloatingOrigin.OnShift += OnShift;
        }

        void OnShift(Vector3 _) => Build();

        void OnDestroy()
        {
            FloatingOrigin.OnShift -= OnShift;
            if (Main == this) Main = null;
        }

        public void Build()
        {
            if (useChildren)
            {
                points.Clear();
                foreach (Transform c in transform) points.Add(c.localPosition);
            }
            int n = points.Count;
            world = new Vector3[n];
            for (int i = 0; i < n; i++) world[i] = transform.TransformPoint(points[i]);
            cum = new float[n + 1];
            for (int i = 1; i < n; i++) cum[i] = cum[i - 1] + Vector3.Distance(world[i - 1], world[i]);
            cum[n] = cum[n - 1] + (loop && n > 1 ? Vector3.Distance(world[n - 1], world[0]) : 0f);
            Length = loop ? cum[n] : cum[n - 1];
        }

        /// <summary>Distance along the route of point i (m).</summary>
        public float DistanceAt(int i) => cum != null && i >= 0 && i < Count ? cum[i] : 0f;

        /// <summary>OSM road info at distance s (null when the route has no metadata).</summary>
        public RoadInfo RoadAt(float s)
        {
            if (roads.Count == 0 || pointRoad.Count != Count) return null;
            int i = SegmentAt(Wrap(s));
            int k = pointRoad[Mathf.Clamp(i, 0, pointRoad.Count - 1)];
            return k >= 0 && k < roads.Count ? roads[k] : null;
        }

        public float Wrap(float s)
        {
            if (loop) { s %= Length; if (s < 0) s += Length; return s; }
            return Mathf.Clamp(s, 0f, Length);
        }

        /// <summary>Signed shortest distance a-b along the route.</summary>
        public float Delta(float a, float b)
        {
            float d = a - b;
            if (!loop) return d;
            d %= Length;
            if (d > Length / 2) d -= Length;
            if (d < -Length / 2) d += Length;
            return d;
        }

        int SegmentAt(float s)
        {
            int lo = 0, hi = world.Length - (loop ? 0 : 1);
            while (hi - lo > 1) { int mid = (lo + hi) / 2; if (cum[mid] <= s) lo = mid; else hi = mid; }
            return lo;
        }

        /// <summary>Position and direction at distance s, shifted sideways by lateral metres (+ = right).</summary>
        public void Sample(float s, float lateral, out Vector3 pos, out Vector3 forward)
        {
            s = Wrap(s);
            int i = SegmentAt(s);
            int j = (i + 1) % world.Length;
            float segLen = cum[i + 1] - cum[i];
            float t = segLen > 0.001f ? (s - cum[i]) / segLen : 0f;
            Vector3 a = world[i], b = world[j];
            forward = (b - a).normalized;
            // smooth the heading across vertices
            int k = loop ? (j + 1) % world.Length : Mathf.Min(j + 1, world.Length - 1);
            Vector3 nextDir = (world[k] - b).normalized;
            if (nextDir.sqrMagnitude > 0.5f) forward = Vector3.Slerp(forward, nextDir, Mathf.Max(0, t - 0.5f)).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            pos = Vector3.Lerp(a, b, t) + right * lateral;
        }

        /// <summary>Project a world position onto the route. hint = previous segment index (faster).</summary>
        public float Project(Vector3 p, ref int hint, out float lateral, out float distance)
        {
            int n = world.Length;
            int best = -1; float bestD = float.MaxValue, bestT = 0;
            int window = hint >= 0 ? 60 : n;
            for (int k = -window; k <= window; k++)
            {
                int i = hint >= 0 ? hint + k : k + window;
                if (loop) i = ((i % n) + n) % n; else if (i < 0 || i >= n - 1) continue;
                if (i >= n) continue;
                Vector3 a = world[i], b = world[(i + 1) % n];
                Vector3 ab = b - a; ab.y = 0;
                Vector3 ap = p - a; ap.y = 0;
                float t = Mathf.Clamp01(Vector3.Dot(ap, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
                Vector3 q = a + ab * t; q.y = p.y;
                float d = (p - q).sqrMagnitude;
                if (d < bestD) { bestD = d; best = i; bestT = t; }
            }
            if (best < 0) { lateral = 0; distance = float.MaxValue; return 0; }
            if (hint >= 0 && bestD > 40f * 40f) { hint = -1; return Project(p, ref hint, out lateral, out distance); }
            hint = best;
            Vector3 A = world[best], B = world[(best + 1) % n];
            Vector3 f = (B - A); f.y = 0; f.Normalize();
            Vector3 r = Vector3.Cross(Vector3.up, f);
            Vector3 onLine = Vector3.Lerp(A, B, bestT);
            Vector3 off = p - onLine; off.y = 0;
            lateral = Vector3.Dot(off, r);
            distance = Mathf.Sqrt(bestD);
            return cum[best] + (cum[best + 1] - cum[best]) * bestT;
        }

        public float SpeedLimitAt(float s, float fallback)
        {
            foreach (var z in speedZones) if (s >= z.fromS && s <= z.toS) return Mathf.Min(fallback, z.limitKmh);
            return fallback;
        }

        void OnDrawGizmos()
        {
            if (points == null || points.Count < 2) return;
            Gizmos.color = new Color(1f, 0.6f, 0f);
            for (int i = 0; i < points.Count - 1; i++)
                Gizmos.DrawLine(transform.TransformPoint(points[i]) + Vector3.up, transform.TransformPoint(points[i + 1]) + Vector3.up);
            if (loop) Gizmos.DrawLine(transform.TransformPoint(points[points.Count - 1]) + Vector3.up, transform.TransformPoint(points[0]) + Vector3.up);
        }
    }
}
