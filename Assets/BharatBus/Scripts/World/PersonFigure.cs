using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Procedural walk / idle for the low-poly people (P2-03): no Animator, no clips. Legs and arms swing about their own
    /// local X while the figure moves; standing figures shift their weight and sway their arms a little. Allocation-free.
    /// Usage: StandCrowd moves the transform and calls <see cref="Tick"/> with the ground speed.
    /// </summary>
    public class PersonFigure : MonoBehaviour
    {
        public Transform legL, legR, armL, armR, body;
        [Tooltip("Stride swing at walking speed (degrees).")] public float legSwing = 28f, armSwing = 22f;
        [Tooltip("Metres per full stride cycle.")] public float strideLength = 1.3f;
        Quaternion lL0, lR0, aL0, aR0, b0; float phase, idleT; bool ready;

        void Awake()
        {
            if (legL) lL0 = legL.localRotation; if (legR) lR0 = legR.localRotation;
            if (armL) aL0 = armL.localRotation; if (armR) aR0 = armR.localRotation; if (body) b0 = body.localRotation;
            idleT = Random.value * 10f; ready = true;
        }

        /// <summary>Advance the pose for this frame. <paramref name="speed"/> in m/s (0 = standing).</summary>
        public void Tick(float speed, float dt)
        {
            if (!ready) return;
            float walk = Mathf.Clamp01(speed / 1.2f);
            phase += speed / Mathf.Max(0.3f, strideLength) * Mathf.PI * 2f * dt;
            idleT += dt;
            float sw = Mathf.Sin(phase) * walk;
            float idleArm = Mathf.Sin(idleT * 0.9f) * 2.5f * (1f - walk);
            if (legL) legL.localRotation = lL0 * Quaternion.Euler(sw * legSwing, 0f, 0f);
            if (legR) legR.localRotation = lR0 * Quaternion.Euler(-sw * legSwing, 0f, 0f);
            if (armL) armL.localRotation = aL0 * Quaternion.Euler(-sw * armSwing + idleArm, 0f, 0f);
            if (armR) armR.localRotation = aR0 * Quaternion.Euler(sw * armSwing - idleArm, 0f, 0f);
            if (body) body.localRotation = b0 * Quaternion.Euler(0f, 0f, Mathf.Sin(idleT * 0.45f) * 1.5f * (1f - walk));   // weight shift
        }
    }
}
