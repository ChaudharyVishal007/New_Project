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

        /// <summary>
        /// The waiting people notice the player's bus coming: heads turn first, then they face it, and one to three hold out
        /// an arm until it slows down for them. If it drives past, they watch it go and settle again.
        /// </summary>
        void ReactToBus(PassengerManager pm, float dist, float dt)
        {
            if (waiting.Count == 0) return;
            var bus = pm.transform; var to = transform.position - bus.position; bool coming = Vector3.Dot(bus.forward, to) > 0f;
            float speed = pm.GetComponent<BusController>().SpeedKmh; int hailing = 0;
            foreach (var w in waiting)
            {
                if (!w || !w.figure || w.Walking) continue;
                if (!w.mood.set) w.mood = new WaitingMood { set = true, noticeAt = Random.Range(65f, 95f), delay = Random.Range(0.1f, 1.4f), style = Random.value < 0.7f ? 0 : 1, hails = Random.value < 0.6f, restFacing = w.transform.rotation };
                bool sees = dist < w.mood.noticeAt && (coming || dist < 45f);
                w.mood.seen = sees ? w.mood.seen + dt : 0f; bool reacts = sees && w.mood.seen > w.mood.delay;
                if (reacts) w.figure.LookAt(bus.position + Vector3.up * 2f + bus.forward * 4f); else w.figure.LookAhead();
                bool wantHail = reacts && coming && !served && speed > 9f && dist > 9f && dist < 75f && (w.mood.hails || hailing == 0) && hailing < 3;
                if (wantHail) hailing++;
                w.figure.Hail(wantHail, w.mood.style);
                var face = w.mood.restFacing;
                if (reacts && w.mood.seen > w.mood.delay + 0.5f && coming) { var d = bus.position - w.transform.position; d.y = 0f; if (d.sqrMagnitude > 1f) face = Quaternion.Slerp(w.mood.restFacing, Quaternion.LookRotation(d), 0.65f); }
                w.transform.rotation = Quaternion.RotateTowards(w.transform.rotation, face, 95f * dt);
            }
        }

        void Update()
        {
            if (served) everServed = true;
            var pm = PassengerManager.Player;
            if (!pm) return;
            float dist = Vector3.Distance(pm.transform.position, transform.position);
            if (dist < 130f) ReactToBus(pm, dist, Time.deltaTime);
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
                bool footing = Footing(p, out p);
                ok = footing && StandCrowd.ClearOfRoute(p, margin) && FreeSpace(p);
            }
            if (!ok) return;
            Vector3 face = Random.insideUnitSphere; face.y = 0;
            if (RoutePath.Main)
            {
                int h = -1; float s = RoutePath.Main.Project(p, ref h, out _, out _); RoutePath.Main.Sample(s, 0f, out var rp, out _);
                var d = rp - p; d.y = 0; if (d.sqrMagnitude > 0.01f) face = Quaternion.Euler(0, Random.Range(-35f, 35f), 0) * d.normalized;
            }
            // somebody who is not already waiting here, as long as there is one: no twins at a stop
            int pick = Random.Range(0, passengerPrefabs.Length);
            for (int k = 0; k < passengerPrefabs.Length && AlreadyHere(passengerPrefabs[pick]); k++) pick = (pick + 1) % passengerPrefabs.Length;
            var prefab = passengerPrefabs[pick];
            var pas = Instantiate(prefab, p, Quaternion.LookRotation(face.sqrMagnitude > 0.01f ? face : Vector3.forward), transform);
            pas.source = prefab; waiting.Add(pas);
        }

        bool AlreadyHere(Passenger prefab) { foreach (var w in waiting) if (w && w.source == prefab) return true; return false; }

        /// <summary>Where feet would rest at this spot: the ground, or the shelter floor above it. False on top of something
        /// that stands on or through a shelter floor, such as its bench.</summary>
        public static bool Footing(Vector3 from, out Vector3 p)
        {
            p = from;
            if (Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 20f, 1, QueryTriggerInteraction.Ignore)) p = hit.point;
            // stand on the shelter floor, not through it, and never inside its wall, a post or a building
            if (Physics.Raycast(p + Vector3.up * 1.7f, Vector3.down, out hit, 2f, ~0, QueryTriggerInteraction.Ignore)) p = hit.point;
            foreach (var under in Physics.RaycastAll(p + Vector3.up * 0.1f, Vector3.down, 0.9f, ~0, QueryTriggerInteraction.Ignore))
                if (under.collider.name == "ShelterBench" || (under.collider.name == "ShelterFloor" && under.point.y < p.y - 0.03f)) return false;
            return true;
        }

        /// <summary>Room for a standing person: nothing solid from knee to head height.</summary>
        public static bool FreeSpace(Vector3 p) => !Physics.CheckCapsule(p + Vector3.up * 0.6f, p + Vector3.up * 1.5f, 0.3f, ~0, QueryTriggerInteraction.Ignore);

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
