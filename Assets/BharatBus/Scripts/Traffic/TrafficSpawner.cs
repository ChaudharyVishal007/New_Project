using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Keeps a pool of traffic inside a window around the player (default ±1.5 km), so a 50 km
    /// Kangra route stays busy without simulating hundreds of vehicles. Vehicles that drift out of
    /// the window are moved, out of sight, to the far edge ahead of the player.
    /// </summary>
    public class TrafficSpawner : MonoBehaviour
    {
        [System.Serializable]
        public class Entry
        {
            public TrafficVehicle prefab;
            [Tooltip("How many of this vehicle in each direction.")]
            public int perDirection = 2;
        }

        public List<Entry> vehicles = new List<Entry>();
        public float window = 1500f;
        public float minSpawnDistance = 400f;   // never pop a vehicle in closer than this
        public float minLaneGap = 35f;

        readonly List<TrafficVehicle> pool = new List<TrafficVehicle>();
        float checkT;

        void Start()
        {
            var route = RoutePath.Main;
            if (!route) { Debug.LogWarning("TrafficSpawner: no RoutePath in scene."); return; }
            float playerS = PassengerManager.Player ? PassengerManager.Player.RouteS : 0f;

            foreach (int dir in new[] { 1, -1 })
            {
                float lane = route.laneOffsets[dir > 0 ? 0 : Mathf.Min(1, route.laneOffsets.Length - 1)];
                var list = new List<TrafficVehicle>();
                foreach (var e in vehicles) for (int i = 0; i < e.perDirection; i++) if (e.prefab) list.Add(e.prefab);
                Shuffle(list);
                int n = list.Count;
                for (int k = 0; k < n; k++)
                {
                    float s = playerS - window + (k + Random.Range(0.1f, 0.6f)) * (2f * window / n);
                    if (dir > 0 && Mathf.Abs(s - playerS) < 60f) s += 120f;
                    var v = Instantiate(list[k], transform);
                    v.Place(route.Wrap(s), dir, lane);
                    pool.Add(v);
                }
            }
        }

        void Update()
        {
            var route = RoutePath.Main;
            var pm = PassengerManager.Player;
            if (!route || !pm) return;
            checkT -= Time.deltaTime;
            if (checkT > 0) return;
            checkT = 0.5f;

            foreach (var v in pool)
            {
                float d = route.Delta(v.s, pm.RouteS);
                if (Mathf.Abs(d) < window) continue;
                if (Vector3.Distance(v.transform.position, pm.transform.position) < minSpawnDistance) continue;
                // move to the far edge ahead of the player, in a free spot
                for (int tries = 0; tries < 6; tries++)
                {
                    float s = route.Wrap(pm.RouteS + Random.Range(window * 0.7f, window * 0.98f));
                    if (!route.loop && s >= route.Length - 5f) s = route.Wrap(pm.RouteS - Random.Range(window * 0.7f, window * 0.98f));
                    if (Free(route, s, v)) { v.Place(s, v.dir, v.lane); break; }
                }
            }
        }

        bool Free(RoutePath route, float s, TrafficVehicle self)
        {
            foreach (var o in pool)
                if (o != self && Mathf.Abs(o.lane - self.lane) < 0.5f && Mathf.Abs(route.Delta(o.s, s)) < minLaneGap) return false;
            return true;
        }

        static void Shuffle<T>(List<T> l)
        {
            for (int i = l.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (l[i], l[j]) = (l[j], l[i]); }
        }
    }
}
