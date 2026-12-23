using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// All bus-audio tuning in one asset (Assets/BharatBus/Audio/BusAudioConfig.asset).
    /// Clips use fixed file names in Assets/BharatBus/Audio/Bus/ so placeholder (generated) sounds
    /// can be replaced by licensed recordings without touching code.
    /// </summary>
    [CreateAssetMenu(menuName = "Bharat Bus/Bus Audio Config", fileName = "BusAudioConfig")]
    public class BusAudioConfig : ScriptableObject
    {
        [Header("Clips")]
        public AudioClip retarder, gearShift, horn, brakeAir, doorOpen, doorClose;
        public AudioClip indicatorTick, switchClick, reverseBeep, tyreRoll, tyreGravel, wind, cabinAmbience;

        [Header("Engines: one sound set per vehicle (Bharat Bus/Audio/Build Engine Profiles)")]
        public VehicleAudioProfile[] engines;
        /// <summary>The engine set of a vehicle; vehicles without one get the generic set.</summary>
        public VehicleAudioProfile EngineFor(string vehicleId)
        {
            VehicleAudioProfile generic = null;
            foreach (var e in engines)
            {
                if (System.Array.IndexOf(e.vehicleIds, vehicleId) >= 0) return e;
                if (e.vehicleIds.Length == 0 && generic == null) generic = e;
            }
            return generic;
        }
        [Tooltip("Pitch is rpm / reference RPM, clamped to this range so the diesel stays deep.")]
        public Vector2 pitchClamp = new Vector2(0.7f, 1.35f);
        public float engineVolume = 0.9f;
        [Tooltip("Volume at zero load vs full load (same RPM sounds heavier when climbing).")]
        public Vector2 loadVolume = new Vector2(0.8f, 1f);
        [Tooltip("How fast load changes are followed (per second).")]
        public float loadResponse = 4f;
        [Tooltip("Engine volume while the gearbox is shifting (torque cut).")]
        public float shiftDuck = 0.78f;

        [Header("Other vehicle sounds")]
        public float retarderVolume = 0.45f;
        public float gearShiftVolume = 0.35f;
        public float tyreVolume = 0.55f;
        public float windVolume = 0.35f;
        public float brakeAirVolume = 0.55f;
        public float reverseVolume = 0.5f;
        public float cabinAmbienceVolume = 0.35f;

        [Header("Horn")]
        public float hornVolume = 1f;
        public float hornMinDistance = 10f, hornMaxDistance = 350f;
        [Tooltip("Brief 4 horn profiles: the steering-wheel horn plays 'horn' (dual tone) or 'hornElectric'; the separate air horn plays 'hornAir'.")]
        public AudioClip hornElectric, hornAir;
        public float airHornMaxDistance = 600f, airHornScareRadius = 80f;
        [Tooltip("A tap still sounds this long (s).")]
        public float hornMinHold = 0.22f;
        public float hornAttack = 0.025f, hornRelease = 0.12f;

        [Header("Controls")]
        public float switchVolume = 0.35f, indicatorVolume = 0.45f, doorVolume = 0.8f;

        [Header("Camera mix")]
        [Tooltip("Cabin view: engine is heard through the body (low-pass + quieter); wind reduced.")]
        public float cabinWindGain = 0.35f, cabinTyreGain = 0.6f;

        [Header("Navigation cues (NavigationManager → BusAudioManager)")]
        [Tooltip("Optional voice clips by cue key; missing keys use a generated chime.")]
        public NavVoicePack navVoice;
        public float navVolume = 0.8f;

        [Header("Development")]
        [Tooltip("Show the audio debug overlay (editor/development builds only; F3 toggles).")]
        public bool debugOverlay = false;
    }
}
