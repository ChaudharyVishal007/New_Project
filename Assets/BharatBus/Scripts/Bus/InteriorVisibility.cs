using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// The detailed cab and saloon (~85 k triangles) are drawn only where they can be made out: the cabin, door and near orbit views, the garage
    /// showroom and the title. In the chase view and from further away the light interior "Saloon_Far" (InteriorShellBuilder) takes their place,
    /// so the windows never look into an empty body (defect found 2026-12-23: H5 had simply switched the interior off).
    /// Uses Renderer.forceRenderingOff, so LODs, shadows and colliders are untouched. Built-in coach only.
    /// </summary>
    public class InteriorVisibility : MonoBehaviour
    {
        const float FarDistance = 18f;
        Renderer[] interior; Renderer far; BusCamera busCam; Camera view; bool hidden;
        /// <summary>For tests: the light interior, null when it has not been built.</summary>
        public Renderer Far => far;
        /// <summary>For tests: true while the interior is skipped.</summary>
        public bool Hidden => hidden;
        public int Count => interior != null ? interior.Length : 0;

        void Start()
        {
            var list = new System.Collections.Generic.List<Renderer>();
            foreach (var r in GetComponentsInChildren<Renderer>(true))
                if (r.name.StartsWith("Interior_") || r.name == "SteeringWheel") list.Add(r); else if (r.name == "Saloon_Far") far = r;
            interior = list.ToArray();
            busCam = FindFirstObjectByType<BusCamera>(); if (busCam) view = busCam.GetComponent<Camera>();
            if (far) far.forceRenderingOff = true;
        }

        void LateUpdate()
        {
            // while driving only: the title and the showroom disable BusCamera and drive the camera themselves
            bool hide = busCam && busCam.isActiveAndEnabled && (busCam.mode == BusCamera.Mode.Chase
                || (busCam.mode != BusCamera.Mode.Cabin && view && (view.transform.position - transform.position).sqrMagnitude > FarDistance * FarDistance));
            if (hide == hidden) return;
            hidden = hide;
            foreach (var r in interior) if (r) r.forceRenderingOff = hide;
            if (far) far.forceRenderingOff = !hide;
        }

        void OnDisable() { if (hidden && interior != null) foreach (var r in interior) if (r) r.forceRenderingOff = false; if (far) far.forceRenderingOff = true; hidden = false; }
    }
}
