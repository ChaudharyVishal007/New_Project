using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace BharatBus.UI
{
    /// <summary>
    /// Hides the driving HUD while a full-screen menu is open and puts back exactly what it hid: every screen-space root
    /// canvas below the menus (sorting order &lt; 500) and the panels' in-game opener buttons (GARAGE, II, SHIFTS, SETTINGS).
    /// A translucent backdrop is not enough: in linear colour the HUD text shows through it.
    /// </summary>
    public sealed class HudHider
    {
        public static readonly string[] Openers = { "GARAGE", "SHIFTS", "SETTINGS", "II", "CleanView" };
        readonly List<Canvas> canvases = new List<Canvas>(); readonly List<GameObject> openers = new List<GameObject>();
        public bool Hiding { get; private set; }

        /// <summary>Hides the HUD and every opener button (including the ones on <paramref name="self"/>).</summary>
        public void Hide(Canvas self)
        {
            if (Hiding) return; Hiding = true;
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            {
                if (!c.isRootCanvas || c.renderMode != RenderMode.ScreenSpaceOverlay) continue;
                if (c != self && c.enabled && c.sortingOrder < 500) { c.enabled = false; canvases.Add(c); }
                foreach (var n in Openers)
                {
                    var o = c.transform.Find(n);
                    if (o && o.gameObject.activeSelf && o.GetComponent<Button>()) { o.gameObject.SetActive(false); openers.Add(o.gameObject); }
                }
            }
        }

        /// <summary>Shows again only what <see cref="Hide"/> hid.</summary>
        public void Restore()
        {
            foreach (var c in canvases) if (c) c.enabled = true;
            foreach (var o in openers) if (o) o.SetActive(true);
            canvases.Clear(); openers.Clear(); Hiding = false;
        }
    }
}
