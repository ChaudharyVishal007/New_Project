using UnityEngine;

namespace BharatBus
{
    /// <summary>
    /// Shows the worn-road pieces (RoadWear, built in the editor) only near the camera: gravel, cracks and patches cannot be made out further away.
    /// Checks a few pieces per frame, so there is no spike and nothing is allocated. The Low profile shows half as far.
    /// </summary>
    public class RoadWearLayer : MonoBehaviour
    {
        [Tooltip("Pieces further than this from the camera are not drawn (m).")] public float showWithin = 260f;
        MeshRenderer[] pieces; int next; Camera cam;
        /// <summary>For tests: pieces built, and pieces switched on now.</summary>
        public int Count => pieces != null ? pieces.Length : 0;
        /// <summary>For tests: pieces drawn now.</summary>
        public int Shown { get { int n = 0; if (pieces != null) foreach (var p in pieces) if (p.enabled) n++; return n; } }

        void Start() { pieces = GetComponentsInChildren<MeshRenderer>(true); Check(pieces.Length); }
        void LateUpdate() { Check(Mathf.CeilToInt(pieces.Length / 20f)); }

        void Check(int n)
        {
            if (!cam || !cam.isActiveAndEnabled) cam = Camera.main; if (!cam || pieces.Length == 0) return;
            float d = MobileQuality.Current == MobileQuality.Profile.Low ? showWithin * .5f : showWithin; var c = cam.transform.position;
            for (int i = 0; i < n; i++) { next = (next + 1) % pieces.Length; var p = pieces[next]; bool on = p.bounds.SqrDistance(c) < d * d; if (p.enabled != on) p.enabled = on; }
        }
    }
}
