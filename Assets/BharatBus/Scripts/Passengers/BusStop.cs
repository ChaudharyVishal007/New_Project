using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    public enum StopType { BusStop, BusStation, BusTerminal, BusDepot }

    /// <summary>
    /// A bus stop. Needs a BoxCollider (isTrigger) covering the place the bus must stop in.
    /// Waiting passengers stand at random points inside the "waitingArea" box.
    /// Stops register themselves and are ordered by their distance along the RoutePath.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class BusStop : MonoBehaviour
    {
        public static readonly List<BusStop> All = new List<BusStop>();

        public string stopName = "Dharamshala";
        public string hindiName = "धर्मशाला";
        [Tooltip("Main bus stands get more passengers.")]
        public bool isTerminus;
        public Transform waitingArea;            // a scaled empty; its box is the waiting area
        public Transform walkAwayPoint;           // where alighting passengers walk to
        public Passenger[] passengerPrefabs;
        public int maxWaiting = 8;
        public Vector2 respawnSeconds = new Vector2(6, 14);

        [Header("Source data (OSM)")]
        public StopType stopType = StopType.BusStop;
        public long osmId;                       // node id (stop) or way id (station)
        public bool hasOsmName;                  // false: name is a generated identifier, not a real name
        public double latitude, longitude;       // WGS84 from OSM
        public float distanceFromStartM;         // along the route geometry (DERIVED)
        public int sequence;                     // 1 = first stop of the route
        public long wayId;                       // OSM way the bus is on at this stop
        public bool leftSideOfTravel = true;     // which side of the road the OSM stop node is on

        public readonly List<Passenger> waiting = new List<Passenger>();
        public float RouteS { get; private set; }
        public int Index { get; set; }
        [System.NonSerialized] public bool served;
        [System.NonSerialized] public bool everServed;   // stays true for the whole run (route results)

        float spawnT;

        void Reset() { GetComponent<BoxCollider>().isTrigger = true; }
        void OnEnable() { All.Add(this); }
        void OnDisable() { All.Remove(this); }

        void Start()
        {
            ComputeRouteS();
            int start = isTerminus ? maxWaiting : Random.Range(maxWaiting / 3, maxWaiting);
            for (int i = 0; i < start; i++) SpawnWaiting();
        }

        public void ComputeRouteS()
        {
            if (!RoutePath.Main) return;
            int hint = -1;
            RouteS = RoutePath.Main.Project(transform.position, ref hint, out _, out _);
        }

        /// <summary>Sort stops along the route and give each an index. Called by PassengerManager.</summary>
        public static void SortAll()
        {
            foreach (var s in All) s.ComputeRouteS();
            All.Sort((a, b) => a.RouteS.CompareTo(b.RouteS));
            for (int i = 0; i < All.Count; i++) All[i].Index = i;
        }

        void Update()
        {
            if (served) everServed = true;
            var pm = PassengerManager.Player;
            if (!pm) return;
            float dist = Vector3.Distance(pm.transform.position, transform.position);
            if (dist > 300f) served = false;
            if (dist > 350f && waiting.Count < maxWaiting)
            {
                spawnT -= Time.deltaTime;
                if (spawnT <= 0) { SpawnWaiting(); spawnT = Random.Range(respawnSeconds.x, respawnSeconds.y); }
            }
        }

        public void SpawnWaiting()
        {
            if (passengerPrefabs == null || passengerPrefabs.Length == 0) return;
            // P3-01: a spot in the waiting area clear of the driving line (stations put some waiting areas next to the
            // route), on the ground, facing the road; skip this spawn if none is found
            float margin = stopType == StopType.BusStation || stopType == StopType.BusTerminal ? 2f : 1f;
            Vector3 p = transform.position; bool ok = false;
            for (int i = 0; i < 10 && !ok; i++)
            {
                p = waitingArea ? waitingArea.TransformPoint(new Vector3(Random.Range(-0.45f, 0.45f), 0, Random.Range(-0.45f, 0.45f))) : transform.position;
                if (Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 20f, 1, QueryTriggerInteraction.Ignore)) p = hit.point;
                ok = StandCrowd.ClearOfRoute(p, margin);
            }
            if (!ok) return;
            Vector3 face = Random.insideUnitSphere; face.y = 0;
            if (RoutePath.Main)
            {
                int h = -1; float s = RoutePath.Main.Project(p, ref h, out _, out _); RoutePath.Main.Sample(s, 0f, out var rp, out _);
                var d = rp - p; d.y = 0; if (d.sqrMagnitude > 0.01f) face = Quaternion.Euler(0, Random.Range(-35f, 35f), 0) * d.normalized;
            }
            var prefab = passengerPrefabs[Random.Range(0, passengerPrefabs.Length)];
            var pas = Instantiate(prefab, p, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : Vector3.forward), transform);
            waiting.Add(pas);
        }

        public bool Contains(Vector3 worldPos)
        {
            var box = GetComponent<BoxCollider>();
            Vector3 local = transform.InverseTransformPoint(worldPos) - box.center;
            Vector3 h = box.size * 0.5f;
            return Mathf.Abs(local.x) <= h.x && Mathf.Abs(local.y) <= h.y + 3f && Mathf.Abs(local.z) <= h.z;
        }

        void OnDrawGizmos()
        {
            var box = GetComponent<BoxCollider>();
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0f, 1f, 0.4f, 0.25f);
            Gizmos.DrawCube(box.center, box.size);
            if (waitingArea)
            {
                Gizmos.matrix = waitingArea.localToWorldMatrix;
                Gizmos.color = new Color(1f, 0.8f, 0f, 0.3f);
                Gizmos.DrawCube(Vector3.zero, new Vector3(1, 0.1f, 1));
            }
        }
    }
}
