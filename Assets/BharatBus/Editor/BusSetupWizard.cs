using UnityEditor;
using UnityEngine;

namespace BharatBus.EditorTools
{
    /// <summary>
    /// Select your bus root (with BusController) and run "Bharat Bus > Tune Bus Wheels" to give
    /// every WheelCollider sensible heavy-vehicle settings. Also adds the standard components.
    /// </summary>
    public static class BusSetupWizard
    {
        [MenuItem("Bharat Bus/Add Bus Components To Selection")]
        static void AddComponents()
        {
            var go = Selection.activeGameObject;
            if (!go) { EditorUtility.DisplayDialog("Bharat Bus", "Select your bus root object first.", "OK"); return; }
            Undo.RegisterFullObjectHierarchyUndo(go, "Add bus components");
            if (!go.GetComponent<Rigidbody>()) go.AddComponent<Rigidbody>();
            foreach (var t in new[] { typeof(BusController), typeof(BusDoor), typeof(BusLights), typeof(BusAudioManager), typeof(PassengerManager), typeof(FloatingOrigin), typeof(LiveryLoader) })
                if (!go.GetComponent(t)) go.AddComponent(t);
            go.tag = "Player";
            Debug.Log("Bus components added. Now create WheelColliders and fill in BusController > Axles, then run 'Tune Bus Wheels'.");
        }

        [MenuItem("Bharat Bus/Tune Bus Wheels")]
        static void Tune()
        {
            var go = Selection.activeGameObject;
            var bus = go ? go.GetComponent<BusController>() : null;
            if (!bus) { EditorUtility.DisplayDialog("Bharat Bus", "Select the bus root (with BusController).", "OK"); return; }
            int wheelCount = 0;
            foreach (var a in bus.axles) { if (a.left) wheelCount++; if (a.right) wheelCount++; }
            if (wheelCount == 0) { EditorUtility.DisplayDialog("Bharat Bus", "Fill in BusController > Axles first.", "OK"); return; }
            float perWheel = bus.mass / wheelCount;

            foreach (var a in bus.axles)
                foreach (var wc in new[] { a.left, a.right })
                {
                    if (!wc) continue;
                    Undo.RecordObject(wc, "Tune wheel");
                    wc.mass = 120f;
                    wc.radius = Mathf.Approximately(wc.radius, 0.5f) ? 0.52f : wc.radius;
                    wc.suspensionDistance = 0.28f;
                    wc.forceAppPointDistance = 0.1f;
                    var spring = wc.suspensionSpring;
                    spring.spring = perWheel * 9.81f * 3.2f / wc.suspensionDistance;   // ~30% sag
                    spring.damper = spring.spring * 0.08f;
                    spring.targetPosition = 0.4f;
                    wc.suspensionSpring = spring;

                    var fwd = wc.forwardFriction;
                    fwd.extremumSlip = 0.4f; fwd.extremumValue = 1.1f; fwd.asymptoteSlip = 0.8f; fwd.asymptoteValue = 0.6f; fwd.stiffness = 1.6f;
                    wc.forwardFriction = fwd;
                    var side = wc.sidewaysFriction;
                    // heavy-tyre grip on dry road (ESTIMATED): it slides before the bus can tip; the slope at small slip, and so normal steering, is the same as before
                    side.extremumSlip = a.steering ? 0.09f : 0.085f; side.extremumValue = 1.0f; side.asymptoteSlip = 0.4f; side.asymptoteValue = 0.88f; side.stiffness = a.steering ? 0.65f : 0.75f;
                    wc.sidewaysFriction = side;
                    EditorUtility.SetDirty(wc);
                }
            var rb = go.GetComponent<Rigidbody>();
            Undo.RecordObject(rb, "Tune rigidbody");
            rb.mass = bus.mass;
#if UNITY_6000_0_OR_NEWER
            rb.linearDamping = 0.02f; rb.angularDamping = 0.6f;
#else
            rb.drag = 0.02f; rb.angularDrag = 0.6f;
#endif
            Debug.Log($"Tuned {wheelCount} wheels for a {bus.mass:0} kg bus. Make sure CenterOfMass is ~0.9 m above the ground.");
        }
    }
}
