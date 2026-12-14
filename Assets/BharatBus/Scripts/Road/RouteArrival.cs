using System;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Arrival zone at the destination bus station. Times the run from the moment the bus first moves,
    /// and when the bus enters the zone reports distance, time and stops served. Gameplay continues normally.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class RouteArrival : MonoBehaviour
    {
        public string stationName = "";
        public string routeName = "";
        public float routeLengthM;

        public static event Action<RouteArrival> OnArrived;
        public bool Completed { get; private set; }
        public float StartTime { get; private set; } = -1f;
        public float ElapsedSeconds { get; private set; }
        public int StopsServed { get; private set; }
        public int StopsTotal { get; private set; }

        BusController bus;

        void Reset() { GetComponent<BoxCollider>().isTrigger = true; }
        void Start() { GetComponent<BoxCollider>().isTrigger = true; bus = FindFirstObjectByType<BusController>(); }

        void Update()
        {
            if (Completed) return;
            if (!bus) bus = FindFirstObjectByType<BusController>();
            if (StartTime < 0f && bus && bus.SpeedKmh > 1f) StartTime = Time.time;
        }

        void OnTriggerEnter(Collider c)
        {
            if (Completed || !c.attachedRigidbody || !c.attachedRigidbody.GetComponent<BusController>()) return;
            Completed = true;
            ElapsedSeconds = StartTime < 0f ? 0f : Time.time - StartTime;
            StopsServed = 0; StopsTotal = 0;
            foreach (var s in BusStop.All)
            {
                if (s.stopType != StopType.BusStop) continue;
                StopsTotal++;
                if (s.served || s.everServed) StopsServed++;
            }
            int m = Mathf.FloorToInt(ElapsedSeconds / 60f), sec = Mathf.FloorToInt(ElapsedSeconds % 60f);
            GameManager.I?.Message($"Arrived: {stationName}\n{routeLengthM / 1000f:0.0} km in {m}:{sec:00} · stops served {StopsServed}/{StopsTotal}", MsgKind.Good);
            OnArrived?.Invoke(this);
        }
    }
}
