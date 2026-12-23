using System.Collections.Generic;
using UnityEngine;

namespace BharatBus.Mods
{
    /// <summary>
    /// The working cockpit of a garage bus. Every bus keeps its own dashboard, dials and wheel (they are part of its model);
    /// this moves that bus's own parts from the real vehicle state, with that bus's own dial scales, and aims the driver's
    /// view so its dials are on screen. Parts are found by the node names the built-in packages already use (SteeringWheel,
    /// SpeedNeedle, RpmNeedle, Pedal_Accel, Pedal_Brake); a bus without a profile or without a part simply keeps it still.
    /// The small gauges, gear lever and clutch of these buses do not move. Steering ratio is an APPROXIMATION, visual only.
    /// </summary>
    [DefaultExecutionOrder(200)]
    public class GarageCockpit : MonoBehaviour
    {
        /// <summary>Dial scales and part axes of one bus (bus space: +X right, +Y up, +Z forward), as modelled in Tools/Blender.</summary>
        public class Profile { public Vector3 dialNormal, wheelNormal; public float sweepDeg, speedMaxKmh, rpmMax = 3000f; public bool restsAtZero; }

        public static readonly Dictionary<string, Profile> Profiles = new Dictionary<string, Profile>
        {
            ["hill_ordinary"] = new Profile { dialNormal = new Vector3(0, 0.296f, -0.955f), wheelNormal = new Vector3(0, 0.857f, -0.515f), sweepDeg = 250f, speedMaxKmh = 120f, restsAtZero = true },     // tata_1613_interior.py
            ["shimla_ordinary"] = new Profile { dialNormal = new Vector3(0, 0.342f, -0.940f), wheelNormal = new Vector3(0, 0.883f, -0.469f), sweepDeg = 270f, speedMaxKmh = 120f, restsAtZero = true },   // ashok_leyland_interior.py
            ["hill_midi"] = new Profile { dialNormal = new Vector3(0, 0.490f, -0.872f), wheelNormal = new Vector3(0, 0.766f, -0.643f), sweepDeg = 240f, speedMaxKmh = 100f },         // build_hill_buses.py
        };

        const float SteeringRatio = 18f, PedalTravelDeg = 16f;
        struct Part { public Transform t; public Quaternion rest; public Vector3 axis; public void Turn(float deg) { if (t) t.localRotation = Quaternion.AngleAxis(deg, axis) * rest; } }

        public float SpeedNeedleDeg { get; private set; }
        public float RpmNeedleDeg { get; private set; }
        public float WheelDeg { get; private set; }
        public Transform SpeedNeedle => speed.t;
        public Transform SteeringWheel => wheel.t;

        BusController bus; Profile p; Part wheel, speed, rpm, accel, brake; float spdShown, rpmShown;

        /// <summary>Attaches the working cockpit of <paramref name="id"/> to its loaded model; null when that bus has no profile.</summary>
        public static GarageCockpit Attach(string id, BusController bus, GameObject root, Dictionary<string, Transform> nodes)
        {
            if (!Profiles.TryGetValue(id, out var p)) return null;
            var c = root.AddComponent<GarageCockpit>(); c.bus = bus; c.p = p;
            Part Find(string n, Vector3 axis) => nodes.TryGetValue(n, out var t) && t ? new Part { t = t, rest = t.localRotation, axis = t.parent.InverseTransformDirection(bus.transform.TransformDirection(axis.normalized)) } : default;
            c.wheel = Find("SteeringWheel", p.wheelNormal); c.speed = Find("SpeedNeedle", p.dialNormal); c.rpm = Find("RpmNeedle", p.dialNormal);
            c.accel = Find("Pedal_Accel", Vector3.right); c.brake = Find("Pedal_Brake", Vector3.right);
            return c;
        }

        /// <summary>Downward tilt (degrees) that puts this bus's own dials in the lower part of the driver's view.</summary>
        public static float ViewPitch(Vector3 eye, Vector3 dial, float normal)
        {
            float down = Mathf.Atan2(eye.y - dial.y, dial.z - eye.z) * Mathf.Rad2Deg;
            return Mathf.Clamp(down - 22f, normal, normal + 9f);      // 22° below the middle of a 60° view: the whole dial above the lower edge
        }

        void LateUpdate()
        {
            if (!bus) return;
            float dt = Time.deltaTime;
            spdShown = Mathf.Lerp(spdShown, bus.SpeedKmh, 1f - Mathf.Exp(-dt * 12f));
            rpmShown = Mathf.Lerp(rpmShown, bus.Engine == BusController.EngineState.Off ? 0f : bus.Rpm, 1f - Mathf.Exp(-dt * 10f));
            // needles are modelled at zero (restsAtZero) or at the middle of their sweep; clockwise for the driver is positive about the axis facing the driver
            float rest = p.restsAtZero ? p.sweepDeg * 0.5f : 0f;
            SpeedNeedleDeg = p.sweepDeg * (Mathf.Clamp01(spdShown / p.speedMaxKmh) - 0.5f); speed.Turn(SpeedNeedleDeg + rest);
            RpmNeedleDeg = p.sweepDeg * (Mathf.Clamp01(rpmShown / p.rpmMax) - 0.5f); rpm.Turn(RpmNeedleDeg + rest);
            var front = bus.axles != null && bus.axles.Length > 0 ? bus.axles[0] : null;
            float road = front != null && front.left && front.right ? (front.left.steerAngle + front.right.steerAngle) * 0.5f : 0f;
            WheelDeg = road * SteeringRatio; wheel.Turn(WheelDeg);
            var inp = BusInput.I; accel.Turn(inp ? inp.Throttle * PedalTravelDeg : 0f); brake.Turn(inp ? inp.Brake * PedalTravelDeg : 0f);
        }
    }
}
