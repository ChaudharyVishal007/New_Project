using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Drives the cockpit model from the EXISTING vehicle state only (no sensors are simulated here):
    ///   speedometer and tachometer needles   ← BusController.SpeedKmh / Rpm
    ///   gear display (D1..D6, N while shifting, R)        ← BusController.Gear / Reverse
    ///   steering wheel                        ← front WheelCollider.steerAngle × visual steering ratio
    ///   pedals                                 ← BusInput throttle / brake
    ///   tell-tales: indicators + hazard (BusLights blink), headlights, retarder, parking brake (BusInput.Handbrake),
    ///   doors open (BusDoor), engine not running (BusController.Engine)
    ///   dial backlight and cabin lights at night (headlights on), cabin lights bright with the door open at night
    ///   small gauges: fuel, coolant and air from ClusterDisplay (VehicleSystemsModel); oil shows running / stopped only (no oil model)
    /// Needle mapping: each needle is modelled at the middle of its sweep and turns half a sweep either way, clockwise as the driver sees it.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class CockpitInstruments : MonoBehaviour
    {
        public BusController bus;
        public BusLights lights;
        public BusDoor door;

        [Header("Moving parts (set by HRTCBusBuilder)")]
        public Transform steeringWheel, steeringAxisTip;
        public Transform speedNeedle, speedAxisTip, rpmNeedle, rpmAxisTip;
        public Transform pedalAccel, pedalAccelAxisTip, pedalBrake, pedalBrakeAxisTip;
        public Transform oilNeedle, oilAxisTip, tempNeedle, tempAxisTip, fuelNeedle, fuelAxisTip, airNeedle, airAxisTip;
        public TextMesh gearText;

        [Header("Tell-tales and lighting (emissive renderers)")]
        public Renderer tellIndL, tellIndR, tellHead, tellRetarder, tellPark, tellDoor, tellEngine;
        public Renderer dialPrint, cabinLights;
        [Tooltip("Small cool fill light over the dash, on with the headlights (P1-09 night cockpit). Optional.")]
        public Light dashFill;

        [Header("Scales")]
        public float speedMaxKmh = 120f, rpmMax = 3000f, sweepDeg = 240f;
        [Tooltip("Sweep of the tachometer when it differs from the speedometer (0 = the same).")]
        public float rpmSweepDeg = 0f;
        /// <summary>Sweep of the four small gauges (degrees).</summary>
        public const float SmallSweepDeg = 140f;
        /// <summary>Brief 4: the start-up needle sweep (0..1 of full scale) set by <see cref="ClusterDisplay"/>; -1 = show the real values.</summary>
        [System.NonSerialized] public float needleSweep01 = -1f;
        [Tooltip("Steering-wheel turns per road-wheel degree (coach steering ratio ≈ 18:1). Visual only.")]
        public float steeringRatio = 18f;
        public float pedalTravelDeg = 16f;

        // read-outs for tests / debug
        public float SpeedNeedleDeg { get; private set; }
        public float RpmNeedleDeg { get; private set; }
        public float WheelDeg { get; private set; }
        public string GearString { get; private set; } = "";

        Renderer speedNeedleR, rpmNeedleR;
        Quaternion wheel0, spd0, rpm0, acc0, brk0;
        Vector3 wheelAxis, spdAxis, rpmAxis, accAxis, brkAxis;
        WheelCollider[] steerWheels;
        MaterialPropertyBlock mpb;
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");
        float spdShown, rpmShown, blinkOn;
        bool lastBlink;

        static Vector3 AxisIn(Transform t, Transform tip) =>
            t && tip && t.parent ? t.parent.InverseTransformDirection((tip.position - t.position).normalized) : Vector3.forward;

        void Start()
        {
            speedNeedleR = speedNeedle ? speedNeedle.GetComponent<Renderer>() : null;
            rpmNeedleR = rpmNeedle ? rpmNeedle.GetComponent<Renderer>() : null;
            if (!bus) bus = GetComponent<BusController>();
            if (!lights) lights = GetComponent<BusLights>();
            if (!door) door = GetComponent<BusDoor>();
            mpb = new MaterialPropertyBlock();
            if (steeringWheel) { wheel0 = steeringWheel.localRotation; wheelAxis = AxisIn(steeringWheel, steeringAxisTip); }
            if (speedNeedle) { spd0 = speedNeedle.localRotation; spdAxis = AxisIn(speedNeedle, speedAxisTip); }
            if (rpmNeedle) { rpm0 = rpmNeedle.localRotation; rpmAxis = AxisIn(rpmNeedle, rpmAxisTip); }
            if (pedalAccel) { acc0 = pedalAccel.localRotation; accAxis = AxisIn(pedalAccel, pedalAccelAxisTip); }
            if (pedalBrake) { brk0 = pedalBrake.localRotation; brkAxis = AxisIn(pedalBrake, pedalBrakeAxisTip); }
            Small S(Transform t, Transform tip) => new Small { t = t, rest = t ? t.localRotation : Quaternion.identity, axis = AxisIn(t, tip) };
            small = new[] { S(oilNeedle, oilAxisTip), S(tempNeedle, tempAxisTip), S(fuelNeedle, fuelAxisTip), S(airNeedle, airAxisTip) };
            var list = new System.Collections.Generic.List<WheelCollider>();
            if (bus && bus.axles != null) foreach (var a in bus.axles) if (a.steering) { if (a.left) list.Add(a.left); if (a.right) list.Add(a.right); }
            steerWheels = list.ToArray();
            if (lights) lights.OnBlink += on => { lastBlink = on; };
            if (!GetComponent<ClusterDisplay>()) gameObject.AddComponent<ClusterDisplay>();   // brief 4: centre display with gauges and lamps
            if (!GetComponent<MirrorViews>()) gameObject.AddComponent<MirrorViews>();         // brief 4: live side mirrors (cabin view)
            if (!GetComponent<InteriorVisibility>()) gameObject.AddComponent<InteriorVisibility>();   // fleet H5: no interior in the chase view
        }

        /// <summary>Clockwise needle angle (deg) from 12 o'clock for a 0..1 value; 0 → -sweep/2.</summary>
        public float NeedleAngle(float v01) => -sweepDeg * 0.5f + sweepDeg * Mathf.Clamp01(v01);

        struct Small { public Transform t; public Quaternion rest; public Vector3 axis; public float shown; }
        Small[] small; ClusterDisplay cluster;
        void SetSmall(int i, float v01)
        {
            if (!small[i].t) return; if (needleSweep01 >= 0f) v01 = needleSweep01;
            small[i].shown = Mathf.Lerp(small[i].shown, Mathf.Clamp01(v01), 1f - Mathf.Exp(-Time.deltaTime * 6f));
            small[i].t.localRotation = Quaternion.AngleAxis(SmallSweepDeg * (small[i].shown - 0.5f), small[i].axis) * small[i].rest;
        }

        void LateUpdate()
        {
            if (!bus) return;
            float dt = Time.deltaTime;
            // needles: light damping like a real gauge (no lag on the reading itself)
            spdShown = Mathf.Lerp(spdShown, bus.SpeedKmh, 1f - Mathf.Exp(-dt * 12f));
            float rpmTarget = bus.Engine == BusController.EngineState.Off ? 0f : bus.Rpm;
            rpmShown = Mathf.Lerp(rpmShown, rpmTarget, 1f - Mathf.Exp(-dt * 10f));
            SpeedNeedleDeg = NeedleAngle(needleSweep01 >= 0f ? needleSweep01 : spdShown / speedMaxKmh);
            RpmNeedleDeg = NeedleAngle(needleSweep01 >= 0f ? needleSweep01 : rpmShown / rpmMax) * (rpmSweepDeg > 0f ? rpmSweepDeg / sweepDeg : 1f);
            if (!cluster) cluster = GetComponent<ClusterDisplay>();
            SetSmall(0, bus.Engine == BusController.EngineState.Running ? 0.55f : 0f);
            if (cluster && cluster.Built) { SetSmall(1, cluster.TempShown); SetSmall(2, cluster.FuelShown); SetSmall(3, Mathf.Min(cluster.AirShown, cluster.Air2Shown < 0f ? 1f : cluster.Air2Shown)); }
            // clockwise as seen from the driver = positive rotation about the axis that points at the driver (Unity is left-handed)
            if (speedNeedle) speedNeedle.localRotation = Quaternion.AngleAxis(SpeedNeedleDeg, spdAxis) * spd0;
            if (rpmNeedle) rpmNeedle.localRotation = Quaternion.AngleAxis(RpmNeedleDeg, rpmAxis) * rpm0;

            // steering wheel follows the real road-wheel angle (positive steerAngle = right turn = clockwise for the driver)
            float road = 0f;
            if (steerWheels != null && steerWheels.Length > 0) { foreach (var w in steerWheels) road += w.steerAngle; road /= steerWheels.Length; }
            WheelDeg = road * steeringRatio;
            if (steeringWheel) steeringWheel.localRotation = Quaternion.AngleAxis(WheelDeg, wheelAxis) * wheel0;

            var inp = BusInput.I;
            float thr = inp ? inp.Throttle : 0f, brk = inp ? inp.Brake : 0f;
            if (pedalAccel) pedalAccel.localRotation = Quaternion.AngleAxis(thr * pedalTravelDeg, accAxis) * acc0;
            if (pedalBrake) pedalBrake.localRotation = Quaternion.AngleAxis(brk * pedalTravelDeg, brkAxis) * brk0;

            string g = bus.Engine == BusController.EngineState.Off ? "" : bus.Neutral ? "N" : bus.Reverse ? "R" : bus.Gear == 0 ? "N" : "D" + bus.Gear;
            if (g != GearString) { GearString = g; if (gearText) gearText.text = g; }

            // tell-tales (only states the simulation actually has)
            bool head = lights && lights.HeadlightsOn;
            int ind = lights ? lights.Indicator : 0; bool haz = lights && lights.Hazard;
            Paint(tellIndL, (ind == -1 || haz) && lastBlink ? new Color(0.2f, 1f, 0.3f) * 3f : Color.black);
            Paint(tellIndR, (ind == 1 || haz) && lastBlink ? new Color(0.2f, 1f, 0.3f) * 3f : Color.black);
            Paint(tellHead, head ? new Color(0.2f, 0.45f, 1f) * 3f : Color.black);
            Paint(tellRetarder, bus.RetarderOn ? new Color(1f, 0.6f, 0.1f) * 3f : Color.black);
            Paint(tellPark, inp && inp.Handbrake ? new Color(1f, 0.1f, 0.08f) * 3f : Color.black);
            Paint(tellDoor, door && (door.IsOpenCommanded || door.OpenAmount > 0.02f) ? new Color(1f, 0.6f, 0.1f) * 3f : Color.black);
            Paint(tellEngine, bus.Engine != BusController.EngineState.Running ? new Color(1f, 0.1f, 0.08f) * 3f : Color.black);
            // brief 4: backlit whenever the ignition is on (day too: the cluster sits deep in the dash shade), brighter at night
            float back = head ? 1.5f : 0.9f;
            Paint(dialPrint, new Color(1f, 0.95f, 0.85f) * back);   // P1-09: readable at night (was 0.6)
            Paint(speedNeedleR, new Color(1f, 0.45f, 0.1f) * (head ? 1.4f : 1.1f));  // backlit needles
            Paint(rpmNeedleR, new Color(1f, 0.45f, 0.1f) * (head ? 1.4f : 1.1f));
            if (dashFill && dashFill.enabled != head) dashFill.enabled = head;
            bool doorOpen = door && door.OpenAmount > 0.05f;
            Paint(cabinLights, head ? (doorOpen ? new Color(1f, 0.97f, 0.9f) * 2.2f : new Color(0.25f, 0.4f, 1f) * 0.5f) : Color.black);
        }

        void Paint(Renderer r, Color c)
        {
            if (!r) return;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(Emission, c);
            r.SetPropertyBlock(mpb);
        }
    }
}
