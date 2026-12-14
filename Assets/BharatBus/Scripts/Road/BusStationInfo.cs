using UnityEngine;

namespace BharatBus
{
    /// <summary>A real bus station from OSM (amenity=bus_station). Footprint is REAL_DATA; apron/bays are DERIVED/APPROXIMATION.</summary>
    public class BusStationInfo : MonoBehaviour
    {
        public string osmName;
        public long osmWayId;
        public double latitude, longitude;           // footprint centroid (WGS84)
        public Vector3[] footprint;                  // world positions of the OSM outline (closed ring, last != first)
        public long accessNodeId;                    // road node used to enter/leave the station
        public Vector3 accessPoint;
        public bool isRouteStart, isRouteEnd;

        public bool Contains(Vector3 p)
        {
            if (footprint == null || footprint.Length < 3) return false;
            bool inside = false;
            for (int i = 0, j = footprint.Length - 1; i < footprint.Length; j = i++)
            {
                Vector3 a = footprint[i], b = footprint[j];
                if ((a.z > p.z) != (b.z > p.z) && p.x < (b.x - a.x) * (p.z - a.z) / (b.z - a.z) + a.x) inside = !inside;
            }
            return inside;
        }

        /// <summary>Horizontal distance from p to the footprint (0 when inside).</summary>
        public float Distance(Vector3 p)
        {
            if (Contains(p)) return 0f;
            float best = float.MaxValue;
            for (int i = 0, j = footprint.Length - 1; i < footprint.Length; j = i++)
            {
                Vector2 a = new Vector2(footprint[j].x, footprint[j].z), b = new Vector2(footprint[i].x, footprint[i].z), q = new Vector2(p.x, p.z);
                Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-4f));
                best = Mathf.Min(best, Vector2.Distance(q, a + ab * t));
            }
            return best;
        }

        void OnDrawGizmos()
        {
            if (footprint == null) return;
            Gizmos.color = isRouteEnd ? Color.red : isRouteStart ? Color.green : Color.cyan;
            for (int i = 0, j = footprint.Length - 1; i < footprint.Length; j = i++) Gizmos.DrawLine(footprint[j] + Vector3.up, footprint[i] + Vector3.up);
        }
    }
}
