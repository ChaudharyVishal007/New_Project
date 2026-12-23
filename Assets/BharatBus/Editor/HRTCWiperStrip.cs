// P1-05: the built-in coach's wipers were modelled parked and joined into the static body mesh by
// Tools/Blender/build_hrtc_volvo.py ("wipers parked on the lower windscreen"), so they cannot move. BusWipers now builds
// moving wipers at runtime; this import step removes the baked copies so the parked position is empty while they sweep.
// Re-running the Blender script would re-bake the whole body atlas, so the strip happens at import instead:
//   - only HRTC_Volvo.fbx, only meshes named HRTC_Volvo_Mesh / _LOD1 / _LOD2, only the Body submesh (0);
//   - a triangle is removed only when ALL three vertices lie inside one of the two wiper volumes below.
// Volumes are in mesh space (x = Blender x, y = Blender y, z = -Blender z): blades x0..x1 at y = front_y(1.30) - 0.035,
// z = 1.30 m, arm tube to 1.36 m. They sit 3-15 cm in front of the windscreen and touch no body panel.
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace BharatBus.EditorTools
{
    public class HRTCWiperStrip : AssetPostprocessor
    {
        /// <summary>Wiper volumes in mesh space (min, max). Shared with BusWipers' geometry and the tests.</summary>
        public static readonly Bounds[] Volumes =
        {
            new Bounds(new Vector3(-0.60f, -5.950f, -1.330f), new Vector3(0.90f, 0.100f, 0.140f)),   // driver side: x -1.05 .. -0.15
            new Bounds(new Vector3(0.44f, -5.950f, -1.330f), new Vector3(0.90f, 0.100f, 0.140f)),    // door side:   x -0.01 .. 0.89
        };

        /// <summary>Triangles removed per mesh at the last import (for the tests and the QA report).</summary>
        public static readonly Dictionary<string, int> LastRemoved = new Dictionary<string, int>();

        void OnPostprocessModel(GameObject root)
        {
            if (!assetPath.EndsWith("/HRTC_Volvo.fbx")) return;
            if (root.transform.Find("MirrorGlass_L")) return;      // the 9600 model is exported without wipers; these volumes belong to the old body
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var m = mf.sharedMesh;
                if (!m || !(m.name == "HRTC_Volvo_Mesh" || m.name == "HRTC_Volvo_LOD1" || m.name == "HRTC_Volvo_LOD2")) continue;
                LastRemoved[m.name] = Strip(m);
            }
        }

        /// <summary>Removes the wiper triangles from submesh 0. Returns how many were removed.</summary>
        public static int Strip(Mesh m)
        {
            var v = m.vertices;
            var tris = m.GetTriangles(0);
            var keep = new List<int>(tris.Length);
            int removed = 0;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 a = v[tris[i]], b = v[tris[i + 1]], c = v[tris[i + 2]];
                bool wiper = false;
                foreach (var vol in Volumes)
                    if (vol.Contains(a) && vol.Contains(b) && vol.Contains(c)) { wiper = true; break; }
                if (wiper) { removed++; continue; }
                keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]);
            }
            if (removed > 0) m.SetTriangles(keep, 0, true);
            return removed;
        }
    }
}
