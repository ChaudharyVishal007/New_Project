using System;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Engine sound of one vehicle: loops for the engine pulling and for the engine turned by the road at four reference speeds,
    /// its own start, where the engine sits and how much of it the driver hears. Master quality directive 2026-12-23, priorities 4-5.
    /// </summary>
    [Serializable]
    public class VehicleAudioProfile
    {
        public string name;
        [Tooltip("Vehicle ids that use this engine; the first profile without ids is used for any other vehicle.")]
        public string[] vehicleIds;
        [TextArea] public string basis;
        public float[] refRpm = new float[4];
        public AudioClip[] load = new AudioClip[4], coast = new AudioClip[4];
        public AudioClip start;
        [Tooltip("Engine position along the vehicle, 0 = rear end, 1 = front end.")]
        public float along = 0.05f;
        public float height = 1.1f;
        [Tooltip("Driver's seat: how much of the engine comes through (volume, low-pass Hz).")]
        public float cabinGain = 0.75f, cabinCutoffHz = 1100f;
    }
}
