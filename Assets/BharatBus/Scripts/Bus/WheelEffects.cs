using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Dust from the rear wheels on gravel and earth, water spray on a wet road, and a faint puff of diesel smoke when the engine pulls hard.
    /// Looks only. What lies under each rear wheel is read a few times a second from the road mesh itself (asphalt or shoulder), so there is no
    /// dust on asphalt. Particles are pooled by Unity, the count is capped, and the Low profile shows fewer. The exhaust's place is an APPROXIMATION.
    /// </summary>
    [RequireComponent(typeof(BusController))]
    public class WheelEffects : MonoBehaviour
    {
        public enum Ground { None, Asphalt, Loose }

        [Tooltip("Speed at which dust and spray begin, and where they are strongest (km/h).")] public float fromKmh = 8f, fullKmh = 50f;
        [Tooltip("Particles per second and wheel at full strength.")] public float dustRate = 26f, sprayRate = 34f, smokeRate = 16f;
        [Tooltip("Smoke of the built-in Volvo compared with the older buses (it has a particulate filter).")] public float cleanEngine = 0.2f;

        BusController bus; DayNightWeather weather; ParticleSystem[] wheel = new ParticleSystem[2]; ParticleSystem smoke; WheelCollider[] rear = new WheelCollider[2];
        readonly Ground[] under = new Ground[2]; float checkT; static Material mat; float loadBefore, burst;

        /// <summary>What lies under the left (0) or right (1) rear wheel.</summary>
        public Ground Under(int side) => under[side];
        /// <summary>For tests: particles alive at the wheels, and from the exhaust.</summary>
        public int WheelParticles => (wheel[0] ? wheel[0].particleCount : 0) + (wheel[1] ? wheel[1].particleCount : 0);
        /// <summary>For tests: exhaust particles alive.</summary>
        public int SmokeParticles => smoke ? smoke.particleCount : 0;
        /// <summary>For tests: particles per second now, both wheels.</summary>
        public float WheelRate { get; private set; }

        void Start()
        {
            bus = GetComponent<BusController>(); weather = FindFirstObjectByType<DayNightWeather>(); if (!mat) mat = Resources.Load<Material>("Effects/M_SmokePuffs");
            if (!mat) { enabled = false; return; }
            for (int i = 0; i < 2; i++) wheel[i] = Make(i == 0 ? "WheelDust_L" : "WheelDust_R", 90, 0.9f, 0.7f, 2.6f);
            smoke = Make("ExhaustSmoke", 40, 1.3f, 0.35f, 1.7f);
        }

        ParticleSystem Make(string n, int max, float life, float from, float to)
        {
            var g = new GameObject(n); g.transform.SetParent(transform, false); var p = g.AddComponent<ParticleSystem>(); p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = p.main; m.simulationSpace = ParticleSystemSimulationSpace.World; m.maxParticles = max; m.startLifetime = new ParticleSystem.MinMaxCurve(life * .7f, life * 1.4f); m.startSpeed = new ParticleSystem.MinMaxCurve(.4f, 1.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(from * .7f, from * 1.2f); m.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f); m.gravityModifier = 0f; m.playOnAwake = true; m.loop = true;
            var e = p.emission; e.rateOverTime = 0f; var sh = p.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(.5f, .1f, .6f); sh.rotation = new Vector3(-60f, 180f, 0f);
            var s = p.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(to / from, new AnimationCurve(new Keyframe(0, from / to), new Keyframe(1, 1)));
            var c = p.colorOverLifetime; c.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, .12f), new GradientAlphaKey(.55f, .5f), new GradientAlphaKey(0, 1) }); c.color = gr;
            var r = p.rotationOverLifetime; r.enabled = true; r.z = new ParticleSystem.MinMaxCurve(-.5f, .5f); var t = p.textureSheetAnimation; t.enabled = true; t.numTilesX = t.numTilesY = 2; t.animation = ParticleSystemAnimationType.WholeSheet; t.frameOverTime = 0f; t.startFrame = new ParticleSystem.MinMaxCurve(0f, .999f);
            var v = p.inheritVelocity; v.enabled = true; v.mode = ParticleSystemInheritVelocityMode.Initial; v.curve = .12f;
            var rn = g.GetComponent<ParticleSystemRenderer>(); rn.sharedMaterial = mat; rn.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rn.receiveShadows = false; rn.maxParticleSize = .6f; p.Play(); return p;
        }

        /// <summary>Asphalt or loose ground at a contact point; road meshes keep asphalt in their first part and gravel in the second.</summary>
        public static Ground Read(Vector3 p)
        {
            if (!Physics.Raycast(p + Vector3.up * .3f, Vector3.down, out var h, 1f, ~0, QueryTriggerInteraction.Ignore)) return Ground.None;
            if (h.collider is TerrainCollider) return Ground.Loose;
            if (h.collider is MeshCollider mc && mc.sharedMesh && mc.name.StartsWith("Road_")) return mc.name.EndsWith("_unpaved") || (mc.sharedMesh.subMeshCount > 1 && h.triangleIndex >= mc.sharedMesh.GetIndexCount(0) / 3) ? Ground.Loose : Ground.Asphalt;
            return Ground.Asphalt;
        }

        void Update()
        {
            float dt = Time.deltaTime; if (dt <= 0f || bus.axles == null || bus.axles.Length == 0) return;
            var back = bus.axles[bus.axles.Length - 1]; rear[0] = back.left; rear[1] = back.right; checkT -= dt; bool look = checkT <= 0f; if (look) checkT = .15f;
            float k = Mathf.InverseLerp(fromKmh, fullKmh, bus.SpeedKmh), wet = weather ? weather.Wetness : 0f, less = MobileQuality.Current == MobileQuality.Profile.Low ? .4f : 1f; WheelRate = 0f;
            // the puffs are lit by the time of day, so dust does not glow at night
            var amb = RenderSettings.ambientSkyColor; var sun = RenderSettings.sun; float lit = Mathf.Clamp(amb.grayscale * RenderSettings.ambientIntensity * .8f + (sun && sun.isActiveAndEnabled ? sun.intensity * .55f : 0f), .05f, 1f);
            for (int i = 0; i < 2; i++)
            {
                var w = rear[i]; if (!w || !wheel[i]) continue; bool down = w.GetGroundHit(out var hit); if (look) under[i] = down ? Read(hit.point) : Ground.None; if (down) wheel[i].transform.position = hit.point + Vector3.up * .08f;
                bool loose = under[i] == Ground.Loose; float strength = !down || under[i] == Ground.None ? 0f : loose ? Mathf.Lerp(1f, .0f, wet * 1.6f) * dustRate : wet * sprayRate; float rate = strength * k * less; WheelRate += rate;
                var e = wheel[i].emission; e.rateOverTime = rate; var m = wheel[i].main; bool dust = loose && wet < .5f; var c = dust ? new Color(.74f, .64f, .51f) : new Color(.82f, .86f, .90f); c *= lit; c.a = dust ? Mathf.Lerp(.16f, .42f, k) : Mathf.Lerp(.08f, .22f, k); m.startColor = c;
            }
            // smoke: a puff as the load comes on, a little while pulling hard
            float load = bus.Engine == BusController.EngineState.Running ? bus.EngineLoad : 0f; burst = Mathf.Max(burst - dt * .8f, Mathf.Clamp01((load - loadBefore) * 6f)); loadBefore = Mathf.MoveTowards(loadBefore, load, dt * 1.5f);
            float engine = Mods.VehicleHost.I && !Mods.VehicleHost.I.IsBuiltIn ? 1f : cleanEngine, on = bus.Engine == BusController.EngineState.Starting ? .5f : burst * .8f + Mathf.InverseLerp(.65f, 1f, load) * .35f;
            var se = smoke.emission; se.rateOverTime = smokeRate * on * less; var sm = smoke.main; var g = new Color(.23f, .23f, .24f) * lit; g.a = .32f * engine; sm.startColor = g;
            if (rear[0]) { var p = transform.InverseTransformPoint(rear[0].transform.position); smoke.transform.localPosition = new Vector3(p.x * .75f, .45f, p.z - 1.6f); }
        }
    }
}
