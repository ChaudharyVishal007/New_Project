using System;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Records one trip (P4-03): collisions (fined crashes and resets to the road), seconds above the posted limit plus
    /// tolerance, then on arrival scores it with <see cref="CareerModel"/>. Career drives add XP, the completion bonus,
    /// reputation, the best score and achievements to the save and save it; free drives only get a score.
    /// Leaving before arrival records nothing (a scene reload discards this component).
    /// </summary>
    public class TripRecorder : MonoBehaviour
    {
        public static TripRecorder I { get; private set; }
        /// <summary>The last completed trip in this session (null before the first arrival).</summary>
        public static TripResult Last { get; private set; }
        public static event Action<TripResult> OnTripScored;

        public int Collisions { get; private set; }
        public float SpeedingSeconds { get; private set; }
        public bool Scored { get; private set; }

        BusController bus; GameManager gm;

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; }

        void OnEnable()
        {
            RouteArrival.OnArrived += Arrived;
            MobileDash.OnResetToRoad += CountReset;
        }

        void OnDisable()
        {
            RouteArrival.OnArrived -= Arrived;
            MobileDash.OnResetToRoad -= CountReset;
            if (gm) gm.OnCrash -= CountCrash;
        }

        void Start()
        {
            bus = FindFirstObjectByType<BusController>();
            gm = GameManager.I;
            if (gm) gm.OnCrash += CountCrash;
        }

        void CountCrash(float speed, string what) { if (!Scored) Collisions++; }
        void CountReset() { if (!Scored) Collisions++; }

        void Update()
        {
            if (Scored || !bus) return;
            var nav = NavigationManager.I;
            if (nav && nav.SpeedLimitKmh > 0 && bus.SpeedKmh > nav.SpeedLimitKmh + CareerModel.Config.speedingToleranceKmh)
                SpeedingSeconds += Time.deltaTime;   // 0 while paused
        }

        void Arrived(RouteArrival a)
        {
            if (Scored) return;
            Scored = true;
            var pm = PassengerManager.Player;
            var facts = new TripFacts
            {
                comfortAvg = pm ? pm.TripComfortAvg : 100f,
                collisions = Collisions, stopsServed = a.StopsServed, stopsTotal = a.StopsTotal, speedingSeconds = SpeedingSeconds, routeLengthM = a.routeLengthM,
            };
            Last = Apply(facts, ShiftPlan.Current, ShiftPlan.CareerMode, SaveData.Current);
            if (Last.career)
            {
                if (gm) gm.AddMoney(Last.bonus, "bonus"); else SaveData.Current.money += Last.bonus;
                SaveData.Save();
                if (gm && Last.LevelUp) gm.Message($"Level {Last.levelAfter}: {CareerModel.Title(Last.levelAfter)}! New shifts unlocked", MsgKind.Good);
            }
            OnTripScored?.Invoke(Last);
        }

        /// <summary>Scores a trip and, for a career drive, applies XP, reputation, best score, trip count and achievements
        /// to <paramref name="save"/> (the bonus is paid by the caller through GameManager). Pure apart from the save.</summary>
        public static TripResult Apply(TripFacts f, ShiftPlan plan, bool career, SaveData save)
        {
            var r = new TripResult { shiftId = plan.id, shiftTitle = plan.title, career = career };
            CareerModel.Parts(f, out r.comfort, out r.safety, out r.service, out r.lawful);
            r.score = CareerModel.Score(f); r.stars = CareerModel.Stars(r.score);
            r.repBefore = r.repAfter = save.reputation;
            r.levelBefore = r.levelAfter = CareerModel.LevelFor(save.careerXp); r.xpTotal = save.careerXp;
            if (!career) return r;

            float lf = CareerModel.LengthFactor(f.routeLengthM);   // P5-05: short routes earn less
            r.xp = CareerModel.Xp(r.score, plan, lf);
            r.bonus = CareerModel.Bonus(r.score, r.levelBefore, lf);
            save.careerXp += r.xp; r.xpTotal = save.careerXp;
            r.levelAfter = CareerModel.LevelFor(save.careerXp);
            save.reputation = r.repAfter = CareerModel.Reputation(save.reputation, r.score);
            save.tripsCompleted++;
            var best = save.bestScores.Find(b => b.shiftId == plan.id);
            r.bestBefore = best?.score ?? -1;
            if (best == null) save.bestScores.Add(new SaveData.BestScore { shiftId = plan.id, score = r.score });
            else best.score = Mathf.Max(best.score, r.score);
            foreach (var id in CareerModel.Earned(f, plan, r.score, save.kmDriven, r.levelAfter))
                if (!save.achievements.Contains(id)) { save.achievements.Add(id); r.newAchievements.Add(id); }
            return r;
        }
    }
}
