using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// All playable maps. Version 1 ships with only Kangra (Himachal Pradesh) playable;
    /// every other location is listed as "Coming soon" so players see what is planned.
    /// To release a new map later: build its scene, add it to Build Settings, then untick
    /// comingSoon (and optionally set an unlock price).
    ///
    /// Create the asset with menu: Bharat Bus > Create Location Database.
    /// It must live in a "Resources" folder named "LocationDatabase".
    /// </summary>
    [CreateAssetMenu(menuName = "Bharat Bus/Location Database", fileName = "LocationDatabase")]
    public class LocationDatabase : ScriptableObject
    {
        [System.Serializable]
        public class Location
        {
            public string id = "hp_kangra";
            public string displayName = "Kangra";
            public string hindiName = "कांगड़ा";
            public string state = "Himachal Pradesh";
            public string sceneName = "HP_Kangra";
            [TextArea] public string description = "Dharamshala – Kangra – Palampur – Baijnath";
            public Sprite thumbnail;
            public bool unlockedByDefault;
            [Tooltip("Shown locked with a 'Coming soon' badge and cannot be unlocked yet.")]
            public bool comingSoon = true;
            public int unlockPrice = 0;
            public int difficulty = 2;  // 1-5, hill routes are harder
        }

        public List<Location> locations = new List<Location>();

        static LocationDatabase cached;
        public static LocationDatabase Load()
        {
            if (!cached) cached = Resources.Load<LocationDatabase>("LocationDatabase");
            if (!cached) Debug.LogError("LocationDatabase asset not found in a Resources folder. Use Bharat Bus > Create Location Database.");
            return cached;
        }

        public Location Get(string id) => locations.Find(l => l.id == id);

        public bool IsUnlocked(Location l) =>
            !l.comingSoon && (l.unlockedByDefault || SaveData.Current.unlockedLocations.Contains(l.id));

        public enum UnlockResult { Ok, ComingSoon, NotEnoughMoney, AlreadyUnlocked }

        public UnlockResult TryUnlock(Location l)
        {
            if (l.comingSoon) return UnlockResult.ComingSoon;
            if (IsUnlocked(l)) return UnlockResult.AlreadyUnlocked;
            if (SaveData.Current.money < l.unlockPrice) return UnlockResult.NotEnoughMoney;
            SaveData.Current.money -= l.unlockPrice;
            SaveData.Current.unlockedLocations.Add(l.id);
            SaveData.Save();
            return UnlockResult.Ok;
        }

        /// <summary>States in display order, Himachal first.</summary>
        public List<string> States()
        {
            var list = new List<string>();
            foreach (var l in locations) if (!list.Contains(l.state)) list.Add(l.state);
            return list;
        }
    }
}
