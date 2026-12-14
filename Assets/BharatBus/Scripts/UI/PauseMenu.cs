using UnityEngine;
using UnityEngine.SceneManagement;

namespace BharatBus
{
    /// <summary>Pause panel inside the gameplay scene. Opens with Esc/P or the HUD pause button.</summary>
    public class PauseMenu : MonoBehaviour
    {
        public GameObject panel, settingsPanel;
        public string mainMenuScene = "MainMenu";

        void Start()
        {
            if (panel) panel.SetActive(false);
            if (settingsPanel) settingsPanel.SetActive(false);
            if (BusInput.I) BusInput.I.OnPause += Toggle;
        }

        void OnDestroy() { if (BusInput.I) BusInput.I.OnPause -= Toggle; }

        public void Toggle()
        {
            if (!GameManager.I) return;
            bool p = !GameManager.I.Paused;
            GameManager.I.SetPaused(p);
            if (panel) panel.SetActive(p);
            if (!p && settingsPanel) settingsPanel.SetActive(false);
        }

        public void Resume() { if (GameManager.I && GameManager.I.Paused) Toggle(); }
        public void OpenSettings() { if (settingsPanel) settingsPanel.SetActive(true); }
        public void CloseSettings() { if (settingsPanel) settingsPanel.SetActive(false); }

        public void RestartDuty()
        {
            GameManager.I?.SetPaused(false);
            SceneLoader.Load(SceneManager.GetActiveScene().name, "Restarting duty");
        }

        public void MainMenuButton()
        {
            GameManager.I?.SetPaused(false);
            SceneLoader.Load(mainMenuScene, "Main menu");
        }

        void OnApplicationPause(bool paused)
        {
            // phone call / app switch: pause the game
            if (paused && GameManager.I && !GameManager.I.Paused) Toggle();
        }
    }
}
