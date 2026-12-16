using System;
using UnityEngine;

namespace BharatBus
{
    public enum MsgKind { Info, Good, Warn, Bad }

    /// <summary>
    /// One per gameplay scene. Holds the money, comfort and damage values and broadcasts
    /// messages to the HUD. Put it on an empty GameObject called "GameManager".
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager I { get; private set; }

        [Header("Current location (set by the scene)")]
        public string locationId = "hp_kangra";

        [Header("Runtime values")]
        [Range(0, 100)] public float comfort = 100f;
        [Range(0, 100)] public float damage = 0f;

        [Header("Penalties")]
        public int repairCost = 1500;

        public int Money => SaveData.Current.money;
        public bool Paused { get; private set; }

        public event Action<int, string> OnMoneyChanged;      // delta, reason
        public event Action<string, MsgKind> OnMessage;
        public event Action<bool> OnPauseChanged;
        /// <summary>A crash that was fined (not within the cooldown of the previous one): impact speed, what was hit. P4-03.</summary>
        public event Action<float, string> OnCrash;

        float hitCooldown;

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this;
            SaveData.Current.lastLocation = locationId;
            Time.timeScale = 1f;
        }

        void OnDestroy() { if (I == this) I = null; }

        void OnApplicationPause(bool paused) { if (paused) SaveData.Save(); }
        void OnApplicationQuit() { SaveData.Save(); }

        void Update() { hitCooldown -= Time.deltaTime; }

        public void AddMoney(int delta, string reason = "")
        {
            SaveData.Current.money += delta;
            OnMoneyChanged?.Invoke(delta, reason);
        }

        public void Message(string text, MsgKind kind = MsgKind.Info) => OnMessage?.Invoke(text, kind);

        /// <summary>Called by the bus on any hard impact.</summary>
        public void ReportCrash(float impactSpeed, string what)
        {
            if (hitCooldown > 0f || impactSpeed < 1.5f) return;
            hitCooldown = 1.5f;
            int fine = Mathf.RoundToInt(80 + impactSpeed * 35);
            AddMoney(-fine, "fine");
            damage = Mathf.Min(100f, damage + impactSpeed * 1.6f);
            comfort = Mathf.Max(0f, comfort - 15f);
            Message($"{what}! Fine {Compat.INR(fine)}", MsgKind.Bad);
            OnCrash?.Invoke(impactSpeed, what);
            if (damage >= 100f)
            {
                AddMoney(-repairCost, "repair");
                damage = 25f;
                Message($"Bus breakdown! Mechanic repair -{Compat.INR(repairCost)}", MsgKind.Bad);
            }
        }

        public void SetPaused(bool p)
        {
            Paused = p;
            Time.timeScale = p ? 0f : 1f;
            AudioListener.pause = p;
            OnPauseChanged?.Invoke(p);
            if (p) SaveData.Save();
        }
    }
}
