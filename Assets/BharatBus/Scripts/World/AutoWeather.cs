using System;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Which weather is likely in Dharamshala in a given month (offline, from the phone's calendar). Pure functions, no scene.
    /// APPROXIMATION: <see cref="RainyDays"/> are published monthly averages of rainy days (Wikipedia, "Climate of Himachal
    /// Pradesh", Dharamshala 1991-2020; other sources differ, e.g. 14 instead of 22 for July; the 1971-2000 IMD values for
    /// January-March are close). The mist shares and the length of a spell are estimates for the game, not measurements.
    /// No snow (user decision 2026-12-23).
    /// </summary>
    public static class WeatherCalendar
    {
        /// <summary>Average rainy days per month, January first.</summary>
        public static readonly float[] RainyDays = { 4.5f, 6.2f, 6.1f, 5.1f, 4.8f, 10.7f, 22f, 23f, 13.9f, 2.6f, 1.2f, 2.2f };
        /// <summary>Estimated chance of mist in the early morning, January first: winter mornings and the monsoon.</summary>
        public static readonly float[] MorningMist = { 0.35f, 0.25f, 0.12f, 0.05f, 0.04f, 0.10f, 0.30f, 0.32f, 0.18f, 0.08f, 0.18f, 0.35f };
        /// <summary>It does not rain all day on a rainy day: share of a rainy day that is wet (estimate).</summary>
        public const float WetShareOfRainyDay = 0.6f;
        /// <summary>Game choice, not climate: even a dry month has some rain, so the weather does change on a long drive.</summary>
        public const float LeastRain = 0.08f;

        /// <summary>Chance (0..1) that a spell is rain in this month (1-12).</summary>
        public static float RainChance(int month)
        {
            int m = Mathf.Clamp(month, 1, 12);
            return Mathf.Max(LeastRain, RainyDays[m - 1] / DateTime.DaysInMonth(2025, m) * WetShareOfRainyDay);
        }

        /// <summary>Chance (0..1) that a spell is mist: strongest from 4 to 9, a fifth of that around midday, half at night.</summary>
        public static float MistChance(int month, float hour)
        {
            float k = hour >= 4f && hour < 9.5f ? 1f : hour >= 9.5f && hour < 17.5f ? 0.2f : 0.5f;
            return MorningMist[Mathf.Clamp(month, 1, 12) - 1] * k;
        }

        /// <summary>The weather for a roll in 0..1: rain first, then mist, the rest clear.</summary>
        public static DayNightWeather.Weather Pick(int month, float hour, float roll)
        {
            float rain = RainChance(month), mist = MistChance(month, hour);
            return roll < rain ? DayNightWeather.Weather.Rain : roll < rain + mist ? DayNightWeather.Weather.Mist : DayNightWeather.Weather.Clear;
        }

        /// <summary>How long a spell lasts (seconds of driving) for a roll in 0..1. Rain lasts longer in the monsoon.</summary>
        public static float SpellSeconds(DayNightWeather.Weather w, int month, float roll)
        {
            bool monsoon = month >= 7 && month <= 9;
            Vector2 minutes = w == DayNightWeather.Weather.Rain ? (monsoon ? new Vector2(5f, 10f) : new Vector2(3f, 6f))
                            : w == DayNightWeather.Weather.Mist ? new Vector2(3f, 7f) : new Vector2(4f, 9f);
            return Mathf.Lerp(minutes.x, minutes.y, Mathf.Clamp01(roll)) * 60f;
        }
    }

    /// <summary>
    /// Changes the weather by itself while driving; there is no setting for it. Added by <see cref="DayNightWeather"/>.
    /// Does nothing while the weather is held: duties that are about rain or mist (their XP depends on it) and tests.
    /// Runs on game time, so the weather waits while the game is paused.
    /// </summary>
    public class AutoWeather : MonoBehaviour
    {
        /// <summary>Seconds a change takes from the first clouds to the full weather.</summary>
        public float driftSeconds = 75f;
        /// <summary>Seconds of driving left in the present spell.</summary>
        public float SpellLeft { get; private set; }
        /// <summary>Overrides the calendar month (1-12) for tests and captures; 0 = the device's calendar.</summary>
        public static int MonthOverride;
        public static int Month => MonthOverride > 0 ? MonthOverride : DateTime.Now.Month;

        System.Random random = new System.Random();
        DayNightWeather sky; bool begun;

        /// <summary>Same sequence every time, for tests.</summary>
        public void Seed(int seed) { random = new System.Random(seed); }

        /// <summary>Ends the present spell now: the next Update picks the following weather.</summary>
        public void EndSpell() => SpellLeft = 0f;

        void Update()
        {
            if (!sky) sky = DayNightWeather.I;
            if (!sky || sky.Held) return;
            if (!begun) { begun = true; Next(true); return; }
            SpellLeft -= Time.deltaTime;
            if (SpellLeft <= 0f) Next(false);
        }

        void Next(bool instant)
        {
            int month = Month;
            var w = WeatherCalendar.Pick(month, sky.hour, (float)random.NextDouble());
            SpellLeft = WeatherCalendar.SpellSeconds(w, month, (float)random.NextDouble());
            if (instant) sky.StartWith(w);
            else { sky.DriftTo(w, driftSeconds); if (w != sky.weather) SpellLeft += driftSeconds; }
        }
    }
}
