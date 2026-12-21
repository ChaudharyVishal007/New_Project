using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// Compact touch-screen dashboard: speed, gear, RPM bar, gradient and retarder lamp.
    /// Uses built-in UI Text so it needs no TextMeshPro resources. Also cycles the steering mode.
    /// </summary>
    public class MobileDash : MonoBehaviour
    {
        public BusController bus;
        public Text speedText, gearText, infoText, steerModeText;
        public Image rpmFill, retarderLamp;
        [Tooltip("Banner for GameManager messages (arrival, crashes, door warnings).")]
        public Text toastText;
        public CanvasGroup toastGroup;
        float toastT;

        static readonly string[] ModeNames = { "BUTTONS", "TILT", "WHEEL" };
        float t;

        void Start()
        {
            if (!bus) bus = FindFirstObjectByType<BusController>();
            // first launch on a phone: default to the on-screen steering wheel
            if (Application.isMobilePlatform && !PlayerPrefs.HasKey("bb_steer_init"))
            {
                PlayerPrefs.SetInt("bb_steer_init", 1);
                SaveData.Current.steeringMode = 2;
                SaveData.Save();
                MobileControlsLayout.RefreshAll();
            }
            UpdateModeLabel();
            if (toastGroup) toastGroup.alpha = 0f;
            if (GameManager.I) GameManager.I.OnMessage += ShowToast;
        }

        void OnDestroy() { if (GameManager.I) GameManager.I.OnMessage -= ShowToast; }

        void ShowToast(string text, MsgKind kind)
        {
            if (!toastText) return;
            toastText.text = text;
            toastText.color = kind == MsgKind.Good ? new Color(0.6f, 1f, 0.6f) : kind == MsgKind.Bad ? new Color(1f, 0.55f, 0.5f) : kind == MsgKind.Warn ? new Color(1f, 0.85f, 0.4f) : Color.white;
            toastT = text.Contains("\n") ? 12f : 4f;
        }

        void Update()
        {
            if (toastGroup)
            {
                toastT -= Time.unscaledDeltaTime;
                toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, toastT > 0f ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            }
            if (!bus) return;
            t -= Time.unscaledDeltaTime;
            if (rpmFill) rpmFill.fillAmount = Mathf.Lerp(rpmFill.fillAmount, bus.Rpm01, Time.deltaTime * 10f);
            if (t > 0f) return;
            t = 0.1f;
            if (speedText) speedText.text = Mathf.RoundToInt(bus.SpeedKmh).ToString();
            if (gearText) gearText.text = bus.Neutral ? "N" : bus.Reverse ? "R" : bus.Gear == 0 ? "N" : "D" + bus.Gear;
            if (infoText) infoText.text = $"{Mathf.RoundToInt(bus.Rpm)} rpm   {bus.SlopePercent:+0;-0;0}%";
            if (retarderLamp) retarderLamp.color = bus.RetarderOn ? new Color(0.2f, 0.9f, 0.3f) : new Color(1f, 1f, 1f, 0.15f);
        }

        /// <summary>Put the bus back upright on the road (left lane), e.g. after rolling off a ghat road.</summary>
        public void ResetBus()
        {
            if (!bus) return;
            var t = bus.transform;
            Vector3 p = t.position + Vector3.up * 1.5f;
            Quaternion r = Quaternion.Euler(0f, t.eulerAngles.y, 0f);
            var route = RoutePath.Main;
            if (route && route.Count > 1)
            {
                int hint = -1;
                float s = route.Project(t.position, ref hint, out _, out float dist);
                if (dist < 80f)
                {
                    route.Sample(s, -1.9f, out var rp, out var f);
                    f.y = 0f;
                    if (Vector3.Dot(f, t.forward) < 0f) { route.Sample(s, 1.9f, out rp, out f); f = -f; f.y = 0f; }
                    p = rp + Vector3.up * 1.2f;
                    r = Quaternion.LookRotation(f.normalized);
                }
            }
            bus.ResetTo(p, r);
            OnResetToRoad?.Invoke();
        }

        /// <summary>The driver used the reset-to-road button (counts as a collision in the trip score, P4-03).</summary>
        public static event System.Action OnResetToRoad;

        public void CycleSteerMode()
        {
            var s = SaveData.Current;
            s.steeringMode = s.steeringMode == 2 ? 0 : s.steeringMode == 0 ? 1 : 2;   // WHEEL → BUTTONS → TILT → WHEEL
            SaveData.Save();
            MobileControlsLayout.RefreshAll();
            UpdateModeLabel();
        }

        void UpdateModeLabel()
        {
            int m = Mathf.Clamp(SaveData.Current.steeringMode, 0, 2);
            if (steerModeText) steerModeText.text = ModeNames[m];
        }
    }
}
