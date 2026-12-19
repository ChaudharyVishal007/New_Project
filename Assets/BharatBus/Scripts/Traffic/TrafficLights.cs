using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Lamps of a traffic vehicle (living traffic, step 1): headlights (on at night, in rain and mist), tail lights (dim
    /// at night), brake lights (when the vehicle brakes or stands) and indicators (blinking at 1.5 Hz on the side the
    /// TrafficVehicle asks for). The lamp mesh has four submeshes (head, tail / brake, indicator left, indicator right);
    /// each state is a cached array of SHARED materials, so no per-vehicle material instances are made and the SRP
    /// batcher keeps batching. Material sets are built once per session from the four base lamp materials.
    /// Usage: set <see cref="Braking"/>, <see cref="Indicator"/> (-1 left, 0 off, +1 right, 2 hazards); headlights
    /// follow <see cref="DayNightWeather"/>.
    /// </summary>
    public class TrafficLights : MonoBehaviour
    {
        [Tooltip("Lamp renderers (LOD0 / LOD1): submeshes head, tail, indicator L, indicator R.")]
        public Renderer[] lamps;
        [Tooltip("Base lamp materials: head, tail, indicator (unlit look when off; emission is added for the on states).")]
        public Material head, tail, indicator;

        public bool Braking { get; set; }
        public int Indicator { get; set; }
        public bool HeadlightsOn { get; private set; }
        public bool BlinkOn => blink;

        static readonly Dictionary<Material, Material[]> variants = new Dictionary<Material, Material[]>();
        static readonly Dictionary<int, Material[]> sets = new Dictionary<int, Material[]>();
        int applied = -1; bool blink;

        /// <summary>Night, rain or mist: headlights on (shared rule for all traffic).</summary>
        public static bool LampsNeeded()
        {
            var d = DayNightWeather.I;
            if (!d) return false;
            return d.hour < 6.5f || d.hour >= 18.5f || d.weather != DayNightWeather.Weather.Clear;
        }

        /// <summary>[0] off, [1] on (dim), [2] bright: copies of a base lamp material with emission (made once, shared).</summary>
        static Material[] Variants(Material m, Color glow, float dim, float bright)
        {
            if (variants.TryGetValue(m, out var v)) return v;
            v = new Material[3];
            v[0] = m;
            for (int i = 1; i < 3; i++)
            {
                var c = new Material(m) { name = m.name + (i == 1 ? "_On" : "_Bright") };
                c.EnableKeyword("_EMISSION"); c.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                c.SetColor("_EmissionColor", glow * (i == 1 ? dim : bright));
                v[i] = c;
            }
            variants[m] = v; return v;
        }

        void Update()
        {
            blink = Indicator != 0 && Mathf.Repeat(Time.time * 1.5f, 1f) < 0.5f;
            HeadlightsOn = LampsNeeded();
            int tailState = Braking ? 2 : HeadlightsOn ? 1 : 0;
            bool l = blink && (Indicator == -1 || Indicator == 2), r = blink && (Indicator == 1 || Indicator == 2);
            int key = (HeadlightsOn ? 1 : 0) | tailState << 1 | (l ? 1 : 0) << 3 | (r ? 1 : 0) << 4;
            if (key == applied || lamps == null || !head || !tail || !indicator) return;
            applied = key;
            int setKey = key ^ (head.GetInstanceID() * 397) ^ (tail.GetInstanceID() * 7919) ^ (indicator.GetInstanceID() * 104729);
            if (!sets.TryGetValue(setKey, out var mats))
            {
                var h = Variants(head, new Color(1f, 0.95f, 0.8f), 2.5f, 4f);
                var t = Variants(tail, new Color(1f, 0.05f, 0.02f), 1.2f, 4f);
                var a = Variants(indicator, new Color(1f, 0.45f, 0.05f), 3f, 3f);
                mats = new[] { h[HeadlightsOn ? 1 : 0], t[tailState], a[l ? 1 : 0], a[r ? 1 : 0] };
                sets[setKey] = mats;
            }
            foreach (var rd in lamps) if (rd) rd.sharedMaterials = mats;
        }

        void OnDisable() { applied = -1; }   // pooled vehicles re-apply on the next enable
    }
}
