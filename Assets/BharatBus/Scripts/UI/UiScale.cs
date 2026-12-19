using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// UI text size and touch-button size (P6-05, design/gdd/accessibility.md §3.1–3.2), per device (PlayerPrefs, not
    /// SaveData). Every screen-space <see cref="CanvasScaler"/> gets its reference resolution divided by the scale (or its
    /// scale factor multiplied, for constant-pixel canvases); the touch-controls canvas (<see cref="TouchCanvasName"/>)
    /// uses the touch scale, every other canvas the text scale. Each scaler's original values are remembered, so
    /// applying again never compounds. A hidden helper object re-applies on scene load and once a second for canvases
    /// built later (one scene query per second).
    /// Usage: <c>UiScale.SetText(1.25f);</c>  <c>UiScale.SetTouch(1.5f);</c>
    /// </summary>
    public static class UiScale
    {
        public const string TextPref = "bharatbus_ui_text_scale", TouchPref = "bharatbus_ui_touch_scale", TouchCanvasName = "MobileUI";
        public static readonly float[] Steps = { 1f, 1.25f, 1.5f };

        public static float Text => PlayerPrefs.GetFloat(TextPref, 1f);
        public static float Touch => PlayerPrefs.GetFloat(TouchPref, 1f);

        public static void SetText(float s) { PlayerPrefs.SetFloat(TextPref, Snap(s)); PlayerPrefs.Save(); Apply(); }
        public static void SetTouch(float s) { PlayerPrefs.SetFloat(TouchPref, Snap(s)); PlayerPrefs.Save(); Apply(); }

        static float Snap(float s) { float best = 1f; foreach (var v in Steps) if (Mathf.Abs(v - s) < Mathf.Abs(best - s)) best = v; return best; }

        struct Base { public Vector2 reference; public float factor; public float applied; }
        static readonly Dictionary<CanvasScaler, Base> bases = new Dictionary<CanvasScaler, Base>();
        static readonly List<CanvasScaler> dead = new List<CanvasScaler>();

        /// <summary>Applies the current scales to every canvas scaler (new ones are registered on the way).</summary>
        public static void Apply()
        {
            float text = Text, touch = Touch;
            foreach (var sc in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var c = sc.GetComponent<Canvas>(); if (!c || !c.isRootCanvas || c.renderMode == RenderMode.WorldSpace) continue;
                if (!bases.TryGetValue(sc, out var b)) b = new Base { reference = sc.referenceResolution, factor = sc.scaleFactor, applied = 1f };
                float s = sc.name == TouchCanvasName ? touch : text;
                if (Mathf.Approximately(b.applied, s) && bases.ContainsKey(sc)) continue;
                if (sc.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize) sc.referenceResolution = b.reference / s;
                else if (sc.uiScaleMode == CanvasScaler.ScaleMode.ConstantPixelSize) sc.scaleFactor = b.factor * s;
                b.applied = s; bases[sc] = b;
            }
            dead.Clear(); foreach (var kv in bases) if (!kv.Key) dead.Add(kv.Key);
            foreach (var d in dead) bases.Remove(d);
            deadKeep.Clear(); foreach (var kv in keep) if (!kv.Key) deadKeep.Add(kv.Key);
            foreach (var d in deadKeep) keep.Remove(d);
            foreach (var kv in keep) ApplyKeep(kv.Key);
            deadBeside.Clear(); foreach (var kv in beside) if (!kv.Key) deadBeside.Add(kv.Key);
            foreach (var d in deadBeside) beside.Remove(d);
            foreach (var kv in beside) ApplyBeside(kv.Key);
        }

        static readonly Dictionary<RectTransform, Vector2> keep = new Dictionary<RectTransform, Vector2>();
        static readonly List<RectTransform> deadKeep = new List<RectTransform>();

        /// <summary>
        /// Keeps a HUD element at its 100 % size and place whatever the text scale (the short top-right HUD buttons: at
        /// larger sizes they would run into the navigation banner). Call after placing it, with its final anchoredPosition.
        /// </summary>
        public static void KeepSize(RectTransform rt) { if (!rt) return; keep[rt] = rt.anchoredPosition; ApplyKeep(rt); }

        static void ApplyKeep(RectTransform rt)
        {
            var sc = rt.GetComponentInParent<CanvasScaler>(); float s = sc ? AppliedTo(sc) : 1f;
            rt.localScale = Vector3.one / s; rt.anchoredPosition = keep[rt] / s;
        }

        struct Beside { public Vector2 pos; public float row, left, max; }
        static readonly Dictionary<RectTransform, Beside> beside = new Dictionary<RectTransform, Beside>();
        static readonly List<RectTransform> deadBeside = new List<RectTransform>();

        /// <summary>
        /// A top-centre HUD card (the navigation maneuver card) next to the kept-size top-right button row: its scale is
        /// capped at <paramref name="maxScale"/>, and it slides left just enough to clear a row <paramref name="rowRef"/>
        /// reference units wide (1080-high reference), never over the top-left HUD block (<paramref name="leftRef"/> units
        /// wide at 100 %, which grows with the text scale). Call after placing it (pivot at its top centre).
        /// </summary>
        public static void FitBesideRow(RectTransform card, float rowRef, float leftRef, float maxScale = 1.25f)
        { if (!card) return; beside[card] = new Beside { pos = card.anchoredPosition, row = rowRef, left = leftRef, max = maxScale }; ApplyBeside(card); }

        /// <summary>The horizontal shift applied to a card by <see cref="FitBesideRow"/> (canvas units), for tests.</summary>
        public static float BesideShift(RectTransform card) => card && beside.TryGetValue(card, out var b) ? card.anchoredPosition.x - b.pos.x : 0f;

        static void ApplyBeside(RectTransform card)
        {
            var b = beside[card];
            var sc = card.GetComponentInParent<CanvasScaler>(); float s = sc ? AppliedTo(sc) : 1f;
            float cap = Mathf.Min(1f, b.max / s); card.localScale = Vector3.one * cap;
            var canvasRt = (RectTransform)card.GetComponentInParent<Canvas>().rootCanvas.transform;
            float W = canvasRt.rect.width, f = canvasRt.rect.height > 1f ? Screen.height / canvasRt.rect.height : 1f, px = Screen.height / 1080f;
            float cardW = card.rect.width * cap, centre = W * 0.5f + b.pos.x;
            float rowLeft = (Screen.width - b.row * px) / f, leftEdge = b.left * s * px / f, margin = 12f * px / f;
            float shift = Mathf.Min(0f, rowLeft - margin - (centre + cardW * 0.5f));
            shift = Mathf.Max(shift, leftEdge + margin + cardW * 0.5f - centre);
            card.anchoredPosition = b.pos + new Vector2(shift, 0f);
        }

        /// <summary>The scale applied to a scaler (1 if never applied), for tests.</summary>
        public static float AppliedTo(CanvasScaler sc) => sc && bases.TryGetValue(sc, out var b) ? b.applied : 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var go = new GameObject("UiScale") { hideFlags = HideFlags.HideInHierarchy };
            Object.DontDestroyOnLoad(go); go.AddComponent<Runner>();
        }

        class Runner : MonoBehaviour
        {
            float next;
            void OnEnable() { SceneManager.sceneLoaded += Loaded; }
            void OnDisable() { SceneManager.sceneLoaded -= Loaded; }
            void Loaded(Scene s, LoadSceneMode m) { next = 0f; }
            void Update()
            {
                if (Time.unscaledTime < next) return;
                next = Time.unscaledTime + 1f;
                Apply();
            }
        }
    }
}
