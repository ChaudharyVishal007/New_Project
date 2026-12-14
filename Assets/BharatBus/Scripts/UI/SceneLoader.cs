using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// Loading screen that survives scene changes. Put it on a Canvas (sort order 100) in the
    /// MainMenu scene; it marks itself DontDestroyOnLoad. Call SceneLoader.Load("HP_Kangra").
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        public static SceneLoader I { get; private set; }

        public CanvasGroup group;
        public Slider progressBar;
        public TMP_Text titleText, tipText;
        [TextArea] public string[] tips =
        {
            "In India we drive on the LEFT. Overtake from the right.",
            "On steep descents, stay off the throttle — engine braking saves your brakes.",
            "Honk before blind hairpin bends in the hills.",
            "Smooth driving earns tips. Sudden braking makes passengers unhappy.",
            "Cows and monkeys move when you honk. Be patient!",
            "Mist reduces visibility in the valley. Turn on your headlights.",
        };

        void Awake()
        {
            if (I) { Destroy(gameObject); return; }
            I = this;
            DontDestroyOnLoad(gameObject);
            Show(false);
        }

        public static void Load(string sceneName, string title = "")
        {
            if (!I) { SceneManager.LoadScene(sceneName); return; }
            I.StartCoroutine(I.Run(sceneName, title));
        }

        IEnumerator Run(string scene, string title)
        {
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SaveData.Save();
            if (titleText) titleText.text = title;
            if (tipText && tips.Length > 0) tipText.text = tips[Random.Range(0, tips.Length)];
            Show(true);
            var op = SceneManager.LoadSceneAsync(scene);
            if (op == null) { Show(false); yield break; }
            while (!op.isDone)
            {
                if (progressBar) progressBar.value = Mathf.Clamp01(op.progress / 0.9f);
                yield return null;
            }
            yield return null;
            Show(false);
        }

        void Show(bool on)
        {
            if (!group) return;
            group.alpha = on ? 1 : 0;
            group.blocksRaycasts = on;
        }
    }
}
