using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Headlights (real Lights), brake/reverse lamps and indicators (emissive renderers).
    /// Emissive renderers need a material with Emission enabled; we drive _EmissionColor
    /// through a MaterialPropertyBlock, so no material instances are created.
    /// </summary>
    public class BusLights : MonoBehaviour
    {
        public Light[] headlights;
        public Renderer[] headlampGlass;
        public Renderer[] brakeLamps;
        public Renderer[] reverseLamps;
        public Renderer[] leftIndicators, rightIndicators;
        public Color headColor = new Color(1f, 0.95f, 0.85f);
        public Color brakeColor = new Color(1f, 0.05f, 0.03f);
        public Color indicatorColor = new Color(1f, 0.55f, 0f);
        public AudioSource tickSource;   // legacy; BusAudioManager listens to OnBlink instead

        /// <summary>Fires on every indicator/hazard lamp change (true = lamps on). Audio ticks are synced to this.</summary>
        public event System.Action<bool> OnBlink;
        public int Indicator => indicator;
        public bool Hazard { get; private set; }

        public bool HeadlightsOn { get; private set; }
        int indicator; // -1 left, 1 right, 0 off
        BusController bus;
        MaterialPropertyBlock mpb;
        static readonly int Emission = Shader.PropertyToID("_EmissionColor");

        void Start()
        {
            bus = GetComponent<BusController>();
            mpb ??= new MaterialPropertyBlock();
            if (BusInput.I)
            {
                BusInput.I.OnLights += ToggleHeadlights;
                BusInput.I.OnIndicatorLeft += () => indicator = indicator == -1 ? 0 : -1;
                BusInput.I.OnIndicatorRight += () => indicator = indicator == 1 ? 0 : 1;
                BusInput.I.OnHazard += () => Hazard = !Hazard;
            }
            SetHeadlights(HeadlightsOn);   // keep a state set earlier (DayNightWeather may start first and turn them on at night)
        }

        public void ToggleHeadlights() => SetHeadlights(!HeadlightsOn);

        public void SetHeadlights(bool on)
        {
            HeadlightsOn = on;
            foreach (var l in headlights) if (l) l.enabled = on;
            Paint(headlampGlass, on ? headColor * 4f : Color.black);
        }

        float blinkT;
        bool blinkOn;

        void Update()
        {
            bool braking = bus && bus.IsBraking;
            Paint(brakeLamps, braking ? brakeColor * 5f : (HeadlightsOn ? brakeColor * 1.2f : Color.black));
            Paint(reverseLamps, bus && bus.Reverse ? Color.white * 3f : Color.black);

            blinkT += Time.deltaTime;
            if (blinkT > 0.4f)
            {
                blinkT = 0; blinkOn = !blinkOn;
                if (indicator != 0 || Hazard) OnBlink?.Invoke(blinkOn);
            }
            Paint(leftIndicators, (indicator == -1 || Hazard) && blinkOn ? indicatorColor * 4f : Color.black);
            Paint(rightIndicators, (indicator == 1 || Hazard) && blinkOn ? indicatorColor * 4f : Color.black);

            // auto-cancel indicator after the turn
            if (indicator != 0 && bus && bus.SpeedKmh > 15f && BusInput.I && Mathf.Abs(BusInput.I.Steer) < 0.05f)
                cancelT += Time.deltaTime; else cancelT = 0;
            if (cancelT > 3f) { indicator = 0; cancelT = 0; }
        }
        float cancelT;

        void Paint(Renderer[] rs, Color c)
        {
            if (rs == null) return;
            mpb ??= new MaterialPropertyBlock();   // callable before Start (other components' Start may run first)
            foreach (var r in rs)
            {
                if (!r) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(Emission, c);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
