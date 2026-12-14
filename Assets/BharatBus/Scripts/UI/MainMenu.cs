using TMPro;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Main menu screen switcher: Home, Locations, Garage, Settings.
    /// Each screen is a child panel (GameObject) that is shown one at a time.
    /// Wire the buttons' OnClick to ShowHome / ShowLocations / ShowGarage / ShowSettings / Quit.
    /// </summary>
    public class MainMenu : MonoBehaviour
    {
        public GameObject homePanel, locationsPanel, garagePanel, settingsPanel;
        public TMP_Text moneyText, statsText, versionText;

        void Start()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            if (SaveData.Current.graphicsQuality >= 0) QualitySettings.SetQualityLevel(SaveData.Current.graphicsQuality, true);
            AudioListener.volume = SaveData.Current.masterVolume;
            if (versionText) versionText.text = "v" + Application.version + "  ·  Map data © OpenStreetMap contributors";
            ShowHome();
        }

        void Update()
        {
            if (moneyText) moneyText.text = Compat.INR(SaveData.Current.money);
            if (statsText) statsText.text = $"Tickets sold: {SaveData.Current.ticketsSold:N0}   ·   Distance: {SaveData.Current.kmDriven:N0} km";
            if (Input.GetKeyDown(KeyCode.Escape) && !homePanel.activeSelf) ShowHome();
        }

        void Show(GameObject p)
        {
            foreach (var g in new[] { homePanel, locationsPanel, garagePanel, settingsPanel }) if (g) g.SetActive(g == p);
        }

        public void ShowHome() => Show(homePanel);
        public void ShowLocations() => Show(locationsPanel);
        public void ShowGarage() => Show(garagePanel);
        public void ShowSettings() => Show(settingsPanel);

        /// <summary>"Continue" button: jump straight into the last played (and unlocked) map.</summary>
        public void Continue()
        {
            var db = LocationDatabase.Load();
            var loc = db ? db.Get(SaveData.Current.lastLocation) : null;
            if (loc == null || !db.IsUnlocked(loc)) loc = db ? db.locations.Find(l => db.IsUnlocked(l)) : null;
            if (loc != null) SceneLoader.Load(loc.sceneName, loc.displayName);
            else ShowLocations();
        }

        public void Quit()
        {
            SaveData.Save();
            Application.Quit();
        }
    }
}
