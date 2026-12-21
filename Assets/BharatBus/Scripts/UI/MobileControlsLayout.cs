using System.Collections.Generic;
using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Shows the right on-screen controls for the chosen steering mode and hides
    /// all touch controls on PC (unless forceOnPC is ticked for testing in the Editor).
    /// </summary>
    public class MobileControlsLayout : MonoBehaviour
    {
        static readonly List<MobileControlsLayout> all = new List<MobileControlsLayout>();

        public GameObject touchRoot;        // everything touch-related
        public GameObject arrowButtons;     // ◀ ▶
        public GameObject steeringWheel;    // SteeringWheelUI
        public GameObject tiltHint;
        public bool forceOnPC = false;

        void OnEnable() { all.Add(this); Refresh(); if (!GetComponent<HudTouchLayout>()) gameObject.AddComponent<HudTouchLayout>(); }   // UI stage 7 layout and look
        void OnDisable() { all.Remove(this); }

        public static void RefreshAll() { foreach (var m in all) m.Refresh(); }

        public void Refresh()
        {
            bool touch = Application.isMobilePlatform || forceOnPC;
            if (touchRoot) touchRoot.SetActive(touch);
            int mode = SaveData.Current.steeringMode;
            if (arrowButtons) arrowButtons.SetActive(mode == 0);
            if (steeringWheel) steeringWheel.SetActive(mode == 2);
            if (tiltHint) tiltHint.SetActive(mode == 1);
        }
    }
}
