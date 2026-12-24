using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Procedural walk / idle for the people: no Animator, no clips. The limbs swing about the person's own left-right axis,
    /// whatever way each bone points, so it drives both simple parts and a skinned skeleton. Knees and elbows bend and the
    /// head looks about when those bones are set. Standing people shift their weight and sway a little. Allocation-free.
    /// Usage: StandCrowd or Passenger moves the transform and calls <see cref="Tick"/> with the ground speed.
    /// </summary>
    public class PersonFigure : MonoBehaviour
    {
        public Transform legL, legR, armL, armR, body;
        [Tooltip("Optional: lower legs, lower arms and head of a skinned person.")] public Transform kneeL, kneeR, elbowL, elbowR, head;
        [Tooltip("Stride swing at walking speed (degrees).")] public float legSwing = 28f, armSwing = 22f;
        [Tooltip("Metres per full stride cycle.")] public float strideLength = 1.3f;

        [Tooltip("Optional: the model below this object; it rises and dips a little with each step.")] public Transform model;

        /// <summary>What this person looks at (world position); weight 0..1 is eased in and out.</summary>
        public void LookAt(Vector3 worldPoint) { lookPoint = worldPoint; lookWant = 1f; }
        public void LookAhead() => lookWant = 0f;
        /// <summary>Hold out an arm for the bus (style 0: arm out at shoulder height, hand patting down; 1: arm up, waving).</summary>
        public void Hail(bool on, int style = 0) { hailWant = on ? 1f : 0f; if (on) hailStyle = style; }
        public float HailAmount => hail;
        /// <summary>How far the head is turned to its target now (degrees; + to the right).</summary>
        public float HeadYaw { get; private set; }
        Vector3 lookPoint; float lookWant, look, hailWant, hail; int hailStyle; float bobRest;

        struct Joint
        {
            public Transform t; Quaternion rest; Vector3 right, up, fwd;   // the person's axes seen from the bone's parent
            public Joint(Transform bone, Transform root)
            {
                t = bone; rest = Quaternion.identity; right = Vector3.right; up = Vector3.up; fwd = Vector3.forward;
                if (!bone) return;
                rest = bone.localRotation; var p = bone.parent ? bone.parent : root;
                right = p.InverseTransformDirection(root.right).normalized; up = p.InverseTransformDirection(root.up).normalized; fwd = p.InverseTransformDirection(root.forward).normalized;
            }
            /// <summary>pitch: + swings the lower end backwards; roll: lean sideways; yaw: turn (degrees).</summary>
            public void Set(float pitch, float roll = 0f, float yaw = 0f)
            {
                if (!t) return;
                var q = Quaternion.AngleAxis(pitch, right);
                if (roll != 0f) q = Quaternion.AngleAxis(roll, fwd) * q;
                if (yaw != 0f) q = Quaternion.AngleAxis(yaw, up) * q;
                t.localRotation = q * rest;
            }
        }

        Joint lL, lR, aL, aR, b, kL, kR, eL, eR, h; float phase, idleT; bool ready;

        void Awake()
        {
            var r = transform;
            lL = new Joint(legL, r); lR = new Joint(legR, r); aL = new Joint(armL, r); aR = new Joint(armR, r); b = new Joint(body, r);
            kL = new Joint(kneeL, r); kR = new Joint(kneeR, r); eL = new Joint(elbowL, r); eR = new Joint(elbowR, r); h = new Joint(head, r);
            if (model) bobRest = model.localPosition.y;
            idleT = Random.value * 10f; ready = true;
        }

        /// <summary>Advance the pose for this frame. <paramref name="speed"/> in m/s (0 = standing).</summary>
        public void Tick(float speed, float dt)
        {
            if (!ready) return;
            float walk = Mathf.Clamp01(speed / 1.2f), idle = 1f - walk;
            phase += speed / Mathf.Max(0.3f, strideLength) * Mathf.PI * 2f * dt;
            idleT += dt;
            float sw = Mathf.Sin(phase) * walk, idleArm = Mathf.Sin(idleT * 0.9f) * 2.5f * idle;
            lL.Set(sw * legSwing); lR.Set(-sw * legSwing);
            look = Mathf.MoveTowards(look, lookWant, dt * 2.2f); hail = Mathf.MoveTowards(hail, hailWant, dt * 2.5f);
            float hs = Mathf.SmoothStep(0f, 1f, hail), pat = Mathf.Sin(idleT * 7f);
            aL.Set(-sw * armSwing + idleArm);
            aR.Set(Mathf.Lerp(sw * armSwing - idleArm, hailStyle == 0 ? -82f + pat * 9f : -158f, hs), hailStyle == 0 ? 0f : pat * 7f * hs);
            b.Set(0f, Mathf.Sin(idleT * 0.45f) * 1.5f * idle);                     // weight shift
            // the knee bends while its leg comes forward (cos falling behind the thigh); the elbow stays a little bent
            float c = Mathf.Cos(phase);
            kL.Set(Mathf.Max(0f, -c) * walk * legSwing * 1.3f); kR.Set(Mathf.Max(0f, c) * walk * legSwing * 1.3f);
            eL.Set(-10f * walk - Mathf.Max(0f, sw) * 12f); eR.Set(Mathf.Lerp(-10f * walk - Mathf.Max(0f, -sw) * 12f, hailStyle == 0 ? -8f + pat * 10f : -18f, hs), hailStyle == 0 ? 0f : pat * 24f * hs);
            // the head: glances about, or follows its target as far as a neck turns
            float glance = Mathf.Sin(idleT * 0.23f) * Mathf.Sin(idleT * 0.11f) * 28f * (0.3f + 0.7f * idle), to = 0f;
            if (look > 0f) { var d = transform.InverseTransformPoint(lookPoint); to = Mathf.Clamp(Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, -68f, 68f); }
            float yaw = Mathf.Lerp(glance, to, Mathf.SmoothStep(0f, 1f, look));
            HeadYaw = Mathf.MoveTowardsAngle(HeadYaw, yaw, dt * 140f); h.Set(Mathf.Sin(idleT * 0.31f) * 3f, 0f, HeadYaw);
            if (model) { var lp = model.localPosition; lp.y = bobRest + (Mathf.Abs(c) - 1f) * 0.022f * walk; model.localPosition = lp; }
        }
    }
}
