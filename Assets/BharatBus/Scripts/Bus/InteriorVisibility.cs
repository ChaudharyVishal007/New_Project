using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Fleet audit H5: the cab and cabin interior (~85 k triangles: Interior_Cabin, Interior_Cockpit, SteeringWheel) is not
    /// drawn in the chase view while driving, where it cannot be made out through the tinted windows from 15 m behind
    /// (before/after captures identical; Editor: −5.8 % triangles on Low, −3.4 % on High). Every other view keeps it: the
    /// cabin and door views, the orbit view, the garage showroom and the title orbit (the side windows show the seats).
    /// Uses Renderer.forceRenderingOff, so LODs, shadows and colliders are untouched. Built-in coach only.
    /// </summary>
    public class InteriorVisibility : MonoBehaviour
    {
        Renderer[] interior; BusCamera busCam; bool hidden;
        /// <summary>For tests: true while the interior is skipped.</summary>
        public bool Hidden => hidden;
        public int Count => interior != null ? interior.Length : 0;

        void Start()
        {
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("Interior_") || r.name == "SteeringWheel") list.Add(r);
            interior = list.ToArray();
            busCam = FindFirstObjectByType<BusCamera>();
        }

        void LateUpdate()
        {
            // chase view while driving only: the title and the showroom disable BusCamera and drive the camera themselves
            bool hide = busCam && busCam.isActiveAndEnabled && busCam.mode == BusCamera.Mode.Chase;
            if (hide == hidden) return;
            hidden = hide;
            foreach (var r in interior) if (r) r.forceRenderingOff = hide;
        }

        void OnDisable() { if (hidden && interior != null) foreach (var r in interior) if (r) r.forceRenderingOff = false; hidden = false; }
    }
}
