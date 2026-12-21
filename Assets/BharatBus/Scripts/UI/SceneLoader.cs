using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using BharatBus.UI;

namespace BharatBus
{
    /// <summary>
    /// Loading screen that survives scene changes. Call <c>SceneLoader.Load("HP_Kangra", "Restarting duty")</c>.
    /// UI stage 8: built in code on the UiKit design system (the scene had no loader, so a reload used to freeze the last
    /// frame). It creates itself after the first scene loads (DontDestroyOnLoad), fades in before the load starts and out
    /// when the new scene is ready (instant with reduced motion), and shows the title, the real load progress and a driving
    /// tip. Tips only describe things the game does. Strings are English and hard-coded (no localisation system yet).
    /// </summary>
    public class SceneLoader : MonoBehaviour
    {
        public static SceneLoader I { get; private set; }

        [TextArea] public string[] tips =
        {
            "In India we drive on the LEFT. Overtake from the right.",
            "On steep descents, stay off the throttle: engine braking and the retarder save your brakes.",
            "Honk before blind hairpin bends in the hills.",
            "Smooth driving earns tips. Sudden braking makes passengers unhappy.",
            "Mist reduces visibility in the valley. Turn on your headlights.",
        };

        CanvasGroup group; Canvas canvas; Text titleText, tipText; Image fill;
        /// <summary>For tests: true while the loading screen covers the game.</summary>
        public bool Showing => group && group.blocksRaycasts;
        /// <summary>For tests: the canvas sort order (above every other screen).</summary>
        public int SortOrder => canvas ? canvas.sortingOrder : 0;
        public bool Loading { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap() { if (!I) new GameObject("SceneLoader").AddComponent<SceneLoader>(); }

        void Awake()
        {
            if (I && I != this) { Destroy(gameObject); return; }
            I = this;
            DontDestroyOnLoad(gameObject);
            Build();
            Set(false);
        }

        public static void Load(string sceneName, string title = "")
        {
            if (!I) { SceneManager.LoadScene(sceneName); return; }
            if (I.Loading) return;
            I.StartCoroutine(I.Run(sceneName, title));
        }

        /// <summary>For tests and screenshots: shows the screen with a title and a progress value, without loading anything.</summary>
        public void Preview(string title, float progress01) { Fill(title, progress01); Set(true); group.alpha = 1f; }
        /// <summary>Hides a <see cref="Preview"/>.</summary>
        public void Hide() { if (!Loading) Set(false); }

        IEnumerator Run(string scene, string title)
        {
            Loading = true;
            Time.timeScale = 1f;
            AudioListener.pause = false;
            SaveData.Save();
            Fill(title, 0f);
            Set(true);
            yield return FadeTo(1f);                       // cover the old scene first
            var op = SceneManager.LoadSceneAsync(scene);
            if (op == null) { Set(false); Loading = false; yield break; }
            while (!op.isDone) { SetProgress(Mathf.Clamp01(op.progress / 0.9f)); yield return null; }
            SetProgress(1f);
            yield return null;                             // let the new scene's Start run under the cover
            yield return FadeTo(0f);
            Set(false);
            Loading = false;
        }

        IEnumerator FadeTo(float target)
        {
            float d = UiTheme.ReducedMotion ? 0f : UiTheme.Current.screenTime, a0 = group.alpha, t0 = Time.unscaledTime;
            while (d > 0f && Time.unscaledTime - t0 < d) { group.alpha = Mathf.Lerp(a0, target, UiFade.Ease((Time.unscaledTime - t0) / d)); yield return null; }
            group.alpha = target;
        }

        void Fill(string title, float progress)
        {
            titleText.text = string.IsNullOrEmpty(title) ? "Loading" : title;
            tipText.text = tips.Length > 0 ? "Tip: " + tips[Random.Range(0, tips.Length)] : "";
            SetProgress(progress);
        }

        void SetProgress(float p) { if (fill) fill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(p), 1f); }

        void Set(bool on)
        {
            if (!group) return;
            if (!on) group.alpha = 0f;
            group.blocksRaycasts = on; group.interactable = on;
            canvas.enabled = on || group.alpha > 0f;
        }

        void Build()
        {
            var th = UiTheme.Current;
            canvas = UiKit.Canvas(transform, "LoadingCanvas", 3000, out var safe);   // above every screen and the UiKit overlay (2000)
            group = canvas.gameObject.AddComponent<CanvasGroup>();
            var ground = UiKit.Panel(canvas.transform, PanelStyle.Ground, "Ground"); UiKit.Fill(ground.rectTransform); ground.raycastTarget = true; ground.transform.SetAsFirstSibling();

            var brand = UiKit.Label(safe, "BHARAT BUS SIMULATOR · KANGRA", TextStyle.Label, th.accent); brand.fontStyle = FontStyle.Bold;
            UiKit.Place(brand.rectTransform, new Vector2(0f, 1f), new Vector2(900, 30), new Vector2(96, -72));

            var col = UiKit.Rect(safe, "Column"); col.anchorMin = col.anchorMax = col.pivot = new Vector2(0f, 0f);
            col.anchoredPosition = new Vector2(96, 96); col.sizeDelta = new Vector2(760, 220);
            UiKit.Column(col, 16, null, TextAnchor.LowerLeft);
            titleText = UiKit.Label(col, "Loading", TextStyle.H1); UiKit.Size(titleText, -1, 52);
            var bar = UiKit.Progress(col, 0f, th.accent, 6f); fill = bar;
            tipText = UiKit.Label(col, "", TextStyle.Body, th.text2, TextAnchor.UpperLeft); UiKit.Size(tipText, -1, 60);
        }
    }
}
