using UnityEngine;

namespace BharatBus.UI
{
    /// <summary>
    /// Which arrangement the driving screen uses. Wide (16:9 and wider, normal sizes): pause and hide top left, speed and map
    /// together top right, the switches in a block under them, then the gear lever, then the pedals. Compact (tablet shapes,
    /// large text or buttons): reading on the left, controls on the right. Every HUD part asks here, so they always agree.
    /// </summary>
    public static class HudZones
    {
        /// <summary>True in the driver's view when the dashboard shows the map: the speed panel then takes the map's corner, clear of the mirror.</summary>
        public static bool MapOnDash;
        static int frame = -1; static bool wide;
        public static bool Wide
        {
            get
            {
                if (frame == Time.frameCount) return wide; frame = Time.frameCount;
                var sa = SafeAreaFitter.Simulated ?? Screen.safeArea;
                return wide = Screen.height > 0 && UiScale.Text < 1.1f && UiScale.Touch < 1.1f && sa.width / Screen.height * 1080f >= 1850f;
            }
        }
    }

    /// <summary>Keeps a HUD part at one of two corners, following <see cref="HudZones.Wide"/>.</summary>
    public class HudZonePlace : MonoBehaviour
    {
        Vector2 wideCorner, widePos, corner, pos, dashPos; int now = -1;
        public static void Set(RectTransform r, Vector2 wideCorner, Vector2 widePos, Vector2 corner, Vector2 pos, Vector2? dashPos = null)
        { var z = r.gameObject.AddComponent<HudZonePlace>(); z.wideCorner = wideCorner; z.widePos = widePos; z.corner = corner; z.pos = pos; z.dashPos = dashPos ?? widePos; z.Update(); }
        void Update()
        {
            int w = HudZones.Wide ? HudZones.MapOnDash ? 2 : 1 : 0; if (w == now) return; now = w;
            var r = (RectTransform)transform; r.anchorMin = r.anchorMax = r.pivot = w > 0 ? wideCorner : corner; r.anchoredPosition = w == 2 ? dashPos : w == 1 ? widePos : pos;
        }
    }
}
