// P1-09 wiring (EDIT MODE), idempotent:
//   unity command script run --file Tools/Graphics/P109Wire.cs --entry P109Wire.Run --timeout 900
// Headlights 150 / 85 m / 60° (inner 32°); cockpit material gets the emission keyword (black: no change by day) so the
// needles can glow at night; a small cool dash fill light; zone reflection probes along the route.
using BharatBus;
using BharatBus.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P109Wire
{
    public static string Run()
    {
        var bus = Object.FindFirstObjectByType<BusController>();
        var bl = bus.GetComponent<BusLights>();
        foreach (var h in bl.headlights) if (h) { h.intensity = 150f; h.range = 85f; h.spotAngle = 60f; h.innerSpotAngle = 32f; EditorUtility.SetDirty(h); }

        var cockpit = AssetDatabase.LoadAssetAtPath<Material>("Assets/BharatBus/Art/Bus/Materials/HRTC_Cockpit.mat");
        cockpit.EnableKeyword("_EMISSION"); cockpit.SetColor("_EmissionColor", Color.black);
        cockpit.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; EditorUtility.SetDirty(cockpit);

        var ci = bus.GetComponent<CockpitInstruments>();
        var fillT = bus.transform.Find("DashFill");
        var fill = fillT ? fillT.GetComponent<Light>() : null;
        if (!fill)
        {
            var go = new GameObject("DashFill"); go.transform.SetParent(bus.transform, false);
            fill = go.AddComponent<Light>();
        }
        fill.transform.localPosition = new Vector3(0.72f, 1.85f, 4.8f);         // just above the dash, ahead of the driver (CabinCamAnchor 0.72, 2.0, 4.2)
        fill.type = LightType.Point; fill.range = 1.0f; fill.intensity = 0.15f; fill.color = new Color(0.7f, 0.8f, 1f);
        fill.shadows = LightShadows.None; fill.renderMode = LightRenderMode.ForcePixel; fill.enabled = false;
        ci.dashFill = fill; EditorUtility.SetDirty(ci);

        // gear display read mirrored from the driver's seat (pre-existing): face the text toward the eye
        var gt = ci.gearText ? ci.gearText.transform : null;
        var eye = bus.transform.Find("CabinCamAnchor");
        // (the builder used the FBX root's up, which is rotated ~90° about X): aim at the eye with the bus's real up
        if (gt && eye) { gt.rotation = Quaternion.LookRotation(gt.position - eye.position, bus.transform.up); EditorUtility.SetDirty(gt); }   // +Z away from the viewer

        string probes = ZoneProbes.Build();
        EditorSceneManager.MarkSceneDirty(bus.gameObject.scene); EditorSceneManager.SaveScene(bus.gameObject.scene);
        AssetDatabase.SaveAssets();
        return $"headlights 150/85 m/60°; cockpit emission keyword on; dash fill light; {probes}";
    }
}
