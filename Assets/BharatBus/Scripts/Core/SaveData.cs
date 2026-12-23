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

        // bus condition per vehicle (P5-03, design/gdd/maintenance.md). Added field: older saves load with no records = new buses.
        [System.Serializable] public class VehicleCondition { public string vehicleId; public float brakes = 100f, tyres = 100f, engine = 100f, damage; public float km; }
        public List<VehicleCondition> conditions = new List<VehicleCondition>();

        /// <summary>The condition record of a vehicle, created (new bus) when missing.</summary>
        public VehicleCondition ConditionOf(string vehicleId)
        {
            if (conditions == null) conditions = new List<VehicleCondition>();
            foreach (var c in conditions) if (c.vehicleId == vehicleId) return c;
            var n = new VehicleCondition { vehicleId = vehicleId }; conditions.Add(n); return n;
        }

        // garage workshop: parts fitted per vehicle. Added field: older saves load with no records = standard buses.
        [System.Serializable] public class VehicleParts { public string vehicleId; public List<string> fitted = new List<string>(); public int ledColour, ledMode = 1; public float ledBrightness = 0.7f; public string paint = "", seat = "", horn = ""; }
        public List<VehicleParts> parts = new List<VehicleParts>();

        /// <summary>The workshop record of a vehicle, created (standard bus) when missing.</summary>
        public VehicleParts PartsOf(string vehicleId)
        {
            if (parts == null) parts = new List<VehicleParts>();
            foreach (var c in parts) if (c.vehicleId == vehicleId) return c;
            var n = new VehicleParts { vehicleId = vehicleId }; parts.Add(n); return n;
        }

        // settings
        public int graphicsQuality = -1;      // graphics profile 0 Low, 1 Medium, 2 High, 3 Ultra; -1 = auto
        /// <summary>UI stage 4: individual graphics overrides on top of the profile (added field: older saves load with
        /// none, i.e. pure profile values). A negative value (or 0 for the frame limit) means "use the profile".</summary>
        [System.Serializable] public class GraphicsOverrides
        {
            public float renderScale = -1f, shadowDistance = -1f;   // 0.5..1.0, metres
            public int msaa = -1, bloom = -1, ssao = -1;             // 1/2/4 samples; 0 off, 1 on
            public float vegetation = -1f;                            // forest density 0.4..1.0
            public int fpsLimit;                                      // 0 = default (60), 30 or 60
            public bool Any => renderScale >= 0 || shadowDistance >= 0 || msaa >= 0 || bloom >= 0 || ssao >= 0 || vegetation >= 0 || fpsLimit > 0;
            public void Clear() { renderScale = shadowDistance = vegetation = -1f; msaa = bloom = ssao = -1; fpsLimit = 0; }
            public GraphicsOverrides Copy() => (GraphicsOverrides)MemberwiseClone();
        }
        public GraphicsOverrides graphics = new GraphicsOverrides();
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
            if (conditions == null) conditions = new List<VehicleCondition>();
            if (parts == null) parts = new List<VehicleParts>();
            parts.RemoveAll(c => c == null || string.IsNullOrEmpty(c.vehicleId));
            foreach (var c in parts)
            {
                if (c.fitted == null) c.fitted = new List<string>();
                c.paint ??= ""; c.seat ??= ""; c.horn ??= "";
                c.ledColour = Mathf.Max(0, c.ledColour); c.ledMode = Mathf.Clamp(c.ledMode, 0, 2);
                c.ledBrightness = float.IsNaN(c.ledBrightness) ? 0.7f : Mathf.Clamp01(c.ledBrightness);
            }
            conditions.RemoveAll(c => c == null || string.IsNullOrEmpty(c.vehicleId));
            foreach (var c in conditions)
            {
                c.brakes = Clamp100(c.brakes, 100f); c.tyres = Clamp100(c.tyres, 100f); c.engine = Clamp100(c.engine, 100f);
                c.damage = Clamp100(c.damage, 0f); c.km = float.IsNaN(c.km) || c.km < 0f ? 0f : c.km;
            }
        }
        static float Clamp100(float v, float ifNaN) => float.IsNaN(v) ? ifNaN : Mathf.Clamp(v, 0f, 100f);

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
