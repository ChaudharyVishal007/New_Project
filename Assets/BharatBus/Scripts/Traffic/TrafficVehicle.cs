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

        public enum Kind { Car, Taxi, Truck, Bus, Tempo, Bike, Suv, Van, Pickup, Scooter, HeavyTruck, Emergency }
        public Kind kind = Kind.Car;
        public float length = 4.2f;
        public float cruiseKmh = 40f;
        [Tooltip("Hill roads: how hard it slows for sharp bends (0 = ignores bends).")]
        public float curveCaution = 1f;
        public Transform[] wheels;
        public float wheelRadius = 0.33f;
        public AudioSource hornSource;
        public LayerMask groundMask = 1;   // Default layer: the road and terrain

        [Header("Living traffic: class behaviour (defaults = the original P2-02 values)")]
        [Tooltip("Acceleration (m/s²) and the hardest braking (m/s²); planning uses comfortBrake.")]
        public float accel = 1.8f, brakeDecel = 7f, comfortBrake = 5f;
        public bool twoWheeler;
        public float wheelbase = 2.5f;
        [Tooltip("May overtake a slower vehicle (or the bus) on the right when the oncoming lane is clear for the whole pass.")]
        public bool canOvertake;
        [Tooltip("Front wheel / fork pivots: yawed with the steering angle.")]
        public Transform[] steerPivots;
        public Transform steeringWheel;
        [Tooltip("Steering column axis in the steering wheel's parent space.")]
        public Vector3 steeringAxis = Vector3.forward;
        [Tooltip("Two-wheelers: the visual model, rolled into bends (the collider stays upright).")]
        public Transform leanRoot;

        public enum PassState { None, Out, Alongside, Back }
        /// <summary>Overtaking state (tests, lights).</summary>
        public PassState Passing { get; private set; }
        /// <summary>Lateral offset actually driven (m); <see cref="lane"/> is the lane the vehicle counts as in.</summary>
        public float LaneNow => laneNow;
        /// <summary>The lane this vehicle drives in when not overtaking (left of its direction of travel).</summary>
        public float HomeLane => homeLane;
        public float SteerDeg { get; private set; }
        public int Overtakes { get; private set; }
        float laneNow, homeLane, blockedT, passCheckT, steerSmooth;
        bool aborting;
        TrafficVehicle passTarget; bool passBus;
        Quaternion steeringBase; bool steeringBaseSet;
        TrafficLights lights;

        [System.NonSerialized] public float s;
        [System.NonSerialized] public int dir = 1;
        [System.NonSerialized] public float lane;
        /// <summary>Drivable span on a point-to-point route (set by TrafficSpawner): the vehicle turns round at its ends.</summary>
        [System.NonSerialized] public float sMin = 0f, sMax = float.MaxValue;
        public float Speed { get; private set; }
        const float HardGap = 1.5f;   // m bumper to bumper (APPROXIMATION)

        Rigidbody rb;
        float cruise, stun, honkT, honkAt;
        Vector3 groundUp = Vector3.up;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            lights = GetComponent<TrafficLights>();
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
            s = routeS; dir = direction; lane = laneOffset; laneNow = laneOffset; homeLane = laneOffset;
            Passing = PassState.None; passTarget = null; passBus = false; blockedT = 0f; aborting = false;
            if (lights) { lights.Indicator = 0; lights.Braking = false; }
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
            TrafficVehicle leadV = null;
            foreach (var o in All)
            {
                if (o == this) continue;
                if (o.dir != dir)
                {
                    // an overtaker coming at us in our lane: an obstacle closing at its own speed (keep well clear)
                    if (Mathf.Abs(o.laneNow - laneNow) > 1.6f) continue;
                    float dc = Ahead(route, o.s);
                    if (dc < float.MaxValue) { dc -= o.Speed * 2.5f; if (dc < gap) { gap = Mathf.Max(0f, dc); lead = 0f; leadLen = o.length; leadV = null; } }
                    continue;
                }
                if (Mathf.Abs(o.lane - lane) > 0.5f) continue;
                float d = Ahead(route, o.s);
                if (d < gap) { gap = d; lead = o.Speed; leadLen = o.length; leadV = o; }
            }
            var pm = RouteTracker.Player;   // P2-02 (PassengerManager is P3 and not in the scene)
            if (pm && pm.DistanceFromRoute < 15f && Mathf.Abs(pm.RouteLateral - lane) < 2.8f)
            {
                float d = Ahead(route, pm.RouteS);
                if (d < gap && d < 150f)
                {
                    var b = pm.GetComponent<BusController>();
                    bool sameWay = Vector3.Dot(pm.transform.forward, transform.forward) > 0f;
                    gap = d; lead = sameWay ? Mathf.Max(0f, Mathf.Abs(b.ForwardSpeed)) : 0f; leadLen = 11f; byBus = true; leadV = null;
                }
            }
            foreach (var a in AnimalAI.All)
            {
                if (!a.OnRoad || Mathf.Abs(a.RouteLateral - lane) > 2f) continue;
                float d = Ahead(route, a.RouteS);
                if (d < gap) { gap = d; lead = 0f; leadLen = 2f; }
            }

            float minGap = (length + leadLen) * 0.5f + 4f;
            UpdatePass(route, gap, lead, leadLen, leadV, byBus, target, dt);
            if (Passing == PassState.Out || Passing == PassState.Alongside) target = Mathf.Max(target, Mathf.Min(cruise * 1.15f, route.SpeedLimitAt(s, 999f) / 3.6f + 2.5f));
            target = Mathf.Min(target, MergeSpeed(route));
            // an aborted pass drops back: slower than the vehicle it tried to pass until it is back in lane behind it
            if (Passing == PassState.Back && aborting) target = Mathf.Min(target, Mathf.Max(0f, (passTarget ? passTarget.Speed : lead) - 3f));
            if (gap < minGap) target = 0f;
            else
            {
                if (gap < minGap + 40f) target = Mathf.Min(target, lead + (gap - minGap) * 0.3f);
                // a speed this vehicle can still stop from (comfortable 5 m/s²) before reaching the following distance
                if (gap < float.MaxValue) target = Mathf.Min(target, Mathf.Sqrt(lead * lead + 2f * comfortBrake * (gap - minGap)));
            }
            if (stun > 0f) { stun -= dt; target = 0f; }

            float before = Speed;
            Speed = Speed < target ? Mathf.Min(target, Speed + accel * dt) : Mathf.Max(target, Speed - brakeDecel * dt);
            if (lights) lights.Braking = Speed < 0.3f || (before - Speed) > 0.6f * dt;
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
                if (TurnLaneClear()) { dir = -dir; lane = -lane; laneNow = lane; homeLane = lane; Passing = PassState.None; if (lights) lights.Indicator = 0; }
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
            route.Sample(s, laneNow, out Vector3 pos, out Vector3 fwd);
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
            if (wheels != null)
            {
                float deg = Speed / Mathf.Max(0.1f, wheelRadius) * Mathf.Rad2Deg * Time.deltaTime;
                foreach (var w in wheels) if (w) w.Rotate(deg, 0f, 0f, Space.Self);
            }
            Visuals();
        }

        /// <summary>Steering angle from the route curvature ahead (and the lane change), front wheels / fork, steering wheel,
        /// two-wheeler lean (v²κ / g). Visual only: the vehicle still follows the route kinematically.</summary>
        void Visuals()
        {
            var route = RoutePath.Main;
            if (!route || (steerPivots == null || steerPivots.Length == 0) && !steeringWheel && !leanRoot) return;
            route.Sample(s, 0, out _, out Vector3 f0); route.Sample(s + dir * 6f, 0, out _, out Vector3 f1);
            f0.y = 0; f1.y = 0;
            float kappa = Vector3.SignedAngle(f0 * dir, f1 * dir, Vector3.up) * Mathf.Deg2Rad / 6f;   // 1/m, + = right
            float target = Mathf.Atan(wheelbase * kappa) * Mathf.Rad2Deg + (homeLane != 0 ? Mathf.Clamp((laneTarget - laneNow) * dir * -2f, -6f, 6f) : 0f);
            steerSmooth = Mathf.Lerp(steerSmooth, Mathf.Clamp(target, -35f, 35f), 1f - Mathf.Exp(-6f * Time.deltaTime));
            SteerDeg = steerSmooth;
            if (steerPivots != null) foreach (var p in steerPivots) if (p) p.localRotation = Quaternion.Euler(0f, SteerDeg, 0f);
            if (steeringWheel)
            {
                if (!steeringBaseSet) { steeringBase = steeringWheel.localRotation; steeringBaseSet = true; }
                steeringWheel.localRotation = Quaternion.AngleAxis(-SteerDeg * 12f, steeringAxis) * steeringBase;
            }
            if (leanRoot)
            {
                float lean = Mathf.Clamp(Mathf.Atan(Speed * Speed * kappa / 9.81f) * Mathf.Rad2Deg, -30f, 30f);
                leanRoot.localRotation = Quaternion.Euler(0f, 0f, -lean);
            }
        }

        // ------------------------------------------------------------------ overtaking (on the right, India)
        float laneTarget => Passing == PassState.Out || Passing == PassState.Alongside ? -homeLane : homeLane;

        void UpdatePass(RoutePath route, float gap, float lead, float leadLen, TrafficVehicle leadV, bool byBus, float target, float dt)
        {
            // lateral motion toward the lane wanted (1.4 m/s), the counted lane flips at the half-way point
            float want = laneTarget;
            // still in the overtaking lane and somebody is in the slot at home: hold this lane until it is free
            if (Passing == PassState.Back && lane != homeLane && !HomeSlotFree(route, HardGap + 1.5f)) want = -homeLane;
            laneNow = Mathf.MoveTowards(laneNow, want, 1.4f * dt);
            lane = Mathf.Abs(laneNow - (-homeLane)) < Mathf.Abs(laneNow - homeLane) ? -homeLane : homeLane;
            var pm = RouteTracker.Player;
            switch (Passing)
            {
                case PassState.None:
                    if (!canOvertake || homeLane == 0f || (leadV == null && !byBus)) { blockedT = 0f; break; }
                    bool slow = lead < cruise * 0.75f && gap < (length + leadLen) * 0.5f + 30f;
                    blockedT = slow ? blockedT + dt : 0f;
                    passCheckT -= dt;
                    if (blockedT > 2.5f && passCheckT <= 0f)
                    {
                        passCheckT = 1f;
                        if (PassIsSafe(route, gap, lead, leadLen))
                        {
                            Passing = PassState.Out; passTarget = leadV; passBus = byBus && leadV == null; Overtakes++;
                            if (lights) lights.Indicator = 1;   // right
                        }
                    }
                    break;
                case PassState.Out:
                case PassState.Alongside:
                {
                    float targetS = passTarget ? passTarget.s : passBus && pm ? pm.RouteS : s;
                    float targetLen = passTarget ? passTarget.length : 12f;
                    float ahead = (s - targetS) * dir;   // + = we are ahead of the vehicle being passed
                    if (Passing == PassState.Out && Mathf.Abs(laneNow - (-homeLane)) < 0.3f) Passing = PassState.Alongside;
                    if ((!passTarget && !passBus) || (ahead > (length + targetLen) * 0.5f + 8f + Speed * 0.6f && HomeSlotFree(route, 5f)))
                    {
                        Passing = PassState.Back; if (lights) lights.Indicator = -1;   // back to the left
                    }
                    else if (Passing == PassState.Out && ahead < -(length + targetLen) * 0.5f && OncomingWithin(route, 60f + Speed * 3f))
                    {
                        Passing = PassState.Back; aborting = true; if (lights) lights.Indicator = -1;   // abort while still behind: drop back in
                    }
                    break;
                }
                case PassState.Back:
                    if (Mathf.Abs(laneNow - homeLane) < 0.05f) { Passing = PassState.None; passTarget = null; passBus = false; blockedT = 0f; aborting = false; if (lights) lights.Indicator = 0; }
                    break;
            }
        }

        /// <summary>
        /// Speed limit (m/s) that opens a gap for an overtaker with somebody beside it in its home lane. Whoever is behind eases
        /// off: the neighbour lets the overtaker in, or the overtaker drops in behind a neighbour that is ahead. Without this
        /// two equally fast vehicles stayed side by side and the overtaker never left the oncoming lane.
        /// </summary>
        float MergeSpeed(RoutePath route)
        {
            float limit = float.MaxValue; bool merging = Merging(route);
            foreach (var o in All)
            {
                if (o == this || !o.isActiveAndEnabled || o.dir != dir) continue;
                float ahead = route.Delta(o.s, s) * dir, half = (length + o.length) * 0.5f;      // + = the other one is ahead
                if (Mathf.Abs(ahead) > half + 6f) continue;
                bool iGiveWay = o.Merging(route) && !merging && Mathf.Abs(o.homeLane - laneNow) < 1.6f && ahead > -half * 0.5f;
                bool iDropIn = merging && Mathf.Abs(o.laneNow - homeLane) < 1.6f && ahead > half * 0.5f;
                if (iGiveWay || iDropIn) limit = Mathf.Min(limit, Mathf.Max(1.5f, o.Speed - 2.5f));
            }
            return limit;
        }

        /// <summary>Past the vehicle it overtook, still in the overtaking lane, wanting to come back.</summary>
        bool Merging(RoutePath route)
        {
            if (aborting || homeLane == 0f || lane == homeLane || (Passing != PassState.Alongside && Passing != PassState.Back)) return false;
            if (Passing == PassState.Back || !passTarget) return Passing == PassState.Back;
            return route.Delta(s, passTarget.s) * dir > (length + passTarget.length) * 0.5f + 8f + Speed * 0.6f;
        }

        /// <summary>Nobody going our way is beside us in the home lane, or closer than <paramref name="margin"/> metres bumper to bumper.</summary>
        bool HomeSlotFree(RoutePath route, float margin)
        {
            foreach (var o in All)
                if (o != this && o.isActiveAndEnabled && o.dir == dir && Mathf.Abs(o.laneNow - homeLane) < 1.6f
                    && Mathf.Abs(route.Delta(o.s, s)) < (length + o.length) * 0.5f + margin) return false;
            return true;
        }

        /// <summary>The whole pass fits: the road ahead is straight enough, and no oncoming vehicle (or the bus coming the
        /// other way) can reach the passing zone before the pass is complete (with a 50 m margin).</summary>
        bool PassIsSafe(RoutePath route, float gap, float lead, float leadLen)
        {
            float rel = Mathf.Max(2.5f, cruise * 1.15f - lead);
            float dist = gap + leadLen + length + 16f;                    // to clear the lead with a margin
            float t = dist / rel + 3f;                                    // + lane changes
            if (t > 18f) return false;                                    // too slow a pass
            float travel = (Speed + cruise * 1.15f) * 0.5f * t;
            float look = Mathf.Min(travel + 60f, 400f);
            for (float d = 20f; d <= look; d += 20f)
            {
                route.Sample(s, 0, out _, out Vector3 a); route.Sample(s + dir * d, 0, out _, out Vector3 b);
                if (Vector3.Angle(a, b) > 16f) return false;              // a bend hides oncoming traffic
                if (route.SpeedLimitAt(s + dir * d, 999f) < 30f) return false;   // town / hairpin zones
            }
            if (!route.loop && (s + dir * look > sMax || s + dir * look < sMin)) return false;
            foreach (var o in All)
            {
                if (o == this || !o.isActiveAndEnabled) continue;
                if (o.dir == dir && o.Passing != PassState.None && Mathf.Abs(Ahead(route, o.s)) < look) return false;   // one at a time
                if (o.dir == dir)
                {
                    // room to pull in: nobody else close in front of the vehicle being passed
                    float beyond = Ahead(route, o.s) - gap;
                    if (beyond > 0.5f && beyond < 1e6f && Mathf.Abs(o.laneNow - homeLane) < 1.6f && beyond < (leadLen + o.length) * 0.5f + length + 20f) return false;
                    continue;
                }
                float d = Ahead(route, o.s);
                if (d < float.MaxValue && d < look + o.Speed * t + 50f) return false;
            }
            var pm = RouteTracker.Player;
            if (pm && pm.DistanceFromRoute < 15f && Mathf.Abs(pm.RouteLateral - (-homeLane)) < 2.8f)
            {
                bool facing = Vector3.Dot(pm.transform.forward, transform.forward) < 0f;
                float d = Ahead(route, pm.RouteS);
                if (facing && d < look + 25f * t + 50f) return false;
            }
            return true;
        }

        bool OncomingWithin(RoutePath route, float dist)
        {
            foreach (var o in All)
            {
                if (o == this || o.dir == dir || !o.isActiveAndEnabled) continue;
                float d = Ahead(route, o.s);
                if (d < dist) return true;
            }
            return false;
        }
    }
}
