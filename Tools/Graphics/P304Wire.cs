// P3-04: air / fuel / coolant systems on the bus, on-screen gauge strip, cockpit readout (EDIT MODE).
//   unity command script run --file Tools/Graphics/P304Wire.cs --entry P304Wire.Run --args '[-0.034, 0.0011]' --timeout 180
// args: readout offset below the gear text along the bus's up (m), TextMesh characterSize.
using BharatBus;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class P304Wire
{
    public static string Run(double down, double charSize)
    {
        var bus = Object.FindFirstObjectByType<BusController>();
        var sys = bus.GetComponent<BusSystems>() ?? bus.gameObject.AddComponent<BusSystems>();
        sys.bus = bus; sys.door = bus.GetComponent<BusDoor>(); EditorUtility.SetDirty(sys);

        var ui = GameObject.Find("SystemsUI") ?? new GameObject("SystemsUI");
        var g = ui.GetComponent<SystemsGauges>() ?? ui.AddComponent<SystemsGauges>();
        g.systems = sys;

        var ci = bus.GetComponentInChildren<CockpitInstruments>();
        var gear = ci ? ci.gearText : null; string cockpit = "no gear text";
        if (gear)
        {
            var t = gear.transform.parent.Find("SystemsText");
            if (!t) { t = Object.Instantiate(gear.gameObject, gear.transform.parent).transform; t.name = "SystemsText"; }
            t.rotation = gear.transform.rotation; t.localScale = gear.transform.localScale;
            t.position = gear.transform.position + bus.transform.up * (float)down;
            var tm = t.GetComponent<TextMesh>(); tm.characterSize = (float)charSize; tm.text = "8.0 bar   70%   60°C";
            g.cockpitText = tm; EditorUtility.SetDirty(tm); EditorUtility.SetDirty(t);
            cockpit = $"cockpit readout {down:0.000} m below the gear text, size {charSize}";
        }
        EditorUtility.SetDirty(g);
        EditorSceneManager.MarkSceneDirty(bus.gameObject.scene); EditorSceneManager.SaveScene(bus.gameObject.scene);
        return $"BusSystems on the bus; SystemsGauges in the scene; {cockpit}";
    }
}
