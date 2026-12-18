using System;
using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>Tuning for the career (design/gdd/career.md §7). Every value is an APPROXIMATION to check in playtests.</summary>
    [Serializable]
    public class CareerConfig
    {
        [Header("Trip score weights (sum 1)")]
        public float wComfort = 0.35f, wSafety = 0.30f, wService = 0.25f, wLawful = 0.10f;
        public float collisionPenalty = 25f;
        [Tooltip("km/h over the posted limit before speeding counts, and score points lost per second of it")]
        public float speedingToleranceKmh = 10f, speedingPerSecond = 2f;
        public int[] starThresholds = { 40, 60, 75, 90 };   // 2, 3, 4, 5 stars
        [Header("XP")]
        public int xpMinimum = 25;
        [Tooltip("P5-05: XP and bonus × clamp(route km / referenceRouteKm, lengthFactorMin, 1) (design/gdd/career.md)")]
        public float referenceRouteKm = 18.2f, lengthFactorMin = 0.4f;
        public float rainMul = 1.2f, nightMul = 1.2f, mistMul = 1.3f, peakMul = 1.1f, mulCap = 1.6f;
        public int[] levelXp = { 0, 150, 400, 750, 1150 };
        public string[] levelTitles = { "New driver", "Local route", "Experienced", "Professional", "Expert" };
        [Header("Money and reputation")]
        public float[] payRate = { 1f, 1.1f, 1.2f, 1.35f, 1.5f };
        public float bonusPerPoint = 5f;
        public float repStart = 50f, repRate = 0.25f, repPivot = 60f;
        public float crowdMin = 0.8f, crowdMax = 1.2f;
    }

    /// <summary>What happened on one trip (inputs to the score).</summary>
    public struct TripFacts
    {
        public float comfortAvg;          // 0..100; 100 when nobody travelled
        public int collisions;            // counted crashes + resets to the road
        public int stopsServed, stopsTotal;
        public float speedingSeconds;     // above limit + tolerance
        public float routeLengthM;        // length of the route driven (0 = the reference route)
    }

    /// <summary>The outcome of a completed trip.</summary>
    [Serializable]
    public class TripResult
    {
        public string shiftId, shiftTitle; public bool career;
        public int score, stars, xp, bonus; public float comfort, safety, service, lawful;
        public float repBefore, repAfter; public int levelBefore, levelAfter, xpTotal;
        /// <summary>The best career score on this shift before this trip (-1: first time).</summary>
        public int bestBefore = -1;
        public List<string> newAchievements = new List<string>();
        public bool LevelUp => levelAfter > levelBefore;
        public bool NewBest => career && score > bestBefore;
    }

    /// <summary>
    /// The career formulas of design/gdd/career.md §4 as pure functions (no Unity objects), so they can be tested with
    /// fixed inputs. <see cref="TripRecorder"/> collects the facts and applies the result to the save.
    /// </summary>
    public static class CareerModel
    {
        public static CareerConfig Config = new CareerConfig();

        public static void Parts(TripFacts f, out float comfort, out float safety, out float service, out float lawful)
        {
            var c = Config;
            comfort = Mathf.Clamp(f.comfortAvg, 0f, 100f);
            safety = Mathf.Max(0f, 100f - c.collisionPenalty * f.collisions);
            service = f.stopsTotal > 0 ? 100f * Mathf.Clamp01((float)f.stopsServed / f.stopsTotal) : 100f;
            lawful = Mathf.Max(0f, 100f - c.speedingPerSecond * f.speedingSeconds);
        }

        public static int Score(TripFacts f)
        {
            var c = Config; Parts(f, out float a, out float b, out float s, out float l);
            return Mathf.Clamp(Mathf.RoundToInt(c.wComfort * a + c.wSafety * b + c.wService * s + c.wLawful * l), 0, 100);
        }

        public static int Stars(int score)
        {
            int st = 1; foreach (int t in Config.starThresholds) if (score >= t) st++;
            return st;
        }

        public static float Multiplier(ShiftPlan p)
        {
            var c = Config; float m = 1f;
            if (p.weather == DayNightWeather.Weather.Rain) m *= c.rainMul;
            if (p.weather == DayNightWeather.Weather.Mist) m *= c.mistMul;
            if (p.Night) m *= c.nightMul;
            if (p.peakCrowds) m *= c.peakMul;
            return Mathf.Min(m, c.mulCap);
        }

        /// <summary>Route length factor (P5-05): 1 for the 18.2 km reference route and longer, down to lengthFactorMin.</summary>
        public static float LengthFactor(float routeLengthM) =>
            routeLengthM <= 0f ? 1f : Mathf.Clamp(routeLengthM / 1000f / Config.referenceRouteKm, Config.lengthFactorMin, 1f);

        public static int Xp(int score, ShiftPlan p, float lengthFactor = 1f) => Mathf.Max(Config.xpMinimum, Mathf.RoundToInt(score * Multiplier(p) * lengthFactor));

        /// <summary>Level 1..5 for a total XP.</summary>
        public static int LevelFor(int xp)
        {
            int lv = 1; for (int i = 1; i < Config.levelXp.Length; i++) if (xp >= Config.levelXp[i]) lv = i + 1;
            return lv;
        }

        /// <summary>XP progress inside the current level: 0..1 (1 at the top level).</summary>
        public static float LevelProgress(int xp)
        {
            int lv = LevelFor(xp); var t = Config.levelXp;
            if (lv >= t.Length) return 1f;
            return Mathf.Clamp01((float)(xp - t[lv - 1]) / (t[lv] - t[lv - 1]));
        }

        /// <summary>XP needed for the next level (0 at the top level).</summary>
        public static int XpToNext(int xp) { int lv = LevelFor(xp); return lv >= Config.levelXp.Length ? 0 : Config.levelXp[lv] - xp; }

        public static string AchievementName(string id) { foreach (var a in Achievements) if (a.id == id) return a.name; return id; }

        public static string Title(int level) => Config.levelTitles[Mathf.Clamp(level, 1, Config.levelTitles.Length) - 1];

        public static int Bonus(int score, int level, float lengthFactor = 1f)
        {
            float pay = Config.payRate[Mathf.Clamp(level, 1, Config.payRate.Length) - 1];
            return Mathf.RoundToInt(Config.bonusPerPoint * score * pay * lengthFactor / 5f) * 5;
        }

        public static float Reputation(float rep, int score) => Mathf.Clamp(rep + Config.repRate * (score - Config.repPivot), 0f, 100f);

        public static string ReputationWord(float rep) => rep < 20 ? "Poor" : rep < 40 ? "Fair" : rep < 60 ? "Good" : rep < 80 ? "Respected" : "Trusted";

        public static float CrowdScale(float rep) => Mathf.Lerp(Config.crowdMin, Config.crowdMax, Mathf.Clamp01(rep / 100f));

        /// <summary>Achievement ids (GDD §3.6) and their names.</summary>
        public static readonly (string id, string name)[] Achievements =
        {
            ("first_trip", "First trip"), ("five_star", "Five-star trip"), ("clean_trip", "Clean trip"), ("all_stops", "Every stop served"),
            ("smooth", "Smooth driver (comfort 90+)"), ("night", "Night trip"), ("rain", "Rain trip"), ("mist", "Mist trip"),
            ("km100", "100 km driven"), ("expert", "Reached level 5"),
        };

        /// <summary>Achievements earned by this trip (ids), given the facts, plan, score, total km and new level.</summary>
        public static List<string> Earned(TripFacts f, ShiftPlan p, int score, float kmDriven, int level)
        {
            var l = new List<string> { "first_trip" };
            if (Stars(score) == 5) l.Add("five_star");
            if (f.collisions == 0) l.Add("clean_trip");
            if (f.stopsTotal > 0 && f.stopsServed >= f.stopsTotal) l.Add("all_stops");
            if (f.comfortAvg >= 90f) l.Add("smooth");
            if (p.Night) l.Add("night");
            if (p.weather == DayNightWeather.Weather.Rain) l.Add("rain");
            if (p.weather == DayNightWeather.Weather.Mist) l.Add("mist");
            if (kmDriven >= 100f) l.Add("km100");
            if (level >= 5) l.Add("expert");
            return l;
        }
    }
}
