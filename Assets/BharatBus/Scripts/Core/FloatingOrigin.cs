using UnityEngine;
using UnityEngine.SceneManagement;

namespace BharatBus
{
    /// <summary>
    /// Real Kangra roads span tens of kilometres. Unity's float precision gets shaky beyond ~5 km
    /// from the origin (jittering wheels, shaking camera). This shifts the whole world back to
    /// (0,0,0) whenever the bus drives too far. Put it on the bus root.
    /// </summary>
    public class FloatingOrigin : MonoBehaviour
    {
        public float threshold = 2000f;
        public static Vector3 TotalOffset { get; private set; }
        public static event System.Action<Vector3> OnShift;

        void LateUpdate()
        {
            Vector3 p = transform.position;
            p.y = 0f;
            if (p.magnitude < threshold) return;

            foreach (var root in SceneManager.GetActiveScene().GetRootGameObjects())
                root.transform.position -= p;

            // particle systems in world space need their particles moved too
            foreach (var ps in FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None))
            {
                if (ps.main.simulationSpace != ParticleSystemSimulationSpace.World) continue;
                var parts = new ParticleSystem.Particle[ps.main.maxParticles];
                int n = ps.GetParticles(parts);
                for (int i = 0; i < n; i++) parts[i].position -= p;
                ps.SetParticles(parts, n);
            }

            TotalOffset += p;
            Physics.SyncTransforms();
            OnShift?.Invoke(p);
        }
    }
}
