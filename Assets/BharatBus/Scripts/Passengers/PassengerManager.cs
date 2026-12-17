using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Lives on the player bus. Handles boarding/alighting, ticket fares, comfort and tips,
    /// and works out the next stop. Fares use the route distance between stops.
    /// </summary>
    public class PassengerManager : MonoBehaviour
    {
        public static PassengerManager Player { get; private set; }

        public int capacity = 42;
        public Transform doorPoint;               // empty just outside the front door
        public float secondsPerPassenger = 0.6f;

        [Header("Fares (₹)")]
        public int baseFare = 10;
        public float farePerKm = 2.2f;           // close to state transport ordinary fares
        public int maxTipPerPassenger = 8;

        [Header("Comfort")]
        public float comfortLongAccel = 2.8f;     // m/s² before passengers complain
        public float comfortLatAccel = 2.6f;

        public readonly List<int> onboardDest = new List<int>();   // destination stop index per passenger
        public BusStop NextStop { get; private set; }
        public float NextStopDistance { get; private set; }
        public float RouteS { get; private set; }
        public float RouteLateral { get; private set; }
        public float DistanceFromRoute { get; private set; }
        public bool Exchanging { get; private set; }

        // ---- this trip (P3-03: passenger card and arrival summary; session only, not saved)
        public int TripBoarded { get; private set; }
        public int TripAlighted { get; private set; }
        public int TripFares { get; private set; }
        public int TripTips { get; private set; }
        public int TripStopsServed { get; private set; }
        /// <summary>Lowest and time-averaged comfort while passengers were aboard (100 when nobody has travelled yet).</summary>
        public float TripComfortMin { get; private set; } = 100f;
        public float TripComfortAvg => comfortTime > 0f ? comfortSum / comfortTime : 100f;
        float comfortSum, comfortTime;

        BusController bus;
        BusDoor door;
        int routeHint = -1;
        float complainT;

        void Awake() { Player = this; }

        void Start()
        {
            bus = GetComponent<BusController>();
            door = GetComponent<BusDoor>();
            BusStop.SortAll();
        }

        public int AlightingAt(BusStop s)
        {
            int n = 0;
            foreach (int d in onboardDest) if (d == s.Index) n++;
            return n;
        }

        void Update()
        {
            var gm = GameManager.I;
            if (!gm) return;

            // --- where are we on the route ---
            if (RoutePath.Main)
            {
                RouteS = RoutePath.Main.Project(transform.position, ref routeHint, out float lat, out float dist);
                RouteLateral = lat; DistanceFromRoute = dist;
                NextStop = null;
                float best = float.MaxValue;
                foreach (var st in BusStop.All)
                {
                    float d = st.RouteS - RouteS + 15f;   // a stop stays "next" until we are 15 m past it
                    if (RoutePath.Main.loop) d = RoutePath.Main.Wrap(d);
                    if (d >= 0 && d < best) { best = d; NextStop = st; }
                }
                NextStopDistance = NextStop ? Mathf.Max(0, best - 15f) : 0f;
            }

            // --- comfort ---
            Vector3 a = bus.LocalAccel;
            float excess = Mathf.Max(0, Mathf.Abs(a.z) - comfortLongAccel) * 7f + Mathf.Max(0, Mathf.Abs(a.x) - comfortLatAccel) * 5f;
            if (onboardDest.Count > 0 && excess > 0)
            {
                gm.comfort = Mathf.Max(0, gm.comfort - excess * Time.deltaTime);
                complainT -= Time.deltaTime;
                if (excess > 4 && complainT <= 0) { gm.Message("Passengers: \"Bhaiya, aaram se chalao!\"", MsgKind.Warn); complainT = 6f; }
            }
            else gm.comfort = Mathf.Min(100, gm.comfort + (onboardDest.Count > 0 ? 1.2f : 4f) * Time.deltaTime);
            if (onboardDest.Count > 0) { comfortSum += gm.comfort * Time.deltaTime; comfortTime += Time.deltaTime; TripComfortMin = Mathf.Min(TripComfortMin, gm.comfort); }

            // --- stop logic ---
            if (Exchanging || door == null) return;
            foreach (var st in BusStop.All)
            {
                if (st.served || !st.Contains(transform.position)) continue;
                if (door.FullyOpen && bus.SpeedKmh < 1f) StartCoroutine(Exchange(st));
                break;
            }
        }

        IEnumerator Exchange(BusStop st)
        {
            Exchanging = true;
            st.served = true;
            TripStopsServed++;
            var gm = GameManager.I;
            int offs = AlightingAt(st);
            int ons = Mathf.Max(0, Mathf.Min(st.waiting.Count, capacity - (onboardDest.Count - offs)));   // a smaller bus may carry more than its seats after a switch
            gm.Message(offs + ons == 0 ? $"{st.stopName}: no passengers. Close doors and go."
                                       : $"{st.stopName}: {offs} getting off, {ons} boarding", MsgKind.Info);

            // alight first
            for (int i = 0; i < offs; i++)
            {
                if (!WaitReady()) { yield return new WaitUntil(WaitReady); }
                onboardDest.Remove(st.Index);
                int tip = Mathf.RoundToInt(gm.comfort / 100f * maxTipPerPassenger);
                if (tip > 0) gm.AddMoney(tip, "tip");
                TripAlighted++; TripTips += Mathf.Max(0, tip);
                if (st.passengerPrefabs != null && st.passengerPrefabs.Length > 0 && doorPoint)
                {
                    var p = Instantiate(st.passengerPrefabs[Random.Range(0, st.passengerPrefabs.Length)], doorPoint.position, doorPoint.rotation);
                    Vector3 to = st.walkAwayPoint ? st.walkAwayPoint.position + Random.insideUnitSphere * 3f : p.transform.position + transform.right * 8f;
                    p.WalkTo(to, () => Destroy(p.gameObject));
                }
                yield return new WaitForSeconds(secondsPerPassenger);
            }
            // board
            for (int i = 0; i < ons; i++)
            {
                if (!WaitReady()) { yield return new WaitUntil(WaitReady); }
                if (st.waiting.Count == 0) break;
                var p = st.waiting[0];
                st.waiting.RemoveAt(0);
                int dest = PickDestination(st);
                onboardDest.Add(dest);
                int fare = Fare(st, BusStop.All[dest]);
                gm.AddMoney(fare, "ticket");
                TripBoarded++; TripFares += fare;
                SaveData.Current.ticketsSold++;
                if (p && doorPoint) p.WalkTo(doorPoint, () => Destroy(p.gameObject));
                yield return new WaitForSeconds(secondsPerPassenger);
            }
            if (offs + ons > 0) gm.Message("All done! Close the doors and drive on", MsgKind.Good);
            Exchanging = false;
        }

        bool WaitReady() => door.FullyOpen && bus.SpeedKmh < 1f;

        int PickDestination(BusStop from)
        {
            int n = BusStop.All.Count;
            if (n < 2) return from.Index;
            bool loop = RoutePath.Main && RoutePath.Main.loop;
            int ahead = loop ? n - 1 : n - 1 - from.Index;
            if (ahead <= 0) return Mathf.Max(0, from.Index - 1); // at the terminus: they go back (next trip)
            int hop = Random.Range(1, Mathf.Min(ahead, 4) + 1);
            return (from.Index + hop) % n;
        }

        public int Fare(BusStop from, BusStop to)
        {
            float km = Mathf.Abs(to.RouteS - from.RouteS) / 1000f;
            if (RoutePath.Main && RoutePath.Main.loop) km = RoutePath.Main.Wrap(to.RouteS - from.RouteS) / 1000f;
            int f = Mathf.RoundToInt(baseFare + km * farePerKm);
            return Mathf.Max(baseFare, Mathf.RoundToInt(f / 5f) * 5);
        }
    }
}
