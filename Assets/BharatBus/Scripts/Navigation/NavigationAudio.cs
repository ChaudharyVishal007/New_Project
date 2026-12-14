using System;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Navigation voice clips, looked up by key. Keys: "{cue}_{maneuver}" for maneuver cues
    /// (e.g. "prepare_TurnLeft", "approach_HairpinRight", "now_KeepLeft"), else the cue name
    /// ("arrived", "arrivedstop", "stopahead", "offroute", "wrongway", "backonroute").
    /// Missing keys fall back to the generated chime, so the pack can be filled in gradually with
    /// properly licensed recordings (record the source in Docs/CREDITS.md). No TTS dependency.
    /// </summary>
    [CreateAssetMenu(menuName = "Bharat Bus/Navigation Voice Pack")]
    public class NavVoicePack : ScriptableObject
    {
        [Serializable] public struct Entry { public string key; public AudioClip clip; }
        public Entry[] entries = new Entry[0];

        public AudioClip Find(string key)
        {
            foreach (var e in entries) if (e.clip && string.Equals(e.key, key, StringComparison.OrdinalIgnoreCase)) return e.clip;
            return null;
        }

        public static string Key(NavCue cue, Maneuver m)
        {
            switch (cue)
            {
                case NavCue.Prepare: return "prepare_" + m.type;
                case NavCue.Approach: return "approach_" + m.type;
                case NavCue.Now: return "now_" + m.type;
                default: return cue.ToString().ToLowerInvariant();
            }
        }
    }

    /// <summary>Placeholder navigation chimes, synthesised once (no asset files, ~40 KB of PCM in total).</summary>
    public static class NavChimes
    {
        static AudioClip soft, firm, arrive, alert;

        public static AudioClip For(NavCue cue)
        {
            switch (cue)
            {
                case NavCue.Now: return firm ? firm : firm = Make("NavChimeNow", new[] { 880f, 1320f }, 0.11f);
                case NavCue.Arrived: case NavCue.ArrivedStop: return arrive ? arrive : arrive = Make("NavChimeArrive", new[] { 660f, 880f, 1320f }, 0.13f);
                case NavCue.OffRoute: case NavCue.WrongWay: return alert ? alert : alert = Make("NavChimeAlert", new[] { 520f, 390f }, 0.16f);
                default: return soft ? soft : soft = Make("NavChimeSoft", new[] { 880f }, 0.14f);
            }
        }

        static AudioClip Make(string name, float[] tones, float each)
        {
            const int Rate = 22050;
            int per = Mathf.RoundToInt(each * Rate), n = per * tones.Length + Rate / 10;
            var d = new float[n];
            for (int t = 0; t < tones.Length; t++)
                for (int i = 0; i < per * 2 && t * per + i < n; i++)
                {
                    float x = i / (float)Rate;
                    float env = Mathf.Min(1f, i / (0.004f * Rate)) * Mathf.Exp(-x * 9f);       // click-free attack, bell decay
                    d[t * per + i] += 0.35f * env * (Mathf.Sin(2 * Mathf.PI * tones[t] * x) + 0.25f * Mathf.Sin(4 * Mathf.PI * tones[t] * x));
                }
            var c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }
    }
}
