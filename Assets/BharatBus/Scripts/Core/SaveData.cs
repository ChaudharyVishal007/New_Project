using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Everything that survives between sessions: money, unlocked locations, settings.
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
        static SaveData _current;

        public static SaveData Current
        {
            get
            {
                if (_current == null) Load();
                return _current;
            }
        }

        public static void Load()
        {
            string json = PlayerPrefs.GetString(Key, "");
            _current = string.IsNullOrEmpty(json) ? new SaveData() : JsonUtility.FromJson<SaveData>(json);
            if (_current == null) _current = new SaveData();
        }

        public static void Save()
        {
            if (_current == null) return;
            PlayerPrefs.SetString(Key, JsonUtility.ToJson(_current));
            PlayerPrefs.Save();
        }

        public static void ResetAll()
        {
            PlayerPrefs.DeleteKey(Key);
            _current = new SaveData();
            Save();
        }
    }
}
