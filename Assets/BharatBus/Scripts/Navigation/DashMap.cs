using UnityEngine;
using UnityEngine.UI;

namespace BharatBus
{
    /// <summary>
    /// Brief 4 (from the user's reference): the offline navigation map on a small dashboard screen in the driver's view.
    /// A world-space canvas (0.26 × 0.16 m) on the dash left of the steering wheel, facing the driver's eye, holding a second
    /// <see cref="NavigationMapView"/> (the same M8 data and drawing as the HUD minimap; heading-up).
    /// Only one map updates at a time: in the cabin view the dash map is on and the HUD minimap is switched off; in every
    /// other view the dash map is off and the HUD minimap is back. Display only. Built-in coach only (child of its body).
    /// </summary>
    public class DashMap : MonoBehaviour
    {
        [Tooltip("Screen centre in bus space (m) and size (m). Left of the steering wheel, on the dash top.")]
        public Vector3 centre = new Vector3(0.20f, 1.628f, 5.60f);      // stands on the dash top (measured: 1.54 m high there), beside the dials
        public Vector2 sizeM = new Vector2(0.26f, 0.16f);
        public float pixelsPerMetre = 1500f;

        public NavigationMapView Map { get; private set; }
        public bool Showing => root && root.gameObject.activeSelf;
        public bool Built { get; private set; }

        RectTransform root; BusCamera busCam; NavigationHUD hud; Transform bus;

        void Start()
        {
            var nav = NavigationManager.I; var bc = FindFirstObjectByType<BusController>();
            bus = bc ? bc.transform : null;
            var body = bus ? bus.Find("Body/HRTC_Volvo") : null;
            if (!nav || !nav.Ready || !body) { enabled = false; return; }
            busCam = FindFirstObjectByType<BusCamera>(); hud = FindFirstObjectByType<NavigationHUD>();

            var go = new GameObject("DashMap", typeof(RectTransform), typeof(Canvas));
            root = (RectTransform)go.transform; root.SetParent(bus, false);
            var cv = go.GetComponent<Canvas>(); cv.renderMode = RenderMode.WorldSpace; cv.sortingOrder = 0;
            root.sizeDelta = sizeM * pixelsPerMetre; root.localScale = Vector3.one / pixelsPerMetre;
            root.localPosition = centre;
            var eye = busCam && busCam.cabinAnchor ? bus.InverseTransformPoint(busCam.cabinAnchor.position) : new Vector3(0.68f, 1.96f, 4.74f);   // the driver's eye
            root.localRotation = Quaternion.LookRotation(centre - eye, Vector3.up);   // the canvas is read looking along +z

            var bezel = new GameObject("Bezel", typeof(RectTransform), typeof(Image)).GetComponent<Image>(); bezel.transform.SetParent(root, false);
            var br = bezel.rectTransform; br.anchorMin = Vector2.zero; br.anchorMax = Vector2.one; br.offsetMin = new Vector2(-14, -14); br.offsetMax = new Vector2(14, 14);
            bezel.sprite = UI.UiKit.Rounded(20); bezel.type = Image.Type.Sliced; bezel.color = new Color(0.03f, 0.035f, 0.04f); bezel.raycastTarget = false;
            var vp = new GameObject("Viewport", typeof(RectTransform)).GetComponent<RectTransform>(); vp.SetParent(root, false);
            vp.anchorMin = Vector2.zero; vp.anchorMax = Vector2.one; vp.offsetMin = vp.offsetMax = Vector2.zero;
            Map = vp.gameObject.AddComponent<NavigationMapView>();
            Map.nav = nav; Map.font = UI.UiTheme.Current.BodyFont; Map.headingUp = true;
            NavigationHUD.MiniPalette(Map); Map.Build(vp);
            var ray = vp.GetComponent<GraphicRaycaster>(); if (ray) ray.enabled = false;   // not touchable on the dash
            root.SetParent(body, true);   // hidden with the built-in body when a mod vehicle is shown
            Built = true;
            Sync(true);
        }

        bool lastCabin;
        void LateUpdate() { if (Built) Sync(false); }

        void Sync(bool force)
        {
            // only while the screen can be seen: another vehicle from the garage hides the built-in body, and then the HUD map stays
            bool cabin = busCam && busCam.mode == BusCamera.Mode.Cabin && root.parent && root.parent.gameObject.activeInHierarchy;
            if (!force && cabin == lastCabin) return;
            lastCabin = cabin;
            root.gameObject.SetActive(cabin);
            if (hud) hud.SuppressMini(cabin);   // one map at a time: the HUD minimap and its pills step aside in the cabin view
        }
    }
}
