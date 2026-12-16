using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// AI vehicle that follows the RoutePath in a lane, keeps distance from whatever is ahead
    /// (other traffic, the player bus, animals), slows for curves and speed zones, and honks
    /// if you block it. Uses a kinematic Rigidbody so the player bus collides with it properly.
    /// Tag the root "TrafficVehicle". Put it on its own layer and exclude that layer from groundMask.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class TrafficVehicle : MonoBehaviour
    {
        public static readonly List<TrafficVehicle> All = new List<TrafficVehicle>();

        public enum Kind { Car, Taxi, Truck, Bus, Tempo, Bike }
        public Kind kind = Kind.Car;
        public float length = 4.2f;
        public float cruiseKmh = 40f;
        [Tooltip("Hill roads: how hard it slows for sharp bends (0 = ignores bends).")]
        public float curveCaution = 1f;
        public Transform[] wheels;
        public float wheelRadius = 0.33f;
        public AudioSource hornSource;
        public LayerMask groundMask = 1;   // Default layer: the road and terrain

        [System.NonSerialized] public float s;
        [System.NonSerialized] public int dir = 1;
        [System.NonSerialized] public float lane;
        /// <summary>Drivable span on a point-to-point route (set by TrafficSpawner): the vehicle turns round at its ends.</summary>
        [System.NonSerialized] public float sMin = 0f, sMax = float.MaxValue;
        public float Speed { get; private set; }
        const float ComfortBrake = 5f, HardGap = 1.5f;   // m/s², m bumper to bumper (APPROXIMATION)

        Rigidbody rb;
        float cruise, stun, honkT, honkAt;
        Vector3 groundUp = Vector3.up;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            cruise = cruiseKmh / 3.6f * Random.Range(0.88f, 1.1f);
            honkAt = Random.Range(2.5f, 6f);
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        /// <summary>Puts the vehicle at route distance <paramref name="routeS"/>, direction and lane; starts at 80 % of
        /// its cruise speed unless <paramref name="speed"/> (m/s) is given.</summary>
        public void Place(float routeS, int direction, float laneOffset, float speed = -1f)
        {
            s = routeS; dir = direction; lane = laneOffset;
            Speed = speed >= 0f ? speed : cruise * 0.8f;
            Move(true);
        }

        public void Stun(float seconds) { stun = seconds; Speed *= 0.3f; }

        /// <summary>True when nothing in the opposite lane is within following distance (+ margin) of this spot,
        /// so turning round here cannot put this vehicle on top of, or right in front of, another.</summary>
        bool TurnLaneClear()
        {
            foreach (var o in All)
            {
                if (o == this || !o.isActiveAndEnabled || o.dir != -dir || Mathf.Abs(o.lane + lane) > 0.5f) continue;
                if (Mathf.Abs(o.s - s) < (length + o.length) * 0.5f + 4f + 6f) return false;
            }
            return true;
        }

        float Ahead(RoutePath r, float otherS)
        {
            float d = (otherS - s) * dir;
            if (r.loop) { d %= r.Length; if (d < 0) d += r.Length; }
            return d < 0 ? float.MaxValue : d;
        }

        void FixedUpdate()
        {
            var route = RoutePath.Main;
            if (!route) return;
            float dt = Time.fixedDeltaTime;

            float target = Mathf.Min(cruise, route.SpeedLimitAt(s, 999f) / 3.6f);

            // slow down for hairpins: compare heading now vs 30 m ahead
            route.Sample(s, 0, out _, out Vector3 f0);
            route.Sample(s + dir * 30f, 0, out _, out Vector3 f1);
            float turn = Vector3.Angle(f0, f1) * curveCaution;
            if (turn > 12f) target = Mathf.Min(target, Mathf.Lerp(cruise, 4f, (turn - 12f) / 70f));

            // find what is ahead in our lane
            float gap = float.MaxValue, lead = 0f, leadLen = 0f;
            bool byBus = false;
            foreach (var o in All)
            {
                if (o == this || o.dir != dir || Mathf.Abs(o.lane - lane) > 0.5f) continue;
                float d = Ahead(route, o.s);
                if (d < gap) { gap = d; lead = o.Speed; leadLen = o.length; }
            }
            var pm = RouteTracker.Player;   // P2-02 (PassengerManager is P3 and not in the scene)
            if (pm && pm.DistanceFromRoute < 15f && Mathf.Abs(pm.RouteLateral - lane) < 2.8f)
            {
                float d = Ahead(route, pm.RouteS);
                if (d < gap && d < 150f)
                {
                    var b = pm.GetComponent<BusController>();
                    bool sameWay = Vector3.Dot(pm.transform.forward, transform.forward) > 0f;
                    gap = d; lead = sameWay ? Mathf.Max(0f, Mathf.Abs(b.ForwardSpeed)) : 0f; leadLen = 11f; byBus = true;
                }
            }
            foreach (var a in AnimalAI.All)
            {
                if (!a.OnRoad || Mathf.Abs(a.RouteLateral - lane) > 2f) continue;
                float d = Ahead(route, a.RouteS);
                if (d < gap) { gap = d; lead = 0f; leadLen = 2f; }
            }

            float minGap = (length + leadLen) * 0.5f + 4f;
            if (gap < minGap) target = 0f;
            else
            {
                if (gap < minGap + 40f) target = Mathf.Min(target, lead + (gap - minGap) * 0.3f);
                // a speed this vehicle can still stop from (comfortable 5 m/s²) before reaching the following distance
                if (gap < float.MaxValue) target = Mathf.Min(target, Mathf.Sqrt(lead * lead + 2f * ComfortBrake * (gap - minGap)));
            }
            if (stun > 0f) { stun -= dt; target = 0f; }

            Speed = Speed < target ? Mathf.Min(target, Speed + 1.8f * dt) : Mathf.Max(target, Speed - 7f * dt);
            float step = Speed * dt;
            // hard limit: never closer than HardGap bumper to bumper, even when 7 m/s² braking is not enough
            // (a vehicle stopped suddenly ahead, or one placed in front); the vehicle then matches the leader's speed
            if (gap < float.MaxValue)
            {
                float room = Mathf.Max(0f, gap - (length + leadLen) * 0.5f - HardGap);
                if (step > room) { step = room; Speed = Mathf.Min(Speed, lead); }
            }
            s += step * dir;

            // end of a point-to-point route: turn around (out of the player's sight)
            if (!route.loop && ((dir > 0 && s >= Mathf.Min(route.Length - 2f, sMax)) || (dir < 0 && s <= Mathf.Max(2f, sMin))))
            {
                // only into a clear lane: otherwise wait at the end (a turn used to drop the vehicle on top of one already there)
                if (TurnLaneClear()) { dir = -dir; lane = -lane; }
                else { Speed = 0f; s = dir > 0 ? Mathf.Min(s, Mathf.Min(route.Length - 2f, sMax)) : Mathf.Max(s, Mathf.Max(2f, sMin)); }
            }
            s = route.Wrap(s);

            if (byBus && Speed < 0.5f && gap < 40f)
            {
                honkT += dt;
                if (honkT > honkAt) { honkT = 0; honkAt = Random.Range(2.5f, 6f); if (hornSource) hornSource.Play(); }
            }
            else honkT = 0;

            Move(false);
        }

        void Move(bool snap)
        {
            var route = RoutePath.Main;
            if (!route) return;
            route.Sample(s, lane, out Vector3 pos, out Vector3 fwd);
            fwd *= dir;
            if (Physics.Raycast(pos + Vector3.up * 8f, Vector3.down, out RaycastHit hit, 30f, groundMask, QueryTriggerInteraction.Ignore))
            {
                pos.y = hit.point.y;
                groundUp = snap ? hit.normal : Vector3.Slerp(groundUp, hit.normal, 0.2f);
            }
            Quaternion rot = Quaternion.LookRotation(Vector3.ProjectOnPlane(fwd, groundUp), groundUp);
            if (snap) { transform.SetPositionAndRotation(pos, rot); rb.position = pos; rb.rotation = rot; }
            else { rb.MovePosition(pos); rb.MoveRotation(rot); }
        }

        void Update()
        {
            if (wheels == null) return;
            float deg = Speed / Mathf.Max(0.1f, wheelRadius) * Mathf.Rad2Deg * Time.deltaTime;
            foreach (var w in wheels) if (w) w.Rotate(deg, 0f, 0f, Space.Self);
        }
    }
}
