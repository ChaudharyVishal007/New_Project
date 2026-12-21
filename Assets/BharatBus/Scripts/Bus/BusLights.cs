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

        /// <summary>Brief 4: the light switch. Off; Parking (side and tail lamps, no beams); Low (dipped beams). High beam and
        /// fog lamps are separate switches that work with the beams on. L cycles Off → Parking → Low.</summary>
        public enum LightMode { Off, Parking, Low }
        public LightMode Mode { get; private set; }
        public bool HighBeam { get; private set; }
        public bool FogLights { get; private set; }
        /// <summary>Lamps glow (side, tail, number plate) in Parking and Low.</summary>
        public bool SideLamps => Mode != LightMode.Off;
        [Tooltip("High beam: range and intensity multipliers and how far the beams aim up (degrees). APPROXIMATIONS.")]
        public float highRange = 1.7f, highIntensity = 1.35f, highAimUp = 2.5f;
        [Tooltip("Fog lamps (APPROXIMATION, no extra lights: the beams widen, shorten and aim lower; the rear lamps glow brighter).")]
        public float fogSpread = 1.4f, fogRange = 0.6f, fogAimDown = 3f;
        float[] baseRange, baseIntensity, baseAngle; Quaternion[] baseRot;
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
                BusInput.I.OnHighBeam += ToggleHighBeam;
                BusInput.I.OnFogLights += ToggleFog;
                BusInput.I.OnIndicatorLeft += () => indicator = indicator == -1 ? 0 : -1;
                BusInput.I.OnIndicatorRight += () => indicator = indicator == 1 ? 0 : 1;
                BusInput.I.OnHazard += () => Hazard = !Hazard;
            }
            SetMode(Mode);   // keep a state set earlier (DayNightWeather may start first and turn them on at night)
        }

        /// <summary>The light switch (L, touch LIGHTS): Off → Parking → Low → Off.</summary>
        public void ToggleHeadlights() => SetMode(Mode == LightMode.Off ? LightMode.Parking : Mode == LightMode.Parking ? LightMode.Low : LightMode.Off);

        /// <summary>Beams on (Low, keeping high beam) or everything off. Used by the automatic night headlights and tests.</summary>
        public void SetHeadlights(bool on) => SetMode(on ? LightMode.Low : LightMode.Off);

        public void ToggleHighBeam()
        {
            if (Mode != LightMode.Low) { GameManager.I?.Message("High beam needs the headlights on", MsgKind.Info); return; }
            HighBeam = !HighBeam; ApplyBeams();
        }

        public void ToggleFog()
        {
            if (Mode == LightMode.Off) { GameManager.I?.Message("Fog lamps need the side lamps or headlights on", MsgKind.Info); return; }
            FogLights = !FogLights; ApplyBeams();
        }

        public void SetMode(LightMode m)
        {
            Mode = m; HeadlightsOn = m == LightMode.Low;
            if (m != LightMode.Low) HighBeam = false;
            if (m == LightMode.Off) FogLights = false;
            ApplyBeams();
        }

        /// <summary>Sets the real headlight Lights from the switches: on for Low (and for fog lamps with side lamps), with the
        /// high-beam or fog shape applied to their stored base values.</summary>
        void ApplyBeams()
        {
            if (headlights == null) return;
            if (baseRange == null || baseRange.Length != headlights.Length)
            {
                baseRange = new float[headlights.Length]; baseIntensity = new float[headlights.Length]; baseAngle = new float[headlights.Length]; baseRot = new Quaternion[headlights.Length];
                for (int i = 0; i < headlights.Length; i++) if (headlights[i]) { baseRange[i] = headlights[i].range; baseIntensity[i] = headlights[i].intensity; baseAngle[i] = headlights[i].spotAngle; baseRot[i] = headlights[i].transform.localRotation; }
            }
            bool beams = Mode == LightMode.Low || (FogLights && Mode == LightMode.Parking);
            for (int i = 0; i < headlights.Length; i++)
            {
                var l = headlights[i]; if (!l) continue;
                l.enabled = beams;
                float range = baseRange[i], inten = baseIntensity[i], ang = baseAngle[i], pitch = 0f;
                if (HighBeam) { range *= highRange; inten *= highIntensity; pitch -= highAimUp; }
                if (FogLights && !HighBeam) { range *= fogRange; ang = Mathf.Min(170f, ang * fogSpread); pitch += fogAimDown; }
                l.range = range; l.intensity = inten; l.spotAngle = ang;
                l.transform.localRotation = baseRot[i] * Quaternion.Euler(pitch, 0f, 0f);
            }
            Paint(headlampGlass, Mode == LightMode.Low ? headColor * (HighBeam ? 5f : 4f) : Mode == LightMode.Parking ? headColor * 0.8f : Color.black);
        }

        float blinkT;
        bool blinkOn;

        void Update()
        {
            bool braking = bus && bus.IsBraking;
            Paint(brakeLamps, braking ? brakeColor * 5f : FogLights ? brakeColor * 3f : (SideLamps ? brakeColor * 1.2f : Color.black));   // rear fog: brighter tail (APPROXIMATION, no separate lamp)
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
