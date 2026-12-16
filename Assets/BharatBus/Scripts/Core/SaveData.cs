using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Everything that survives between sessions: money, career progress, unlocked locations, settings.
    /// Stored as JSON in PlayerPrefs (works offline on Android, iOS and PC).
    /// </summary>
    [System.Serializable]
    public class SaveData
    {
        public int money = 1000;
        public int ticketsSold;
        public float kmDriven;
        public List<string> unlockedLocations = new List<string>();
        public string lastLocation = "";
        public int selectedLivery;
        public string selectedVehicleId = "hrtc_himsuta";   // B5: built-in bus or an imported .vehiclemod id (unknown ids fall back to the built-in bus)

        // career (P4-03, design/gdd/career.md). Added fields only: a save written before them loads with these defaults.
        public int careerXp;
        public float reputation = 50f;
        public int tripsCompleted;
        [System.Serializable] public class BestScore { public string shiftId; public int score; }
        public List<BestScore> bestScores = new List<BestScore>();
        public List<string> achievements = new List<string>();

        // settings
        public int graphicsQuality = -1;      // graphics profile 0 Low, 1 Medium, 2 High, 3 Ultra; -1 = auto
        public float masterVolume = 0.8f;
        public float busVolume = 1f, environmentVolume = 1f, uiVolume = 1f, musicVolume = 0.7f;   // audio categories
        public int steeringMode;               // 0 buttons, 1 tilt, 2 steering wheel slider
        public bool kmhUnits = true;
        public bool showMinimap = true;
        public bool navNorthUp = false;        // navigation map orientation (default heading-up)
        public bool navVoice = true;           // navigation cues on/off

        const string Key = "bharatbus_save_v1";
        /// <summary>The previous good save, kept so a damaged save can be recovered (P4-03).</summary>
        const string BackupKey = "bharatbus_save_v1_backup";
        static SaveData _current;

        public static SaveData Current
        {
            get
            {
                if (_current == null) Load();
                return _current;
            }
        }

        /// <summary>True when the last Load had to fall back to the backup (or to a new save) because the main save was damaged.</summary>
        public static bool LoadedFromBackup { get; private set; }

        public static void Load()
        {
            LoadedFromBackup = false;
            string json = PlayerPrefs.GetString(Key, "");
            _current = string.IsNullOrEmpty(json) ? new SaveData() : Parse(json);
            if (_current == null)
            {
                LoadedFromBackup = true;
                Debug.LogWarning("SaveData: the save could not be read; using the backup copy");
                _current = Parse(PlayerPrefs.GetString(BackupKey, "")) ?? new SaveData();
            }
            _current.Sanitize();
        }

        static SaveData Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try { return JsonUtility.FromJson<SaveData>(json); } catch (System.Exception) { return null; }
        }

        /// <summary>Keeps loaded values in range (an edited or damaged save must not break the game).</summary>
        void Sanitize()
        {
            careerXp = Mathf.Max(0, careerXp); tripsCompleted = Mathf.Max(0, tripsCompleted);
            reputation = float.IsNaN(reputation) ? 50f : Mathf.Clamp(reputation, 0f, 100f);
            if (bestScores == null) bestScores = new List<BestScore>();
            if (achievements == null) achievements = new List<string>();
            if (unlockedLocations == null) unlockedLocations = new List<string>();
        }

        public static void Save()
        {
            if (_current == null) return;
            string previous = PlayerPrefs.GetString(Key, "");
            if (Parse(previous) != null) PlayerPrefs.SetString(BackupKey, previous);   // keep the last good save
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(_current));
            PlayerPrefs.Save();
        }

        public static void ResetAll()
        {
            PlayerPrefs.DeleteKey(Key); PlayerPrefs.DeleteKey(BackupKey);
            _current = new SaveData();
            Save();
        }
    }
}
