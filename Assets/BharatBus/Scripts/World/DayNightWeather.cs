using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Time of day + weather for a hill district: Clear, Rain (monsoon) and Mist (valley fog).
    /// Keys: N = jump to day/night, R (via BusInput.OnWeather) = cycle weather.
    /// Works with URP or Built-in. Uses RenderSettings fog and a procedural or 6-sided skybox.
    /// </summary>
    public class DayNightWeather : MonoBehaviour
    {
        public enum Weather { Clear, Rain, Mist }

        [Header("Time")]
        [Range(0, 24)] public float hour = 9f;
        [Tooltip("Real minutes for a full 24 h day. 0 = time does not move.")]
        public float dayLengthMinutes = 0f;
        public Light sun;
        public Gradient sunColor;
        public AnimationCurve sunIntensity = AnimationCurve.EaseInOut(0, 0, 1, 1.2f);
        public float moonIntensity = 0.12f;

        [Header("Sky & fog")]
        public Material daySkybox, nightSkybox;
        public Color dayFog = new Color(0.72f, 0.78f, 0.84f), nightFog = new Color(0.05f, 0.07f, 0.11f);
        public Color rainFog = new Color(0.45f, 0.5f, 0.55f), mistFog = new Color(0.82f, 0.84f, 0.86f);
        public float clearFogDensity = 0.0012f, rainFogDensity = 0.004f, mistFogDensity = 0.012f;

        [Header("Weather")]
        public Weather weather = Weather.Clear;
        public ParticleSystem rainParticles;        // child of the camera
        public AudioSource rainAudio;
        public Material[] wetSurfaces;              // road materials: smoothness goes up when wet
        public string smoothnessProperty = "_Smoothness";
        public float drySmoothness = 0.15f, wetSmoothness = 0.75f;

        [Header("Night lights")]
        public GameObject[] enableAtNight;          // street lamps, lit windows, shop lights
        public BusLights busLights;
        public bool autoHeadlights = true;

        public bool IsNight => hour < 6.2f || hour > 18.6f;
        float wet;

        void Start()
        {
            if (BusInput.I) BusInput.I.OnWeather += CycleWeather;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            Apply(true);
        }

        void OnDestroy() { if (BusInput.I) BusInput.I.OnWeather -= CycleWeather; }

        public void CycleWeather()
        {
            weather = (Weather)(((int)weather + 1) % 3);
            GameManager.I?.Message(weather == Weather.Rain ? "Monsoon rain — roads are slippery" :
                                   weather == Weather.Mist ? "Valley mist — drive slowly" : "Clear skies", MsgKind.Info);
            Apply(true);
        }

        public void ToggleDayNight() { hour = IsNight ? 9f : 20.5f; Apply(true); }
        public void SetHour(float h) { hour = Mathf.Repeat(h, 24f); Apply(true); }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.N)) ToggleDayNight();
            if (dayLengthMinutes > 0)
            {
                hour = Mathf.Repeat(hour + Time.deltaTime * 24f / (dayLengthMinutes * 60f), 24f);
                Apply(false);
            }
            float wantWet = weather == Weather.Rain ? 1f : 0f;
            if (!Mathf.Approximately(wet, wantWet))
            {
                wet = Mathf.MoveTowards(wet, wantWet, Time.deltaTime / (wantWet > wet ? 20f : 90f));
                foreach (var m in wetSurfaces) if (m) m.SetFloat(smoothnessProperty, Mathf.Lerp(drySmoothness, wetSmoothness, wet));
            }
        }

        void Apply(bool full)
        {
            bool night = IsNight;
            float t = hour / 24f;
            if (sun)
            {
                float elev = Mathf.Sin((hour - 6f) / 12f * Mathf.PI); // -1..1, 1 at noon
                sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(-10f, 170f, (hour - 6f) / 12f), 150f, 0f);
                if (night) { sun.transform.rotation = Quaternion.Euler(50f, 210f, 0f); sun.intensity = moonIntensity; sun.color = new Color(0.6f, 0.7f, 1f); }
                else { sun.intensity = sunIntensity.Evaluate(Mathf.Clamp01(elev)); if (sunColor != null) sun.color = sunColor.Evaluate(t); }
                if (weather != Weather.Clear) sun.intensity *= 0.35f;
                sun.shadows = night ? LightShadows.None : LightShadows.Soft;
            }

            Color fog = night ? nightFog : (weather == Weather.Rain ? rainFog : weather == Weather.Mist ? mistFog : dayFog);
            if (night && weather != Weather.Clear) fog = Color.Lerp(nightFog, rainFog, 0.15f);
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = weather == Weather.Mist ? mistFogDensity : weather == Weather.Rain ? rainFogDensity : clearFogDensity;
            RenderSettings.ambientIntensity = night ? 0.25f : 1f;

            if (full)
            {
                if (daySkybox && nightSkybox) RenderSettings.skybox = night ? nightSkybox : daySkybox;
                DynamicGI.UpdateEnvironment();
            }

            if (rainParticles)
            {
                if (weather == Weather.Rain && !rainParticles.isPlaying) rainParticles.Play();
                if (weather != Weather.Rain && rainParticles.isPlaying) rainParticles.Stop();
            }
            if (rainAudio)
            {
                if (weather == Weather.Rain && !rainAudio.isPlaying) rainAudio.Play();
                if (weather != Weather.Rain) rainAudio.Stop();
            }
            foreach (var g in enableAtNight) if (g) g.SetActive(night);
            if (autoHeadlights && busLights && full) busLights.SetHeadlights(night || weather == Weather.Mist);
        }
    }
}
