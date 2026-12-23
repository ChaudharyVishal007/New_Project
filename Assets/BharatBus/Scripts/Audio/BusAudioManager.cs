using System;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Central bus audio. Consumes existing state only — BusController (engine state, RPM, throttle,
    /// load, gear, retarder, engine braking, reverse, braking, speed), BusInput (horn, lights, indicators,
    /// hazard, camera, pause, engine), BusDoor (OnDoorChanged), BusLights (OnBlink) and BusCamera (mode).
    ///
    /// AudioSources created once at start on 6 emitters (no runtime allocation):
    ///   engine: 4 speeds x pulling/overrun loops + start one-shot (+ low-pass for the cabin view), at the place and with the
    ///   sound set of the vehicle being driven (VehicleAudioProfile);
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
        public float[] LayerWeights { get; } = new float[5];   // the four reference speeds, engine braking
        /// <summary>Engine sound set of the vehicle being driven.</summary>
        public VehicleAudioProfile Engine { get; private set; }
        /// <summary>For tests: engine loops (0-3 pulling, 4-7 overrun) and the start sound.</summary>
        public System.Collections.Generic.IReadOnlyList<AudioSource> EngineLayers => layers;
        public AudioSource StartSource => start;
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
        AudioSource[] layers = new AudioSource[8]; Mods.VehicleHost host;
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
            for (int i = 0; i < 8; i++) layers[i] = Source(engineBay, null, true, 0.85f, 6f, 140f);
            start = Source(engineBay, null, false, 0.85f, 6f, 140f);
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

        /// <summary>Fits the engine sound to a vehicle: its clips, and the engine and horns at the right end of its body.</summary>
        void VehicleChanged(string id)
        {
            var e = config.EngineFor(id); if (e == null) return;
            bool playing = layers[0].isPlaying; StopEngine(); start.Stop(); Engine = e;
            for (int i = 0; i < 4; i++) { layers[i].clip = e.load[i]; layers[i + 4].clip = e.coast[i]; }
            start.clip = e.start;
            var box = host ? host.bodyCollider : null;
            float front = box ? box.center.z + box.size.z * 0.5f : 6.1f, rear = box ? box.center.z - box.size.z * 0.5f : -6.1f;
            Place(start, e.height, Mathf.Lerp(rear, front, e.along)); Place(horn, 0.9f, front); Place(air.src, 3.2f, front - 0.5f);
            Place(wind, 3f, front - 1.6f); Place(reverse, 2.4f, rear + 0.3f);
            if (playing) StartEngine();
        }
        static void Place(AudioSource s, float y, float z) { var p = s.transform.localPosition; s.transform.localPosition = new Vector3(p.x, y, z); }

        void StopEngine() { foreach (var l in layers) l.Stop(); }
        /// <summary>The pulling and overrun loops of one speed have the same length and start together, so they stay in step.</summary>
        void StartEngine()
        {
            for (int i = 0; i < 4; i++)
            {
                if (!layers[i].clip || layers[i].isPlaying) continue;
                int at = UnityEngine.Random.Range(0, layers[i].clip.samples);
                foreach (var l in new[] { layers[i], layers[i + 4] }) if (l.clip) { l.timeSamples = Mathf.Min(at, l.clip.samples - 1); l.Play(); }
            }
        }

        void Start()
        {
            if (!bus) return;
            host = GetComponent<Mods.VehicleHost>();
            VehicleChanged(host ? host.ActiveId : Mods.ModSchema.BuiltInId);
            if (host) host.OnVehicleChanged += VehicleChanged;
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
            if (host) host.OnVehicleChanged -= VehicleChanged;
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
            StartEngine();
            if (!retarder.isPlaying) retarder.Play();
            if (!cabin.isPlaying) cabin.Play();
            engineFade = 0f;   // fade the loops in under the tail of the start sound
        }

        void StopLoops()
        {
            StopEngine();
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
            if (!wheel.active) { var c = HornOf(host ? SaveData.Current.PartsOf(host.ActiveId).horn : ""); if (horn.clip != c) horn.clip = c; }
            Press(wheel, hornScareRadius);
        }
        /// <summary>The clip of a workshop horn; the bus's own (per the horn profile setting) for an empty or unknown id.</summary>
        AudioClip HornOf(string id)
        {
            var c = string.IsNullOrEmpty(id) ? null : Resources.Load<AudioClip>("Workshop/Horns/" + id);
            return c ? c : WheelHorn == HornProfile.Electric && config.hornElectric ? config.hornElectric : config.horn;
        }
        AudioSource sample; float sampleEnd;
        /// <summary>Plays a horn once for the garage: to the player only, no traffic, people or animals react, and also while the game is paused.</summary>
        public void HearHorn(string id, float seconds = 1.45f)
        {
            if (!sample) { sample = Source(gameObject, null, true, 0f, 1f, 500f); sample.ignoreListenerPause = true; sample.priority = 0; }
            sample.Stop(); sample.clip = HornOf(id); sample.volume = 0.6f * Bus; sample.Play(); sampleEnd = Time.unscaledTime + seconds;
        }
        /// <summary>True while a garage sample is sounding (tests).</summary>
        public bool Hearing => sample && sample.isPlaying;
        void StepSample() { if (sample && sample.isPlaying) { float left = sampleEnd - Time.unscaledTime; if (left <= 0f) sample.Stop(); else sample.volume = 0.6f * Bus * Mathf.Clamp01(left / 0.12f); } }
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
            StepSample();
            if (!bus || Engine == null) return;
            float dt = Time.deltaTime;
            CameraMode = cam ? cam.mode : BusCamera.Mode.Chase;
            bool cabinView = CameraMode == BusCamera.Mode.Cabin;
            var state = bus.Engine;

            // ---- engine layers: RPM crossfade, RPM pitch, load-dependent loudness
            float rpm = bus.Rpm;
            SmoothedLoad = Mathf.MoveTowards(SmoothedLoad, Mathf.Max(bus.EngineLoad, bus.Throttle01 * 0.6f), config.loadResponse * dt);
            bool loopsOn = state == BusController.EngineState.Running || state == BusController.EngineState.Stopping;
            engineFade = Mathf.MoveTowards(engineFade, loopsOn ? 1f : 0f, dt / (state == BusController.EngineState.Stopping ? 1.2f : 0.5f));
            var refs = Engine.refRpm; float refsLow = refs[0], refsLM = refs[1], refsM = refs[2], refsH = refs[3];
            float wIdle = 1f - Mathf.InverseLerp(refsLow, refsLM, rpm);
            float wLow = Mathf.Min(Mathf.InverseLerp(refsLow, refsLM, rpm), 1f - Mathf.InverseLerp(refsLM, refsM, rpm));
            float wMid = Mathf.Min(Mathf.InverseLerp(refsLM, refsM, rpm), 1f - Mathf.InverseLerp(refsM, refsH, rpm));
            float wHigh = Mathf.InverseLerp(refsM, refsH, rpm);
            float eb = bus.EngineBraking01;
            float loudness = Mathf.Lerp(config.loadVolume.x, config.loadVolume.y, SmoothedLoad);
            float duck = bus.Gear == 0 && !bus.Reverse ? config.shiftDuck : 1f;
            float camGain = cabinView ? Engine.cabinGain : 1f;
            float baseVol = config.engineVolume * engineFade * duck * camGain * Bus;
            LayerWeights[0] = wIdle; LayerWeights[1] = wLow; LayerWeights[2] = wMid; LayerWeights[3] = wHigh; LayerWeights[4] = eb;
            for (int i = 0; i < 8; i++)
            {
                var l = layers[i]; int k = i % 4; bool pull = i < 4;
                l.volume = Mathf.Sqrt(LayerWeights[k] * (pull ? SmoothedLoad : 1f - SmoothedLoad)) * loudness * baseVol;      // equal-power crossfade in speed and in load
                l.pitch = Mathf.Clamp(Mathf.Max(rpm, 1f) / refs[k], config.pitchClamp.x * (state == BusController.EngineState.Stopping ? 0.45f : 1f), config.pitchClamp.y);
            }
            engineLpf.enabled = cabinView;
            engineLpf.cutoffFrequency = Engine.cabinCutoffHz;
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
            GUILayout.Label($"AUDIO DEBUG (F3)   {Engine?.name}: {bus.Engine}");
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
