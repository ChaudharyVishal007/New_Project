using System;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Heavy-vehicle driving model built on WheelColliders with a physically based drivetrain:
    ///   engine torque curve (Volvo D8K-class, 350 hp / 1400 Nm) → torque converter (multiplies torque
    ///   at low speed, locks up from 2nd) → 6-speed automatic → final drive → rear wheels.
    /// Wheel speed drives engine RPM back through the same ratios, so wheelspin, lugging on climbs,
    /// kick-down and engine braking all emerge from the model. Also: driveline retarder for ghat
    /// descents, rolling resistance, aerodynamic drag, rate-limited (hydraulic) steering,
    /// anti-roll bars, hill-hold and automatic reverse (hold brake while stopped).
    ///
    /// Hierarchy (see README):
    ///   Bus (Rigidbody + this + BusDoor + BusLights + BusAudioManager + PassengerManager + FloatingOrigin)
    ///     ├─ Body (your 3D model)
    ///     ├─ CenterOfMass (empty, ~0.9 m above ground, slightly behind the middle)
    ///     ├─ WheelColliders/FL, FR, RL, RR
    ///     └─ WheelMeshes/FL, FR, RL, RR
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class BusController : MonoBehaviour
    {
        [Serializable]
        public class Axle
        {
            public WheelCollider left, right;
            public Transform leftMesh, rightMesh;
            public bool steering;
            public bool motor;
        }

        [Header("Wheels")]
        public Axle[] axles;
        public Transform centerOfMass;

        [Header("Vehicle")]
        [Tooltip("Laden 12 m coach: ~11.5 t kerb + passengers and luggage.")]
        public float mass = 13500f;
        [Tooltip("Top speed. User decision 2026-12-22: the real figure of each bus. Volvo 9600 12.2 m: ESTIMATED from its gearing at 2200 rpm (Docs/VEHICLE_PHYSICS_CALIBRATION.md).")]
        public float maxSpeedKmh = 125f;
        public float maxReverseKmh = 12f;

        [Header("Engine (torque curve in Nm vs RPM)")]
        public AnimationCurve torqueCurve = new AnimationCurve(
            new Keyframe(600, 750, 0.75f, 0.75f), new Keyframe(1200, 1200, 0.75f, 0f),       // published: 1200 Nm at 1200-1600 rpm, 221 kW at 2200 rpm
            new Keyframe(1600, 1200, 0f, -0.4017f), new Keyframe(2200, 959, -0.4017f, -6.393f), new Keyframe(2350, 0, -6.393f, 0));
        public float idleRpm = 600f, maxRpm = 2200f;
        [Tooltip("Engine friction + exhaust brake when off throttle (Nm at the crank, at max RPM).")]
        public float engineBrakeNm = 380f;
        [Tooltip("How fast the engine can spin up/down (RPM per second).")]
        public float rpmResponse = 2600f;

        [Header("Transmission")]
        [Tooltip("Manual gearbox with a clutch, worked by the driving aid (ManualDriveline). Off = automatic with torque converter.")]
        public bool manualGearbox = true;
        public float[] gearRatios = { 5.95f, 3.40f, 2.12f, 1.49f, 1.13f, 0.93f };
        public float reverseRatio = 5.6f;
        public float finalDrive = 3.70f;
        public float drivelineEfficiency = 0.88f;
        [Tooltip("Torque converter stall RPM and torque multiplication at stall.")]
        public float stallRpm = 1700f, stallTorqueRatio = 2.0f;
        public float shiftTime = 0.9f;

        [Header("Brakes")]
        public float brakeTorque = 17200f;   // P5-04: ~6.5 m/s² full pedal from 40 km/h (PowertrainTests 05)
        public float handbrakeTorque = 40000f;
        [Tooltip("Driveline retarder (Nm on the propeller shaft). Engages off-throttle on descents and with light braking.")]
        public float retarderNm = 3430f;   // same effort at the wheels as before the real final drive (2400 x 5.29 / 3.70)

        [Header("Resistance")]
        [Tooltip("½·ρ·Cd·A ≈ 0.5 × 1.2 × 0.65 × 8.4 m²")]
        public float dragCoefficient = 3.3f;
        public float rollingResistance = 0.008f;

        public enum EngineState { Off, Starting, Running, Stopping }
        [Header("Engine state")]
        [Tooltip("Start the engine automatically shortly after the scene loads (plays the start sequence).")]
        static bool startOnLoad;
        /// <summary>For tests: start the engine by itself when a scene loads. In the game the player starts it.</summary>
        public static void StartEngineOnLoad(bool on) => startOnLoad = on;
        public float crankTime = 1.6f, catchTime = 0.9f, crankRpm = 190f;

        [Header("Steering & stability")]
        [Tooltip("Mean of the two front wheels at full lock (deg). 41 gives the Volvo 9600's published 10.25 m turning radius: 45.4 inner, 37.2 outer.")]
        public float lowSpeedSteerAngle = 41f;
        public float highSpeedSteerAngle = 9f;
        [Tooltip("Road-wheel steering rate in degrees per second (hydraulic power steering).")]
        public float steerRate = 45f;
        [Tooltip("Legacy single anti-roll value (used only when 'Coach suspension' is off).")]
        public float antiRoll = 35000f;

        [Header("Coach suspension (B3) — APPROXIMATION, no validated Volvo data")]
        [Tooltip("Derive spring and damper per axle from ride frequency and damping ratio, using each axle's static load from the centre of mass.")]
        public bool coachSuspension = true;
        [Tooltip("Body bounce frequency (Hz). Air-sprung coaches sit around 1.2-1.5 Hz; the pre-B3 springs gave ~2.0 Hz front / 1.5 Hz rear.")]
        public float rideFreqFront = 1.35f, rideFreqRear = 1.45f;
        [Tooltip("Fraction of critical damping. ~0.35 settles a bump in about one cycle without a harsh ride (0.45 was tried: almost identical, slightly firmer).")]
        public float dampingRatio = 0.35f;
        [Tooltip("Anti-roll bar per axle (N per unit of normalised travel difference). Sets how much of the roll the body shows.")]
        public float antiRollFront = 9000f, antiRollRear = 14000f;

        // ---- state (read by HUD / audio / passengers) ----
        public bool Reverse { get; private set; }
        /// <summary>Brief 4: the push-button selector. N = no drive, engine free to rev; D = automatic forward gears; R = reverse.</summary>
        public enum Selector { D, N, R }
        public bool Neutral { get; private set; }
        public Selector Selected => Neutral ? Selector.N : Reverse ? Selector.R : Selector.D;
        /// <summary>Gear assist (default off since 2026-12-23: the driver picks D, N or R; per device). On: D is chosen after the engine starts and when the accelerator is
        /// pressed in N, and holding the brake at a standstill selects R (the pedals swap in R). Off = manual selector with all
        /// interlocks: the engine cranks only in N; D and R only below <see cref="selectMaxKmh"/>; the accelerator drives in R.</summary>
        public static bool GearAssist
        {
            get => assistOverride ?? PlayerPrefs.GetInt("bharatbus_gear_assist_2", 0) == 1;      // new key: the old one was saved as "on" by default
            set { if (assistOverride.HasValue) { assistOverride = value; return; } PlayerPrefs.SetInt("bharatbus_gear_assist_2", value ? 1 : 0); PlayerPrefs.Save(); }
        }
        static bool? assistOverride;
        /// <summary>For tests: use this value and leave the player's saved setting alone; null = the saved setting.</summary>
        public static void OverrideGearAssist(bool? value) => assistOverride = value;
        public float selectMaxKmh = 3f;
        public event Action<Selector> OnSelectorChanged;
        public int Gear { get; private set; } = 1;   // 1..n, 0 while shifting
        public float Rpm { get; private set; } = 600f;
        public float Rpm01 { get; private set; }
        public float SpeedKmh { get; private set; }
        public float ForwardSpeed { get; private set; }   // m/s, signed
        public Vector3 LocalAccel { get; private set; }   // m/s² in bus space (x = lateral, z = longitudinal)
        public bool IsBraking { get; private set; }
        public bool RetarderOn { get; private set; }
        public EngineState Engine { get; private set; } = EngineState.Off;
        public event Action<EngineState> OnEngineStateChanged;
        // ---- read by the audio system (no influence on physics) ----
        public float Throttle01 { get; private set; }       // effective throttle after door lock / governor
        public float EngineLoad { get; private set; }       // 0..1 share of available engine torque in use
        public float EngineBraking01 { get; private set; }  // 0..1 engine braking (overrun, converter locked)
        public float Retarder01 { get; private set; }       // 0..1 retarder effort
        public float SlopePercent { get; private set; }

        /// <summary>Set by BusDoor. Throttle is blocked while the doors are open.</summary>
        [NonSerialized] public bool doorsOpen;
        /// <summary>Condition multipliers set by <see cref="BusCondition"/> (P5-03): service brake torque and engine torque. 1 = new.</summary>
        [NonSerialized] public float brakeFactor = 1f, engineFactor = 1f;
        /// <summary>Brief 4 air brakes (set by BusSystems): service brake effectiveness of the front (secondary circuit) and rear
        /// (primary circuit) axles, and the spring brakes applied by lost air (0..1, on the rear axle like the parking brake).</summary>
        [NonSerialized] public float frontServiceAir = 1f, rearServiceAir = 1f, springBrake01 = 0f;
        /// <summary>Service brake input 0–1 this physics step (wear, P5-03).</summary>
        public float Brake01 { get; private set; }

        public event Action<bool> OnReverseChanged;

        Rigidbody rb;
        float neutralHintT, reverseTimer, shiftTimer, doorWarnTimer, steerAngle, shiftCooldown;
        int pendingGear = 1;
        float engineT;
        Vector3 lastVel;

        public void StartEngine()
        {
            if (Engine != EngineState.Off && Engine != EngineState.Stopping) return;
            if (!Neutral)
            {
                if (GearAssist) SetSelector(Selector.N);
                else { GameManager.I?.Message("Select N to start the engine", MsgKind.Warn); return; }   // starter interlock
            }
            engineT = 0f; SetEngine(EngineState.Starting);
        }

        /// <summary>Selects D, N or R with the interlocks (true when accepted). N always; D and R need a running engine; R needs a
        /// standstill (below selectMaxKmh); D from R also needs a standstill. A refused request says why.</summary>
        public bool Select(Selector s)
        {
            if (s == Selected) return true;
            if (s != Selector.N && Engine != EngineState.Running) { GameManager.I?.Message("Start the engine first", MsgKind.Warn); return false; }
            bool needStop = s == Selector.R || (s == Selector.D && Reverse);
            if (needStop && SpeedKmh > selectMaxKmh) { GameManager.I?.Message("Stop the bus before changing direction", MsgKind.Warn); return false; }
            SetSelector(s); return true;
        }

        /// <summary>Moves the selector one step toward D (+1) or toward R (-1): R → N → D.</summary>
        public bool StepSelector(int dir) => Select(dir > 0 ? (Selected == Selector.R ? Selector.N : Selector.D) : (Selected == Selector.D ? Selector.N : Selector.R));

        void SetSelector(Selector s)
        {
            bool wasN = Neutral; Neutral = s == Selector.N;
            if ((s == Selector.R) != Reverse) SetReverse(s == Selector.R);
            else if (wasN != Neutral) { Gear = 1; pendingGear = 1; shiftTimer = 0; }
            OnSelectorChanged?.Invoke(s);
        }
        public void StopEngine() { if (Engine == EngineState.Running || Engine == EngineState.Starting) { engineT = 0f; SetEngine(EngineState.Stopping); } }
        public void ToggleEngine() { if (Engine == EngineState.Running || Engine == EngineState.Starting) StopEngine(); else StartEngine(); }
        void SetEngine(EngineState e)
        {
            if (Engine == e) return; Engine = e;
            if (e == EngineState.Off && !Neutral) SetSelector(Selector.N);                       // the selector resets to N with the engine off
            if (e == EngineState.Running && Neutral && GearAssist) SetSelector(Selector.D);      // assist: ready to drive
            OnEngineStateChanged?.Invoke(e);
        }

        void Start()
        {
            if (BusInput.I) { BusInput.I.OnEngine += ToggleEngine; BusInput.I.OnSelectorStep += StepFromInput; BusInput.I.OnSelectorPick += PickFromInput; }
            if (!GearAssist) SetSelector(Selector.N);      // the engine starts in N; the driver picks D
            if (startOnLoad && Application.isPlaying) Invoke(nameof(StartEngine), 0.6f);
        }

        void OnDestroy() { if (BusInput.I) { BusInput.I.OnEngine -= ToggleEngine; BusInput.I.OnSelectorStep -= StepFromInput; BusInput.I.OnSelectorPick -= PickFromInput; } }
        void StepFromInput(int d) => StepSelector(d);
        void PickFromInput(Selector s) => Select(s);

        void UpdateEngineState(float dt)
        {
            engineT += dt;
            if (Engine == EngineState.Starting && engineT >= crankTime + catchTime) SetEngine(EngineState.Running);
            if (Engine == EngineState.Stopping && Rpm < 60f) SetEngine(EngineState.Off);
        }
        int motorWheels;

        void Awake()
        {
            rb = GetComponent<Rigidbody>();
            rb.mass = mass;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            if (axles == null || axles.Length == 0) return;   // added from an editor script; wheels come later
            if (centerOfMass) rb.centerOfMass = transform.InverseTransformPoint(centerOfMass.position);
            // a long, heavy vehicle: rough yaw/pitch/roll inertia of a 12 x 2.55 x 3.5 m box
            rb.inertiaTensor = new Vector3(
                mass * (3.5f * 3.5f + 12f * 12f) / 12f,
                mass * (2.55f * 2.55f + 12f * 12f) / 12f,
                mass * (2.55f * 2.55f + 3.5f * 3.5f) / 12f);
            rb.inertiaTensorRotation = Quaternion.identity;
            foreach (var a in axles)
            {
                if (a.motor) motorWheels += 2;
                if (a.left) a.left.ConfigureVehicleSubsteps(5f, 12, 15);
            }
            if (coachSuspension) ConfigureSuspension();
            if (motorWheels == 0) Debug.LogWarning("BusController: no axle is marked as motor.");
            Rpm = idleRpm;
        }

        void FixedUpdate()
        {
            var inp = BusInput.I;
            if (inp == null || axles == null || motorWheels == 0) return;
            float dt = Time.fixedDeltaTime;

            Vector3 vel = rb.Vel();
            ForwardSpeed = Vector3.Dot(vel, transform.forward);
            SpeedKmh = Mathf.Abs(ForwardSpeed) * 3.6f;
            Vector3 acc = (vel - lastVel) / dt;
            lastVel = vel;
            LocalAccel = Vector3.Lerp(LocalAccel, transform.InverseTransformDirection(acc), dt * 6f);
            SlopePercent = Mathf.Tan(Mathf.Asin(Mathf.Clamp(transform.forward.y, -1f, 1f))) * 100f;

            SaveData.Current.kmDriven += Mathf.Abs(ForwardSpeed) * dt / 1000f;
            float thr = inp.Throttle, brk = inp.Brake;

            bool assist = GearAssist;
            if (assist && Neutral && thr > 0 && Engine == EngineState.Running) SetSelector(Selector.D);   // assist: N → D on the accelerator
            neutralHintT -= dt;
            if (!assist && Neutral && thr > 0 && Engine == EngineState.Running && SpeedKmh < 1f && neutralHintT <= 0f) { neutralHintT = 8f; GameManager.I?.Message("In neutral: select D to drive or R to reverse", MsgKind.Info); }
            // --- automatic reverse (gear assist): hold brake while stopped ---
            if (assist && !Neutral)
            {
                if (!Reverse)
                {
                    if (brk > 0 && thr == 0 && SpeedKmh < 1f) { reverseTimer += dt; if (reverseTimer > 0.45f) SetSelector(Selector.R); }
                    else reverseTimer = 0;
                }
                else
                {
                    if (thr > 0 && brk == 0 && SpeedKmh < 1f) { reverseTimer += dt; if (reverseTimer > 0.2f) SetSelector(Selector.D); }
                    else reverseTimer = 0;
                    (thr, brk) = (brk, thr); // in reverse the pedals swap roles
                }
            }

            doorWarnTimer -= dt;
            if (doorsOpen && thr > 0)
            {
                thr = 0;
                if (doorWarnTimer <= 0) { GameManager.I?.Message("Close the doors first!", MsgKind.Warn); doorWarnTimer = 3f; }
            }

            UpdateEngineState(dt);
            bool running = Engine == EngineState.Running;
            if (!running) thr = 0f;                     // no drive without a running engine

            float dir = Reverse ? -1f : 1f;
            float limit = Reverse ? maxReverseKmh : maxSpeedKmh;
            if (SpeedKmh > limit) thr *= Mathf.Clamp01(1f - (SpeedKmh - limit) / 3f);   // governor

            // --- drivetrain ---
            float wheelRadius = 0.52f, wheelRadSec = 0f; int n = 0;
            foreach (var a in axles)
                if (a.motor) { wheelRadius = a.left.radius; wheelRadSec += a.left.rpm + a.right.rpm; n += 2; }
            wheelRadSec = n > 0 ? wheelRadSec / n * Mathf.PI / 30f * dir : ForwardSpeed / wheelRadius;

            if (manualGearbox) UpdateManual(dt, thr, brk, wheelRadSec * dir, running); else if (!Neutral) UpdateGear(dt, thr, wheelRadSec);
            float ratio = (Reverse ? reverseRatio : gearRatios[Mathf.Max(1, Gear == 0 ? pendingGear : Gear) - 1]) * finalDrive;
            float turbineRpm = Mathf.Max(0f, wheelRadSec * ratio * 30f / Mathf.PI);

            bool shifting = Gear == 0;
            bool lockup = !Neutral && !Reverse && !shifting && Gear >= 2 && turbineRpm > idleRpm * 1.6f;
            float targetRpm;
            float tqMult = 1f;
            if (Neutral) { targetRpm = Mathf.Lerp(idleRpm, maxRpm, thr); tqMult = 0f; lockup = false; }   // N: no drive, free revs
            else if (lockup) targetRpm = turbineRpm;
            else
            {
                // torque converter: engine runs toward stall under load, turbine follows the wheels
                targetRpm = Mathf.Max(turbineRpm, Mathf.Lerp(idleRpm, stallRpm, thr));
                float sr = Mathf.Clamp01(turbineRpm / Mathf.Max(targetRpm, 1f));
                tqMult = Mathf.Lerp(stallTorqueRatio, 1f, sr / 0.85f);
            }
            targetRpm = Mathf.Clamp(targetRpm, idleRpm, maxRpm + 150f);
            if (Engine == EngineState.Off || Engine == EngineState.Stopping) targetRpm = 0f;
            else if (Engine == EngineState.Starting)
                targetRpm = engineT < crankTime ? crankRpm : Mathf.Lerp(idleRpm + 330f, idleRpm, (engineT - crankTime) / catchTime);
            if (manual != null && running) Rpm = manual.Rpm; else Rpm = Mathf.MoveTowards(Rpm, targetRpm, rpmResponse * dt);
            Rpm01 = Mathf.Clamp01((Rpm - idleRpm) / (maxRpm - idleRpm));

            float dmg = GameManager.I ? 1f - GameManager.I.damage / 220f : 1f;
            float engineNm = shifting || !running ? 0f : torqueCurve.Evaluate(Rpm) * thr * dmg * engineFactor;
            if (Rpm > maxRpm) engineNm *= Mathf.Clamp01(1f - (Rpm - maxRpm) / 150f);  // governor cut
            float driveNm = engineNm * tqMult * ratio * drivelineEfficiency;          // at the axle

            // engine braking only when the converter is locked (it's what makes coasting downhill controllable)
            float engineBrakeAxle = (thr < 0.02f && lockup && running) ? engineBrakeNm * Mathf.Clamp01(Rpm / maxRpm) * ratio : 0f;
            if (manual != null)
            {
                // the clutch carries drive and engine braking; engine braking goes to the wheels as brake torque, which cannot push the bus backwards
                driveNm = Mathf.Max(0f, manualAxleNm * dir); engineBrakeAxle = Mathf.Max(0f, -manualAxleNm * dir);
            }
            Throttle01 = thr;
            EngineLoad = running ? Mathf.Clamp01(engineNm / Mathf.Max(1f, torqueCurve.Evaluate(Mathf.Max(Rpm, idleRpm)))) : 0f;
            EngineBraking01 = engineBrakeAxle > 0f ? Mathf.Clamp01(Rpm / maxRpm) : 0f;

            // retarder: off-throttle on descents steeper than 3 %, or first 35 % of brake pedal travel
            float retard = 0f;
            if (!Reverse && SpeedKmh > 8f)
            {
                if (brk > 0.02f) retard = Mathf.Clamp01(brk / 0.35f);
                else if (thr < 0.02f && SlopePercent < -3f) retard = Mathf.Clamp01((-SlopePercent - 3f) / 6f) * 0.6f;
            }
            RetarderOn = retard > 0.05f;
            Retarder01 = retard * Mathf.Clamp01(SpeedKmh / 25f);
            float retarderAxle = retard * retarderNm * finalDrive * Mathf.Clamp01(SpeedKmh / 25f);

            IsBraking = brk > 0.05f || inp.Handbrake;

            float steerMax = SteerMax(SpeedKmh);
            steerAngle = Mathf.MoveTowards(steerAngle, inp.Steer * steerMax, steerRate * dt);

            foreach (var a in axles)
            {
                if (a.steering)
                {
                    // Ackermann from the wheelbase and front track: both wheels roll round the same centre
                    Ackermann(a, steerAngle, out float inner, out float outer);
                    a.left.steerAngle = steerAngle < 0 ? inner : outer;
                    a.right.steerAngle = steerAngle > 0 ? inner : outer;
                }

                float motor = a.motor ? driveNm * dir / motorWheels : 0f;
                a.left.motorTorque = motor;
                a.right.motorTorque = motor;

                float b = brk * brakeTorque * brakeFactor * (a.steering ? 0.55f * frontServiceAir : 0.45f * rearServiceAir);
                Brake01 = brk;
                if (a.motor) b += (engineBrakeAxle + retarderAxle) / motorWheels;
                if (brk == 0 && SpeedKmh < 1.5f && (thr == 0 || HoldForClutch(thr, dir))) b += brakeTorque * 0.25f; // hill-hold, until the clutch can carry the bus
                if (!a.steering) b += handbrakeTorque * Mathf.Max(inp.Handbrake ? 1f : 0f, springBrake01);   // parking brake, or spring brakes from lost air
                a.left.brakeTorque = b;
                a.right.brakeTorque = b;

                ApplyAntiRoll(a);
            }

            // aerodynamic drag and rolling resistance
            float v2 = vel.sqrMagnitude;
            if (v2 > 0.01f)
            {
                rb.AddForce(-vel.normalized * dragCoefficient * v2);
                bool grounded = false;
                foreach (var a in axles) grounded |= a.left.isGrounded || a.right.isGrounded;
                if (grounded)
                    rb.AddForce(-vel.normalized * Mathf.Min(rollingResistance * mass * 9.81f, mass * Mathf.Sqrt(v2) / dt * 0.5f));
            }
        }

        /// <summary>Steering available at a speed (deg): the full lock up to 15 km/h, as on a real bus, then less and less (a driving aid) up to 70 km/h.</summary>
        public float SteerMax(float kmh) => Mathf.Lerp(lowSpeedSteerAngle, highSpeedSteerAngle, Mathf.InverseLerp(15f, 70f, kmh));

        /// <summary>Inner and outer wheel angles (deg) for a mean angle, so both front wheels roll round the same centre.</summary>
        void Ackermann(Axle front, float mean, out float inner, out float outer)
        {
            inner = outer = mean; if (Mathf.Abs(mean) < 0.05f) return;
            Vector3 l = front.left.transform.position, r = front.right.transform.position; float wb = 0f;
            foreach (var a in axles) if (!a.steering) wb = Mathf.Max(wb, Mathf.Abs(Vector3.Dot(a.left.transform.position - l, transform.forward)));
            if (wb < 1f) return;
            float half = Vector3.Distance(l, r) * 0.5f, R = wb / Mathf.Tan(Mathf.Abs(mean) * Mathf.Deg2Rad), s = Mathf.Sign(mean);
            inner = s * Mathf.Atan(wb / Mathf.Max(0.5f, R - half)) * Mathf.Rad2Deg; outer = s * Mathf.Atan(wb / (R + half)) * Mathf.Rad2Deg;
        }

        ManualDriveline manual; float manualAxleNm, manualWheelRadius = 0.52f;
        /// <summary>The running manual gearbox and clutch; null for an automatic.</summary>
        public ManualDriveline Manual => manual;
        /// <summary>Clutch pedal shown in the cab: 0 = released, 1 = down.</summary>
        public float ClutchPedal01 => manual != null && Engine == EngineState.Running && !Neutral ? 1f - manual.Clutch : 0f;

        void UpdateManual(float dt, float thr, float brk, float wheelRad, bool running)
        {
            if (manual == null)
            {
                foreach (var a in axles) if (a.motor && a.left) manualWheelRadius = a.left.radius;
                manual = new ManualDriveline(new ManualDriveline.Spec
                {
                    torque = r => Mathf.Max(0f, torqueCurve.Evaluate(r)), idleRpm = idleRpm, maxRpm = maxRpm, gears = gearRatios, reverse = reverseRatio, finalDrive = finalDrive,
                    efficiency = drivelineEfficiency, clutchNm = torqueCurve.Evaluate(1400f) * 1.65f, dragNm = engineBrakeNm * 0.53f, exhaustNm = engineBrakeNm * 0.47f, shiftTime = shiftTime,
                    massR2 = mass * manualWheelRadius * manualWheelRadius,
                });
                manual.Stalled += StopEngine;
            }
            if (!running) { manual.StopEngine(); manualAxleNm = 0f; Gear = 1; return; }
            manual.StartEngine();
            int want = Neutral ? 0 : Reverse ? -1 : Mathf.Max(1, manual.Gear);
            if (manual.Gear != want) { if (want > 0 && wheelRad > 2f) manual.MatchGear(wheelRad); else manual.Select(want, wheelRad); }   // N to D while rolling: the gear for this speed
            float dmg = GameManager.I ? 1f - GameManager.I.damage / 220f : 1f;
            manualAxleNm = manual.Step(dt, thr, 0f, wheelRad, brk, dmg * engineFactor);
            Gear = manual.Shifting ? 0 : Mathf.Max(1, manual.Gear); pendingGear = Mathf.Max(1, manual.Gear);
        }

        /// <summary>Pulling away: true while the clutch does not yet carry the bus against the slope.</summary>
        bool HoldForClutch(float thr, float dir) => manual != null && !Neutral && Engine == EngineState.Running
            && manualAxleNm * dir < mass * 9.81f * Mathf.Max(0f, transform.forward.y * dir) * manualWheelRadius;

        void UpdateGear(float dt, float thr, float wheelRadSec)
        {
            if (shiftTimer > 0)
            {
                shiftTimer -= dt;
                Gear = shiftTimer <= 0 ? pendingGear : 0;
            }
            shiftCooldown -= dt;
            if (Reverse) { Gear = 1; pendingGear = 1; return; }
            if (shiftTimer > 0 || shiftCooldown > 0) return;

            int g = Mathf.Max(1, Gear);
            float rpmIn(int gear) => wheelRadSec * gearRatios[gear - 1] * finalDrive * 30f / Mathf.PI;
            // shift schedule: light throttle shifts early (economy), full throttle holds revs (kick-down)
            float upAt = Mathf.Lerp(1350f, 2050f, thr);
            // B3 fix: full-throttle kick-down used to be 1350 rpm with a +100 guard, so 2nd needed 1450 rpm after the shift,
            // i.e. 2550 rpm in 1st (above the 2350 governor cut) — the bus stayed in 1st at ~25 km/h with the pedal held.
            float downAt = Mathf.Lerp(850f, 1200f, thr);
            if (g < gearRatios.Length && rpmIn(g) > upAt && rpmIn(g + 1) > downAt + 50f) StartShift(g + 1);
            else if (g > 1 && rpmIn(g) < downAt && rpmIn(g - 1) < maxRpm - 150f) StartShift(g - 1);
        }

        void StartShift(int to) { pendingGear = to; shiftTimer = shiftTime; shiftCooldown = shiftTime + 0.8f; Gear = 0; }

        /// <summary>The drivetrain and brake values a vehicle profile may change (P5-04, design/gdd/powertrain.md).</summary>
        public class Powertrain
        {
            public Keyframe[] torqueCurve; public float idleRpm, maxRpm, engineBrakeNm;
            public float[] gearRatios; public float reverseRatio, finalDrive, shiftTime;
            public float retarderNm, brakeTorque, maxSpeedKmh;
            /// <summary>Manual gearbox with a clutch; false = automatic with torque converter.</summary>
            public bool manual;
            /// <summary>Peak of the torque curve (Nm).</summary>
            public float PeakNm { get { float m = 0; foreach (var k in torqueCurve) m = Mathf.Max(m, k.value); return m; } }
        }

        /// <summary>A copy of the current powertrain.</summary>
        public Powertrain GetPowertrain() => new Powertrain
        {
            torqueCurve = torqueCurve.keys, idleRpm = idleRpm, maxRpm = maxRpm, engineBrakeNm = engineBrakeNm,
            gearRatios = (float[])gearRatios.Clone(), reverseRatio = reverseRatio, finalDrive = finalDrive, shiftTime = shiftTime,
            retarderNm = retarderNm, brakeTorque = brakeTorque, maxSpeedKmh = maxSpeedKmh, manual = manualGearbox,
        };

        /// <summary>Applies a powertrain (vehicle switch). The gearbox restarts in 1st.</summary>
        public void SetPowertrain(Powertrain p)
        {
            torqueCurve = new AnimationCurve(p.torqueCurve); idleRpm = p.idleRpm; maxRpm = p.maxRpm; engineBrakeNm = p.engineBrakeNm;
            gearRatios = (float[])p.gearRatios.Clone(); reverseRatio = p.reverseRatio; finalDrive = p.finalDrive; shiftTime = p.shiftTime;
            retarderNm = p.retarderNm; brakeTorque = p.brakeTorque; maxSpeedKmh = p.maxSpeedKmh;
            manualGearbox = p.manual; manual = null; manualAxleNm = 0f;
            Gear = 1; pendingGear = 1; shiftTimer = 0; shiftCooldown = 0;
            Rpm = Mathf.Clamp(Rpm, Engine == EngineState.Running ? idleRpm : 0f, maxRpm);
        }

        void SetReverse(bool r)
        {
            Reverse = r; reverseTimer = 0; Gear = 1; pendingGear = 1; shiftTimer = 0;
            OnReverseChanged?.Invoke(r);
            if (r) GameManager.I?.Message("Reverse gear", MsgKind.Info);
        }

        /// <summary>
        /// B3: spring k = (2πf)²·m and damper c = 2ζ√(k·m) per wheel, with m the sprung load of that corner from the axle
        /// positions and the centre of mass. PhysX already carries the static load, so ride height (targetPosition) is
        /// unchanged; only the body's response to load transfer and bumps changes.
        /// </summary>
        public void ConfigureSuspension()
        {
            if (axles == null || axles.Length < 2 || !axles[0].left || !axles[axles.Length - 1].left) return;
            Vector3 com = centerOfMass ? transform.InverseTransformPoint(centerOfMass.position) : rb.centerOfMass;
            float zFront = float.MinValue, zRear = float.MaxValue;
            foreach (var a in axles) { float z = transform.InverseTransformPoint(a.left.transform.position).z; zFront = Mathf.Max(zFront, z); zRear = Mathf.Min(zRear, z); }
            float wb = Mathf.Max(0.5f, zFront - zRear);
            foreach (var a in axles)
            {
                float z = transform.InverseTransformPoint(a.left.transform.position).z;
                bool front = z > (zFront + zRear) * 0.5f;
                float share = front ? (com.z - zRear) / wb : (zFront - com.z) / wb;      // static load share of this axle
                float corner = Mathf.Max(100f, mass * Mathf.Clamp01(share) * 0.5f - a.left.mass);
                float w = 2f * Mathf.PI * (front ? rideFreqFront : rideFreqRear);
                foreach (var wc in new[] { a.left, a.right })
                {
                    var sp = wc.suspensionSpring;
                    sp.spring = w * w * corner;
                    sp.damper = 2f * dampingRatio * Mathf.Sqrt(sp.spring * corner);
                    wc.suspensionSpring = sp;
                    // At rest the hub hangs (1 - target) x travel below the collider's centre: raise the centre by that, so the loaded wheel sits in its arch
                    wc.center = Vector3.up * ((1f - sp.targetPosition) * wc.suspensionDistance);
                }
            }
            // the body came down over the wheels: the centre of mass keeps its height above the road
            if (centerOfMass) rb.centerOfMass = com + axles[0].left.center;
        }

        void ApplyAntiRoll(Axle a)
        {
            float travelL = 1f, travelR = 1f;
            bool gl = a.left.GetGroundHit(out WheelHit hl);
            bool gr = a.right.GetGroundHit(out WheelHit hr);
            if (gl) travelL = (a.left.center.y - a.left.transform.InverseTransformPoint(hl.point).y - a.left.radius) / a.left.suspensionDistance;
            if (gr) travelR = (a.right.center.y - a.right.transform.InverseTransformPoint(hr.point).y - a.right.radius) / a.right.suspensionDistance;
            float f = (travelL - travelR) * (coachSuspension ? (a.steering ? antiRollFront : antiRollRear) : antiRoll);
            if (gl) rb.AddForceAtPosition(a.left.transform.up * -f, a.left.transform.position);
            if (gr) rb.AddForceAtPosition(a.right.transform.up * f, a.right.transform.position);
        }

        void LateUpdate()
        {
            foreach (var a in axles)
            {
                Pose(a.left, a.leftMesh);
                Pose(a.right, a.rightMesh);
            }
        }

        static void Pose(WheelCollider wc, Transform mesh)
        {
            if (!wc || !mesh) return;
            wc.GetWorldPose(out Vector3 p, out Quaternion q);
            mesh.SetPositionAndRotation(p, q);
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.contactCount == 0) return;
            // ignore the road/terrain we drive on
            if (Vector3.Dot(c.GetContact(0).normal, Vector3.up) > 0.6f) return;
            string what = c.collider.CompareTag("Animal") ? "You hit an animal" :
                          c.collider.CompareTag("TrafficVehicle") ? "Collision" : "Crash";
            GameManager.I?.ReportCrash(c.relativeVelocity.magnitude, what);
            var tv = c.collider.GetComponentInParent<TrafficVehicle>();
            if (tv) tv.Stun(1.5f);
        }

        /// <summary>Teleport, e.g. when starting a duty or resetting a stuck bus.</summary>
        public void ResetTo(Vector3 pos, Quaternion rot)
        {
            rb.SetVel(Vector3.zero);
            rb.angularVelocity = Vector3.zero;
            rb.position = pos + Vector3.up * 0.5f;
            rb.rotation = rot;
            transform.SetPositionAndRotation(rb.position, rot);
            SetReverse(false);
            if (manual != null && !Neutral) manual.MatchGear(0f);
        }
    }
}
