using UnityEngine;

namespace BharatBus.UI
{
    /// <summary>
    /// Brief 4 (from the user's reference): a clean view. Hides the HUD's information panels (cluster card, passenger card,
    /// navigation card, map and route info) so the road and the cockpit show; the pause and clean-view buttons, the touch
    /// controls, messages and hints stay. Panels fade through a CanvasGroup (they keep updating), so this never fights
    /// <see cref="HudHider"/>, which enables and disables whole canvases for menus. Session only.
    /// </summary>
    public static class HudPanels
    {
        /// <summary>Panel roots by name (each gets a CanvasGroup): SystemsGauges "Cluster", PassengerPanel "PassengerCard",
        /// NavigationHUD's cards and map.</summary>
        public static readonly string[] Names = { "Cluster", "PassengerCard", "ManeuverCard", "NavMap", "RouteInfo", "ElevationPill", "RoadPill", "SpeedLimit" };
        public static bool Hidden { get; private set; }
        public static event System.Action<bool> OnChanged;

        public static void Toggle() => Set(!Hidden);

        /// <summary>True while the engine is off and only the start button shows (EngineStartHud); the player's own choice is kept.</summary>
        public static bool Asleep { get; private set; }
        public static void SetAsleep(bool on) { Asleep = on; Apply(); }

        public static void Set(bool hidden) { Hidden = hidden; Apply(); OnChanged?.Invoke(hidden); }

        static void Apply()
        {
            bool hidden = Hidden || Asleep;
            foreach (var rt in Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (System.Array.IndexOf(Names, rt.name) < 0) continue;
                if (!rt.TryGetComponent(out CanvasGroup g)) g = rt.gameObject.AddComponent<CanvasGroup>();
                g.alpha = hidden ? 0f : 1f; g.blocksRaycasts = !hidden; g.interactable = !hidden;
            }
        }
    }
}
