using UnityEngine;

namespace BharatBus.UI
{
    /// <summary>
    /// Keeps a full-screen RectTransform inside <see cref="Screen.safeArea"/> (camera cut-outs, rounded corners, gesture
    /// bars). Put every interactive or text element of a screen-space canvas under it; backgrounds that should bleed to
    /// the screen edge stay outside. Re-applies only when the safe area or the screen size changes.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeAreaFitter : MonoBehaviour
    {
        Rect applied = new Rect(-1, -1, -1, -1); Vector2Int screen;

        /// <summary>Simulated safe area for Editor tests (pixels); null = the device's real one.</summary>
        public static Rect? Simulated;

        void OnEnable() { applied = new Rect(-1, -1, -1, -1); Apply(); }
        void Update() => Apply();

        void Apply()
        {
            var sa = Simulated ?? Screen.safeArea; var sz = new Vector2Int(Screen.width, Screen.height);
            if (sa == applied && sz == screen) return;
            applied = sa; screen = sz;
            var (min, max) = Anchors(sa, sz);
            var r = (RectTransform)transform; r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero;
        }

        /// <summary>Anchors (0..1) of a safe rect in a screen of the given size; the whole screen when the input is invalid.</summary>
        public static (Vector2 min, Vector2 max) Anchors(Rect safe, Vector2Int screen)
        {
            if (screen.x <= 0 || screen.y <= 0 || safe.width <= 0 || safe.height <= 0) return (Vector2.zero, Vector2.one);
            var min = new Vector2(Mathf.Clamp01(safe.xMin / screen.x), Mathf.Clamp01(safe.yMin / screen.y));
            var max = new Vector2(Mathf.Clamp01(safe.xMax / screen.x), Mathf.Clamp01(safe.yMax / screen.y));
            return max.x <= min.x || max.y <= min.y ? (Vector2.zero, Vector2.one) : (min, max);
        }
    }
}
