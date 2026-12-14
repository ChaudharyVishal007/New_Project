using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>Settings panel (used in the main menu and the pause menu).</summary>
    public class SettingsMenu : MonoBehaviour
    {
        public TMP_Dropdown qualityDropdown;
        public TMP_Dropdown steeringDropdown;   // Buttons / Tilt / Steering wheel
        public Slider volumeSlider;
        public Toggle minimapToggle;
        public GameObject resetConfirmPanel;

        void OnEnable()
        {
            var s = SaveData.Current;
            if (qualityDropdown)
            {
                qualityDropdown.ClearOptions();
                qualityDropdown.AddOptions(new List<string>(MobileQuality.ProfileNames));   // Low / Medium / High / Ultra
                qualityDropdown.SetValueWithoutNotify(s.graphicsQuality >= 0 && s.graphicsQuality <= 3 ? s.graphicsQuality : (int)MobileQuality.Current);
                qualityDropdown.onValueChanged.RemoveAllListeners();
                qualityDropdown.onValueChanged.AddListener(v => { s.graphicsQuality = v; if (MobileQuality.I) MobileQuality.I.Apply((MobileQuality.Profile)v); });
            }
            if (steeringDropdown)
            {
                steeringDropdown.ClearOptions();
                steeringDropdown.AddOptions(new List<string> { "Buttons", "Tilt phone", "Steering wheel" });
                steeringDropdown.SetValueWithoutNotify(s.steeringMode);
                steeringDropdown.onValueChanged.RemoveAllListeners();
                steeringDropdown.onValueChanged.AddListener(v => { s.steeringMode = v; MobileControlsLayout.RefreshAll(); });
            }
            if (volumeSlider)
            {
                volumeSlider.SetValueWithoutNotify(s.masterVolume);
                volumeSlider.onValueChanged.RemoveAllListeners();
                volumeSlider.onValueChanged.AddListener(v => { s.masterVolume = v; AudioListener.volume = v; });
            }
            if (minimapToggle)
            {
                minimapToggle.SetIsOnWithoutNotify(s.showMinimap);
                minimapToggle.onValueChanged.RemoveAllListeners();
                minimapToggle.onValueChanged.AddListener(v => s.showMinimap = v);
            }
            if (resetConfirmPanel) resetConfirmPanel.SetActive(false);
        }

        void OnDisable() => SaveData.Save();

        public void AskReset() { if (resetConfirmPanel) resetConfirmPanel.SetActive(true); }
        public void CancelReset() { if (resetConfirmPanel) resetConfirmPanel.SetActive(false); }
        public void ConfirmReset() { SaveData.ResetAll(); OnEnable(); }
    }
}
