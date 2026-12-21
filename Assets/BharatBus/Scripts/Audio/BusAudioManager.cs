using System;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Central bus audio. Consumes existing state only — BusController (engine state, RPM, throttle,
    /// load, gear, retarder, engine braking, reverse, braking, speed), BusInput (horn, lights, indicators,
    /// hazard, camera, pause, engine), BusDoor (OnDoorChanged), BusLights (OnBlink) and BusCamera (mode).
    ///
    /// 13 AudioSources created once at start on 6 emitters (no runtime allocation):
    ///   rear engine bay: idle/low/mid/high/brake loops + start one-shot (+ low-pass for the cabin view)
    ///   rear axle: retarder;  front bumper: horn;  centre/low: tyres;  front/roof: wind;
    ///   driver: cabin ambience, reverse buzzer, control/mechanical one-shots.
    /// Category volumes (bus / environment / UI) come from SaveData; master via AudioListener.volume.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class BusAudioManager : MonoBehaviour
    {
        public BusAudioConfig config;

        /// <summary>Animals and traffic listen to this (position, radius).</summary>
        public static event Action<Vector3, float> OnHorn;
        public float hornScareRadius = 40f;

        // ---- state for the debug overlay / validation
        public float[] LayerWeights { get; } = new float[5];   // idle, low, mid, high, brake
        public float SmoothedLoad { get; private set; }
        public bool HornActive => wheel.active;
        /// <summary>Brief 4: the separate air horn (T key, AIR touch button), its own source and sound.</summary>
        public bool AirHornActive => air.active;
        /// <summary>Horn profiles: the steering-wheel horn is Electric or DualTone (per device setting); Air is the separate horn.</summary>
        public enum HornProfile { Electric, DualTone, Air }
        public static HornProfile WheelHorn
        {
            get => (HornProfile)Mathf.Clamp(PlayerPrefs.GetInt("bharatbus_wheel_horn", (int)HornProfile.DualTone), 0, 1);
            set { PlayerPrefs.SetInt("bharatbus_wheel_horn", value == HornProfile.Electric ? 0 : 1); PlayerPrefs.Save(); }
        }
        /// <summary>For tests: the clip each horn source plays.</summary>
        public AudioClip WheelHornClip => wheel.src ? wheel.src.clip : null;
        public AudioClip AirHornClip => air.src ? air.src.clip : null;
        public AudioSource WheelHornSource => wheel.src;
        public AudioSource AirHornSource => air.src;

        /// <summary>One horn: a single looping source (holding never stacks instances), tap = short blast, soft attack/release.</summary>
        class HornChannel { public AudioSource src; public bool down, active; public float held, vol; }
        readonly HornChannel wheel = new HornChannel(), air = new HornChannel();
        public BusCamera.Mode CameraMode { get; private set; } = BusCamera.Mode.Chase;
        public int ActiveSources { get; private set; }

        BusController bus; BusDoor door; BusLights lights; BusCamera cam;
        AudioSource[] layers = new AudioSource[5];
        AudioSource start, retarder, horn, tyre, wind, cabin, reverse, sfx;
        AudioLowPassFilter engineLpf;
        int lastGear = 1;
        bool wasBraking, gravel;
        float engineFade, surfaceT;
        int routeHint = -1;

        void Awake()
        {
            bus = GetComponent<BusController>();
            door = GetComponent<BusDoor>();
            lights = GetComponent<BusLights>();
            if (!config) { Debug.LogWarning("BusAudioManager: no BusAudioConfig assigned"); enabled = false; return; }

            var engineBay = Emitter("EngineBay", new Vector3(0f, 1.2f, -5.2f));
            for (int i = 0; i < 5; i++) layers[i] = Source(engineBay, LayerClip(i), true, 0.85f, 6f, 140f);
            start = Source(engineBay, config.engineStart, false, 0.85f, 6f, 140f);
            engineLpf = engineBay.AddComponent<AudioLowPassFilter>(); engineLpf.cutoffFrequency = 22000f; engineLpf.enabled = false;
            retarder = Source(Emitter("RearAxle", new Vector3(0f, 0.7f, -2.7f)), config.retarder, true, 0.8f, 4f, 80f);
            horn = Source(Emitter("FrontHorn", new Vector3(0f, 0.9f, 6.1f)), config.horn, true, 1f, config.hornMinDistance, config.hornMaxDistance);
            horn.priority = 0; wheel.src = horn;
            air.src = Source(Emitter("RoofAirHorn", new Vector3(0f, 3.4f, 5.6f)), config.hornAir ? config.hornAir : config.horn, true, 1f, config.hornMinDistance, config.airHornMaxDistance);
            air.src.priority = 0;
            tyre = Source(Emitter("Tyres", new Vector3(0f, 0.4f, 0f)), config.tyreRoll, true, 0.8f, 5f, 90f);
            wind = Source(Emitter("Wind", new Vector3(0f, 3.0f, 4.5f)), config.wind, true, 0.7f, 5f, 60f);
            var driver = Emitter("Driver", new Vector3(0.7f, 2.2f, 4.5f));
            cabin = Source(driver, config.cabinAmbience, true, 0f, 1f, 20f);
            reverse = Source(Emitter("ReverseBuzzer", new Vector3(0f, 2.5f, -5.8f)), config.reverseBeep, true, 0.5f, 5f, 60f);
            sfx = Source(driver, null, false, 0.4f, 3f, 60f);
            sfx.volume = 1f;   // one-shots only: PlayOneShot is scaled by the source volume, and Source() starts at 0 (P0-03: every one-shot was silent)
            others = new[] { start, retarder, horn, air.src, tyre, wind, cabin, reverse, sfx };
        }
        AudioSource[] others;

        GameObject Emitter(string n, Vector3 local)
        {
            var go = new GameObject("Audio_" + n);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            return go;
        }

        AudioSource Source(GameObject go, AudioClip clip, bool loop, float spatial, float minD, float maxD)
        {
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.loop = loop; s.playOnAwake = false; s.volume = 0f;
            s.spatialBlend = spatial; s.minDistance = minD; s.maxDistance = maxD;
            s.rolloffMode = AudioRolloffMode.Logarithmic; s.dopplerLevel = 0f;
            return s;
        }

        AudioClip LayerClip(int i) => i switch { 0 => config.engineIdle, 1 => config.engineLow, 2 => config.engineMid, 3 => config.engineHigh, _ => config.engineBrake };
        float LayerRef(int i) => i switch { 0 => config.idleRef, 1 => config.lowRef, 2 => config.midRef, 3 => config.highRef, _ => config.midRef };

        void Start()
        {
            if (!bus) return;
            bus.OnEngineStateChanged += EngineChanged;
            if (door) door.OnDoorChanged += DoorChanged;
            if (lights) lights.OnBlink += Blink;
            var inp = BusInput.I;
            if (inp)
            {
                inp.OnHornDown += HornDown; inp.OnHornUp += HornUp; inp.OnAirHornDown += AirHornDown; inp.OnAirHornUp += AirHornUp;
                inp.OnLights += Click; inp.OnIndicatorLeft += Click; inp.OnIndicatorRight += Click;
                inp.OnHazard += Click; inp.OnPause += Click; inp.OnEngine += Click;
                inp.OnCamera += CameraChanged;
            }
            CacheCamera();
            nav = NavigationManager.I;
            if (nav) nav.OnCue += NavCueHeard;
            AudioListener.volume = SaveData.Current.masterVolume;
            if (bus.Engine == BusController.EngineState.Running) StartLoops();
        }

        void OnDestroy()
        {
            if (bus) bus.OnEngineStateChanged -= EngineChanged;
            if (door) door.OnDoorChanged -= DoorChanged;
            if (lights) lights.OnBlink -= Blink;
            var inp = BusInput.I;
            if (inp)
            {
                inp.OnHornDown -= HornDown; inp.OnHornUp -= HornUp; inp.OnAirHornDown -= AirHornDown; inp.OnAirHornUp -= AirHornUp;
                inp.OnLights -= Click; inp.OnIndicatorLeft -= Click; inp.OnIndicatorRight -= Click;
                inp.OnHazard -= Click; inp.OnPause -= Click; inp.OnEngine -= Click; inp.OnCamera -= CameraChanged;
            }
            if (nav) nav.OnCue -= NavCueHeard;
        }

        // ---------------------------------------------------------------- navigation cues
        // NavigationManager raises cues; voice clips come from config.navVoice when assigned, otherwise a generated
        // chime. Played on the existing driver one-shot source: no extra AudioSource (budget unchanged).
        NavigationManager nav;
        float navCooldown;
        void NavCueHeard(NavCue cue, Maneuver m)
        {
            if (!SaveData.Current.navVoice || !sfx || Time.time < navCooldown) return;
            if (cue == NavCue.BackOnRoute || cue == NavCue.StopAhead && !config.navVoice) return;   // shown on screen; chime only with a voice clip
            AudioClip clip = config.navVoice ? config.navVoice.Find(NavVoicePack.Key(cue, m)) : null;
            if (!clip) clip = NavChimes.For(cue);
            if (!clip) return;
            sfx.pitch = 1f;
            sfx.PlayOneShot(clip, config.navVolume * Ui);
            navCooldown = Time.time + 0.6f;
        }

        // ---------------------------------------------------------------- events
        void EngineChanged(BusController.EngineState e)
        {
            switch (e)
            {
                case BusController.EngineState.Starting:
                    start.volume = config.engineVolume * Bus; start.pitch = 1f; start.Play();
                    break;
                case BusController.EngineState.Running:
                    StartLoops();
                    break;
            }
        }

        void StartLoops()
        {
            foreach (var l in layers) if (l.clip && !l.isPlaying) { l.timeSamples = UnityEngine.Random.Range(0, l.clip.samples); l.Play(); }
            if (!retarder.isPlaying) retarder.Play();
            if (!cabin.isPlaying) cabin.Play();
            engineFade = 0f;   // fade the loops in under the tail of the start sound
        }

        void StopLoops()
        {
            foreach (var l in layers) l.Stop();
            retarder.Stop(); cabin.Stop();
        }

        void DoorChanged(bool open) { var c = open ? config.doorOpen : config.doorClose; if (c) { sfx.pitch = 1f; sfx.PlayOneShot(c, config.doorVolume * Bus); } }
        void Blink(bool on) { if (config.indicatorTick) { sfx.pitch = on ? 1f : 0.86f; sfx.PlayOneShot(config.indicatorTick, config.indicatorVolume * Bus); } }
        void Click() { if (config.switchClick) { sfx.pitch = 1f; sfx.PlayOneShot(config.switchClick, config.switchVolume * Ui); } }
        void CameraChanged() { Click(); Invoke(nameof(CacheCamera), 0.05f); }
        void CacheCamera() { var c = Camera.main; cam = c ? c.GetComponent<BusCamera>() : null; }

        void HornDown()
        {
            // the wheel horn's sound follows the profile setting (changed only while silent, never mid-blast)
            if (!wheel.active) { var c = WheelHorn == HornProfile.Electric && config.hornElectric ? config.hornElectric : config.horn; if (horn.clip != c) horn.clip = c; }
            Press(wheel, hornScareRadius);
        }
        void HornUp() => wheel.down = false;
        void AirHornDown()
        {
            // a pneumatic horn runs on the brake air: below 2.5 bar it cannot sound (APPROXIMATION)
            var sys = GetComponent<BusSystems>();
            if (sys && sys.Model != null && sys.Model.AirBar < 2.5f) { GameManager.I?.Message("Not enough air for the air horn", MsgKind.Warn); return; }
            Press(air, config.airHornScareRadius);
        }
        void AirHornUp() => air.down = false;

        void Press(HornChannel h, float scareRadius)
        {
            h.down = true; h.held = 0f; h.active = true;
            if (!h.src.isPlaying) { h.src.volume = 0f; h.src.Play(); }   // one source per horn: a held or repeated press never adds an instance
            OnHorn?.Invoke(transform.position, scareRadius);
        }

        void StepHorn(HornChannel h, float dt)
        {
            if (!h.active) return;
            h.held += dt;
            bool sustain = h.down || h.held < config.hornMinHold;
            h.vol = Mathf.MoveTowards(h.vol, sustain ? 1f : 0f, dt / (sustain ? config.hornAttack : config.hornRelease));
            h.src.volume = h.vol * config.hornVolume * Bus;
            if (!sustain && h.vol <= 0f) { h.src.Stop(); h.active = false; }
        }

        // ---------------------------------------------------------------- per frame
        float Bus => SaveData.Current.busVolume;
        float Env => SaveData.Current.environmentVolume;
        float Ui => SaveData.Current.uiVolume;

        void Update()
        {
            if (!bus) return;
            float dt = Time.deltaTime;
            CameraMode = cam ? cam.mode : BusCamera.Mode.Chase;
            bool cabinView = CameraMode == BusCamera.Mode.Cabin;
            var state = bus.Engine;

            // ---- engine layers: RPM crossfade, RPM pitch, load-dependent loudness
            float rpm = bus.Rpm;
            SmoothedLoad = Mathf.MoveTowards(SmoothedLoad, Mathf.Max(bus.EngineLoad, bus.Throttle01 * 0.6f), config.loadResponse * dt);
            bool loopsOn = state == BusController.EngineState.Running || state == BusController.EngineState.Stopping;
            engineFade = Mathf.MoveTowards(engineFade, loopsOn ? 1f : 0f, dt / (state == BusController.EngineState.Stopping ? 1.2f : 0.5f));
            float refsLow = config.idleRef, refsLM = config.lowRef, refsM = config.midRef, refsH = config.highRef;
            float wIdle = 1f - Mathf.InverseLerp(refsLow, refsLM, rpm);
            float wLow = Mathf.Min(Mathf.InverseLerp(refsLow, refsLM, rpm), 1f - Mathf.InverseLerp(refsLM, refsM, rpm));
            float wMid = Mathf.Min(Mathf.InverseLerp(refsLM, refsM, rpm), 1f - Mathf.InverseLerp(refsM, refsH, rpm));
            float wHigh = Mathf.InverseLerp(refsM, refsH, rpm);
            float eb = bus.EngineBraking01;
            float combust = 1f - 0.55f * eb;
            float loudness = Mathf.Lerp(config.loadVolume.x, config.loadVolume.y, SmoothedLoad) * combust;
            float duck = bus.Gear == 0 && !bus.Reverse ? config.shiftDuck : 1f;
            float camGain = cabinView ? config.cabinEngineGain : 1f;
            float baseVol = config.engineVolume * engineFade * duck * camGain * Bus;
            LayerWeights[0] = wIdle; LayerWeights[1] = wLow; LayerWeights[2] = wMid; LayerWeights[3] = wHigh; LayerWeights[4] = eb;
            for (int i = 0; i < 4; i++)
            {
                var l = layers[i];
                l.volume = Mathf.Sqrt(LayerWeights[i]) * loudness * baseVol;      // equal-power crossfade
                l.pitch = Mathf.Clamp(Mathf.Max(rpm, 1f) / LayerRef(i), config.pitchClamp.x * (state == BusController.EngineState.Stopping ? 0.45f : 1f), config.pitchClamp.y);
            }
            layers[4].volume = eb * Mathf.InverseLerp(700f, 1300f, rpm) * config.engineBrakeVolume * baseVol;
            layers[4].pitch = Mathf.Clamp(rpm / LayerRef(4), config.pitchClamp.x, config.pitchClamp.y);
            engineLpf.enabled = cabinView;
            engineLpf.cutoffFrequency = config.cabinEngineCutoffHz;
            if (state == BusController.EngineState.Off && engineFade <= 0f && layers[0].isPlaying) StopLoops();

            // ---- gear shift: once per change, reacting to the existing gearbox
            int g = bus.Gear;
            if (g != lastGear)
            {
                if (g == 0 && lastGear > 0 && !bus.Reverse && config.gearShift) { sfx.pitch = 1f; sfx.PlayOneShot(config.gearShift, config.gearShiftVolume * Bus); }
                lastGear = g;
            }

            // ---- retarder
            retarder.volume = bus.Retarder01 * config.retarderVolume * Bus * engineFade;
            retarder.pitch = 0.7f + Mathf.Clamp01(bus.SpeedKmh / 80f) * 0.6f;

            // ---- tyres (surface from the route's OSM metadata) and wind
            surfaceT -= dt;
            if (surfaceT <= 0f && RoutePath.Main)
            {
                surfaceT = 0.5f;
                float s = RoutePath.Main.Project(transform.position, ref routeHint, out _, out float dist);
                var ri = dist < 15f ? RoutePath.Main.RoadAt(s) : null;
                bool g2 = ri != null && ri.surfaceFromOsm && (ri.surface.Contains("unpaved") || ri.surface.Contains("gravel") || ri.surface.Contains("dirt") || ri.surface.Contains("ground"));
                if (g2 != gravel && config.tyreGravel) { gravel = g2; tyre.clip = gravel ? config.tyreGravel : config.tyreRoll; tyre.Play(); }
                tyreBridge = ri != null && ri.bridge;
            }
            float v = bus.SpeedKmh;
            float roll = Mathf.Pow(Mathf.InverseLerp(4f, 80f, v), 0.8f);
            SetLoop(tyre, roll * config.tyreVolume * (cabinView ? config.cabinTyreGain : 1f) * (tyreBridge ? 1.15f : 1f) * Env);
            tyre.pitch = 0.8f + v / 80f * 0.45f + (tyreBridge ? 0.08f : 0f);
            SetLoop(wind, Mathf.Pow(Mathf.InverseLerp(20f, 85f, v), 1.5f) * config.windVolume * (cabinView ? config.cabinWindGain : 1f) * Env);

            // ---- cabin ambience: only heard from the driver's seat
            cabin.volume = cabinView ? config.cabinAmbienceVolume * engineFade * (0.6f + 0.4f * Mathf.InverseLerp(600f, 2000f, rpm)) * Env : 0f;

            // ---- air brakes: application and release (events, not per frame)
            bool braking = bus.IsBraking;
            if (config.brakeAir)
            {
                if (braking && !wasBraking && v > 3f) { sfx.pitch = 1.25f; sfx.PlayOneShot(config.brakeAir, config.brakeAirVolume * 0.5f * Bus); }
                if (!braking && wasBraking && v < 5f) { sfx.pitch = 1f; sfx.PlayOneShot(config.brakeAir, config.brakeAirVolume * Bus); }
            }
            wasBraking = braking;

            // ---- reverse buzzer while in reverse
            if (bus.Reverse && state == BusController.EngineState.Running) { if (!reverse.isPlaying) reverse.Play(); reverse.volume = config.reverseVolume * Bus; }
            else if (reverse.isPlaying) reverse.Stop();

            // ---- horns: tap = short blast, hold = continuous; soft attack/release (wheel horn and air horn independently)
            StepHorn(wheel, dt); StepHorn(air, dt);

            int active = 0; foreach (var l in layers) if (l.isPlaying) active++;
            foreach (var s2 in others) if (s2.isPlaying) active++;
            ActiveSources = active;
        }
        bool tyreBridge;

        static void SetLoop(AudioSource s, float vol)
        {
            s.volume = vol;
            if (vol > 0.001f) { if (!s.isPlaying) s.Play(); }
            else if (s.isPlaying) s.Stop();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        bool showDebug;
        void LateUpdate() { if (Input.GetKeyDown(KeyCode.F3)) showDebug = !showDebug; }
        void OnGUI()
        {
            if (!(showDebug || (config && config.debugOverlay)) || !bus) return;
            GUI.color = Color.white;
            GUILayout.BeginArea(new Rect(10, 140, 300, 330), GUI.skin.box);
            GUILayout.Label($"AUDIO DEBUG (F3)   engine: {bus.Engine}");
            GUILayout.Label($"RPM: {bus.Rpm:0}   Gear: {(bus.Reverse ? "R" : bus.Gear.ToString())}   Speed: {bus.SpeedKmh:0} km/h");
            GUILayout.Label($"Throttle: {bus.Throttle01 * 100:0}%   Load: {SmoothedLoad * 100:0}%");
            GUILayout.Label($"Idle {LayerWeights[0]:0.00}  Low {LayerWeights[1]:0.00}  Mid {LayerWeights[2]:0.00}  High {LayerWeights[3]:0.00}");
            GUILayout.Label($"Engine brake: {LayerWeights[4]:0.00}   Retarder: {bus.Retarder01:0.00}");
            GUILayout.Label($"Horn: {(HornActive ? "ON" : "off")}   Door: {(door ? (door.IsOpenCommanded ? "open" : "closed") : "-")}");
            GUILayout.Label($"Indicator: {(lights ? (lights.Hazard ? "hazard" : lights.Indicator == -1 ? "left" : lights.Indicator == 1 ? "right" : "off") : "-")}   Camera: {CameraMode}");
            GUILayout.Label($"Tyre surface: {(gravel ? "gravel" : "asphalt")}{(tyreBridge ? " (bridge)" : "")}   Sources playing: {ActiveSources}");
            GUILayout.EndArea();
        }
#endif
    }
}
