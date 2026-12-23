using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace BharatBus
{
    /// <summary>
    /// Time of day + weather for a hill district: Clear, Rain (monsoon) and Mist (valley fog).
    /// Keys: N = jump to day/night, R (via BusInput.OnWeather) = cycle weather.
    ///
    /// Graphics Milestone 1 (Docs/GRAPHICS_UPGRADE_ROADMAP.md): the look is driven by time-of-day keyframes
    /// ("looks": sun, trilight ambient, fog, sky exposure/tint, reflections, exposure, white balance) interpolated by
    /// hour, with Rain and Mist applied as modifiers. Fog is exponential and is the aerial perspective of the valley.
    /// Everything is parameters on existing systems: no extra render passes. The sky material and the wet road
    /// materials are runtime copies or restored on exit, so play sessions never change project assets.
    /// The weather changes by itself (<see cref="AutoWeather"/>); SetWeather fixes it, DriftTo changes it slowly.
    /// </summary>
    public class DayNightWeather : MonoBehaviour
    {
        public enum Weather { Clear, Rain, Mist }
        public static DayNightWeather I { get; private set; }

        [Range(0, 24)] public float hour = 9f;
        [Tooltip("Real minutes per game day. 0 = time stands still.")]
        public float dayLengthMinutes = 0f;
        public Light sun;
        [Tooltip("Legacy (pre-Milestone-1) inputs, used only when 'looks' is empty.")]
        public Gradient sunColor;
        public AnimationCurve sunIntensity = AnimationCurve.EaseInOut(0, 0, 1, 1.2f);
        public float moonIntensity = 0.12f;

        [Header("Sky")]
        public Material daySkybox, nightSkybox;   // daySkybox: the HDRI (Skybox/Panoramic); nightSkybox optional
        [Header("Fog colours (weather tints)")]
        public Color dayFog = new Color(0.72f, 0.78f, 0.84f), nightFog = new Color(0.05f, 0.07f, 0.11f);
        public Color rainFog = new Color(0.45f, 0.5f, 0.55f), mistFog = new Color(0.82f, 0.84f, 0.86f);
        public float clearFogDensity = 0.0012f, rainFogDensity = 0.004f, mistFogDensity = 0.012f;

        [Header("Weather")]
        public Weather weather = Weather.Clear;
        public ParticleSystem rainParticles;        // child of the camera
        public AudioSource rainAudio;
        public Material[] wetSurfaces;              // road materials: smoothness goes up and albedo darkens when wet
        [Tooltip("Per wet surface (same index): a 'wet' metallic/gloss mask whose alpha holds the water film. URP Lit reads " +
                 "smoothness as _Smoothness x mask alpha, so a dry mask (asphalt alpha ~0.23) caps the gloss; the wet mask is " +
                 "swapped in while the surface is wet (P1-05). Empty = smoothness only.")]
        public Texture2D[] wetGlossMaps;
        public string smoothnessProperty = "_Smoothness";
        public float drySmoothness = 0.15f, wetSmoothness = 0.75f;
        [Range(0, 1)] public float wetDarkening = 0.35f;
        [Tooltip("Baked reflection probes (stations, route zones). Baked by day, so their intensity follows the look's " +
                 "reflection value (RenderSettings.reflectionIntensity only scales the sky). P1-09.")]
        public ReflectionProbe[] reflectionProbes;
        [Tooltip("The look's reflection value at which the probes show their baked brightness (the daytime looks).")]
        public float probeReferenceReflection = 1f;
        [Header("Night lights")]
        public GameObject[] enableAtNight;          // street lamps, lit windows, shop lights
        public BusLights busLights;
        public bool autoHeadlights = true;

        [Serializable]
        public struct Look
        {
            public string name; public float hour;
            public Color sun; public float sunIntensity;
            public Color ambientSky, ambientEquator, ambientGround;
            public Color fog; public float fogDensity;
            public float skyExposure; public Color skyTint;
            public float reflection, postExposure, temperature;
        }
        [Header("Time-of-day looks (Milestone 1)")]
        public Look[] looks = DefaultLooks();
        [Tooltip("Solar noon elevation in degrees (Kangra ~32° N: ~35° in December, ~81° in June).")]
        public float noonElevation = 58f;
        public float sunrise = 6.0f, sunset = 18.6f;

        public bool IsNight => hour < sunrise + 0.2f || hour > sunset;
        public float Wetness => wet;
        float wet = 0f, lastFullHour = -99f;
        Material skyInstance; Volume volume; ColorAdjustments colorAdj; WhiteBalance whiteBal;
        float[] origSmooth; Color[] origBase; Texture[] origGloss; float[] dryGlossMean, wetGlossMean; int baseColorId, glossMapId;

        void Awake() { I = this; }
        void OnEnable() { MobileQuality.OnProfileChanged += ScaleRain; }
        void OnDisable() { MobileQuality.OnProfileChanged -= ScaleRain; }

        float rainRate = -1f; int rainMax;
        /// <summary>Rain density follows the graphics profile (Low 35 %, Medium 70 %, High/Ultra 100 %): no spike on weak phones.</summary>
        void ScaleRain(MobileQuality.Profile p)
        {
            if (!rainParticles) return;
            var em = rainParticles.emission; var main = rainParticles.main;
            if (rainRate < 0f) { rainRate = em.rateOverTime.constant; rainMax = main.maxParticles; }
            float k = p == MobileQuality.Profile.Low ? 0.35f : p == MobileQuality.Profile.Medium ? 0.7f : 1f;
            em.rateOverTime = rainRate * k * Mathf.Max(0.12f, RainIntensity); main.maxParticles = Mathf.Max(50, (int)(rainMax * k));
        }

        void Start()
        {
            if (BusInput.I) BusInput.I.OnWeather += CycleWeather;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            if (!daySkybox) daySkybox = RenderSettings.skybox;
            if (daySkybox) 
            {
                skyInstance = new Material(daySkybox) { name = daySkybox.name + " (runtime)" };
                var cloudy = Resources.Load<Shader>("Weather/WeatherSky");   // same sky, plus a cloud cover for rain and mist
                if (cloudy && cloudy.isSupported && daySkybox.shader.name == "Skybox/Panoramic") skyInstance.shader = cloudy;
            }
            if (sun) sunShadow = sun.shadowStrength;
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                if (v.isGlobal && v.sharedProfile) { volume = v; v.profile.TryGet(out colorAdj); v.profile.TryGet(out whiteBal); break; }   // v.profile = runtime copy
            baseColorId = Shader.PropertyToID("_BaseColor");
            glossMapId = Shader.PropertyToID("_MetallicGlossMap");
            if (wetSurfaces != null)
            {
                int n = wetSurfaces.Length;
                origSmooth = new float[n]; origBase = new Color[n]; origGloss = new Texture[n]; dryGlossMean = new float[n]; wetGlossMean = new float[n];
                for (int i = 0; i < n; i++)
                {
                    var m = wetSurfaces[i]; if (!m) continue;
                    origSmooth[i] = m.GetFloat(smoothnessProperty); origBase[i] = m.GetColor(baseColorId);
                    origGloss[i] = m.HasProperty(glossMapId) ? m.GetTexture(glossMapId) : null;
                    var w = WetGloss(i);
                    // average alpha of each mask: keeps the dry look identical when the wet mask is swapped in at wet ~ 0
                    dryGlossMean[i] = w ? MeanAlpha(origGloss[i] as Texture2D, 0.23f) : 1f;
                    wetGlossMean[i] = w ? MeanAlpha(w, 0.75f) : 1f;
                }
            }
            Snap(weather, true);
            if (!GetComponent<AutoWeather>()) gameObject.AddComponent<AutoWeather>();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
            if (BusInput.I) BusInput.I.OnWeather -= CycleWeather;
            // shared road materials are project assets in the Editor: put them back exactly
            RestoreWetSurfaces();
            if (skyInstance) Destroy(skyInstance);
        }

        /// <summary>True while the weather is fixed (a rain or mist duty, or a test): <see cref="AutoWeather"/> leaves it alone.</summary>
        public bool Held { get; private set; }
        /// <summary>The weather being drifted to; equals <see cref="weather"/> once the change has passed its middle.</summary>
        public Weather Target { get; private set; }
        /// <summary>How much of the rain and mist look is in (0..1).</summary>
        public float RainShare => rainShare;
        public float MistShare => mistShare;
        /// <summary>How hard it rains now (0..1): starts light, builds up, thins out before it stops.</summary>
        public float RainIntensity => weather == Weather.Rain ? Mathf.Lerp(0.12f, 1f, Mathf.InverseLerp(0.5f, 1f, rainShare)) : 0f;
        static readonly int OvercastId = Shader.PropertyToID("_Overcast");
        float sunShadow = 1f, rainShare, mistShare, driftTime = 75f, envShare;

        /// <summary>Key R on a keyboard: brings the next weather in within 15 s. The automatic weather carries on afterwards.</summary>
        public void CycleWeather() => DriftTo((Weather)(((int)Target + 1) % 3), 15f);

        /// <summary>Fixes the weather at once and holds it (rain and mist duties, tests).</summary>
        public void SetWeather(Weather w, bool instantWetness = false) { Held = true; Snap(w, instantWetness); }

        /// <summary>Hands the weather back to <see cref="AutoWeather"/>.</summary>
        public void ReleaseWeather() => Held = false;

        /// <summary>The weather a drive begins with: at once, without holding it.</summary>
        public void StartWith(Weather w) => Snap(w, true);

        /// <summary>Slow change: the sky and the air change first, the rain starts or ends in the middle.</summary>
        public void DriftTo(Weather w, float seconds) { Target = w; driftTime = Mathf.Max(0.1f, seconds); }

        void Snap(Weather w, bool instantWetness)
        {
            weather = Target = w; rainShare = w == Weather.Rain ? 1f : 0f; mistShare = w == Weather.Mist ? 1f : 0f;
            if (instantWetness) { wet = w == Weather.Rain ? 1f : 0f; ApplyWet(); }
            envShare = rainShare + mistShare;
            ScaleRain(MobileQuality.Current);
            Apply(true);
        }

        /// <summary>One step of a slow change; nothing to do (and no cost) when the target weather is fully in.</summary>
        void Drift()
        {
            float wantRain = Target == Weather.Rain ? 1f : 0f, wantMist = Target == Weather.Mist ? 1f : 0f;
            if (rainShare == wantRain && mistShare == wantMist) return;
            float step = Time.deltaTime / driftTime; if (step <= 0f) return;
            rainShare = Mathf.MoveTowards(rainShare, wantRain, step); mistShare = Mathf.MoveTowards(mistShare, wantMist, step);
            var now = rainShare >= 0.5f ? Weather.Rain : mistShare >= 0.5f ? Weather.Mist : Weather.Clear;
            bool changed = now != weather;
            if (changed)
            {
                var was = weather; weather = now;
                GameManager.I?.Message(now == Weather.Rain ? "It has started to rain" : now == Weather.Mist ? "Mist is settling in the valley" :
                                       was == Weather.Rain ? "The rain has stopped" : "The mist is lifting", MsgKind.Info);
            }
            ScaleRain(MobileQuality.Current);
            bool env = Mathf.Abs(rainShare + mistShare - envShare) >= 0.1f || (rainShare == wantRain && mistShare == wantMist);   // sky lighting in ten small steps
            if (env) envShare = rainShare + mistShare;
            Apply(env || changed, changed);
        }

        public void ToggleDayNight() { hour = IsNight ? 9f : 20.5f; Apply(true); }
        public void SetHour(float h) { hour = Mathf.Repeat(h, 24f); Apply(true); }

        void Update()
        {
            if ((!KeyBindingsPanel.I || !KeyBindingsPanel.I.IsOpen) && KeyBindings.Down(GameKey.TimeOfDay)) ToggleDayNight();
            if (dayLengthMinutes > 0)
            {
                hour = Mathf.Repeat(hour + Time.deltaTime * 24f / (dayLengthMinutes * 60f), 24f);
                bool env = Mathf.Abs(Mathf.DeltaAngle(hour * 15f, lastFullHour * 15f)) > 7.5f;   // refresh sky lighting every ~30 game minutes
                Apply(env);
            }
            Drift();
            float wantWet = weather == Weather.Rain ? 1f : 0f;
            if (!Mathf.Approximately(wet, wantWet))
            {
                wet = Mathf.MoveTowards(wet, wantWet, Time.deltaTime / (wantWet > wet ? 20f : 90f));
                ApplyWet();
            }
        }

        float[] probeBase;
        /// <summary>Probe intensity = baked intensity x (look reflection / reference), so night reflections are not daylight.</summary>
        void ScaleProbes(float reflection)
        {
            if (reflectionProbes == null) return;
            if (probeBase == null || probeBase.Length != reflectionProbes.Length)
            {
                probeBase = new float[reflectionProbes.Length];
                for (int i = 0; i < reflectionProbes.Length; i++) probeBase[i] = reflectionProbes[i] ? reflectionProbes[i].intensity : 1f;
            }
            float k = Mathf.Clamp(reflection / Mathf.Max(0.01f, probeReferenceReflection), 0f, 1.5f);
            for (int i = 0; i < reflectionProbes.Length; i++) if (reflectionProbes[i]) reflectionProbes[i].intensity = probeBase[i] * k;
        }

        Texture2D WetGloss(int i) => wetGlossMaps != null && i < wetGlossMaps.Length ? wetGlossMaps[i] : null;

        /// <summary>Mean alpha of a readable texture, else the given fallback (mask textures are not CPU-readable in a player;
        /// the fallbacks are the measured means of the shipped masks, see Tools/Art/make_wet_masks.py).</summary>
        static float MeanAlpha(Texture2D t, float fallback)
        {
            if (!t || !t.isReadable) return fallback;
            var px = t.GetPixels32(Mathf.Min(t.mipmapCount - 1, 4)); double s = 0;
            foreach (var p in px) s += p.a; return Mathf.Max(0.01f, (float)(s / (px.Length * 255.0)));
        }

        /// <summary>Effective smoothness this frame: what URP Lit actually shades (multiplier x mean mask alpha).</summary>
        public float EffectiveSmoothness(int i)
        {
            if (wetSurfaces == null || i >= wetSurfaces.Length || !wetSurfaces[i]) return 0f;
            var m = wetSurfaces[i]; var g = m.HasProperty(glossMapId) ? m.GetTexture(glossMapId) : null;
            float mean = !g ? 1f : g == WetGloss(i) ? wetGlossMean[i] : dryGlossMean != null && i < dryGlossMean.Length ? dryGlossMean[i] : 1f;
            return m.GetFloat(smoothnessProperty) * mean;
        }

        void ApplyWet()
        {
            for (int i = 0; wetSurfaces != null && origSmooth != null && i < wetSurfaces.Length; i++)
            {
                var m = wetSurfaces[i]; if (!m) continue;
                var w = WetGloss(i);
                if (w && origGloss[i])
                {
                    // dry: original mask. Wet: water-film mask, multiplier blended from "same look as dry" up to 1.
                    bool useWet = wet > 0.001f;
                    m.SetTexture(glossMapId, useWet ? w : origGloss[i]);
                    float dryEquivalent = origSmooth[i] * dryGlossMean[i] / wetGlossMean[i];
                    m.SetFloat(smoothnessProperty, useWet ? Mathf.Lerp(dryEquivalent, 1f, wet) : origSmooth[i]);
                }
                else
                    m.SetFloat(smoothnessProperty, Mathf.Lerp(Mathf.Max(origSmooth[i], drySmoothness), Mathf.Max(origSmooth[i], wetSmoothness), wet));
                m.SetColor(baseColorId, Color.Lerp(origBase[i], origBase[i] * (1f - wetDarkening), wet));
            }
        }

        void RestoreWetSurfaces()
        {
            // shared road materials are project assets in the Editor: put them back exactly
            for (int i = 0; wetSurfaces != null && origSmooth != null && i < wetSurfaces.Length; i++)
            {
                var m = wetSurfaces[i]; if (!m) continue;
                m.SetFloat(smoothnessProperty, origSmooth[i]); m.SetColor(baseColorId, origBase[i]);
                if (origGloss[i]) m.SetTexture(glossMapId, origGloss[i]);
            }
        }

        /// <summary>The interpolated look for an hour (wraps around midnight).</summary>
        public Look Evaluate(float h)
        {
            int n = looks.Length;
            int i1 = 0; while (i1 < n && looks[i1].hour <= h) i1++;
            var a = looks[(i1 - 1 + n) % n]; var b = looks[i1 % n];
            float span = Mathf.Repeat(b.hour - a.hour, 24f); if (span <= 0f) span = 24f;
            float t = Mathf.Clamp01(Mathf.Repeat(h - a.hour, 24f) / span);
            t = t * t * (3f - 2f * t);
            return new Look
            {
                name = t < 0.5f ? a.name : b.name, hour = h,
                sun = Color.Lerp(a.sun, b.sun, t), sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
                ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t), ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t), ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t),
                fog = Color.Lerp(a.fog, b.fog, t), fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),
                skyExposure = Mathf.Lerp(a.skyExposure, b.skyExposure, t), skyTint = Color.Lerp(a.skyTint, b.skyTint, t),
                reflection = Mathf.Lerp(a.reflection, b.reflection, t), postExposure = Mathf.Lerp(a.postExposure, b.postExposure, t),
                temperature = Mathf.Lerp(a.temperature, b.temperature, t),
            };
        }

        /// <param name="full">also refresh the sky lighting, rain and night lights</param>
        /// <param name="lamps">also set the automatic headlamps (not on every step of a slow change: the player may have changed them)</param>
        void Apply(bool full, bool lamps = true)
        {
            bool night = IsNight;
            if (looks == null || looks.Length < 2) { ApplyLegacy(full); return; }
            var L = Evaluate(hour);

            // ---- weather modifiers, blended by how far each weather has come in (rain: grey, dim, dense; mist: bright, very dense, soft sun)
            if (rainShare > 0f) L = Blend(L, Rainy(L), rainShare);
            if (mistShare > 0f) L = Blend(L, Misty(L), mistShare);

            // ---- sun (east -> south -> west) or moon
            if (sun)
            {
                if (night)
                {
                    sun.transform.rotation = Quaternion.Euler(48f, 210f, 0f);
                    sun.shadows = LightShadows.None;
                }
                else
                {
                    float day = Mathf.Clamp01((hour - sunrise) / (sunset - sunrise));
                    float elev = Mathf.Max(2f, noonElevation * Mathf.Sin(day * Mathf.PI));
                    float sunAzimuth = Mathf.Lerp(95f, 265f, day);              // degrees clockwise from +Z (north)
                    sun.transform.rotation = Quaternion.Euler(elev, sunAzimuth + 180f, 0f);
                    sun.shadows = LightShadows.Soft;
                }
                sun.color = L.sun; sun.intensity = L.sunIntensity;
                sun.shadowStrength = sunShadow * (1f - 0.85f * rainShare) * (1f - 0.6f * mistShare);   // no hard shadows under cloud
            }

            // ---- ambient, reflections, fog
            // Daylight: ambient from the (exposed, tinted) HDRI sky, as the scene was lit before Milestone 1, so dawn, golden
            // hour and sunset tint it naturally. Night (sky exposure < 0.3): the flat moonlit trilight from the look.
            if (L.skyExposure >= 0.3f && skyInstance) { RenderSettings.ambientMode = AmbientMode.Skybox; }
            else
            {
                RenderSettings.ambientMode = AmbientMode.Trilight;
                RenderSettings.ambientSkyColor = L.ambientSky; RenderSettings.ambientEquatorColor = L.ambientEquator; RenderSettings.ambientGroundColor = L.ambientGround;
            }
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = L.reflection;
            ScaleProbes(L.reflection);
            RenderSettings.fogColor = L.fog; RenderSettings.fogDensity = L.fogDensity;

            // ---- sky (runtime copy of the HDRI material)
            if (skyInstance)
            {
                skyInstance.SetFloat("_Exposure", L.skyExposure);
                skyInstance.SetColor("_Tint", L.skyTint);
                if (skyInstance.HasProperty(OvercastId)) skyInstance.SetFloat(OvercastId, Mathf.Clamp01(rainShare * 1.6f + mistShare * 0.85f));   // the clouds close before the rain starts
                RenderSettings.skybox = night && nightSkybox ? nightSkybox : skyInstance;
            }

            // ---- grade
            if (colorAdj) { colorAdj.postExposure.overrideState = true; colorAdj.postExposure.value = L.postExposure; }
            if (whiteBal) { whiteBal.temperature.overrideState = true; whiteBal.temperature.value = L.temperature; }

            if (full)
            {
                DynamicGI.UpdateEnvironment();   // sky reflection cubemap; only on discrete changes, never per frame
                lastFullHour = hour;
                if (rainParticles)
                {
                    if (weather == Weather.Rain && !rainParticles.isPlaying) rainParticles.Play();
                    if (weather != Weather.Rain && rainParticles.isPlaying) rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                }
                if (rainAudio)
                {
                    if (weather == Weather.Rain && !rainAudio.isPlaying) rainAudio.Play();
                    if (weather != Weather.Rain) rainAudio.Stop();
                }
                foreach (var g in enableAtNight) if (g) g.SetActive(night);
                if (lamps && autoHeadlights && busLights) busLights.SetHeadlights(night || weather != Weather.Clear || hour > sunset - 0.4f);
            }
        }

        Look Rainy(Look L)
        {
            float lum = L.fog.grayscale;
            L.fog = Color.Lerp(L.fog, rainFog * Mathf.Max(0.15f, lum / Mathf.Max(0.01f, rainFog.grayscale)), 0.7f);
            L.fogDensity = Mathf.Max(L.fogDensity * 5f, rainFogDensity * 0.25f);
            L.sunIntensity *= 0.3f; L.skyExposure *= 0.7f; L.skyTint = Color.Lerp(L.skyTint, new Color(0.42f, 0.44f, 0.47f), 0.6f);
            L.ambientSky = Desat(L.ambientSky, 0.6f) * 0.8f; L.ambientEquator = Desat(L.ambientEquator, 0.6f) * 0.8f;
            L.reflection *= 0.8f; L.postExposure -= 0.15f;
            return L;
        }

        Look Misty(Look L)
        {
            float lum = L.fog.grayscale;
            L.fog = Color.Lerp(L.fog, mistFog * Mathf.Max(0.12f, lum / Mathf.Max(0.01f, mistFog.grayscale)), 0.75f);
            L.fogDensity = Mathf.Max(L.fogDensity * 12f, mistFogDensity * 0.2f);
            L.sunIntensity *= 0.5f; L.skyExposure *= 0.75f; L.skyTint = Color.Lerp(L.skyTint, new Color(0.5f, 0.5f, 0.5f), 0.5f);
            L.ambientSky = Desat(L.ambientSky, 0.5f); L.ambientEquator = Desat(L.ambientEquator, 0.5f);
            return L;
        }

        static Look Blend(Look a, Look b, float t) => t >= 1f ? b : new Look
        {
            name = a.name, hour = a.hour,
            sun = Color.Lerp(a.sun, b.sun, t), sunIntensity = Mathf.Lerp(a.sunIntensity, b.sunIntensity, t),
            ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t), ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t), ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t),
            fog = Color.Lerp(a.fog, b.fog, t), fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),
            skyExposure = Mathf.Lerp(a.skyExposure, b.skyExposure, t), skyTint = Color.Lerp(a.skyTint, b.skyTint, t),
            reflection = Mathf.Lerp(a.reflection, b.reflection, t), postExposure = Mathf.Lerp(a.postExposure, b.postExposure, t),
            temperature = Mathf.Lerp(a.temperature, b.temperature, t),
        };

        static Color Desat(Color c, float k) { float g = c.grayscale; return Color.Lerp(c, new Color(g, g, g, c.a), k); }

        /// <summary>The original (pre-Milestone-1) behaviour, used if no looks are configured.</summary>
        void ApplyLegacy(bool full)
        {
            bool night = IsNight; float t = hour / 24f;
            if (sun)
            {
                float elev = Mathf.Sin((hour - 6f) / 12f * Mathf.PI);
                sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(-10f, 170f, (hour - 6f) / 12f), 150f, 0f);
                if (night) { sun.transform.rotation = Quaternion.Euler(50f, 210f, 0f); sun.intensity = moonIntensity; sun.color = new Color(0.6f, 0.7f, 1f); }
                else { sun.intensity = sunIntensity.Evaluate(Mathf.Clamp01(elev)); if (sunColor != null) sun.color = sunColor.Evaluate(t); }
                if (weather != Weather.Clear) sun.intensity *= 0.35f;
                sun.shadows = night ? LightShadows.None : LightShadows.Soft;
            }
            Color fog = night ? nightFog : (weather == Weather.Rain ? rainFog : weather == Weather.Mist ? mistFog : dayFog);
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = weather == Weather.Mist ? mistFogDensity : weather == Weather.Rain ? rainFogDensity : clearFogDensity;
            RenderSettings.ambientIntensity = night ? 0.25f : 1f;
            if (full && daySkybox && nightSkybox) { RenderSettings.skybox = night ? nightSkybox : daySkybox; DynamicGI.UpdateEnvironment(); }
        }

        /// <summary>Art-directed keyframes (Docs/GRAPHICS_ART_BIBLE.md §2). Sun intensities calibrated to the scene's pre-M1 sun (2.2 at midday);
        /// values are art, not measurements.</summary>
        public static Look[] DefaultLooks() => new[]
        {
            K("Night",        0.0f, C(0.55f,0.65f,0.95f), 0.30f, C(0.13f,0.17f,0.28f), C(0.10f,0.12f,0.19f), C(0.04f,0.04f,0.06f), C(0.06f,0.075f,0.11f), 0.00050f, 0.08f, C(0.30f,0.36f,0.55f), 0.18f, 0.45f, -8f),
            K("Pre-dawn",     5.3f, C(0.60f,0.62f,0.85f), 0.30f, C(0.16f,0.19f,0.29f), C(0.13f,0.13f,0.18f), C(0.05f,0.05f,0.06f), C(0.13f,0.14f,0.20f), 0.00050f, 0.12f, C(0.38f,0.40f,0.55f), 0.22f, 0.3f,  -5f),
            K("Dawn",         6.3f, C(1.00f,0.62f,0.40f), 0.85f, C(0.40f,0.40f,0.50f), C(0.42f,0.33f,0.30f), C(0.12f,0.10f,0.09f), C(0.62f,0.56f,0.58f), 0.00042f, 0.45f, C(0.58f,0.48f,0.45f), 0.55f, 0.0f,   8f),
            K("Morning",      8.0f, C(1.00f,0.90f,0.78f), 1.80f, C(0.55f,0.64f,0.80f), C(0.50f,0.50f,0.48f), C(0.20f,0.18f,0.15f), C(0.70f,0.76f,0.84f), 0.00030f, 0.95f, C(0.50f,0.50f,0.50f), 0.90f, 0.0f,   2f),
            K("Midday",      12.5f, C(1.00f,0.97f,0.92f), 2.20f, C(0.58f,0.68f,0.84f), C(0.52f,0.54f,0.54f), C(0.22f,0.20f,0.17f), C(0.72f,0.79f,0.88f), 0.00024f, 1.05f, C(0.50f,0.50f,0.50f), 1.00f, 0.0f,   0f),
            K("Afternoon",   15.5f, C(1.00f,0.93f,0.84f), 2.05f, C(0.57f,0.65f,0.80f), C(0.53f,0.52f,0.50f), C(0.22f,0.19f,0.15f), C(0.72f,0.77f,0.84f), 0.00027f, 1.00f, C(0.51f,0.50f,0.49f), 0.95f, 0.0f,   3f),
            K("Golden hour", 17.4f, C(1.00f,0.74f,0.46f), 1.65f, C(0.50f,0.52f,0.62f), C(0.58f,0.46f,0.36f), C(0.20f,0.15f,0.11f), C(0.78f,0.68f,0.58f), 0.00034f, 0.80f, C(0.58f,0.50f,0.42f), 0.80f, 0.05f, 14f),
            K("Sunset",      18.3f, C(1.00f,0.50f,0.28f), 0.85f, C(0.38f,0.36f,0.48f), C(0.52f,0.34f,0.27f), C(0.14f,0.10f,0.08f), C(0.66f,0.48f,0.42f), 0.00040f, 0.50f, C(0.62f,0.44f,0.38f), 0.55f, 0.0f,  18f),
            K("Dusk",        19.1f, C(0.60f,0.55f,0.80f), 0.35f, C(0.20f,0.21f,0.32f), C(0.20f,0.16f,0.18f), C(0.06f,0.05f,0.06f), C(0.20f,0.19f,0.27f), 0.00048f, 0.16f, C(0.40f,0.38f,0.52f), 0.25f, 0.2f,   0f),
            K("Night",       21.0f, C(0.55f,0.65f,0.95f), 0.30f, C(0.13f,0.17f,0.28f), C(0.10f,0.12f,0.19f), C(0.04f,0.04f,0.06f), C(0.06f,0.075f,0.11f), 0.00050f, 0.08f, C(0.30f,0.36f,0.55f), 0.18f, 0.45f, -8f),
        };

        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);
        static Look K(string n, float h, Color sun, float si, Color sky, Color eq, Color gr, Color fog, float fd, float exp, Color tint, float refl, float post, float temp)
            => new Look { name = n, hour = h, sun = sun, sunIntensity = si, ambientSky = sky, ambientEquator = eq, ambientGround = gr, fog = fog, fogDensity = fd, skyExposure = exp, skyTint = tint, reflection = refl, postExposure = post, temperature = temp };
    }
}
