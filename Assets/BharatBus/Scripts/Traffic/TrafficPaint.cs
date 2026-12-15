using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Picks a paint for a traffic vehicle when it spawns: one of a few shared paint materials (no per-instance materials,
    /// so the SRP batcher still batches). The body renderers' material slot 0 is the paint; slot 1 the shared detail atlas.
    /// Colour weights per vehicle type are set by TrafficPrefabBuilder (APPROXIMATION of Indian road traffic).
    /// </summary>
    public class TrafficPaint : MonoBehaviour
    {
        public Material[] paints;
        public float[] weights;
        public Renderer[] bodies;

        void Awake()
        {
            if (paints == null || paints.Length == 0 || bodies == null) return;
            float sum = 0f; for (int i = 0; i < paints.Length; i++) sum += weights != null && i < weights.Length ? weights[i] : 1f;
            float r = Random.value * sum; int pick = 0;
            for (; pick < paints.Length - 1; pick++) { r -= weights != null && pick < weights.Length ? weights[pick] : 1f; if (r <= 0f) break; }
            foreach (var b in bodies)
            {
                if (!b) continue;
                var mats = b.sharedMaterials; if (mats.Length == 0) continue;
                mats[0] = paints[pick]; b.sharedMaterials = mats;
            }
        }
    }
}
