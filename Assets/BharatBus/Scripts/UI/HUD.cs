using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// In-game HUD: money, passengers, comfort, damage, next stop, speedometer, gear, gradient,
    /// hints, toasts and floating "+₹45 ticket" popups. Every field is optional.
    /// </summary>
    public class HUD : MonoBehaviour
    {
        [Header("Sources")]
        public BusController bus;
        public PassengerManager passengers;
        public BusDoor door;

        [Header("Top-left")]
        public TMP_Text moneyText;
        public TMP_Text paxText, comfortText, damageText;
        public RectTransform popupParent;
        public TMP_Text popupPrefab;

        [Header("Next stop")]
        public TMP_Text nextStopName, nextStopInfo;

        [Header("Speedometer")]
        public TMP_Text speedText, gearText, slopeText;
        public RectTransform needle;
        public float needleMinAngle = 135f, needleMaxAngle = -135f, maxDial = 120f;
        public Image rpmFill;

        [Header("Messages")]
        public TMP_Text hintText;
        public CanvasGroup toastGroup;
        public TMP_Text toastText;
        public Image toastBackground;
        public Color info = new Color(0.07f, 0.09f, 0.12f, 0.85f), good = new Color(0.1f, 0.4f, 0.15f, 0.9f),
                     warn = new Color(0.85f, 0.45f, 0f, 0.92f), bad = new Color(0.7f, 0.1f, 0.1f, 0.92f);

        Coroutine toastCo;
        float uiT;

        void Start()
        {
            if (GameManager.I)
            {
                GameManager.I.OnMessage += Toast;
                GameManager.I.OnMoneyChanged += Popup;
            }
            if (toastGroup) toastGroup.alpha = 0;
        }

        void OnDestroy()
        {
            if (GameManager.I)
            {
                GameManager.I.OnMessage -= Toast;
                GameManager.I.OnMoneyChanged -= Popup;
            }
        }

        void Update()
        {
            if (!bus) return;
            float kmh = bus.SpeedKmh;
            if (needle) needle.localEulerAngles = new Vector3(0, 0, Mathf.Lerp(needleMinAngle, needleMaxAngle, kmh / maxDial));
            if (rpmFill) rpmFill.fillAmount = bus.Rpm01;

            uiT -= Time.unscaledDeltaTime;
            if (uiT > 0) return;
            uiT = 0.1f;   // text updates 10×/s is plenty and saves garbage on phones

            var gm = GameManager.I;
            if (speedText) speedText.text = Mathf.RoundToInt(kmh).ToString();
            if (gearText) gearText.text = bus.Reverse ? "R" : bus.Gear == 0 ? "-" : bus.Gear.ToString();
            if (slopeText) slopeText.text = Mathf.Abs(bus.SlopePercent) > 3f ? $"{(bus.SlopePercent > 0 ? "▲" : "▼")} {Mathf.Abs(bus.SlopePercent):0}%" : "";
            if (gm)
            {
                if (moneyText) { moneyText.text = Compat.INR(gm.Money); moneyText.color = gm.Money < 0 ? new Color(1f, 0.4f, 0.4f) : new Color(1f, 0.84f, 0.3f); }
                if (comfortText) comfortText.text = Mathf.RoundToInt(gm.comfort) + "%";
                if (damageText) damageText.text = Mathf.RoundToInt(gm.damage) + "%";
            }
            if (passengers)
            {
                if (paxText) paxText.text = $"{passengers.onboardDest.Count}/{passengers.capacity}";
                var st = passengers.NextStop;
                if (st)
                {
                    float d = passengers.NextStopDistance;
                    if (nextStopName) nextStopName.text = $"{st.stopName}  <size=80%><color=#FFCC80>{st.hindiName}</color></size>";
                    if (nextStopInfo) nextStopInfo.text = $"{(d >= 1000 ? (d / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(d) + " m")} · {st.waiting.Count} waiting · {passengers.AlightingAt(st)} getting off";
                }
                else if (nextStopName) { nextStopName.text = "End of route"; if (nextStopInfo) nextStopInfo.text = ""; }
            }
            if (hintText) hintText.text = Hint();
        }

        string Hint()
        {
            if (!passengers || !door) return "";
            var st = passengers.NextStop;
            bool inZone = st && st.Contains(bus.transform.position);
            bool touch = Application.isMobilePlatform;
            if (door.IsOpenCommanded && !inZone) return touch ? "Doors open — tap DOOR to close" : "Doors open — press E to close";
            if (inZone && !st.served && !door.IsOpenCommanded) return bus.SpeedKmh > 1 ? "Stop the bus…" : touch ? "Tap DOOR to open" : "Press E to open the doors";
            if (st && !st.served && passengers.NextStopDistance < 250 && !inZone) return "Bus stop ahead — slow down and stop on the LEFT";
            if (passengers.DistanceFromRoute > 12f) return "You are off the route";
            if (passengers.RouteLateral > 0.8f && bus.ForwardSpeed > 5f && passengers.DistanceFromRoute < 8f) return "Keep LEFT!";
            if (bus.SlopePercent < -8f && bus.SpeedKmh > 35f) return "Steep descent — slow down";
            return "";
        }

        void Toast(string msg, MsgKind kind)
        {
            if (!toastGroup || !toastText) return;
            toastText.text = msg;
            if (toastBackground) toastBackground.color = kind == MsgKind.Good ? good : kind == MsgKind.Warn ? warn : kind == MsgKind.Bad ? bad : info;
            if (toastCo != null) StopCoroutine(toastCo);
            toastCo = StartCoroutine(ToastRoutine());
        }

        IEnumerator ToastRoutine()
        {
            toastGroup.alpha = 1;
            yield return new WaitForSecondsRealtime(2.4f);
            for (float t = 0; t < 0.3f; t += Time.unscaledDeltaTime) { toastGroup.alpha = 1 - t / 0.3f; yield return null; }
            toastGroup.alpha = 0;
        }

        void Popup(int delta, string reason)
        {
            if (!popupPrefab || !popupParent) return;
            var p = Instantiate(popupPrefab, popupParent);
            p.text = (delta >= 0 ? "+" : "") + Compat.INR(delta) + (string.IsNullOrEmpty(reason) ? "" : " " + reason);
            p.color = delta >= 0 ? new Color(0.41f, 0.94f, 0.68f) : new Color(1f, 0.42f, 0.42f);
            StartCoroutine(FloatUp(p));
        }

        IEnumerator FloatUp(TMP_Text p)
        {
            var rt = p.rectTransform;
            Vector2 start = rt.anchoredPosition;
            for (float t = 0; t < 1.6f; t += Time.unscaledDeltaTime)
            {
                rt.anchoredPosition = start + Vector2.up * (t * 30f);
                p.alpha = t < 0.2f ? t / 0.2f : 1f - (t - 0.2f) / 1.4f;
                yield return null;
            }
            Destroy(p.gameObject);
        }
    }
}
